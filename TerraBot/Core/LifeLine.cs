using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Falling into lava, or in it already, and no key helps any more: out goes the hook to whatever it can reach soonest that hangs clear of the lava.
    /// Then, with all the time in the world, either a jump to ground that is known to be safe, or a foothold of its own blocks to stand on.
    /// </summary>
    public class LifeLine
    {
        enum At { Off, Thrown, Hang, Leap }
        At state; int ticks, still, leapDir, leapHold, casts; Vector2 aim, was; uint rest; List<Point> steps; int step;
        public static int Thrown, Held, Out, Lost;
        public bool Busy => state != At.Off;
        static bool Bad(Vector2 at) => Collision.LavaCollision(at, 20, 42);

        static bool Cast(Vector2 from, Vector2 ray, float range, out Vector2 at, out float far)
        {
            at = default; far = 0f;
            for (float d = 12f; d < range; d += 6f)
            {
                Vector2 c = from + ray * d; int x0 = (int)((c.X - 5f) / 16f), x1 = (int)((c.X + 5f) / 16f), y0 = (int)((c.Y - 5f) / 16f), y1 = (int)((c.Y + 5f) / 16f);
                for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
                    if (Grid.InBounds(x, y) && Main.tile[x, y].HasUnactuatedTile && Main.tileSolid[Main.tile[x, y].TileType]) { at = new Vector2(x * 16 + 8, y * 16 + 8); far = d; return true; }
            }
            return false;
        }

        /// <summary>Where the body ends up when it is pulled to that point, and whether it stays out of the lava: once it has moved, that is.</summary>
        static bool Hangs(Vector2 pos, Vector2 anchor, float pull, bool wet, out Vector2 end, out int bad)
        {
            end = pos; bad = 0;
            for (int t = 0; t < 90; t++)
            {
                Vector2 to = anchor - (end + new Vector2(10f, 21f)); float d = to.Length(); Vector2 v = d > pull ? to * (pull / d) : to;
                Vector2 m = Collision.TileCollision(end, v, 20, 42, true, false, 1); end += m; if (Bad(end)) bad++;
                if (m.LengthSquared() < 0.1f) break;
            }
            return !Bad(end) && !Bad(end + new Vector2(0f, 12f));
        }

        /// <summary>Under water and short of breath: up to where the head comes out, or at least a good way up and then again.</summary>
        public bool Can(Player p) { probe = true; var io = new Inputs(); try { return Air(p, ref io); } finally { probe = false; } } bool probe, chain; int held = -1;
        public bool Air(Player p, ref Inputs io)
        {
            if (Tune.Line <= 0f || state != At.Off || Main.GameUpdateCount < rest && !chain || p.dead || p.grappling[0] >= 0 && !chain) return false;
            Item hook = p.miscEquips[4]; float range = Zip.Reach(hook), pull = Zip.Speed(hook), shot = Math.Max(6f, hook.shootSpeed), best = 1e9f; if (range <= 0f) return false; Vector2 pick = default, c = p.Center; bool out1 = false;
            // Up to the ceiling and back down again is no way out: it did that fifteen times and drowned three blocks below the air. Twice without getting any higher, and only a throw that ends in the air will do.
            if (Main.GameUpdateCount - vainAt > 1500 || Math.Abs(p.Center.X - vain.X) > 320f || p.velocity.Y == 0f && p.Center.Y < vain.Y - 64f) { vains = 0; } bool only = Tune.Lungs > 0f && vains >= 2; bool yo = Tune.Yoyo > 0f && (probe || chain || Surface.ByHook(p) > 0); if (yo && vains > 0 && p.Center.Y < vain.Y - 40f) { vains = 0; only = false; }   // higher than the last time: on like that
            for (int k = 0; k < 64; k++)
            {
                double a = -Math.PI / 2 + Math.PI * 1.1 * (k / 63.0 - 0.5); Vector2 ray = new((float)Math.Cos(a), (float)Math.Sin(a));
                if (!Cast(c, ray, range - 30f, out Vector2 at, out float far) || !Hangs(p.position, at, pull, false, out Vector2 end, out int bad) || bad > 0) continue;
                if (wet.TryGetValue(at.ToTileCoordinates(), out uint till) && Main.GameUpdateCount < till) continue;
                bool dry = !Collision.DrownCollision(end, 20, 42, 1f) && !Collision.DrownCollision(end + new Vector2(0f, 10f), 20, 42, 1f); float up = p.position.Y - end.Y; if (!dry && (only || up < (yo ? 56f : 90f))) continue;
                float cost = far / shot + Vector2.Distance(p.position, end) / pull + (dry ? 0f : 400f - up); if (cost < best) { best = cost; pick = at; out1 = dry; }
            }
            if (probe) return best < 1e9f;
            if (best >= 1e9f) { rest = Main.GameUpdateCount + 15; return false; }
            held = -1; if (!out1) { if (vains++ == 0) vain = p.Center; vainAt = Main.GameUpdateCount; } aim = pick; state = At.Thrown; ticks = still = 0; air = true; airFrom = p.position.Y; if (wet.Count > 60) wet.Clear(); Thrown++;
            BotLog.Write($"lifeline: hook to {(int)(aim.X / 16)},{(int)(aim.Y / 16)} from {Runner.Where(p)}, {(out1 ? "to the air" : "up through the water")}, breath {p.breath}", true);
            return Tick(p, MoveStats.Default, ref io);
        }
        /// <summary>On its way up throw by throw: nobody starts to build in between.</summary>
        public bool Climbing => Tune.Yoyo > 0f && vains < 2 && Main.GameUpdateCount - airAt < 40; uint airAt;
        int vains; uint vainAt; Vector2 vain; bool air; float airFrom; readonly Dictionary<Point, uint> wet = new();

        public bool Start(Player p, ref Inputs io, bool fall = false)
        {
            if (Tune.Line <= 0f || state != At.Off || Main.GameUpdateCount < rest || p.dead || p.grappling[0] >= 0) return false;
            Item hook = p.miscEquips[4]; float range = Zip.Reach(hook), pull = Zip.Speed(hook); if (range <= 0f) return false;
            // Saved from the same spot three times in a few minutes: then it is this that keeps it there. One game hung on for an hour and a half.
            Spot here = Runner.Where(p);
            if (Tune.Widow > 0f || Tune.Knot > 0f)
            {
                saved.RemoveAll(q => Main.GameUpdateCount - q.When > 60 * 60 * 4); int same = 0; foreach (var q in saved) if (Math.Abs(q.At.X - here.X) < 9 && Math.Abs(q.At.Y - here.Y) < 9) same++;
                if (same >= 3 && !Grid.InLava(p)) { rest = Main.GameUpdateCount + 60 * 6; if (same < 5) { Deathbed.Add(here); Deathbed.Add(here); saved.Add((new Point(here.X, here.Y), Main.GameUpdateCount)); BotLog.Write($"lifeline: here again at {here}, letting it be", true); } return false; }
            }
            float shot = Math.Max(6f, hook.shootSpeed), best = 1e9f; bool wet = Grid.InLava(p); Vector2 c = p.Center; Vector2 pick = default;
            for (int k = 0; k < 48; k++)
            {
                double a = -Math.PI / 2 + Math.PI * 2 * (k / 48.0 - 0.5); Vector2 ray = new((float)Math.Cos(a), (float)Math.Sin(a)); if (ray.Y > 0.45f) continue;
                if (!Cast(c, ray, range - 20f, out Vector2 at, out float far)) continue;
                // It keeps falling while the hook is on its way.
                int fly = (int)(far / shot) + 2; Vector2 pos = p.position, v = p.velocity; int dip = 0;
                for (int t = 0; t < fly; t++) { v.Y = Math.Min(10f, v.Y + 0.4f); Vector2 m = Collision.TileCollision(pos, v, 20, 42, true, false, 1); pos += m; if (Bad(pos)) dip++; }
                if (Vector2.Distance(pos + new Vector2(10f, 21f), at) > range - 24f) continue;   // falling away from it: the line is only so long
                if (!Hangs(pos, at, pull, wet, out Vector2 end, out int bad)) continue;
                float cost = fly + Vector2.Distance(pos, end) / pull + (dip + bad) * 6f; if (cost < best) { best = cost; pick = at; }
            }
            if (best >= 1e9f) { rest = Main.GameUpdateCount + 4; return false; }
            saved.Add((new Point(here.X, here.Y), Main.GameUpdateCount)); aim = pick; state = At.Thrown; ticks = still = 0; casts++; air = false; Thrown++;
            BotLog.Write($"lifeline: hook to {(int)(aim.X / 16)},{(int)(aim.Y / 16)} from {Runner.Where(p)}, {(fall ? "a deadly drop" : wet ? "in the lava" : "over lava")}, life {p.statLife}", true);
            return Tick(p, MoveStats.Default, ref io);
        }

        public static int Yos;
        readonly List<(Point At, uint When)> saved = new();
        void End(bool ok) { state = At.Off; rest = Main.GameUpdateCount + (ok ? 0u : 6u); if (ok) Out++; else Lost++; }

        public bool Tick(Player p, in MoveStats stats, ref Inputs io)
        {
            if (state == At.Off) return false;
            if (p.dead) { state = At.Off; return false; }
            io = new Inputs(); ticks++;
            bool tied = p.grappling[0] >= 0;
            switch (state)
            {
                case At.Thrown:
                    io.Aim = aim; if (ticks <= 2) io.Hook = p.releaseHook;
                    if (tied && held >= 0 && p.grappling[0] == held && Main.projectile[held].active) { airAt = Main.GameUpdateCount; if (ticks > 45) { held = -1; io.Jump = p.releaseJump; End(false); } return true; }
                    if (tied) { held = -1; state = At.Hang; ticks = still = 0; steps = null; Held++; return true; }
                    if (ticks > 45) { End(false); return false; }
                    if (p.velocity.Y == 0f && ticks > 4 && !Grid.InLava(p) && !air) { End(true); return false; }
                    return true;
                case At.Hang:
                    if (!tied) { End(p.velocity.Y == 0f); return false; }
                    // In cobweb already: that holds it, no fall starts here, and no block goes in between. Let go.
                    if (Tune.Knot > 0f && !air && Fighter.InWeb(p) && !Grid.InLava(p)) { io.Jump = p.releaseJump; if (io.Jump) End(true); return true; }
                    if (Vector2.DistanceSquared(was, p.position) < 0.3f) still++; else still = 0; was = p.position;
                    if (still < 4) { if (ticks > 240) { io.Jump = p.releaseJump; End(false); } return true; }
                    if (Grid.InLava(p)) { io.Jump = p.releaseJump; End(false); return true; }
                    if (air)
                    {
                        if (Tune.Yoyo > 0f && p.releaseHook && Collision.DrownCollision(p.position, p.width, p.height, p.gravDir) && airFrom - p.position.Y > 20f)
                        {
                            // The next throw while still hanging on the last one: nothing is lost by sinking in between. The old one goes when the new one holds.
                            int old = p.grappling[0]; state = At.Off; chain = true; bool on; try { on = Air(p, ref io); } finally { chain = false; } if (on) { held = old; airAt = Main.GameUpdateCount; return true; } state = At.Hang;
                        }
                        if (Collision.DrownCollision(p.position, p.width, p.height, p.gravDir)) { wet[aim.ToTileCoordinates()] = Main.GameUpdateCount + 900; io.Jump = p.releaseJump; state = At.Off; airAt = Main.GameUpdateCount; rest = Main.GameUpdateCount + (airFrom - p.position.Y > (Tune.Yoyo > 0f ? 36f : 60f) ? 2u : 90u); return true; }   // from here on up again, or, if that didn't get it anywhere, by hand
                        if (p.breath < p.breathMax * 0.97f) { ticks = 0; return true; }
                        if (Tune.Yoyo > 0f) { io.Jump = p.releaseJump; if (io.Jump) { Yos++; BotLog.Write($"full of air at {Runner.Where(p)}, down again"); End(true); } return true; }
                    }
                    if (steps == null || step >= steps.Count)
                    {
                        if (ticks % 10 == 0 && Jump(p, stats, out leapDir, out leapHold)) { state = At.Leap; ticks = 0; io.Jump = p.releaseJump; io.Dir = leapDir; return true; }
                        if (steps == null) { steps = Foothold(p); step = 0; if (steps == null && ticks > 60 * 8) { io.Jump = p.releaseJump; BotLog.Write("lifeline: nowhere to go from here"); End(false); return true; } }
                    }
                    if (steps != null)
                    {
                        while (step < steps.Count && Grid.Blocks(steps[step].X, steps[step].Y)) step++;
                        int slot = Pack.FillerSlot(p);
                        if (step < steps.Count) { if (slot < 0 || ticks > 60 * 15) { steps = null; } else if (Pack.Hold(p, slot)) { io.Aim = new Vector2(steps[step].X * 16 + 8, steps[step].Y * 16 + 8); io.Use = true; } }
                        // Something under its feet: let go, the jump comes down on it again.
                        else if (Jump(p, stats, out leapDir, out leapHold)) { state = At.Leap; ticks = 0; io.Jump = p.releaseJump; io.Dir = leapDir; }
                        else if (ticks > 60 * 6) { state = At.Leap; ticks = 0; leapDir = 0; leapHold = 1; io.Jump = p.releaseJump; }
                    }
                    if (ticks > 60 * (Tune.Knot > 0f ? 8 : 20)) { io.Jump = p.releaseJump; End(false); }
                    return true;
                case At.Leap:
                    if (tied) { io.Jump = p.releaseJump; io.Dir = leapDir; if (ticks > 30) End(false); return true; }
                    io.Dir = leapDir; io.Jump = ticks < leapHold && p.jump > 0;
                    if (p.velocity.Y == 0f && ticks > 3) { io.Dir = p.velocity.X > 0.3f ? -1 : p.velocity.X < -0.3f ? 1 : 0; BotLog.Write($"lifeline: safe at {Runner.Where(p)}, life {p.statLife}", true); End(true); return true; }
                    // Missed it: the next hook, while there is still something in reach.
                    if (ticks > 8 && p.GetModPlayer<BotPlayer>().Deadly() || ticks > 120) { state = At.Off; rest = 0; Lost++; return false; }
                    return true;
            }
            return false;
        }

        /// <summary>
        /// What letting go really does: the pull towards the hook stays on as speed, and only a hook dead level with the body gives a jump, half a one.
        /// </summary>
        static void Release(Player p, ref Ghost g)
        {
            Projectile h = Main.projectile[p.grappling[0]]; Vector2 to = h.Center - p.Center; float d = to.Length(), pull = Zip.Speed(p.miscEquips[4]);
            g.Vel = d > pull ? to * (pull / d) : to; g.Jump = 0; g.ReleaseJump = false;
            if (g.Vel.Y == 0f) { g.Vel.Y = -g.JumpSpeed; g.Jump = g.JumpHeight / 2; } else g.Vel.Y += 0.01f;
        }

        /// <summary>Letting go with a jump, that way, held so long: does it come down on ground that is neither hot nor under lava, and not too far down?</summary>
        static bool Jump(Player p, in MoveStats stats, out int dir, out int hold)
        {
            dir = 0; hold = 0; float best = 1e9f;
            for (int d = -1; d <= 1; d++) foreach (int h in new[] { 2, 8, 15 })
            {
                Ghost g = Ghost.From(p, stats); Release(p, ref g); float top = g.Pos.Y; bool ok = false; int t = 0;
                for (; t < 110; t++) { g.Step(d, t < h); top = Math.Min(top, g.Pos.Y); if (Collision.LavaCollision(g.Pos, Ghost.W, Ghost.H)) break; if (g.Vel.Y == 0f && t > 3) { ok = true; break; } }
                if (!ok || g.Pos.Y - top > 16 * 22) continue;
                for (int b = 0; b < 25 && ok; b++) { g.Step(Math.Abs(g.Vel.X) < 0.25f ? 0 : -Math.Sign(g.Vel.X), false); if (Collision.LavaCollision(g.Pos, Ghost.W, Ghost.H)) ok = false; }
                int l = (int)(g.Pos.X / 16f), y = (int)((g.Pos.Y + Ghost.H + 1f) / 16f); if (!ok || g.Vel.Y != 0f || Grid.Hurts(l, y) || Grid.Hurts(l + 1, y)) continue;
                float c = t + (g.Pos.Y > p.position.Y + 40f ? 60f : 0f); if (c < best) { best = c; dir = d; hold = h; }
            }
            return best < 1e9f;
        }

        /// <summary>The shortest row of blocks from something solid to right under its feet, around the body.</summary>
        static List<Point> Foothold(Player p)
        {
            if (Pack.FillerCount(p) < 8) return null;
            int l = (int)(p.position.X / 16f), r = (int)((p.position.X + 19.9f) / 16f), top = (int)(p.position.Y / 16f), feet = (int)((p.position.Y + 41.9f) / 16f), under = feet + 1;
            bool Free(int x, int y) => Grid.InBounds(x, y) && !Main.tile[x, y].HasTile && !(x >= l && x <= r && y >= top && y <= feet);
            bool Stuck(int x, int y) => Grid.Blocks(x, y);
            for (int x = l; x <= r; x++) if (Grid.Support(x, under)) return new List<Point>();
            var from = new Dictionary<Point, Point>(); var q = new Queue<Point>();
            // Backwards, from under the feet to anything solid.
            for (int x = l; x <= r; x++) if (Free(x, under)) { var s = new Point(x, under); from[s] = s; q.Enqueue(s); }
            while (q.Count > 0 && from.Count < 400)
            {
                Point c = q.Dequeue(); bool hold = false; foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) }) hold |= Stuck(c.X + dx, c.Y + dy);
                if (hold || Main.tile[c.X, c.Y].WallType > 0) { var path = new List<Point>(); while (true) { path.Add(c); if (from[c] == c) break; c = from[c]; } return path.Count <= 14 ? path : null; }
                foreach (var (dx, dy) in new[] { (0, -1), (1, 0), (-1, 0), (0, 1) }) { var n = new Point(c.X + dx, c.Y + dy); if (Math.Abs(n.X - l) <= 5 && Math.Abs(n.Y - feet) <= 5 && Free(n.X, n.Y) && !from.ContainsKey(n)) { from[n] = c; q.Enqueue(n); } }
            }
            return null;
        }
    }
}
