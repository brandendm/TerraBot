using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Goes after monsters instead of waiting for them: most sit behind rock, fill up what may be alive at once, and never come.</summary>
    public class Hunter
    {
        int prey = -1, chase, calls, vain; bool going; readonly HashSet<int> hopeless = new();
        public static bool Meaty(int t) => t is NPCID.EaterofSouls or NPCID.LittleEater or NPCID.BigEater or NPCID.Corruptor or NPCID.DevourerHead or NPCID.BloodCrawler or NPCID.BloodCrawlerWall or NPCID.FaceMonster or NPCID.Crimera or NPCID.LittleCrimera or NPCID.BigCrimera or NPCID.Herpling;
        /// <summary>Worth a trip: drops something, not a chest with 3,500 life, not a fish.</summary>
        static bool Prey(NPC n, Player p) => n.active && !n.friendly && n.damage > 0 && n.value > 0f && !n.dontTakeDamage && n.lifeMax < 1500 && !(n.wet && n.noGravity) && Math.Abs(n.Center.X - p.Center.X) < 950f && Math.Abs(n.Center.Y - p.Center.Y) < 560f && !Grid.Wet((int)(n.Center.X / 16), (int)(n.Center.Y / 16));


        /// <summary>True when it is busy with one. meat: those that drop chunks or vertebrae first; only: nothing else.</summary>
        public bool Tick(Player p, Spot here, Runner legs, bool meat, bool only, bool up, ref Inputs io)
        {
            if (++calls % 7200 == 0) hopeless.Clear();
            if (prey < 0 || !Prey(Main.npc[prey], p) || only && !Meaty(Main.npc[prey].type) || ++chase > 60 * 25)
            {
                if (prey >= 0 && chase > 60 * 25) hopeless.Add(prey); chase = 0; prey = -1; going = false; float bd = 900f;
                foreach (NPC n in Main.ActiveNPCs) if (Prey(n, p) && !hopeless.Contains(n.whoAmI) && (!only || Meaty(n.type))) { float d = Vector2.Distance(n.Center, p.Center) - (meat && Meaty(n.type) ? 500f : 0f); if (d < bd) { bd = d; prey = n.whoAmI; } }
            }
            if (prey < 0) return false;
            NPC f = Main.npc[prey]; int nx = (int)(f.Center.X / 16), ny = (int)(f.Bottom.Y / 16) - 1;
            if (Collision.CanHitLine(p.position, p.width, p.height, f.position, f.width, f.height) && Vector2.Distance(f.Center, p.Center) < 480f) { legs.Forget(); going = false; return true; }
            if (!going || legs.Finished || legs.Want is not SpotGoal g || Math.Abs(g.Target.X - nx) + Math.Abs(g.Target.Y - ny) > 12) { if (going && legs.Finished && ++vain > 3) { hopeless.Add(prey); vain = 0; prey = -1; going = false; return false; } going = true; legs.Begin(new SpotGoal(nx, up ? Math.Max(ny, 60) : ny, vain > 0 ? 2 : 6)); }
            io = legs.Tick(p); return true;
        }

        int got; readonly HashSet<Point> leave = new();
        /// <summary>Souls, chunks and vertebrae that lie around.</summary>
        public bool Collect(Player p, Runner legs, ref Inputs io)
        {
            Item best = null; float near = 700f; foreach (Item it in Main.ActiveItems) if (it.type is ItemID.SoulofNight or ItemID.RottenChunk or ItemID.Vertebrae) { float d = Vector2.Distance(it.Center, p.Center); if (d < near && !leave.Contains(new Point(it.whoAmI, it.type))) { near = d; best = it; } }
            if (best == null) { got = 0; return false; }
            int x = (int)(best.Center.X / 16), y = (int)(best.Center.Y / 16); if (++got > 60 * 15) { got = 0; leave.Add(new Point(best.whoAmI, best.type)); return false; }
            if (legs.Want is not SpotGoal g || Math.Abs(g.Target.X - x) > 2 || Math.Abs(g.Target.Y - y) > 2 || legs.Finished) legs.Begin(new SpotGoal(x, y, 1));
            io = legs.Tick(p); return true;
        }
    }

    /// <summary>
    /// The parts of a Mechanical Worm: six Souls of Night, six chunks or vertebrae, five iron or lead bars. In hardmode everything that dies in the corruption or crimson
    /// below the rock layer has one chance in five of a soul, so it goes there and lets them come.
    /// </summary>
    public class Harvest : IJob
    {
        public const int Souls = 6, Parts = 6; const int Iron = 11;   // five for the worm, six for three chests
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "off to hunt for souls";
        int lacking, ticks, since, dir, home, turns, floor, row, cooldown; bool smelt, there, craft, dug, upper; int ore; readonly Hunter hunter = new(); readonly Quiver quiver = new(); int hunt, foes, close, killed; Point vein, sink; int tried; readonly HashSet<Point> skip = new();

        static int Count(Player p, params int[] t) => Pack.Count(p, i => Array.IndexOf(t, i.type) >= 0);
        public static int Night(Player p) => Count(p, ItemID.SoulofNight);
        public static int Meat(Player p) => Math.Max(Count(p, ItemID.RottenChunk), Count(p, ItemID.Vertebrae));
        public static int Metal(Player p) => Math.Max(Ore.Bars(p, Ore.All[0]), Ore.Bars(p, Ore.All[1]));
        static bool Has(Player p) => Count(p, ItemID.MechanicalWorm) > 0;
        public static string Bag(Player p) => $"{Night(p)} souls, {Meat(p)} chunks, {Metal(p)} iron";
        static bool Evil(Player p) => p.ZoneCorrupt || p.ZoneCrimson;

        void End(string why, Player p) { Finished = true; BotLog.Write($"harvest: {why}, {ticks / 60}s, {Bag(p)}, me at {Runner.Where(p)}", true); Legs.Forget(); }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++; since++; Legs.Stats = stats; Legs.Synchronous = sync; Spot here = Runner.Where(p); var io = new Inputs(); if (p.dead) { Legs.Forget(); there = false; return io; }
            if (cooldown > 0) cooldown--; bool ground = p.velocity.Y == 0f; bool up = Night(p) >= Souls; int deep = up ? Grid.SurfaceY(there ? home : here.X) - 1 : (int)Main.rockLayer + 40; if (up != upper) { upper = up; there = false; sink = default; Legs.Forget(); }
            if (Has(p) && !craft) { End("has a Mechanical Worm", p); return io; }
            if (ticks % 120 == 0) Stash.MakeRoom(p);
            { string d = Doing; if (!craft && quiver.Tick(p, here, Legs, ref io, ref d)) { Doing = d; return io; } }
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
            if (Evil(p) && (up ? here.Y < Main.worldSurface : here.Y > Main.rockLayer + 5) && (!there || Math.Abs(here.X - home) < 60))
            {
                if (!there) { there = true; home = Math.Clamp(here.X + dir * 45, 380, Main.maxTilesX - 380); since = 0; BotLog.Write($"hunting ground at {here}, {ticks / 60}s", true); }
                Doing = $"hunting for souls ({Bag(p)})";
                since = 0; hunt++; foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0) { foes++; if (n.value > 0f && (Main.player[n.target < 0 || n.target > 254 ? 0 : n.target].Center - n.Center).Length() < 900f) close++; }
                if (hunt % 3600 == 0) { int kills = 0; foreach (int k in NPC.killCount) kills += k; string who = ""; foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0) who += $" {n.TypeName}@{(int)(n.Center.X / 16) - here.X},{(int)(n.Center.Y / 16) - here.Y}"; BotLog.Write($"hunt minute {hunt / 3600}: {foes / 3600f:0.0} about, {close / 3600f:0.0} close, {kills - killed} killed, {Bag(p)}, zone {(p.ZoneCorrupt ? "corrupt" : p.ZoneCrimson ? "crimson" : "none")}:{who}", true); killed = kills; foes = close = 0; }
                if (hunter.Tick(p, here, Legs, Meat(p) < Parts, false, up, ref io)) return io;
                // To and fro over some forty blocks, with solid ground to shoot from.
                if (Legs.Want is not CaveGoal || Legs.Finished) { dug = !dug; Legs.Begin(new CaveGoal(Math.Clamp(home + (dug ? 20 : -20), 380, Main.maxTilesX - 380), here.Y)); }
                return Legs.Tick(p);
            }
            if (there && Math.Abs(here.X - home) < 200) { if (Legs.Want is not SpotGoal s0 || s0.Target.X != home || Legs.Finished) Legs.Begin(new SpotGoal(home, deep, 8)); if (since < 60 * 100) return Legs.Tick(p); there = false; Legs.Forget(); }
            if (turns > 3) { End("no corrupted caves", p); return io; }
            // Down in one go, whatever the edge of it says on the way.
            if (sink == default && Evil(p) && Math.Abs(here.X - tried) > 50) { sink = new Point(Math.Clamp(here.X + dir * 30, 380, Main.maxTilesX - 380), deep); since = 0; BotLog.Write($"corruption at {here}, going to {sink}", true); }
            if (sink != default)
            {
                Doing = "down into the corrupted caves"; if (Math.Abs(here.Y - deep) <= 8 && Math.Abs(here.X - sink.X) <= 8 || since > 60 * 120) { tried = here.X; sink = default; Legs.Forget(); return io; }
                if (Legs.Want is not SpotGoal sg || sg.Target.X != sink.X || Legs.Finished) Legs.Begin(new SpotGoal(sink.X, sink.Y, 6));
                return Legs.Tick(p);
            }
            Doing = "looking for corrupted caves";
            if (Legs.Want is not CaveGoal c || Legs.Finished || Math.Sign(c.X - here.X) != dir) Legs.Begin(new CaveGoal(Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380), Math.Max(here.Y, (int)Main.worldSurface)));
            return Legs.Tick(p);
        }

        Inputs Make(Player p, Spot here, in MoveStats stats, bool ground)
        {
            var io = new Inputs(); craft = true; Doing = "making a Mechanical Worm"; p.AdjTiles();
            if (Has(p))
            {
                for (int x = floor - 1; x <= floor + 8; x++) for (int y = row - 1; y <= row; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType is TileID.MythrilAnvil or TileID.Furnaces or TileID.WorkBenches) { if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; } if (++turns > 900) break; return io; }
                craft = false; return io;
            }
            if (!ground || FlatGoal.Start(here) is not int s) { if (Legs.Want is not FlatGoal || Legs.Finished) Legs.Begin(new FlatGoal()); return Legs.Tick(p); }
            floor = s; row = here.Y; Legs.Forget(); int bars = Math.Max(Count(p, ItemID.IronBar), Count(p, ItemID.LeadBar)); int want = bars < 5 || smelt && Metal(p) > bars ? TileID.Furnaces : TileID.MythrilAnvil; if (want == TileID.Furnaces) smelt = true; else smelt = false;
            if (!p.adjTile[want])
            {
                int slot = Pack.Slot(p, i => i.createTile == want); if (slot < 0) { if (want == TileID.Furnaces)
                {
                    // Lost on the way: another one, at a workbench.
                    if (cooldown > 0) return io; cooldown = 10; if (Gear.Make(p, r => r.createItem.type == ItemID.Furnace)) return io;
                    if (!p.adjTile[TileID.WorkBenches]) { int w = Pack.Slot(p, i => i.createTile == TileID.WorkBenches); if (w >= 0) { cooldown = 0; if (Pack.Hold(p, w)) { io.Aim = new Vector2((s + 3) * 16 + 8, here.Y * 16 + 8); io.Use = true; } return io; } if (Gear.Make(p, r => r.createItem.createTile == TileID.WorkBenches)) return io; }
                    if (Count(p, ItemID.Torch) < 3 && Gear.Make(p, r => r.createItem.type == ItemID.Torch)) return io;
                    if (++lacking > 30) { End($"no furnace, stone {Count(p, ItemID.StoneBlock)}, wood {Gear.Wood(p)}, torches {Count(p, ItemID.Torch)}", p); } return io;
                } End("no anvil", p); return io; }
                if (Pack.Hold(p, slot)) { io.Aim = new Vector2((s + (want == TileID.Furnaces ? 0 : 5)) * 16 + 24, here.Y * 16 + 8); io.Use = true; } return io;
            }
            if (cooldown > 0) return io; cooldown = 6;
            if (want == TileID.Furnaces) Gear.Make(p, r => r.createItem.type is ItemID.IronBar or ItemID.LeadBar, true);
            else if (Gear.Make(p, r => r.createItem.type == ItemID.MechanicalWorm)) BotLog.Write($"got the Mechanical Worm after {ticks / 60}s", true);
            return io;
        }
    }
}
