using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Hardmode ore. With the Pwnhammer to the corruption or crimson: nearly all altars there lie just under the surface layer, one every 15 to 30 blocks,
    /// so one tunnel sideways at that depth passes many. Every altar brings the next kind of ore. Then down for cobalt or palladium, a pickaxe out of it,
    /// mythril or orichalcum, and the anvil everything mechanical is made at.
    /// </summary>
    public class Hardrock : IJob
    {
        const int SightX = 58, SightY = 32, Below = 22;
        enum Phase { Seek, Down, Sweep, Ore, Smith }
        Phase phase; readonly Hunter hunter = new(); readonly Quiver quiver = new(); int meat, anvilAt; bool low; int ticks, since, dir, turns, idle, from; bool target; Point at; readonly HashSet<Point> skip = new(); Smith smith;
        public Runner Legs => smith?.Legs ?? legs; readonly Runner legs = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "off to the altars";
        public int Altars { get; private set; }
        const int Wanted = 6; public Atlas Map; public int Only;   // just this many altars, nothing else

        static int Power(Player p) { int k = Pack.BestPick(p); return k < 0 ? 0 : p.inventory[k].pick; }
        public static bool HasAnvil(Player p) => Pack.Slot(p, i => i.type is ItemID.MythrilAnvil or ItemID.OrichalcumAnvil) >= 0;
        /// <summary>Enough in the bag for the next thing on the list.</summary>
        static bool Next(Player p)
        {
            if (Power(p) < 110) return Ore.Bars(p, Ore.Hard[0]) >= 15 || Ore.Bars(p, Ore.Hard[1]) >= 18;
            if (!HasAnvil(p)) return Ore.Bars(p, Ore.Hard[2]) >= 10 || Ore.Bars(p, Ore.Hard[3]) >= 12;
            // Repeater, then all of the armor in one go.
            foreach (var k in Ore.Hard) { int b = Ore.Bars(p, k); if (Gear.Shot(p) < 32f ? b >= 12 : Tune.Mail > 0f && p.statDefense < Plate && b >= 54) return true; }
            return false;
        }
        const int Plate = 30;
        /// <summary>Fit for the corrupted caves. In molten armor it dies there every three minutes.</summary>
        public static bool Armed(Player p) => Gear.Shot(p) >= 32f && (p.statDefense >= Plate || Tune.Mail <= 0f);
        static bool Wants(Player p, int tile) => tile is TileID.Iron or TileID.Lead ? Harvest.Metal(p) < 11 : HasAnvil(p) ? tile is TileID.Cobalt or TileID.Palladium or TileID.Mythril or TileID.Orichalcum : Power(p) < 110 ? tile is TileID.Cobalt or TileID.Palladium : tile is TileID.Mythril or TileID.Orichalcum;

        void End(string why, Player p) { Finished = true; BotLog.Write($"hardrock: {why}, {ticks / 60}s, {Altars} altars, pick {Power(p)}, anvil {HasAnvil(p)}, me at {Runner.Where(p)}", true); legs.Forget(); }
        void Go(Phase f) { if (f == Phase.Down) start = Runner.Where(Buddy.Me).X; phase = f; since = 0; target = false; legs.Forget(); }
        static bool Evil(int t) => t is TileID.Ebonstone or TileID.Crimstone;
        static int EvilHere(Spot h) { int n = 0; for (int x = h.X - SightX; x < h.X + SightX; x += 2) for (int y = h.Y - SightY; y < h.Y + SightY; y += 2) if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Evil(Main.tile[x, y].TileType)) n++; return n; }
        bool See(Spot h, Func<int, bool> what, out Point best)
        {
            best = default; float near = 1e9f;
            for (int x = h.X - SightX; x < h.X + SightX; x++) for (int y = h.Y - SightY; y < h.Y + SightY; y++)
            {
                if (!Grid.InBounds(x, y) || !Main.tile[x, y].HasTile || !what(Main.tile[x, y].TileType) || skip.Contains(new Point(x, y)) || Grid.BadLiquid(x, y - 1)) continue;
                float d = Math.Abs(x - h.X) + 1.6f * Math.Abs(y - h.Y); if (d < near) { near = d; best = new Point(x, y); }
            }
            return near < 1e9f;
        }

        /// <summary>It is getting nearer to where it wants to go: that is headway, however far the walk.</summary>
        public bool Headway { get; private set; }
        Spot last; Point bound; float nearest; int start;
        bool Closer(Point to, Spot h) { float d = Math.Abs(to.X - h.X) + Math.Abs(to.Y - h.Y); if (to != bound || d > nearest + 150) { bound = to; nearest = d; return true; } if (d > nearest - 8) return false; nearest = d; return true; }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++; since++; legs.Stats = stats; legs.Synchronous = sync; Spot here = Runner.Where(p); var io = new Inputs();
            if (p.dead) return io;
            bool retrace = Tune.Retrace > 0f && Map != null; Headway = false;
            if (retrace)
            {
                // Dead, or home with the mirror: whatever it was at is a long way off now. It used to dig its tunnel at home.
                if (ticks > 1 && Math.Abs(here.X - last.X) + Math.Abs(here.Y - last.Y) > 120) { if (phase == Phase.Seek) Map.Died(last.X); if (phase != Phase.Seek || target) BotLog.Write($"back from {here} to where I was, {last}", true); Go(Phase.Seek); from = -9999; idle = 0; bound = default; }
                last = here;
            }
            if (ticks % 120 == 0) Stash.MakeRoom(p);
            { string d = Doing; if (smith == null && quiver.Tick(p, here, Legs, ref io, ref d)) { Doing = d; return io; } }
            if (smith != null)
            {
                io = smith.Tick(p, stats, sync); Doing = smith.Doing;
                if (smith.Finished) { smith = null; since = 0; BotLog.Write($"now pick {Power(p)}, anvil {HasAnvil(p)}, defense {p.statDefense}, bow {Gear.Shot(p)}", true); if (HasAnvil(p) && anvilAt == 0) { anvilAt = ticks; BotLog.Write($"got the anvil after {ticks / 60}s", true); } if (HasAnvil(p) && Armed(p)) End("armed", p); }
                return io;
            }
            if (Only > 0 && Altars >= Only) { End("altars done", p); return io; }
            if (Only == 0 && HasAnvil(p) && (Armed(p) || ticks - anvilAt > 60 * (300 + Tune.Mail))) { End(Armed(p) ? "armed" : "anvil, but no armor", p); return io; }
            int hammer = Pack.Slot(p, i => i.type == ItemID.Pwnhammer);
            if (dir == 0) { dir = Main.dungeonX > Main.maxTilesX / 2 ? 1 : -1; if (hammer < 0) { End("no Pwnhammer", p); return io; } }
            int level = (int)Main.worldSurface + Below; bool ground = p.velocity.Y == 0f;

            if (phase != Phase.Ore)
            {
                // The chunks for the Mechanical Worm drop here, near the surface, and hardly at all where the souls are.
                if (Harvest.Meat(p) < Harvest.Parts && phase == Phase.Sweep && meat < 60 * Tune.Chunks)
                {
                    if (ticks % 1800 == 0) { string who = ""; foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0) who += $" {n.TypeName}@{(int)(n.Center.X / 16) - here.X},{(int)(n.Center.Y / 16) - here.Y}"; BotLog.Write($"about at {here}, zone {p.ZoneCorrupt} {p.ZoneCrimson}:{who}"); }
                    if (hunter.Collect(p, legs, ref io)) { Doing = "picking up chunks"; meat++; return io; }
                    if (hunter.Tick(p, here, legs, true, true, false, ref io)) { Doing = $"hunting for chunks ({Harvest.Meat(p)})"; meat++; since--; return io; }
                    if (Altars >= Wanted) { meat++; idle = 0; }
                }
                else if (Altars >= Wanted || Altars >= 3 && ticks > 60 * 360) { if (Only > 0) { End("altars done", p); return io; } BotLog.Write($"{Altars} altars after {ticks / 60}s, now the ore", true); Go(Phase.Ore); return io; }
                if (!target && ground && ticks % 20 == 0 && See(here, t => t == TileID.DemonAltar, out at)) { target = true; since = 0; legs.Forget(); if (retrace) Map.Saw(at); BotLog.Write($"an altar at {at}, me {here}", true); }
                if (target)
                {
                    Doing = "going to break an altar";
                    if (!Main.tile[at.X, at.Y].HasTile || Main.tile[at.X, at.Y].TileType != TileID.DemonAltar) { Altars++; target = false; legs.Forget(); if (retrace) Map.Gone(at); BotLog.Write($"altar {Altars} broken after {ticks / 60}s", true); return io; }
                    if (since > 60 * 70) { for (int x = at.X - 3; x <= at.X + 3; x++) for (int y = at.Y - 2; y <= at.Y + 2; y++) skip.Add(new Point(x, y)); target = false; legs.Forget(); if (retrace) Map.Gone(at); BotLog.Write($"can't get to the altar at {at}"); return io; }
                    if (new ReachGoal(at).Done(here) && ground) { legs.Forget(); if (Pack.Hold(p, hammer)) { io.Aim = new Vector2(at.X * 16 + 8, at.Y * 16 + 8); io.Use = true; } return io; }
                    if (legs.Want is not ReachGoal g || g.At != at || legs.Finished) legs.Begin(new ReachGoal(at));
                    return legs.Tick(p);
                }
            }
            switch (phase)
            {
                case Phase.Seek:
                    Doing = "looking for corruption or crimson";
                    if (retrace)
                    {
                        // None of it down there, and it walked from one end to the other.
                        if (here.Y > Main.UnderworldLayer - 20)
                        {
                            Doing = "up out of hell"; int m = Walk.Mirror(p); if (m >= 0 && since % 1800 < 400) { legs.Forget(); if (ground && Pack.Hold(p, m)) io.Use = p.itemAnimation == 0 && p.releaseUseItem; return io; }
                            Headway = Closer(new Point(here.X, level), here); if (legs.Want is not SpotGoal || legs.Finished) legs.Begin(new SpotGoal(here.X + dir * 12, Main.UnderworldLayer - 120, 10)); return legs.Tick(p);
                        }
                        Point seen = default; float sd = 1e9f; foreach (var q in Map.Altars) { float d = Math.Abs(q.X - here.X) + Math.Abs(q.Y - here.Y); if (d < sd && !skip.Contains(q)) { sd = d; seen = q; } }
                        if (seen != default)
                        {
                            Doing = "back to an altar I saw"; Headway = Closer(seen, here);
                            if (sd < 40 && Main.tile[seen.X, seen.Y].TileType != TileID.DemonAltar) { Map.Gone(seen); break; }
                            if (Math.Abs(seen.X - here.X) > 45) { if (legs.Want is not CaveGoal ag || legs.Finished || ag.X != seen.X) legs.Begin(new CaveGoal(seen.X, Math.Min(here.Y, seen.Y))); }
                            else if (legs.Want is not SpotGoal sg || legs.Finished || sg.Target.X != seen.X) legs.Begin(new SpotGoal(seen.X, seen.Y, 6));
                            return legs.Tick(p);
                        }
                        if (Map.New) Headway = true;
                    }
                    if (ground && ticks % 30 == 0 && Math.Abs(here.X - from) > 60 && EvilHere(here) >= 40) { if (retrace) Map.Mark(new Place(Biome.Evil, Layer.Under), here, EvilHere(here)); BotLog.Write($"corrupted land at {here}, going down to row {level}", true); Go(Phase.Down); break; }
                    if (Map == null && (here.X < 400 || here.X > Main.maxTilesX - 400)) { int inward = here.X < 400 ? 1 : -1; if (inward != dir) turns++; dir = inward; if (turns > 3) { End("no corruption anywhere", p); break; } legs.Forget(); }
                    if (Map != null)
                    {
                        // Where it has seen any, else on where it hasn't been.
                        if (Map.Best(new Place(Biome.Evil, Layer.Under), here, out var known) || Map.Above(new Place(Biome.Evil, Layer.Under), here, out known))
                        {
                            if (retrace) Headway = Closer(new Point(known.X, 0), new Spot(here.X, 0));
                            if (Math.Abs(known.X - here.X) <= 6) { if (EvilHere(here) >= 40 || Math.Abs(here.Y - level) > 30) { BotLog.Write($"known corrupted land at {here}, to row {level}", true); Go(Phase.Down); break; } Map.Dry(new Place(Biome.Evil, Layer.Under), known.X); break; }
                            if (legs.Want is not CaveGoal kg || legs.Finished || kg.X != known.X) legs.Begin(new CaveGoal(known.X, Math.Min(here.Y, level))); return legs.Tick(p);
                        }
                        if (Map.Edge(here.X, ref dir) < 0) Map.Forget();
                    }
                    if (legs.Want is not CaveGoal cg || legs.Finished || Math.Sign(cg.X - here.X) != dir) legs.Begin(new CaveGoal(Math.Clamp(here.X + dir * 120, 380, Main.maxTilesX - 380), Math.Min(here.Y, level)));
                    return legs.Tick(p);
                case Phase.Down:
                    Doing = "digging down to the altars"; if (Math.Abs(here.Y - level) <= 6 || since > 60 * 90) { Go(Phase.Sweep); break; }
                    if (legs.Want is not SpotGoal || legs.Finished) legs.Begin(new SpotGoal(here.X + dir * 6, level, 5));
                    return legs.Tick(p);
                case Phase.Sweep:
                    Doing = "a tunnel past the altars"; if (ground && ticks % 60 == 0) idle = EvilHere(here) >= 40 ? 0 : idle + 1;
                    if (idle > 6 && Altars < 2 && here.X > 420 && here.X < Main.maxTilesX - 420) {
                        // Twice here and no altar: this is land the Wall's death turned, not the old corruption. On to other parts.
                        if (retrace) { int n = Map.Barren(start); dir = -dir; if (n >= 2) { Map.Dry(new Place(Biome.Evil, Layer.Under), start); if (Math.Abs(here.X - start) > 60) Map.Dry(new Place(Biome.Evil, Layer.Under), here.X); } }
                        idle = 0; from = here.X; BotLog.Write($"only a stripe of corruption, on from {here}"); Go(Phase.Seek); break; }
                    if (idle > 25 || here.X < 400 && dir < 0 || here.X > Main.maxTilesX - 400 && dir > 0) { idle = 0; if (++turns > (Altars >= 3 ? 2 : 5)) { if (Altars >= 2 && Only == 0) { Go(Phase.Ore); break; } End("no more altars", p); break; } dir = -dir; legs.Forget(); BotLog.Write($"no corruption around {here} any more, turning round"); }
                    if (legs.Want is not CaveGoal c || legs.Finished || Math.Sign(c.X - here.X) != dir) legs.Begin(new CaveGoal(Math.Clamp(here.X + dir * 70, 380, Main.maxTilesX - 380), level));
                    return legs.Tick(p);
                case Phase.Ore:
                    if (Next(p) && ground) { smith = new Smith { Hard = true }; target = false; legs.Forget(); BotLog.Write("enough hardmode ore, setting up to smith", true); return io; }
                    if (target && (!Main.tile[at.X, at.Y].HasTile || !Wants(p, Main.tile[at.X, at.Y].TileType))) { target = false; legs.Forget(); }
                    if (!target && ground && See(here, t => Wants(p, t), out at)) { target = true; since = 0; }
                    if (target)
                    {
                        Doing = "going for hardmode ore";
                        if (since > 60 * 45) { for (int x = at.X - 6; x <= at.X + 6; x++) for (int y = at.Y - 6; y <= at.Y + 6; y++) skip.Add(new Point(x, y)); target = false; legs.Forget(); return io; }
                        if (new ReachGoal(at).Done(here) && ground) { legs.Forget(); if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(at.X * 16 + 8, at.Y * 16 + 8); io.Use = true; } return io; }
                        if (legs.Want is not ReachGoal g || g.At != at || legs.Finished) legs.Begin(new ReachGoal(at));
                        return legs.Tick(p);
                    }
                    Doing = "looking for hardmode ore"; int deep = (int)Main.rockLayer + (Power(p) < 110 ? 60 : 140);
                    if (here.X < 420) dir = 1; else if (here.X > Main.maxTilesX - 420) dir = -1;
                    if (Math.Abs(here.Y - deep) <= 12) low = true; else if (here.Y < deep - 90) low = false;
                    if (!low) { if (legs.Want is not SpotGoal || legs.Finished) legs.Begin(new SpotGoal(here.X, deep, 10)); }
                    else if (legs.Want is not CaveGoal c2 || legs.Finished || Math.Sign(c2.X - here.X) != dir) legs.Begin(new CaveGoal(Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380), deep));
                    return legs.Tick(p);
            }
            return io;
        }
    }
}
