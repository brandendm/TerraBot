using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// Night on the surface, hurt, and things closing in: straight down a few blocks, a lid on top, heal there.
    /// Much quicker than walls, because the ground is the walls.
    /// </summary>
    public class Burrow
    {
        const int Depth = 5;
        bool active; int ticks; Spot from; uint again;
        public string Doing => "digging in for the night";
        public void Reset() => active = false;

        public bool Tick(Player p, Fighter f, Shelter shelter, in MoveStats stats, ref Inputs io)
        {
            Spot here = Runner.Where(p);
            int pick = Pack.BestPick(p);
            if (!active)
            {
                if (Main.dayTime || shelter.Active || pick < 0 || p.velocity.Y != 0f || p.wet || Main.GameUpdateCount < again
                    || here.Y > Main.worldSurface || p.statLife > p.statLifeMax2 * (Main.bloodMoon ? 0.8f : 0.7f) || Pack.FillerCount(p) < 6) return false;
                for (int x = here.X; x <= here.X + 1; x++)
                    for (int y = here.Y + 1; y <= here.Y + Depth + 1; y++)
                    {
                        bool bad = !Grid.Solid(x, y) || y <= here.Y + Depth && Grid.DigTicks(x, y, p.inventory[pick].pick, 15) < 0;
                        for (int k = -1; k <= 1; k++) bad |= Grid.Wet(x + k, y) || Grid.BadLiquid(x + k, y);
                        if (bad) { again = Main.GameUpdateCount + 45; return false; }
                    }
                active = true; ticks = 0; from = here;
                BotLog.Write($"night, {p.statLife} hp and {f.Crowd} around: digging in", true);
            }
            if (++ticks > 60 * 12 || here.X != from.X && here.Y > from.Y || Math.Abs(here.X - from.X) > 3 || p.wet) { active = false; again = Main.GameUpdateCount + 300; return false; }
            io = new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(from.X), stats.Slow) };
            if (here.Y >= from.Y + Depth && p.velocity.Y == 0f) { active = false; shelter.Force(p); return true; }
            for (int x = from.X; x <= from.X + 1; x++)
                for (int y = here.Y + 1; y <= Math.Min(here.Y + 2, from.Y + Depth); y++)
                {
                    if (!Grid.Blocks(x, y)) continue;
                    if (Pack.Hold(p, pick)) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; }
                    return true;
                }
            return true;
        }
    }
}
