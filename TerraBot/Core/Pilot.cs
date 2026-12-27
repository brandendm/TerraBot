using System;
using System.Collections.Generic;
using System.Numerics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// Steers through a fight: left, right or stay, with or without a jump, looked at again every three ticks. Nobody wrote down how; the network
    /// found out by itself in millions of fights in a small copy of the game (mini/ in the repository). It sees what is on the screen, in the same numbers as there.
    /// </summary>
    internal static class Pilot
    {
        const int Slots = 8, GX = 10, GY = 7, Self = 16, Per = 14, Inputs = Self + Slots * Per + (2 * GX + 1) * (2 * GY + 1) * 2;
        static float[][] w, b, layer; static int loaded = -1; internal static float[] Seen => see; static readonly float[] see = new float[Inputs];
        static readonly List<(float d, float x, float y, float vx, float vy, int w, int h, float dmg, int slot)> near = new();

        public static bool Ready { get { if (loaded != (int)Tune.PilotGen) Load(); return w != null; } }

        static void Load()
        {
            loaded = (int)Tune.PilotGen; w = null;
            try
            {
                Mod mod = ModLoader.GetMod("TerraBot"); string file = loaded > 0 ? $"pilot{loaded}.bin" : "pilot.bin"; byte[] raw = mod.FileExists(file) ? mod.GetFileBytes(file) : null; if (raw == null) return;
                using var r = new System.IO.BinaryReader(new System.IO.MemoryStream(raw)); int n = r.ReadInt32(); var size = new int[n + 1]; for (int i = 0; i <= n; i++) size[i] = r.ReadInt32();
                if (size[0] != Inputs) { BotLog.Write($"the pilot expects {size[0]} inputs, there are {Inputs}"); return; }
                var ww = new float[n][]; b = new float[n][]; layer = new float[n][];
                for (int l = 0; l < n; l++)
                {
                    ww[l] = new float[size[l] * size[l + 1]]; b[l] = new float[size[l + 1]]; layer[l] = new float[size[l + 1]];
                    for (int i = 0; i < ww[l].Length; i++) ww[l][i] = r.ReadSingle(); for (int i = 0; i < b[l].Length; i++) b[l][i] = r.ReadSingle();
                }
                w = ww;
            }
            catch (Exception e) { BotLog.Write("no pilot: " + e.Message); }
        }

        /// <summary>Which of the kinds it has practised against, or -1.</summary>
        static int Kind(NPC n) => n.type switch
        {
            NPCID.BlueSlime => 0, NPCID.MotherSlime => 1, NPCID.LavaSlime => 2, NPCID.Hellbat => 3, NPCID.Demon or NPCID.VoodooDemon => 4, NPCID.FireImp => 5, NPCID.BurningSphere => 6, _ => -1
        };

        /// <summary>Is there something to steer around that it knows, and nothing close by that it doesn't?</summary>
        public static bool Knows(Player p, float within)
        {
            near.Clear(); bool close = false; float cx = p.position.X + 10, cy = p.position.Y + 21;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.CountsAsACritter || n.townNPC) continue;
                float d = Math.Abs(n.position.X + n.width / 2 - cx) + Math.Abs(n.position.Y + n.height / 2 - cy); if (d >= 1100f) continue;
                int k = Kind(n); if (k < 0) { if (d < within * 1.3f || n.boss) return false; continue; }
                close |= d < within; near.Add((d, n.position.X + n.width / 2 - cx, n.position.Y + n.height / 2 - cy, n.velocity.X, n.velocity.Y, n.width, n.height, n.damage, k));
            }
            foreach (Projectile q in Main.ActiveProjectiles)
            {
                if (!q.hostile || q.damage <= 0) continue; float d = Math.Abs(q.position.X + q.width / 2 - cx) + Math.Abs(q.position.Y + q.height / 2 - cy); if (d >= 1100f) continue;
                if (q.type != ProjectileID.DemonSickle) { if (d < within) return false; continue; }
                close |= d < within; near.Add((d, q.position.X + q.width / 2 - cx, q.position.Y + q.height / 2 - cy, q.velocity.X, q.velocity.Y, q.width, q.height, q.damage * 2, 7));
            }
            return close;
        }

        /// <summary>After Knows: where to, and whether to jump. heading is the way the trip goes, 0 for none.</summary>
        public static (int dir, bool jump) Steer(Player p, in MoveStats s, int heading)
        {
            float[] o = see; Array.Clear(o); int k = 0; void Put(float v) => o[k++] = v;
            Put(p.velocity.X / 6f); Put(p.velocity.Y / 10f); Put(p.velocity.Y == 0f ? 1 : 0); Put(p.jump / 15f); Put(p.releaseJump ? 1 : 0); Put(p.wet ? 1 : 0); Put(p.HasBuff(BuffID.OnFire) ? 1 : 0); Put(p.HasBuff(BuffID.Burning) ? 1 : 0);
            Put(p.statLife / (float)p.statLifeMax2); Put(p.statLife / 200f); Put((int)p.statDefense / 30f); Put(p.immune ? Math.Min(p.immuneTime, 40) / 40f : 0f); Put(heading); Put(s.MaxRun / 6f); Put(s.AccRun / 6f); Put(Player.jumpSpeed / 10f);
            near.Sort((a, c) => a.d.CompareTo(c.d));
            for (int i = 0; i < Slots && i < near.Count; i++)
            {
                var n = near[i]; int q = Self + i * Per; o[q + n.slot] = 1f; o[q + 8] = n.x / 300f; o[q + 9] = n.y / 300f; o[q + 10] = n.vx / 8f; o[q + 11] = n.vy / 8f;
                o[q + 12] = Math.Min(2f, (n.dmg - (int)p.statDefense * 0.5f) / Math.Max(1, p.statLife)); o[q + 13] = (n.w + n.h) / 60f;
            }
            k = Self + Slots * Per; int tx = (int)((p.position.X + 10) / 16f), ty = (int)((p.position.Y + 21) / 16f);
            for (int y = ty - GY; y <= ty + GY; y++) for (int x = tx - GX; x <= tx + GX; x++)
            {
                if (!Grid.InBounds(x, y)) { Put(1); Put(0); continue; }
                Tile t = Main.tile[x, y]; float solid = 0f; bool there = t.HasTile && !t.IsActuated;
                if (there) solid = Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType] ? 1f : Main.tileSolidTop[t.TileType] && (Main.tileSolid[t.TileType] || t.TileFrameY == 0) ? 0.5f : 0f;
                Put(solid); Put(t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava || there && TileID.Sets.TouchDamageHot[t.TileType] ? 1f : t.LiquidAmount > 0 ? 0.3f : 0f);
            }
            float[] from = o;
            for (int l = 0; l < w.Length; l++)
            {
                float[] to = layer[l], ww = w[l]; int n = from.Length, at = 0, step = Vector<float>.Count;
                for (int j = 0; j < to.Length; j++)
                {
                    var sum = Vector<float>.Zero; int i = 0; for (; i + step <= n; i += step) sum += new Vector<float>(from, i) * new Vector<float>(ww, at + i);
                    float v = b[l][j] + Vector.Dot(sum, Vector<float>.One); for (; i < n; i++) v += from[i] * ww[at + i];
                    at += n; to[j] = l < w.Length - 1 ? Math.Max(0f, v) : v;
                }
                from = to;
            }
            int best = 0; for (int i = 1; i < 6; i++) if (from[i] > from[best]) best = i;
            return (best % 3 - 1, best >= 3);
        }
    }
}
