using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Somewhere with enough flat floor to set up shop.</summary>
    public class FlatGoal : Goal
    {
        public const int Width = 7;
        /// <summary>The floor strip starting at column x, feet row y: solid, level, with room above.</summary>
        public static bool Strip(int x, int y)
        {
            for (int k = 0; k < Width; k++)
            {
                if (!Grid.InBounds(x + k, y + 1) || !Grid.Solid(x + k, y + 1)) return false;
                Tile f = Main.tile[x + k, y + 1];
                if (f.Slope != 0 || f.IsHalfBlock) return false;
                for (int h = 0; h < 3; h++)
                {
                    Tile t = Main.tile[x + k, y - h];
                    if ((t.HasTile && !Main.tileCut[t.TileType]) || t.LiquidAmount > 0) return false;
                }
            }
            return true;
        }
        public static int? Start(Spot s)
        {
            for (int o = 2; o <= 3; o++) if (Strip(s.X - o, s.Y)) return s.X - o;
            return null;
        }
        public override bool Done(Spot s) => Start(s).HasValue;
        public override float Estimate(Spot s) => 0f;
        public override int Heading(Spot s) => 1;
    }

    /// <summary>
    /// Turns ore into armor: bench, furnace and anvil on a flat bit of floor, bars, then the best pieces it can afford.
    /// Packs the stations up again afterwards.
    /// </summary>
    public class Smith
    {
        enum Phase { Find, Bench, Furnace, Bars, Anvil, Make, Pack }
        Phase phase; int ticks, stuck, cooldown; int floor, row;
        readonly Runner legs = new();
        public Runner Legs => legs;
        public bool Finished { get; private set; }
        public bool Worked { get; private set; }
        /// <summary>For hardmode ore: the pickaxe, then the anvil, then armor.</summary>
        public bool Hard;
        public string Doing = "";

        static readonly int[] Stations = { TileID.MythrilAnvil, TileID.Anvils, TileID.Furnaces, TileID.WorkBenches };
        readonly HashSet<Point> mine = new(); int done;
        static bool Station(Item i, int tile) => i.createTile == tile;

        /// <summary>Is there enough in the bag for at least one better piece, anvil and all?</summary>
        public static bool Ready(Player p)
        {
            bool furnace = Core.Pack.Slot(p, i => Station(i, TileID.Furnaces)) >= 0
                || Core.Pack.Count(p, i => i.type == ItemID.StoneBlock) >= 20 && Gear.Wood(p) >= 4 && (Core.Pack.Count(p, i => i.type == ItemID.Torch) >= 3 || Core.Pack.Count(p, i => i.type == ItemID.Gel) >= 1 && Gear.Wood(p) >= 5);
            bool bench = Core.Pack.Slot(p, i => Station(i, TileID.WorkBenches)) >= 0 || Gear.Wood(p) >= 14;
            if (!furnace || !bench) return false;
            bool anvil = Core.Pack.Slot(p, i => Station(i, TileID.Anvils)) >= 0;
            int soft = Math.Max(Ore.Bars(p, Ore.All[0]), Ore.Bars(p, Ore.All[1]));
            if (!anvil && soft < 5) return false;
            if (Tune.Hook > 0f && !Zip.IsHook(p.miscEquips[4]) && Zip.Gems(p) >= 15) return true;
            float shot = Gear.Shot(p);
            if (Ore.EvilBow(p) > shot) return true;
            if (Tune.Pails > 0f && anvil && Spare(p) && Pail.Wanted(p) >= 4 && soft >= 8) return true;
            bool armored = Gear.Armored(p);
            int pick = Core.Pack.BestPick(p), power = pick < 0 ? 0 : p.inventory[pick].pick;
            foreach (var k in Ore.All)
            {
                int bars = Ore.Bars(p, k) - (!anvil && k.Rank == 1 && Ore.Bars(p, k) == soft ? 5 : 0);
                if (bars >= 7 && (shot < 8 || armored) && (k.Rank == 1 ? 8 : k.Rank == 2 ? 9 : 11) > shot + 1) return true;
                if (bars >= 12 && (power < 40 || armored) && Gear.Wood(p) >= 8 && (k.Rank == 1 ? 40 : k.Rank == 2 ? 45 : 55) > power + 3) return true;
                for (int s = 0; s < 3; s++)
                    if (bars >= Cost(k.Rank, s) && Defense(k, s) > p.armor[s].defense) return true;
            }
            return false;
        }

        /// <summary>Armored well enough for hell: iron is free for other things.</summary>
        static bool Spare(Player p) => p.statDefense >= Tune.Plated;
        static int Cost(int rank, int slot) => slot switch { 0 => rank == 1 ? 15 : rank == 2 ? 15 : 20, 1 => rank == 1 ? 25 : rank == 2 ? 25 : 30, _ => rank == 1 ? 20 : rank == 2 ? 20 : 25 };
        public static int Defense(in Ore.Kind k, int slot) => slot switch { 1 => k.Rank + 2, _ => k.Rank + 1 };

        void Go(Phase n) { phase = n; stuck = 0; BotLog.Write("smith: " + n); }
        void Quit(string why) { Finished = true; BotLog.Write("smith: " + why, true); }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs();
            ticks++; stuck++;
            if (cooldown > 0) cooldown--;
            legs.Stats = stats; legs.Synchronous = sync;
            Spot here = Runner.Where(p);
            if (ticks > 60 * 120) { Quit("taking too long, leaving it"); return io; }

            if (phase == Phase.Find)
            {
                Doing = "looking for a flat spot to smith on";
                if (p.velocity.Y == 0f && FlatGoal.Start(here) is int s) { floor = s; row = here.Y; Go(Hard ? Phase.Furnace : Phase.Bench); return io; }   // hardmode metal needs no workbench
                if (legs.Want is not FlatGoal || legs.Finished) legs.Begin(new FlatGoal());
                if (legs.Pacing >= 2) { Quit("nowhere flat around here"); return io; }
                return legs.Tick(p);
            }

            if (Hard) foreach (int t in Stations) if (Find(t) is Point f) mine.Add(f);
            if (Hard && phase == Phase.Pack)
            {
                // Everything it put down comes along again, also what it was chased away from. Without a furnace there is no more smelting.
                Doing = "packing up the smithy"; Point near = default; float nd = 1e9f;
                foreach (Point q in mine) if (Main.tile[q.X, q.Y].HasTile && Array.IndexOf(Stations, (int)Main.tile[q.X, q.Y].TileType) >= 0) { float d = Math.Abs(q.X - here.X) + Math.Abs(q.Y - here.Y); if (d < nd) { nd = d; near = q; } }
                if (near == default || stuck > 60 * 40) { if (++done > 40) Finished = true; return io; }
                if (p.velocity.Y == 0f && new ReachGoal(near).Done(here)) { legs.Forget(); if (Core.Pack.Hold(p, Core.Pack.BestPick(p))) { io.Aim = new Vector2(near.X * 16 + 8, near.Y * 16 + 8); io.Use = true; } return io; }
                if (legs.Want is not ReachGoal rg || rg.At != near || legs.Finished) legs.Begin(new ReachGoal(near));
                return legs.Tick(p);
            }
            // Stay in the middle, where everything is in reach.
            if (here.Y != row || Math.Abs(here.X - floor - 2) > 3) { phase = Phase.Find; legs.Forget(); return io; }
            io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(floor + 2), stats.Slow);
            if (stuck > 400) { if (phase == Phase.Pack) Finished = true; else Go(Phase.Pack); return io; }
            p.AdjTiles();

            switch (phase)
            {
                case Phase.Bench:
                    Doing = "setting up the smithy";
                    if (Standing(TileID.WorkBenches)) { Go(Phase.Furnace); break; }
                    if (Core.Pack.Slot(p, i => Station(i, TileID.WorkBenches)) < 0) { if (!Gear.Make(p, r => Station(r.createItem, TileID.WorkBenches))) Go(Phase.Pack); break; }
                    Put(p, TileID.WorkBenches, new Point(floor, row), ref io);
                    break;
                case Phase.Furnace:
                    if (Standing(TileID.Furnaces)) { Go(Phase.Bars); break; }
                    if (Core.Pack.Slot(p, i => Station(i, TileID.Furnaces)) < 0)
                    {
                        if (Core.Pack.Count(p, i => i.type == ItemID.Torch) < 3) Gear.Make(p, r => r.createItem.type == ItemID.Torch);
                        if (!Gear.Make(p, r => Station(r.createItem, TileID.Furnaces) && r.createItem.type == ItemID.Furnace)) Go(Phase.Pack);
                        break;
                    }
                    Put(p, TileID.Furnaces, new Point(floor + 3, row), ref io);
                    break;
                case Phase.Bars:
                    Doing = "smelting";
                    if (cooldown > 0) break;
                    cooldown = 3;
                    bool any = false;
                    foreach (var k in Ore.All) if (Gear.Make(p, r => r.createItem.type == k.Bar, true)) { any = true; stuck = 0; break; }
                    if (!any && Ore.EvilBow(p) > Gear.Shot(p)) foreach (var k in Ore.Evil) if (Gear.Make(p, r => r.createItem.type == k.Bar, true)) { any = true; stuck = 0; break; }
                    if (!any && Hard) foreach (var k in Ore.Hard) if (Gear.Make(p, r => r.createItem.type == k.Bar, true)) { any = true; stuck = 0; break; }
                    if (!any) Go(Phase.Anvil);
                    break;
                case Phase.Anvil:
                    Doing = "setting up the anvil";
                    if (Hard && Core.Pack.Slot(p, i => Station(i, TileID.MythrilAnvil)) >= 0) { Put(p, TileID.MythrilAnvil, new Point(floor + 5, row), ref io); break; }
                    if (Standing(TileID.Anvils) || Standing(TileID.MythrilAnvil)) { Go(Phase.Make); break; }
                    if (Core.Pack.Slot(p, i => Station(i, TileID.Anvils)) < 0) { if (!Gear.Make(p, r => Station(r.createItem, TileID.Anvils))) Go(Phase.Pack); break; }
                    Put(p, TileID.Anvils, new Point(floor + 5, row), ref io);
                    break;
                case Phase.Make:
                    Doing = "forging armor";
                    if (cooldown > 0) break;
                    if (Carpenter.Mill(p)) { cooldown = 12; stuck = 0; break; }
                    if (Hard && (Core.Pack.BestPick(p) is int bp && bp >= 0 && p.inventory[bp].pick < 110 && Gear.Make(p, r => r.createItem.type is ItemID.CobaltPickaxe or ItemID.PalladiumPickaxe)
                        || !Hardrock.HasAnvil(p) && Gear.Make(p, r => r.createItem.type is ItemID.MythrilAnvil or ItemID.OrichalcumAnvil))) { cooldown = 12; stuck = 0; Worked = true; break; }
                    if (Gear.CraftNext(p)) { cooldown = 12; stuck = 0; Worked = true; }
                    else if (Spare(p) && Pail.Wanted(p) > 0 && Gear.Make(p, r => r.createItem.type == ItemID.EmptyBucket)) { cooldown = 12; stuck = 0; Worked = true; }
                    else if (stuck > 25) Go(Phase.Pack);
                    break;
                case Phase.Pack:
                    Doing = "packing up the smithy";
                    foreach (int t in new int[] { TileID.MythrilAnvil, TileID.Anvils, TileID.Furnaces, TileID.WorkBenches })
                        if (Find(t) is Point at)
                        {
                            if (Core.Pack.Hold(p, Core.Pack.BestPick(p))) { io.Aim = new Vector2(at.X * 16 + 8, at.Y * 16 + 8); io.Use = true; }
                            return io;
                        }
                    if (stuck > 50) Finished = true;
                    break;
            }
            return io;
        }

        Point? Find(int type)
        {
            for (int x = floor - 1; x <= floor + FlatGoal.Width; x++)
                for (int y = row - 1; y <= row; y++)
                    if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type) return new Point(x, y);
            return null;
        }
        bool Standing(int type) => Find(type).HasValue;

        static void Put(Player p, int tile, Point at, ref Inputs io)
        {
            if (!Core.Pack.Hold(p, Core.Pack.Slot(p, i => Station(i, tile)))) return;
            io.Aim = new Vector2(at.X * 16 + 8, at.Y * 16 + 8); io.Use = true;
        }
    }
}
