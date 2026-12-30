using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// The parts of a Mechanical Worm: six Souls of Night, six chunks or vertebrae, five iron or lead bars. In hardmode everything that dies in the corruption or crimson
    /// below the rock layer has one chance in five of a soul, so it goes there and lets them come.
    /// </summary>
    public class Harvest : IJob
    {
        const int Souls = 6, Parts = 6, Iron = 5;
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "off to hunt for souls";
        int ticks, since, dir, home, turns, floor, row, cooldown; bool there, craft, dug; int ore; Point vein; readonly HashSet<Point> skip = new();

        static int Count(Player p, params int[] t) => Pack.Count(p, i => Array.IndexOf(t, i.type) >= 0);
        public static int Night(Player p) => Count(p, ItemID.SoulofNight);
        static int Meat(Player p) => Math.Max(Count(p, ItemID.RottenChunk), Count(p, ItemID.Vertebrae));
        static int Metal(Player p) => Math.Max(Ore.Bars(p, Ore.All[0]), Ore.Bars(p, Ore.All[1]));
        static bool Has(Player p) => Count(p, ItemID.MechanicalWorm) > 0;
        public static string Bag(Player p) => $"{Night(p)} souls, {Meat(p)} chunks, {Metal(p)} iron";
        static bool Evil(Player p) => p.ZoneCorrupt || p.ZoneCrimson;

        void End(string why, Player p) { Finished = true; BotLog.Write($"harvest: {why}, {ticks / 60}s, {Bag(p)}, me at {Runner.Where(p)}", true); Legs.Forget(); }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++; since++; Legs.Stats = stats; Legs.Synchronous = sync; Spot here = Runner.Where(p); var io = new Inputs(); if (p.dead) { Legs.Forget(); there = false; return io; }
            if (cooldown > 0) cooldown--; bool ground = p.velocity.Y == 0f; int deep = (int)Main.rockLayer + 40;
            if (Has(p) && !craft) { End("has a Mechanical Worm", p); return io; }
            if (ticks % 120 == 0) Stash.MakeRoom(p);
            if (Night(p) >= Souls && Meat(p) >= Parts && Metal(p) >= Iron || craft) return Make(p, here, stats, ground);

            // What lies there and is worth picking up.
            Item best = null; float near = 700f; foreach (Item it in Main.ActiveItems) if (it.type is ItemID.SoulofNight or ItemID.RottenChunk or ItemID.Vertebrae || it.type is ItemID.IronOre or ItemID.LeadOre) { float d = Vector2.Distance(it.Center, p.Center); if (d < near && !skip.Contains(new Point(it.whoAmI, it.type))) { near = d; best = it; } }
            if (best != null)
            {
                Doing = "picking up " + best.Name; int x = (int)(best.Center.X / 16), y = (int)(best.Center.Y / 16);
                if (++ore > 60 * 15) { ore = 0; skip.Add(new Point(best.whoAmI, best.type)); return io; }
                if (Legs.Want is not SpotGoal g || Math.Abs(g.Target.X - x) > 2 || Math.Abs(g.Target.Y - y) > 2 || Legs.Finished) Legs.Begin(new SpotGoal(x, y, 1));
                return Legs.Tick(p);
            }
            ore = 0;
            // Iron on the way.
            if (Metal(p) < Iron)
            {
                if (vein != default && (!Main.tile[vein.X, vein.Y].HasTile || since > 60 * 30)) { if (Main.tile[vein.X, vein.Y].HasTile) skip.Add(vein); vein = default; Legs.Forget(); }
                if (vein == default && ground && ticks % 30 == 0) { float bd = 60f; for (int x = here.X - 45; x < here.X + 45; x++) for (int y = here.Y - 28; y < here.Y + 28; y++) if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType is TileID.Iron or TileID.Lead && !skip.Contains(new Point(x, y))) { float d = Math.Abs(x - here.X) + 1.6f * Math.Abs(y - here.Y); if (d < bd) { bd = d; vein = new Point(x, y); since = 0; } } }
                if (vein != default)
                {
                    Doing = "iron for the worm"; if (new ReachGoal(vein).Done(here) && ground) { Legs.Forget(); if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(vein.X * 16 + 8, vein.Y * 16 + 8); io.Use = true; } return io; }
                    if (Legs.Want is not ReachGoal rg || rg.At != vein || Legs.Finished) Legs.Begin(new ReachGoal(vein)); return Legs.Tick(p);
                }
            }
            if (dir == 0) dir = Main.dungeonX > Main.maxTilesX / 2 ? 1 : -1;
            if (here.X < 420) { dir = 1; turns++; } else if (here.X > Main.maxTilesX - 420) { dir = -1; turns++; }
            if (Evil(p) && here.Y > Main.rockLayer + 5)
            {
                if (!there) { there = true; home = here.X; BotLog.Write($"hunting ground at {here}, {ticks / 60}s", true); }
                Doing = $"hunting for souls ({Bag(p)})";
                // To and fro over some forty blocks, with solid ground to shoot from.
                if (Legs.Want is not CaveGoal || Legs.Finished) { dug = !dug; Legs.Begin(new CaveGoal(Math.Clamp(home + (dug ? 20 : -20), 380, Main.maxTilesX - 380), here.Y)); }
                return Legs.Tick(p);
            }
            if (there && Math.Abs(here.X - home) < 90) { if (Legs.Want is not SpotGoal s0 || s0.Target.X != home || Legs.Finished) Legs.Begin(new SpotGoal(home, deep, 8)); if (since++ < 60 * 200) return Legs.Tick(p); there = false; }
            Doing = Evil(p) ? "down into the corrupted caves" : "looking for corrupted caves"; if (turns > 3) { End("no corrupted caves", p); return io; }
            if (Evil(p)) { if (Legs.Want is not SpotGoal || Legs.Finished) Legs.Begin(new SpotGoal(here.X + dir * 5, deep, 6)); }
            else if (Legs.Want is not CaveGoal c || Legs.Finished || Math.Sign(c.X - here.X) != dir) Legs.Begin(new CaveGoal(Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380), Math.Max(here.Y, (int)Main.worldSurface)));
            return Legs.Tick(p);
        }

        Inputs Make(Player p, Spot here, in MoveStats stats, bool ground)
        {
            var io = new Inputs(); craft = true; Doing = "making a Mechanical Worm"; p.AdjTiles();
            if (Has(p))
            {
                for (int x = floor - 1; x <= floor + 8; x++) for (int y = row - 1; y <= row; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType is TileID.MythrilAnvil or TileID.Furnaces) { if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; } if (++turns > 900) break; return io; }
                craft = false; return io;
            }
            if (!ground || FlatGoal.Start(here) is not int s) { if (Legs.Want is not FlatGoal || Legs.Finished) Legs.Begin(new FlatGoal()); return Legs.Tick(p); }
            floor = s; row = here.Y; Legs.Forget(); int bars = Math.Max(Count(p, ItemID.IronBar), Count(p, ItemID.LeadBar)); int want = bars < Iron ? TileID.Furnaces : TileID.MythrilAnvil;
            if (!p.adjTile[want])
            {
                int slot = Pack.Slot(p, i => i.createTile == want); if (slot < 0) { if (want == TileID.Furnaces) { End("no furnace", p); return io; } End("no anvil", p); return io; }
                if (Pack.Hold(p, slot)) { io.Aim = new Vector2((s + (want == TileID.Furnaces ? 0 : 5)) * 16 + 24, here.Y * 16 + 8); io.Use = true; } return io;
            }
            if (cooldown > 0) return io; cooldown = 6;
            if (want == TileID.Furnaces) Gear.Make(p, r => r.createItem.type is ItemID.IronBar or ItemID.LeadBar, true);
            else if (Gear.Make(p, r => r.createItem.type == ItemID.MechanicalWorm)) BotLog.Write($"got the Mechanical Worm after {ticks / 60}s", true);
            return io;
        }
    }
}
