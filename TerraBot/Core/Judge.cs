using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// The look-ahead stops somewhere. This says how good a place that is to have ended up in: how much it is going to hurt from there.
    /// A small network, taught by playing recorded fights over and over and seeing what came of them. It only knows what is on the screen.
    /// </summary>
    internal static class Judge
    {
        public const int Foes = 6, PerFoe = 10, Self = 22, Inputs = Self + Foes * PerFoe;
        static float[][] w, b; static int[] size; static float[][] layer; static bool tried;
        static readonly float[] input = new float[Inputs];
        static readonly (float d, int i)[] order = new (float, int)[64];

        public static bool Ready { get { if (!tried) Load(); return w != null; } }

        static void Load()
        {
            tried = true;
            try
            {
                Mod mod = ModLoader.GetMod("TerraBot");
                string file = Tune.Gen > 1f ? $"judge{Tune.Gen:0}.bin" : "judge.bin"; byte[] raw = mod.FileExists(file) ? mod.GetFileBytes(file) : null;
                if (raw == null) return;
                using var r = new System.IO.BinaryReader(new System.IO.MemoryStream(raw));
                int layers = r.ReadInt32(); size = new int[layers + 1]; for (int i = 0; i <= layers; i++) size[i] = r.ReadInt32();
                if (size[0] != Inputs) { BotLog.Write($"the judge expects {size[0]} inputs, there are {Inputs}"); return; }
                var ww = new float[layers][]; b = new float[layers][]; layer = new float[layers][];
                for (int l = 0; l < layers; l++)
                {
                    ww[l] = new float[size[l] * size[l + 1]]; b[l] = new float[size[l + 1]]; layer[l] = new float[size[l + 1]];
                    for (int i = 0; i < ww[l].Length; i++) ww[l][i] = r.ReadSingle();
                    for (int i = 0; i < b[l].Length; i++) b[l][i] = r.ReadSingle();
                }
                w = ww;
            }
            catch (Exception e) { BotLog.Write("no judge: " + e.Message); }
        }

        /// <summary>Hurt to come, in hundreds of life, with dying on top.</summary>
        public static float Of(Player p, in Ghost g, List<Fighter.Threat> foes, float lost)
        {
            See(p, g, foes, lost, input);
            float[] from = input;
            for (int l = 0; l < w.Length; l++)
            {
                float[] to = layer[l], ww = w[l]; int n = from.Length, k = 0;
                for (int o = 0; o < to.Length; o++)
                {
                    var s = System.Numerics.Vector<float>.Zero; int i = 0, step = System.Numerics.Vector<float>.Count;
                    for (; i + step <= n; i += step) s += new System.Numerics.Vector<float>(from, i) * new System.Numerics.Vector<float>(ww, k + i);
                    float v = b[l][o] + System.Numerics.Vector.Dot(s, System.Numerics.Vector<float>.One);
                    for (; i < n; i++) v += from[i] * ww[k + i];
                    k += n; to[o] = l < w.Length - 1 ? Math.Max(0f, v) : v;
                }
                from = to;
            }
            return Math.Clamp(from[0], 0f, 4f);
        }

        /// <summary>What it gets to see: itself, the room around it, and the nearest things that hurt.</summary>
        public static void See(Player p, in Ghost g, List<Fighter.Threat> foes, float lost, float[] x)
        {
            Array.Clear(x, 0, x.Length);
            Vector2 c = g.Pos + new Vector2(Ghost.W, Ghost.H) * 0.5f; int cx = (int)(c.X / 16f), cy = (int)(c.Y / 16f), feet = (int)((g.Pos.Y + Ghost.H + 1f) / 16f);
            float life = Math.Max(1f, p.statLife - lost);
            x[0] = life / 200f; x[1] = life / Math.Max(1, p.statLifeMax2); x[2] = p.statDefense / 25f; x[3] = g.Vel.X / 5f; x[4] = g.Vel.Y / 10f; x[5] = g.Vel.Y == 0f ? 1f : 0f;
            x[6] = Grid.Wet(cx, cy) ? 1f : 0f; x[7] = p.potionDelay == 0 ? 1f : 0f; x[8] = Math.Min(foes.Count, 12) / 6f;
            for (int k = 0; k < 8; k++)
            {
                int dx = k is 0 or 1 or 7 ? 1 : k is 3 or 4 or 5 ? -1 : 0, dy = k is 1 or 2 or 3 ? 1 : k is 5 or 6 or 7 ? -1 : 0, n = 0;
                while (n < 12 && Grid.InBounds(cx + dx * (n + 1), cy + dy * (n + 1)) && !Grid.Solid(cx + dx * (n + 1), cy + dy * (n + 1))) n++;
                x[9 + k] = n / 12f;
            }
            int f = 0; while (f < 20 && Grid.InBounds(cx, feet + f) && !Grid.Support(cx, feet + f) && !Grid.BadLiquid(cx, feet + f)) f++;
            x[17] = f / 20f; x[18] = Grid.InBounds(cx, feet + f) && Grid.BadLiquid(cx, feet + f) ? 1f : 0f; x[19] = Grid.InBounds(cx, feet + f) && Grid.Hurts(cx, feet + f) ? 1f : 0f;
            x[20] = p.immuneTime > 0 && p.immune ? p.immuneTime / 40f : 0f; x[21] = Grid.InBounds(cx, cy) && Main.tile[cx, cy].HasTile && Main.tile[cx, cy].TileType == TileID.Cobweb ? 1f : 0f;
            int m = 0;
            for (int i = 0; i < foes.Count && m < order.Length; i++) order[m++] = (Vector2.DistanceSquared(foes[i].Pos + new Vector2(foes[i].W, foes[i].H) * 0.5f, c), i);
            for (int s = 0; s < Foes && s < m; s++)
            {
                int best = s; for (int i = s + 1; i < m; i++) if (order[i].d < order[best].d) best = i;
                (order[s], order[best]) = (order[best], order[s]);
                Fighter.Threat e = foes[order[s].i]; Vector2 d = e.Pos + new Vector2(e.W, e.H) * 0.5f - c; int o = Self + s * PerFoe;
                x[o] = 1f; x[o + 1] = Math.Clamp(d.X / 200f, -3f, 3f); x[o + 2] = Math.Clamp(d.Y / 200f, -3f, 3f); x[o + 3] = Math.Clamp(e.Vel.X / 6f, -3f, 3f); x[o + 4] = Math.Clamp(e.Vel.Y / 6f, -3f, 3f);
                x[o + 5] = e.Damage / 50f; x[o + 6] = e.Shot ? 1f : 0f; x[o + 7] = e.Ghostly ? 1f : 0f; x[o + 8] = Math.Min(3f, d.Length() / 200f); x[o + 9] = e.Way is Fighter.Way.Worm or Fighter.Way.Segment ? 1f : e.Way is Fighter.Way.Bat ? 0.5f : 0f;
            }
        }
    }
}
