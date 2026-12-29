using System;
using System.Collections.Generic;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// A rough look over the land before planning in detail: what does it cost from here to the goal, two by two tiles at a time?
    /// The straight line can't tell a cave from solid rock, this can. Runs on the planner's thread.
    /// </summary>
    public class Flow
    {
        const int W = 200, H = 180, N = W * H;   // cells of two by two tiles, centred on the start
        readonly int x0, y0;
        readonly float[] cost = new float[N];
        readonly float[] dig = new float[N];
        readonly bool[] bad = new bool[N], wet = new bool[N], floor = new bool[N];

        public static double Spent; public static int Built;
        public Flow(PathRequest rq, TileMap map)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // Most trips go down: look further that way.
            int down = rq.Goal.Estimate(new Spot(rq.Start.X, rq.Start.Y + 60)) < rq.Goal.Estimate(rq.Start) ? 60 : -60;
            x0 = rq.Start.X - W; y0 = rq.Start.Y - H + down;
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    int c = j * W + i, x = x0 + i * 2, y = y0 + j * 2; float d = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        int tx = x + (k & 1), ty = y + (k >> 1);
                        if (!map.Inside(tx, ty)) { d += 500f; continue; }
                        if (map.Bad(tx, ty)) bad[c] = true;
                        if (k == 0 && Tune.Nest > 0f && Main.tile[tx, ty].WallType == Terraria.ID.WallID.SpiderUnsafe) d += Tune.Nest * 2f;
                        if (map.Wet(tx, ty)) wet[c] = true;
                        if (map.Support(tx, ty)) floor[c] = true;
                        if (map.Blocks(tx, ty)) { int t = map.Dig(tx, ty, rq.Pick, rq.DigTime); d += t < 0 ? 300f : t; }
                    }
                    dig[c] = d; cost[c] = float.MaxValue;
                }
            var open = new PriorityQueue<int, float>();
            void Seed(int c, float v) { if (v < cost[c]) { cost[c] = v; open.Enqueue(c, v); } }
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float e = rq.Goal.Estimate(new Spot(x0 + i * 2, y0 + j * 2 + 1));
                    bool edge = i == 0 || j == 0 || i == W - 1 || j == H - 1;
                    if (edge || e < 40f) Seed(j * W + i, e);
                }
            // Backwards from the goal: v is what it costs to get there from cell b, a is a cell one could have come from.
            while (open.TryDequeue(out int b, out float v))
            {
                if (v > cost[b]) continue;
                int i = b % W, j = b / W;
                float into = dig[b] + (bad[b] ? 700f : 0f), wade = wet[b] ? 2.4f : 1f, head = j > 0 ? dig[b - W] * 0.5f : 0f;
                bool stand = j + 1 < H && floor[b + W];
                if (j > 0) Seed2(b - W, v + into + 5f * wade);                                    // fell or dug down into it
                if (j + 1 < H) Seed2(b + W, v + into + 68f * wade);                               // built up into it
                for (int s = -1; s <= 1; s += 2)
                {
                    if (i + s < 0 || i + s >= W) continue;
                    Seed2(b + s, v + into + head + (stand ? 10.8f : 22f) * wade);                 // walked, jumped or bridged
                    if (j + 1 < H && stand) Seed2(b + s + W, v + into + head + 18f * wade);       // up a slope
                }
            }
            Spent += clock.Elapsed.TotalMilliseconds; Built++;
            void Seed2(int c, float v) { if (v < cost[c]) { cost[c] = v; open.Enqueue(c, v); } }
        }

        /// <summary>Below zero: outside the part that was looked at.</summary>
        public float At(Spot s)
        {
            int i = (s.X - x0) >> 1, j = (s.Y - 1 - y0) >> 1;
            if (i < 0 || j < 0 || i >= W || j >= H) return -1f;
            float v = cost[j * W + i];
            return v == float.MaxValue ? -1f : v;
        }
    }
}
