using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Blocks for the bridge while already in hell. After a bridge that came to nothing it used to start the next one with whatever was left, often
    /// none at all, up to twenty times. The banks down there are ash, which comes off quickly: it goes to where the most of it is in reach of one
    /// spot on screen, digs that out, and on to the next. Nothing that has lava next to it.
    /// </summary>
    public class Refill
    {
        const int SightX = 58, SightY = 32, Least = 10;
        readonly int want, from; int had, still, ticks, blockTicks, travel, fails; bool digging; Point block; Point? post;
        readonly HashSet<Point> no = new(), skip = new();
        public bool Finished { get; private set; }
        public string Doing => $"digging up ash for the bridge ({had}/{want})";

        public Refill(Spot here, int have, int want)
        {
            this.want = want; from = had = have;
            BotLog.Write($"only {have} blocks for a bridge, digging up some ground at {here}", true);
        }

        void End(string why, Spot here) { Finished = true; BotLog.Write($"{why}: {had - from} blocks more in {ticks / 60}s, {had} now, at {here}", true); if (had < want) BotLog.Map("not enough ground here", here.X, here.Y, 40, 20); }

        /// <summary>Worth digging: a block for the bridge, nothing next to it that runs or burns, and whoever steps into the hole lands on the ground.</summary>
        static bool Good(int x, int y)
        {
            if (!Grid.InBounds(x, y) || !Grid.Blocks(x, y) || !(Main.tile[x, y].TileType is TileID.Ash or TileID.Stone or TileID.Dirt or TileID.Mud or TileID.ClayBlock)) return false;
            for (int a = x - 1; a <= x + 1; a++) for (int b = y - 1; b <= y + 1; b++) if (Grid.Damp(a, b) || Grid.Hurts(a, b)) return false;
            return BankGoal.Ground(x, y + 1, 7);
        }

        static bool Stands(int x, int y)
        {
            if (!Grid.Support(x, y + 1) && !Grid.Support(x + 1, y + 1)) return false;
            for (int i = 0; i < 2; i++) for (int h = 0; h < 3; h++) if (Grid.Blocks(x + i, y - h) || Grid.Damp(x + i, y - h)) return false;
            return !Grid.Hurts(x, y + 1) && !Grid.Hurts(x + 1, y + 1);
        }

        /// <summary>The place on screen with the most in reach, less what the way there costs.</summary>
        Point? Best(Spot h)
        {
            int w = SightX * 2, t = SightY * 2, x0 = h.X - SightX, y0 = h.Y - SightY; var sum = new int[w + 1, t + 1];
            for (int x = 0; x < w; x++) for (int y = 0; y < t; y++) sum[x + 1, y + 1] = sum[x, y + 1] + sum[x + 1, y] - sum[x, y] + (Good(x0 + x, y0 + y) && !no.Contains(new Point(x0 + x, y0 + y)) ? 1 : 0);
            int Count(int l, int u, int r, int d) => sum[r + 1, d + 1] - sum[l, d + 1] - sum[r + 1, u] + sum[l, u];
            Point? best = null; float top = 0f;
            for (int x = 4; x < w - 5; x++) for (int y = 5; y < t - 4; y++)
            {
                int gx = x0 + x, gy = y0 + y; if (gy < Main.UnderworldLayer + 5 || !Grid.InBounds(gx, gy) || !Stands(gx, gy)) continue;
                int n = Count(x - 3, y - 4, x + 4, y + 3) - Count(x, y + 1, x + 1, y + 3); if (n < Least) continue;
                float v = n - 0.35f * (Math.Abs(gx - h.X) + 1.5f * Math.Abs(gy - h.Y)); if (best != null && v <= top) continue;
                bool failed = false; foreach (var s in skip) if (Math.Abs(s.X - gx) <= 3 && Math.Abs(s.Y - gy) <= 3) { failed = true; break; }
                if (!failed) { best = new Point(gx, gy); top = v; }
            }
            return best;
        }

        public Inputs Tick(Player p, Spot here, in MoveStats stats, Runner legs, int have)
        {
            ticks++;
            if (have > had) { had = have; still = 0; } else still++;
            int pick = Pack.BestPick(p);
            if (have >= want) { End("enough for a bridge", here); return default; }
            if (pick < 0 || here.Y <= Main.UnderworldLayer) { End("not here", here); return default; }
            if (still > 60 * 60 || fails > 6 || ticks > 60 * 60 * 8) { End("no more to be had here", here); return default; }

            if (post == null)
            {
                if (p.velocity.Y != 0f) return default;
                post = Best(here); travel = 0; digging = false; legs.Forget();
                if (post == null) { End("nothing in sight to dig", here); return default; }
            }
            if (!digging)
            {
                Point q = post.Value;
                if (here.X == q.X && Math.Abs(here.Y - q.Y) <= 1 && p.velocity.Y == 0f) { digging = true; legs.Forget(); }
                else if (++travel > 60 * 20) { skip.Add(q); post = null; fails++; legs.Forget(); return default; }
                else
                {
                    if (legs.Want is not SpotGoal g || g.Target.X != q.X || g.Target.Y != q.Y || legs.Finished) legs.Begin(new SpotGoal(q.X, q.Y, 0));
                    return legs.Tick(p);
                }
            }
            if (p.velocity.Y != 0f) return default;
            // Pushed off by something: whatever is in reach from here will do, then the next place.
            for (int y = here.Y - 4; y <= here.Y + 3; y++) for (int k = 0; k <= 3; k++) for (int side = 0; side < 2; side++)
            {
                var t = new Point(side == 0 ? here.X + 1 + k : here.X - k, y);
                if (y > here.Y && k == 0 || no.Contains(t) || !Good(t.X, t.Y)) continue;
                if (Grid.DigTicks(t.X, t.Y, p.inventory[pick].pick, 15) < 0) { no.Add(t); continue; }
                if (block != t) { block = t; blockTicks = 0; }
                if (++blockTicks > 180) { no.Add(t); continue; }
                var io = new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow) };
                if (Pack.Hold(p, pick)) { io.Aim = new Vector2(t.X * 16 + 8, t.Y * 16 + 8); io.Use = true; }
                return io;
            }
            post = null; return default;
        }
    }
}
