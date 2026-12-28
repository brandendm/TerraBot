using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// A Bone Serpent has twenty parts, every part takes up room for one monster, and there is only room for ten: as long as it lives nothing new turns up.
    /// An arrow hurts it once, a grenade once for every part it catches, and they all share the same life. Grenades leave the bridge alone.
    /// </summary>
    public static class Grenadier
    {
        const float Speed = 5.5f, Reach = 62f; static readonly List<Fighter.Threat> body = new(); static readonly List<int> ahead = new(); static uint next; public static int Thrown;
        public static int Slot(Player p) => Pack.Slot(p, i => i.type == ItemID.Grenade);
        static bool Long(NPC n) => n.type is NPCID.BoneSerpentHead or NPCID.BoneSerpentBody or NPCID.BoneSerpentTail;

        /// <summary>The place to throw at right now, if that catches enough of it.</summary>
        public static bool Throw(Player p, ref Inputs io)
        {
            int slot = Slot(p); if (Tune.Grenades <= 0f || slot < 0 || p.itemAnimation > 0 || Main.GameUpdateCount < next || p.dead) return false;
            body.Clear(); ahead.Clear(); foreach (NPC n in Main.ActiveNPCs) if (Long(n) && Vector2.Distance(n.Center, p.Center) < 900f) body.Add(Fighter.Of(n));
            if (body.Count < 4 || p.statLife < 110) return false;   // its own grenade hurts it as well
            foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0 && !Long(n) && Vector2.Distance(n.Center, p.Center) < 120f) return false;   // and goes off on whatever is in the way
            next = Main.GameUpdateCount + 3;
            foreach (var e in body) ahead.Add(e.Way == Fighter.Way.Segment ? body.FindIndex(q => q.Who == e.Ahead) : -1);
            // Where every part will be, tick by tick.
            const int T = 52, A = 40; int N = body.Count; Span<Vector2> at = stackalloc Vector2[N]; var from = p.Center; Span<Vector2> g = stackalloc Vector2[A], v = stackalloc Vector2[A]; Span<int> caught = stackalloc int[A], when = stackalloc int[A]; Span<bool> gone = stackalloc bool[A];
            for (int k = 0; k < A; k++) { float a = MathHelper.TwoPi * k / A; g[k] = from; v[k] = new Vector2(MathF.Cos(a), MathF.Sin(a)) * Speed; caught[k] = when[k] = 0; gone[k] = false; }
            var me = p.Center + p.velocity * 6f;
            for (int t = 1; t <= T; t++)
            {
                for (int i = 0; i < N; i++)
                {
                    var e = body[i]; Vector2? lead = ahead[i] < 0 ? null : body[ahead[i]].Pos + new Vector2(body[ahead[i]].W, body[ahead[i]].H) * 0.5f;
                    Fighter.Advance(ref e, me, p.Bottom.Y, lead); body[i] = e; at[i] = e.Pos + new Vector2(e.W, e.H) * 0.5f;
                }
                if (t < 3) continue;   // the arm takes a moment
                for (int k = 0; k < A; k++)
                {
                    if (gone[k]) continue; if (t - 2 > 10) v[k].Y += 0.2f; g[k] += v[k]; if (Grid.Solid((int)(g[k].X / 16f), (int)(g[k].Y / 16f))) { gone[k] = true; continue; }
                    int hit = 0; bool touch = false; for (int i = 0; i < N; i++) { float dx = Math.Abs(at[i].X - g[k].X), dy = Math.Abs(at[i].Y - g[k].Y); if (dx < Reach + 8 && dy < Reach + 8) hit++; if (dx < 7 + body[i].W / 2 && dy < 7 + body[i].H / 2) touch = true; }
                    if (!touch) continue; gone[k] = true; when[k] = t;
                    var where = p.Center + p.velocity * Math.Min(t, 20); if (Math.Abs(where.X - g[k].X) < 86f && Math.Abs(where.Y - g[k].Y) < 98f) continue;   // not on its own feet
                    caught[k] = hit;
                }
            }
            int best = -1; for (int k = 0; k < A; k++) if (caught[k] >= (int)Tune.Grenades && (best < 0 || caught[k] > caught[best] || caught[k] == caught[best] && when[k] < when[best])) best = k;
            if (best < 0 || !Pack.Hold(p, slot)) return false;
            float b = MathHelper.TwoPi * best / A; io.Aim = p.Center + new Vector2(MathF.Cos(b), MathF.Sin(b)) * 200f; io.Use = true; next = Main.GameUpdateCount + 20; Thrown++;
            BotLog.Write($"grenade at the Bone Serpent, {caught[best]} parts in reach"); return true;
        }
    }
}
