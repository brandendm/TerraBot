using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core.Bosses
{
    /// <summary>The Twins played by the network: it moves the feet, twenty times a second, from the same numbers it knew in practice (look() in brain/twins.c). The bow shoots by itself, as there.</summary>
    public sealed class NetFight : IRaw
    {
        public Runner Legs { get; } = new(); public bool Finished { get; private set; } public string Doing { get; private set; } = "getting ready"; public bool AllowShelter => false;
        /// <summary>Only the feet: somebody else shoots.</summary>
        public bool Mute;
        readonly Net net; readonly float mid, floor, half; readonly int floors; readonly float gap; readonly float[] see = new float[92]; int tick, act = 1; bool was;
        public NetFight(Net net, int center, int row, int half, int floors, int gap) { this.net = net; mid = center * 16f + 8f; floor = row * 16f; this.half = half * 16f; this.floors = floors; this.gap = gap * 16f; }

        static NPC Find(int type) { foreach (NPC n in Main.ActiveNPCs) if (n.type == type) return n; return null; }
        readonly float[] best = new float[7]; readonly int[] who = new int[7];

        void Look(Player p)
        {
            Array.Clear(see); int n = 0; float x = p.Center.X - mid, up = Math.Max(0f, floor - p.Bottom.Y); Item bow = p.inventory[Math.Max(0, Pack.BowSlot(p))]; int burn = 0; for (int i = 0; i < Player.MaxBuffs; i++) if (p.buffType[i] == BuffID.CursedInferno) burn = p.buffTime[i];
            see[n++] = (float)p.statLife / p.statLifeMax2; see[n++] = p.statLifeMax2 / 400f; see[n++] = (int)p.statDefense / 40f; see[n++] = (p.GetWeaponDamage(bow) + 13f) / Math.Max(1, bow.useTime) / 5f; see[n++] = p.velocity.X / 6f; see[n++] = p.velocity.Y / 8f; see[n++] = p.velocity.Y == 0f ? 1f : 0f; see[n++] = p.jump / 15f;
            see[n++] = p.wingTime / 100f; see[n++] = (p.wingsLogic > 0 ? p.wingTimeMax : 0) / 100f; see[n++] = (p.immune ? Math.Min(40, p.immuneTime) : 0) / 40f; see[n++] = Math.Min(180, burn) / 120f; see[n++] = p.potionDelay / 3600f;
            see[n++] = x / 1000f; see[n++] = (half - x) / 1000f; see[n++] = (half + x) / 1000f; see[n++] = up / 500f; see[n++] = floors / 4f; see[n++] = up % gap / gap; see[n++] = gap / 160f; see[n++] = was ? 1f : 0f;
            foreach (int type in new[] { NPCID.Spazmatism, NPCID.Retinazer })
            {
                if (Find(type) is NPC e) { Vector2 d = e.Center - p.Center; float far = d.Length() + 1e-6f; see[n] = 1f; see[n + 1] = d.X / 500f; see[n + 2] = d.Y / 500f; see[n + 3] = e.velocity.X / 10f; see[n + 4] = e.velocity.Y / 10f; see[n + 5] = (float)e.life / e.lifeMax; see[n + 6] = e.ai[0] is >= 1f and < 3f ? 1f : 0f; see[n + 7] = e.ai[0] >= 3f ? 1f : 0f; see[n + 8] = e.ai[1] == 0f ? 1f : 0f; see[n + 9] = e.ai[1] == 2f ? 1f : 0f; see[n + 10] = e.ai[2] / (e.ai[1] == 2f ? 60f : 500f); see[n + 11] = e.ai[3] / (e.ai[1] == 0f ? 60f : 10f); see[n + 12] = d.X / far; see[n + 13] = d.Y / far; see[n + 14] = 100f / (far + 50f); }
                n += 15;
            }
            // The seven shots that come closest soonest.
            int m = 0; foreach (Projectile s in Main.ActiveProjectiles)
            {
                if (!s.hostile || s.damage <= 0) continue; Vector2 d = s.Center - p.Center, v = Speed(s) - p.velocity; float t = -Vector2.Dot(d, v) / (v.LengthSquared() + 0.01f); if (t < -4f) continue; float z = t + (d + v * t).Length() * 0.3f; int k = m < 7 ? m++ : 7; if (k == 7) { if (z >= best[6]) continue; k = 6; }
                while (k > 0 && best[k - 1] > z) { best[k] = best[k - 1]; who[k] = who[k - 1]; k--; } best[k] = z; who[k] = s.whoAmI;
            }
            for (int k = 0; k < m; k++) { Projectile s = Main.projectile[who[k]]; Vector2 v = Speed(s); see[n++] = (s.Center.X - p.Center.X) / 300f; see[n++] = (s.Center.Y - p.Center.Y) / 300f; see[n++] = v.X / 15f; see[n++] = v.Y / 15f; see[n++] = Laser(s) ? 0.5f : 1f; }
        }
        static bool Laser(Projectile s) => s.type is ProjectileID.EyeLaser or ProjectileID.DeathLaser;
        static Vector2 Speed(Projectile s) => Laser(s) ? s.velocity * (1 + s.extraUpdates) : s.velocity;

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Doing = "the network plays: " + net.Name; if (p.dead) return default; if (tick++ % 3 == 0) { Look(p); act = net.Choose(see); }
            int k = act / 3; var io = new Inputs { Dir = act % 3 - 1, Jump = k == 1, Down = k == 2 }; was = io.Jump; float x = p.Center.X - mid;
            // In practice there is a wall at each end.
            if (x > half - 16f && io.Dir > 0 || x < -half + 16f && io.Dir < 0) io.Dir = 0; if (x > half) io.Dir = -1; if (x < -half) io.Dir = 1;
            if (p.statLife < p.statLifeMax2 * 0.45f && p.potionDelay == 0) io.Heal = true;
            if (Mute) return io; NPC foe = Find(NPCID.Spazmatism) ?? Find(NPCID.Retinazer); if (foe != null) MechFight.Shoot(p, foe, ref io); return io;
        }
    }
}
