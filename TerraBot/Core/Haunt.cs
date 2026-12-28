using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// Where on the bridge to wait for the demon. The game puts new monsters on some ground just off screen, and what it is depends on how deep that
    /// ground lies: above the hell line it is a bat or a slime from the caves. Many also start out in a closed house or a pocket in the rock and never
    /// come. So for every stretch: how much of what the game would place there is of the hell kind and can fly to where the bot stands?
    /// </summary>
    public sealed class Haunt
    {
        const int RX = 100, RY = 70, W = 2 * RX + 1, H = 2 * RY + 1, Tries = 500, Step = 10;
        readonly Bosses.WallBridge b; readonly int lo, hi; int at; readonly List<float> share = new(); readonly bool[] air = new bool[W * H]; readonly Queue<int> next = new(); readonly Random dice = new(5);
        public int From { get; private set; } public int To { get; private set; } public bool Done { get; private set; } public float Best, Mean;
        public Haunt(Bosses.WallBridge bridge, int lo, int hi) { b = bridge; this.lo = at = lo; this.hi = hi; From = lo; To = hi; }

        static bool Hard(int x, int y) { Tile t = Main.tile[x, y]; return t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType]; }
        /// <summary>One spot a call, so that nobody notices the work.</summary>
        public void Think()
        {
            if (Done) return;
            if (at <= hi) { share.Add(Reach(at, b.DeckAt(at) - 1)); at += Step; return; }
            Done = true; int wide = Math.Max(1, (int)(Tune.Haunt / Step)); if (share.Count <= wide + 2) return;
            foreach (float s in share) Mean += s / share.Count; int top = 0;
            for (int i = 0; i + wide < share.Count; i++) { float z = 0f; for (int k = 0; k <= wide; k++) z += share[i + k] / (wide + 1); if (z > Best) { Best = z; top = i; } }
            if (Best < Mean * 1.15f) return;   // much the same everywhere: then the whole bridge
            From = lo + top * Step; To = Math.Min(hi, From + wide * Step);
            BotLog.Write($"the best place to wait is {From} to {To}: {Best:P0} of what turns up there can get here, {Mean:P0} on the bridge as a whole", true);
        }

        float Reach(int x, int y)
        {
            Flood(x, y - 1); int hit = 0;
            for (int r = 0; r < Tries; r++)
            {
                int gx = -1, gy = -1;
                for (int m = 0; m < 50 && gx < 0; m++)
                {
                    int a = dice.Next(x - 84, x + 84), c = dice.Next(y - 47, y + 47); if (!Grid.InBounds(a, c) || c >= Main.maxTilesY - 5 || Hard(a, c)) continue;
                    for (int n = c; n < y + 47 && n < Main.maxTilesY - 2; n++) if (Hard(a, n)) { if (a < x - 62 || a > x + 62 || n < y - 35 || n > y + 35) { gx = a; gy = n; } break; }
                    if (gx < 0) continue;
                    for (int q = gx - 1; q < gx + 1 && gx >= 0; q++) for (int z = gy - 3; z < gy; z++) if (!Grid.InBounds(q, z) || Hard(q, z) || Grid.Lava(q, z)) { gx = -1; break; }
                }
                if (gx < 0 || gy <= Main.maxTilesY - 190) continue; int ix = gx - x + RX, iy = gy - 2 - (y - 1) + RY; if (ix >= 0 && iy >= 0 && ix < W && iy < H && air[iy * W + ix]) hit++;
            }
            return hit / (float)Tries;
        }

        /// <summary>Everywhere a body two wide and three high can fly to from there.</summary>
        void Flood(int sx, int sy)
        {
            Array.Clear(air, 0, air.Length); next.Clear(); int x0 = sx - RX, y0 = sy - RY;
            bool Free(int i, int j) { int x = x0 + i, y = y0 + j; if (!Grid.InBounds(x + 1, y + 1) || !Grid.InBounds(x, y - 1)) return false; for (int a = 0; a < 2; a++) for (int c = -1; c < 2; c++) if (Grid.Solid(x + a, y + c) && !Grid.Platform(x + a, y + c)) return false; return true; }
            for (int d = 0; d < 6 && next.Count == 0; d++) if (Free(RX, RY - d)) { next.Enqueue((RY - d) * W + RX); air[(RY - d) * W + RX] = true; }
            while (next.Count > 0)
            {
                int c = next.Dequeue(), i = c % W, j = c / W;
                void Go(int a, int e) { if (a < 0 || e < 0 || a >= W || e >= H || air[e * W + a] || !Free(a, e)) return; air[e * W + a] = true; next.Enqueue(e * W + a); }
                Go(i + 1, j); Go(i - 1, j); Go(i, j + 1); Go(i, j - 1);
            }
        }
    }
}
