using System;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core.Bosses
{
    /// <summary>
    /// Is it ready for this boss? Seconds it needs to kill it against seconds it stays alive, from what it wears and carries. The idea is from AutoTerraMod's readiness check, the numbers are ours to correct:
    /// every fight writes what it expected and what came of it.
    /// </summary>
    public static class Readiness
    {
        /// <summary>Of a hundred arrows that many hit; so many hits a second it takes.</summary>
        public static float Hits = 0.6f, Taken = 0.35f;
        public static (float Kill, float Live) Of(Player p, int life, int defense, int damage)
        {
            int slot = Pack.BowSlot(p); if (slot < 0) return (9999f, 0f); Item bow = p.inventory[slot]; int shots = 0, best = 0;
            for (int i = 0; i < 58; i++) if (p.inventory[i].ammo == bow.useAmmo) { shots += p.inventory[i].stack; best = Math.Max(best, p.inventory[i].damage); }
            float hit = Math.Max(1f, (p.GetWeaponDamage(bow) + best) * (1f + p.GetWeaponCrit(bow) / 100f) - defense * 0.5f), rate = 60f / Math.Max(1, bow.useAnimation), kill = life / (hit * rate * Hits);
            if (shots < kill * rate) kill = 9999f;
            int heal = 0, sips = 1 + (int)(Math.Min(kill, 300f) / 60f); for (int i = 0; i < 58 && sips > 0; i++) if (p.inventory[i].potion && p.inventory[i].healLife > 0) { int n = Math.Min(sips, p.inventory[i].stack); heal += n * p.inventory[i].healLife; sips -= n; }
            return (kill, (p.statLifeMax2 + heal) / (Math.Max(1f, damage - p.statDefense * 0.5f) * Taken));
        }
        public static string Say(Player p, int life, int defense, int damage) { var (k, l) = Of(p, life, defense, damage); return $"needs {k:0}s, lives {l:0}s, ready {(k >= 9999f ? 0f : l / k):0.00}"; }
    }
}
