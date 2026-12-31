using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Something that doesn't burn lies at the bottom of a lava lake. The game lets nobody put a block into lava, so there is no way down through it. But what lies about comes to whoever
    /// is within 42 pixels, through rock as well: so a tunnel under the lake, or beside it, up to a spot with a row of rock left in between.
    /// This finds the way, for the legs to follow in pieces: their own search only ever looks for the nearest place, which is on top of the lava.
    /// </summary>
    public class Sunk
    {
        const int W = 90, H = 50;   // what a screen and a bit shows
        readonly List<Spot> way = new(); int at, ticks, tries; readonly Point thing;
        public bool Failed { get; private set; }
        public int Ticks => ticks; public int Length => way.Count; public Spot End => way.Count > 0 ? way[^1] : default;

        /// <summary>How many rows of lava stand over it.</summary>
        public static int Over(int x, int y) { int n = 0; for (int k = 0; k < 60 && Grid.InBounds(x, y - k); k++) if (Grid.Lava(x, y - k) && !Grid.Blocks(x, y - k)) n++; else if (k > 1) break; return n; }

        /// <summary>Up to two tiles in between, 32 pixels: it is pulled from 42 away.</summary>
        static bool Reaches(int x, int y, Point t) => Math.Max(Math.Max(x - t.X, t.X - (x + 1)), 0) <= 3 && Math.Max(Math.Max(y - 2 - t.Y, t.Y - y), 0) <= 3;

        public Sunk(Player p, Point thing)
        {
            this.thing = thing; Spot h = Runner.Where(p); int pw = Pack.BestPick(p); int power = pw < 0 ? 0 : p.inventory[pw].pick;
            int x0 = Math.Clamp(Math.Min(h.X, thing.X) - W / 2, 50, Main.maxTilesX - 50), x1 = Math.Clamp(Math.Max(h.X, thing.X) + W / 2, 50, Main.maxTilesX - 50), y0 = Math.Min(h.Y, thing.Y) - 14, y1 = Math.Min(Math.Max(h.Y, thing.Y) + H, Main.maxTilesY - 48), w = x1 - x0, t = y1 - y0;
            if (w < 4 || t < 6 || w > 400) { Failed = true; return; }
            // What a tile costs to be in: open 1, soft rock more, and never one with lava in it, next to it or over it: breaking that lets it in.
            var cost = new float[w, t];
            for (int i = 0; i < w; i++) for (int j = 0; j < t; j++)
            {
                int x = x0 + i, y = y0 + j; float c = 1f; if (!Grid.InBounds(x, y)) { cost[i, j] = -1f; continue; }
                if (Grid.Lava(x, y)) c = -1f;
                else if (Grid.Blocks(x, y))
                {
                    int type = Main.tile[x, y].TileType; bool soft = type is TileID.Ash or TileID.Stone or TileID.Dirt or TileID.Mud or TileID.Silt or TileID.ClayBlock or TileID.AshGrass;
                    // Broken hellstone leaves lava. The bricks of the ruins give way to any pickaxe.
                    c = soft ? 3.5f : type == TileID.Hellstone || type is TileID.Obsidian or TileID.Ebonstone or TileID.Crimstone && power < 65 || Main.tileDungeon[type] ? -1f : 6f;
                    for (int a = -1; a <= 1 && c > 0f; a++) for (int b = -1; b <= 1; b++) if ((a == 0 || b == 0) && Grid.Lava(x + a, y + b) && !Grid.Blocks(x + a, y + b)) { c = -1f; break; }
                }
                cost[i, j] = c;
            }
            float Body(int i, int j) { float s = 0f; for (int a = 0; a < 2; a++) for (int b = 0; b < 3; b++) { if (i + a >= w || j - b < 0 || cost[i + a, j - b] < 0f) return -1f; s += cost[i + a, j - b]; } return s / 6f; }
            var far = new Dictionary<int, float>(); var from = new Dictionary<int, int>(); var open = new PriorityQueue<int, float>(); int Id(int i, int j) => i * t + j;
            int s0 = Id(Math.Clamp(h.X - x0, 0, w - 1), Math.Clamp(h.Y - y0, 0, t - 1)), end = -1; far[s0] = 0f; open.Enqueue(s0, 0f);
            while (open.TryDequeue(out int n, out float d))
            {
                if (d > far[n]) continue; int i = n / t, j = n % t; if (n != s0 && Reaches(x0 + i, y0 + j, thing)) { end = n; break; }
                for (int k = 0; k < 4; k++)
                {
                    int a = i + (k == 0 ? 1 : k == 1 ? -1 : 0), b = j + (k == 2 ? 1 : k == 3 ? -1 : 0); if (a < 0 || b < 2 || a >= w - 1 || b >= t - 1) continue; float c = Body(a, b); if (c < 0f) continue;
                    // Out in the open over a lake a wrong step is the end: rather through the rock.
                    if (k < 2 && !Grid.Support(x0 + a, y0 + b + 1) && !Grid.Support(x0 + a + 1, y0 + b + 1)) c += 1.5f; if (k == 3) c += 1f;
                    float e = d + c; int m = Id(a, b); if (far.TryGetValue(m, out float old) && old <= e) continue; far[m] = e; from[m] = n; open.Enqueue(m, e);
                }
            }
            if (end < 0)
            {
                Failed = true; if (Environment.GetEnvironmentVariable("TB_SUNK") == null) return;
                for (int j = Math.Max(0, Math.Min(h.Y, thing.Y) - 6 - y0); j < Math.Min(t, Math.Max(h.Y, thing.Y) + 26 - y0); j++) { var b = new System.Text.StringBuilder(); for (int i = Math.Max(0, thing.X - 62 - x0); i < Math.Min(w, thing.X + 62 - x0); i++) b.Append(x0 + i == thing.X && y0 + j == thing.Y ? 'H' : x0 + i == h.X && y0 + j == h.Y ? '@' : far.ContainsKey(Id(i, j)) ? 'o' : Grid.Lava(x0 + i, y0 + j) ? '~' : cost[i, j] < 0f ? 'X' : Grid.Blocks(x0 + i, y0 + j) ? '#' : '.'); BotLog.Write($"  way {b}"); }
                return;
            }
            for (int n = end; ; n = from[n]) { way.Add(new Spot(x0 + n / t, y0 + n % t)); if (n == s0) break; } way.Reverse();
        }

        public Inputs Tick(Player p, Runner legs)
        {
            ticks++; if (Failed) return default; Spot here = Runner.Where(p);
            // Killed, and back at home: this way began somewhere else.
            if (Math.Abs(way[at].X - here.X) + Math.Abs(way[at].Y - here.Y) > 60) { Failed = true; return default; }
            // The farthest point of the way it is close to, and on from there.
            for (int k = Math.Min(way.Count - 1, at + 24); k > at; k--) if (Math.Abs(way[k].X - here.X) <= 1 && Math.Abs(way[k].Y - here.Y) <= 1) { at = k; tries = 0; break; }
            int next = at; while (next < way.Count - 1 && next - at < 14) { next++; if (next > at + 5 && (way[next].X == way[next - 1].X) != (way[next - 1].X == way[next - 2].X)) { next--; break; } }
            Spot g = way[next];
            if (legs.Want is not SpotGoal s || !s.Target.Equals(g) || legs.Finished)
            {
                if (legs.Finished && legs.Want is SpotGoal q && q.Target.Equals(g) && ++tries > 6) { Failed = true; return default; }
                legs.Begin(new SpotGoal(g.X, g.Y, next == way.Count - 1 ? 0 : 1));
            }
            return legs.Tick(p);
        }

        public string Say() { string s = ""; for (int k = 0; k < way.Count; k += Math.Max(1, way.Count / 8)) s += $" {way[k].X},{way[k].Y}"; return $"{way.Count} steps:{s} to {End.X},{End.Y}"; }
    }

    /// <summary>
    /// Straight in after it. In Classic the bag stays when it dies: sink to the thing, have it pulled in, burn, and wake up with it. Lava hits every 40 ticks for some 76, and one sinks
    /// at 2.5 pixels a tick, so with 200 life that is good for sixteen rows. One death more, in runs with forty of them, for the thing everything after it hangs on.
    /// </summary>
    public class Dive
    {
        readonly Point thing; int ticks, digs; public bool Over { get; private set; } public int Ticks => ticks;
        public Dive(Point thing) => this.thing = thing;

        /// <summary>First row of lava over it, or 0 if something solid is in between.</summary>
        static int Surface(Point t, out int left)
        {
            left = 0;
            foreach (int x in new[] { t.X, t.X - 1 })
            {
                int y = t.Y - 2; bool free = true; while (y > Main.UnderworldLayer - 20 && free && (Grid.Lava(x, y) || Grid.Lava(x + 1, y))) { free = !Grid.Blocks(x, y) && !Grid.Blocks(x + 1, y); y--; }
                if (free) { left = x; return y + 1; }
            }
            return 0;
        }
        /// <summary>Life it takes to get there, with a potion on the way if one can be drunk.</summary>
        public static int Takes(Player p, Point t) { int s = Surface(t, out _); if (s == 0) return 9999; int ticks = Math.Max(0, (int)((t.Y - s - 3) * 16 / 2.5f)); return (1 + ticks / 40) * Math.Max(1, 80 - p.statDefense / 2) + ticks / 15; }
        public static int Has(Player p) => p.statLife + (p.potionDelay == 0 && p.QuickHeal_GetItemToUse() is Item i ? i.healLife : 0);

        /// <summary>Where to jump from: right over it, on the floor above it if there is one, or a little way up over the open lake.</summary>
        public static Spot? From(Point t)
        {
            int s = Surface(t, out int x); if (s == 0) return null;
            for (int r = s - 1; r > s - 40; r--)
            {
                bool free = true; for (int i = 0; i < 2 && free; i++) for (int h = 0; h < 3 && free; h++) free = Grid.InBounds(x + i, r - h) && !Grid.Blocks(x + i, r - h) && !Grid.Lava(x + i, r - h);
                if (free) return new Spot(x, Grid.Blocks(x, r + 1) || Grid.Blocks(x + 1, r + 1) ? r : r - 2);
            }
            return null;
        }
        /// <summary>From here it can be done: over the spot, or a jump away with nothing in between.</summary>
        public static bool Ready(Player p, Point t)
        {
            int s = Surface(t, out int x); if (s == 0 || p.velocity.Y != 0f) return false; Spot h = Runner.Where(p); int up = s - h.Y; if (up < 0) return false; if (h.X == x) return up < 12;
            return Math.Abs(h.X - x) <= 4 + Math.Min(8, up) && Collision.CanHitLine(p.position - new Vector2(0, 16), 20, 30, new Vector2(x * 16, s * 16 - 48), 32, 40);
        }

        public Inputs Tick(Player p, in MoveStats stats)
        {
            var io = new Inputs(); ticks++; if (ticks > 60 * 25) { Over = true; return io; }
            Surface(thing, out int left); if (left == 0) left = thing.X; float to = (left + 1) * 16; io.Dir = Steer.To(p.Center.X, p.velocity.X, to, stats.Slow); int f = (int)Math.Round(p.Bottom.Y / 16f) - 1;
            if (p.lavaWet) { if (p.statLife < 120 && p.potionDelay == 0) Stash.Quaff(p); return io; }
            if (p.velocity.Y != 0f) return io;
            if (Math.Abs(p.Center.X - to) > 4f) { io.Jump = Math.Abs(p.Center.X - to) > 40f && !Grid.Blocks((int)(p.Center.X / 16) + io.Dir * 2, f + 1) && p.releaseJump; return io; }
            // On a floor over it: through that.
            for (int c = left; c <= left + 1; c++) if (Grid.Blocks(c, f + 1)) { if (++digs > 60 * 15) Over = true; if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(c * 16 + 8, (f + 1) * 16 + 8); io.Use = true; } return io; }
            io.Down = true; return io;   // a platform
        }
    }
}
