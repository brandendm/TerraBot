using System;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Never without arrows in hardmode: at home it cuts wood for a thousand, and from the caves it goes home for them when they run out.</summary>
    public class Quiver
    {
        int next, now, warp;
        static int Arrows(Player p) => Pack.Count(p, i => i.ammo == AmmoID.Arrow);
        /// <summary>True while it sees to that itself.</summary>
        public bool Tick(Player p, Spot here, Runner legs, ref Inputs io, ref string doing)
        {
            now++; if (Tune.Fletch <= 0f || p.dead) return false; var bot = p.GetModPlayer<BotPlayer>(); int n = Arrows(p);
            if (now > next && here.Y < Main.worldSurface + 5 && here.Y < Grid.SurfaceY(here.X) + 12 && n < Tune.Fletch * 0.4f && (Main.dayTime || n < 60) && bot.Gear == null)
            {
                int wood = (int)((Tune.Fletch - n) / 25f) + 12; next = now + 60 * 150; BotLog.Write($"only {n} arrows: wood for more, {Gear.Wood(p)} of {wood}", true);
                bot.Gear = Gear.ForQuiver(wood); legs.Forget(); return true;
            }
            if (warp > 0 || n < 25 && now > next && here.Y > Main.worldSurface + 40 && p.velocity.Y == 0f && Walk.Mirror(p) >= 0)
            {
                if (warp == 0) BotLog.Write($"{n} arrows left, home for more", true); if (++warp > 60 * 6 || here.Y < Main.worldSurface + 5) { warp = 0; next = here.Y < Main.worldSurface + 5 ? 0 : now + 60 * 60; legs.Forget(); return false; }
                doing = "home for arrows"; legs.Forget(); int m = Walk.Mirror(p); if (m >= 0 && Pack.Hold(p, m)) io.Use = p.itemAnimation == 0 && p.releaseUseItem; return true;
            }
            return false;
        }
    }
}
