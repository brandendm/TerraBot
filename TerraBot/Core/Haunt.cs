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
            int second = -1; float other = 0f;   // and one far enough off that what lives under the first is forgotten
            for (int i = 0; i + wide < share.Count; i++) { if (Math.Abs(i - top) * Step < Math.Min(150, (hi - lo) * 0.45f)) continue; float z = 0f; for (int k = 0; k <= wide; k++) z += share[i + k] / (wide + 1); if (z > other) { other = z; second = i; } }
            if (second < 0) return;   // too short to choose: the whole bridge
            spots[0] = lo + top * Step; spots[1] = lo + second * Step; Go(0, wide * Step);
            BotLog.Write($"the best places to wait are {spots[0]} and {spots[1]}: {Best:P0} and {other:P0} of what turns up there can get here, {Mean:P0} on the bridge as a whole", true);
        }
        readonly int[] spots = { -1, -1 }; int now, since; public int Moves;
        void Go(int k, int wide) { now = k; From = spots[k]; To = Math.Min(hi, From + wide); since = 0; }

        /// <summary>What sits in the lava under the bridge never comes up and never leaves, and takes the room of something new. Too much of that: over to the other place.</summary>
        public void Watch(Player p, int deck)
        {
            if (!Done || spots[1] < 0 || p.position.X / 16f < From - 5 || p.position.X / 16f > To + 5 || ++since < 60 * 25 || since % 60 != 0) return;
            float stuck = 0f; foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0 && n.Center.Y / 16f > deck + 9 && n.type != Terraria.ID.NPCID.VoodooDemon && Math.Abs(n.Center.X - p.Center.X) < 1700f) stuck += n.type is Terraria.ID.NPCID.LavaSlime ? 1f : n.aiStyle == Terraria.ID.NPCAIStyleID.Worm ? 0f : 0.34f;
            if (stuck < Tune.Clog && since < 60 * 240) return;
            int wide = To - From; Go(1 - now, wide); Moves++; BotLog.Write($"{stuck:0.#} places taken by what lives under here, over to {From}");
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
