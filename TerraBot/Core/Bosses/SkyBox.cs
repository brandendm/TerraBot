using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core.Bosses
{
    /// <summary>
    /// The place to fight the Destroyer from: up a pillar, on the way three chests on blocks, 34 rows above them a closed box with a hole
    /// one block wide in its floor. The worm hangs right below, the sticks land on the chests, and the walls stop its lasers.
    /// </summary>
    internal sealed class SkyBox
    {
        public const int Hang = 34, Side = 4; public static int Rise => (int)Tune.Rise;
        /// <summary>A box below this row gets no Wyverns: of 60 fights down there 57 were won, of the ones higher up about half.</summary>
        public static int Calm => (int)(Main.worldSurface * 0.45) + 48;
        enum Do { Plank, Chest, Block, Dig }
        readonly record struct Op(Do What, int X, int Y, int Stand);
        int center, row, top, shelf, stalled, at, wait, tried; List<Op> ops; bool hung;
        public int Elapsed { get; private set; }
        public bool Ready { get; private set; }
        public bool Failed { get; private set; }
        public int Center => center;
        public int Row => row;
        int Pillar => center + Side;

        /// <summary>What it takes: blocks for pillar and box, three chests.</summary>
        public static bool Affords(Player p) => Pack.FillerCount(p) >= Rise + 30 && Pack.Count(p, i => i.createTile == TileID.Containers) >= 1;

        void Stop(string why, bool good) { Ready = good; Failed = !good; var h = Runner.Where(Main.LocalPlayer); if (!good) BotLog.Map("sky box: " + why, h.X, h.Y, 14, 9); BotLog.Write($"sky box: {why}, around {center}, row {row}, chests at {shelf}, {Elapsed / 60}s", true); }
        static bool Taken(int x, int y) => Main.tile[x, y].HasTile && !Main.tileCut[Main.tile[x, y].TileType];
        static int Ground(int x) { int y = 50; while (y < Main.worldSurface + 60 && !Grid.Solid(x, y)) y++; return y; }

        /// <summary>The nearest place low enough, or else the lowest one around here.</summary>
        public static bool Find(int x, int feet, int reach, out int foot, out int ground, out int box)
        {
            foot = ground = box = 0; x = Math.Clamp(x, 200, Main.maxTilesX - 200); float best = -1e9f;
            for (int k = 0; k <= reach * 2; k++)
            {
                int a = x + (k % 2 == 0 ? k / 2 : -(k + 1) / 2), g = Ground(a), c = a - Side, high = g;
                if (Math.Abs(g - feet) > 14 || !Grid.InBounds(c - 60, 60) || !Grid.InBounds(c + 60, 60) || Grid.Wet(a, g - 1)) continue;
                for (int q = -60; q <= 60; q += 2) high = Math.Min(high, Ground(c + q));
                int r = high - Rise; bool open = r > 60; float worth = Math.Min(r, Calm + 2) - k * 0.1f; if (worth <= best) continue;
                for (int y = g - 1; y >= r - 5 && open; y--) for (int w = y > r + Hang + 1 ? -1 : -8; w <= 1; w++) if (Taken(a + w, y)) { open = false; break; }
                if (!open) continue; best = worth; foot = a; ground = g; box = r; if (r >= Calm) break;
            }
            return best > -1e8f;
        }
        bool Plan(int x, int feet)
        {
            if (!Find(x, feet, 45, out int a, out int g, out int r)) return false;
            center = a - Side; top = g; row = r; shelf = r + Hang; return true;
        }

        bool Met(Op o)
        {
            Tile t = Main.tile[o.X, o.Y];
            return o.What switch { Do.Plank => Grid.Support(o.X, o.Y), Do.Chest => t.HasTile && t.TileType == TileID.Containers, Do.Block => Grid.Solid(o.X, o.Y), _ => !t.HasTile };
        }

        /// <summary>One after the other, each from its own place to stand. True when all of it is there.</summary>
        bool Work(Player p, in MoveStats stats, ref Inputs io)
        {
            while (at < ops.Count && Met(ops[at])) { at++; wait = 0; stalled = 0; }
            if (at >= ops.Count) return true;
            Op o = ops[at]; float to = o.Stand * 16 + 8; if (++wait > 60 * 10) { Stop($"{o.What} at {o.X - center},{o.Y - row} doesn't work", false); return false; }
            io.Dir = Steer.To(p.Center.X, p.velocity.X, to, stats.Slow); if (Math.Abs(p.Center.X - to) > 9f || p.velocity.Y != 0f) { io.Jump = Math.Abs(p.velocity.X) < 0.05f && wait % 40 > 30 && p.releaseJump; return false; }
            if (o.What == Do.Plank && Pack.Slot(p, i => i.createTile == TileID.Platforms) < 0) { if (!Gear.Make(p, r => r.createItem.createTile == TileID.Platforms)) Stop("no wood for platforms", false); return false; }
            int slot = o.What switch { Do.Plank => Pack.Slot(p, i => i.createTile == TileID.Platforms), Do.Chest => Pack.Slot(p, i => i.createTile == TileID.Containers), Do.Block => Pack.FillerSlot(p), _ => Pack.BestPick(p) };
            if (slot < 0) { Stop($"nothing left for {o.What}", false); return false; }
            io.Aim = new Vector2(o.X * 16 + 8, o.Y * 16 + 8); io.Use = Pack.Hold(p, slot); return false;
        }

        int nap, bedAt; float slept; public bool Napping { get; private set; }
        /// <summary>The box is shut, the hole not dug yet: with a bed along it sleeps until dark, time runs five times as fast then. The bed stands over where the hole comes, so it is taken away again first.</summary>
        bool Nap(Player p, in MoveStats stats, ref Inputs io)
        {
            Napping = false; if (Tune.Nap <= 0f || ops[^1].What != Do.Dig || nap > 60 * 420) return false; bool wait = Main.dayTime || Main.time > 10800;
            int x0 = -1; for (int k = -2; k <= 2 && x0 < 0; k++) if (Main.tile[center + k, row - 1] is { HasTile: true } t && t.TileType == TileID.Beds) x0 = center + k;
            if (!wait) { if (p.sleeping.isSleeping) { Napping = true; io.Jump = nap++ % 2 == 0; return true; } if (x0 < 0) return false; }
            else if (Main.dayTime && Main.time > 54000 - 1200 && x0 < 0) return false;
            else if (x0 < 0)
            {
                int bed = Pack.Slot(p, i => i.createTile == TileID.Beds); if (bed < 0 || bedAt++ > 60 * 12) return false;
                float at0 = center * 16 + 8; Napping = true; stalled = 0; io.Dir = Steer.To(p.Center.X, p.velocity.X, at0, stats.Slow); if (Math.Abs(p.Center.X - at0) > 9f || p.velocity.Y != 0f) return true;
                io.Aim = new Vector2((center + (bedAt / 90 % 2 == 0 ? 0 : -1)) * 16 + 8, (row - 1) * 16 + 8); io.Use = Pack.Hold(p, bed); return true;
            }
            Napping = true; stalled = wait_(); nap++;
            if (!wait)
            {
                float mid = center * 16 + 8; io.Dir = Steer.To(p.Center.X, p.velocity.X, mid, stats.Slow); io.Aim = new Vector2(x0 * 16 + 8, (row - 1) * 16 + 8); io.Use = Pack.Hold(p, Pack.BestPick(p));
                if (slept > 0f) { BotLog.Write($"slept {slept / 60:0}s until dark", true); slept = 0f; } return true;
            }
            if (p.sleeping.isSleeping) { slept++; return true; }
            // The half with the pillow is for sleeping, the other one for waking up there.
            if (nap % 30 == 10) { for (int k = 0; k < 4; k++) if (!Player.IsHoveringOverABottomSideOfABed(x0 + k, row - 1)) { io.Aim = new Vector2((x0 + k) * 16 + 8, (row - 1) * 16 + 8); io.Interact = true; break; } }
            return true;
        }
        int wait_() { wait = 0; return 0; }

        /// <summary>Where the pillar begins, once it knows; and whether it has begun.</summary>
        public Spot Foot => new(Pillar, top - 1); public bool Begun { get; private set; }
        public bool Near(Player p) { bool near = Math.Abs(p.Center.X / 16f - Pillar - 0.5f) <= 3f && Math.Abs(p.Bottom.Y / 16f - top) <= 2f; if (near) Begun = true; return near; }

        public Inputs Tick(Player p, in MoveStats stats)
        {
            var io = new Inputs(); Elapsed++; int x = (int)(p.Center.X / 16), feet = (int)Math.Round(p.Bottom.Y / 16);
            if (row == 0)
            {
                if (p.velocity.Y != 0f) return io;
                if (!Plan(x, feet)) { Stop("no room here", false); return io; }
                BotLog.Write($"sky box: pillar at {Pillar} from {top}, chests at row {shelf}, box at row {row}");
            }
            if (++stalled > 60 * 20) { Stop("stuck", false); return io; }
            if (hung && ops != null && at >= ops.Count - 1 && Nap(p, stats, ref io)) return io;
            if (ops != null)
            {
                if (feet > (hung ? row : shelf) + 3) { Stop("fell off", false); return io; }
                if (!Work(p, stats, ref io)) return io;
                if (hung) { if (Math.Abs(p.Center.X - center * 16 - 8) < 4f) { if (++tried > 20) Stop("complete", true); } else io.Dir = Steer.To(p.Center.X, p.velocity.X, center * 16 + 8, stats.Slow); return io; }
                hung = true; ops = null; at = 0; return io;
            }
            int goal = hung ? row : shelf;
            while (top > goal && Grid.Solid(Pillar, top - 1)) { top--; stalled = 0; }
            if (Math.Abs(x - Pillar) > 2 && feet > top - 6 && !(hung && top == shelf))
            { io.Dir = Math.Sign(Pillar - x); io.Jump = Math.Abs(p.velocity.X) < 0.3f ? p.velocity.Y == 0f ? p.releaseJump : p.jump > 0 : false; return io; }
            if (feet > top + 4) { Stop("fell off", false); return io; }
            if (top > goal)
            {
                io.Dir = Steer.To(p.Center.X, p.velocity.X, Pillar * 16 + 8, stats.Slow);
                if (Math.Abs(p.Center.X - Pillar * 16 - 8) > 7) { io.Jump = Math.Abs(p.velocity.X) < 0.1f && p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return io; }
                io.Jump = p.velocity.Y == 0f && p.releaseJump; io.Aim = new Vector2(Pillar * 16 + 8, top * 16 - 8);
                io.Use = Pack.Hold(p, Pack.FillerSlot(p)) && p.Bottom.Y <= (top - 1) * 16; return io;
            }
            if (p.velocity.Y != 0f) return io;
            ops = new(); at = 0; wait = 0; int C = center;
            if (!hung)
            {
                for (int k = 3; k >= -2; k--) ops.Add(new(Do.Block, C + k, shelf, C + k + 1));   // blocks: sticks fall through platforms, and what a chest stands on doesn't break
                int own = Pack.Count(p, i => i.createTile == TileID.Containers), put = 0; foreach (int k in new[] { 0, -2, 2 }) if (put++ < own) ops.Add(new(Do.Chest, C + k, shelf - 1, C + 1));
                return io;
            }
            for (int k = 3; k >= -3; k--) ops.Add(new(Do.Block, C + k, row, C + k + 1));
            for (int h = 1; h <= 3; h++) ops.Add(new(Do.Block, C - 3, row - h, C - 1));
            for (int h = 1; h <= 3; h++) ops.Add(new(Do.Block, C + 3, row - h, C + 1));
            for (int k = -3; k <= 3; k++) ops.Add(new(Do.Block, C + k, row - 4, C + Math.Clamp(k, -1, 1)));
            ops.Add(new(Do.Dig, C, row, C + 1));
            return io;
        }
    }
}
