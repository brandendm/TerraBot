using Microsoft.Xna.Framework;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// Running out of air: straight up. Dig whatever is overhead, jump, put a block underfoot, again.
    /// Water doesn't climb, so a hole dug into the ceiling of a flooded cave is full of air.
    /// </summary>
    public class Surface
    {
        const int Highest = 24;
        int blind;
        bool active; int column, ticks, quiet, lowest; uint again;
        public string Doing => "going straight up for air";
        public void Reset() => active = false;

        /// <summary>Rows between the head and the first air or dry rock right above. -1 when it's too far, or something bad is up there.</summary>
        static int Rise(int x, int feet, int pick)
        {
            for (int k = 0; k < Highest; k++)
            {
                int y = feet - 2 - k; bool wet = false;
                for (int c = x; c <= x + 1; c++)
                {
                    if (!Grid.InBounds(c, y) || Grid.BadLiquid(c, y) || Grid.BadLiquid(c, y - 1)) return -1;
                    if (Grid.Blocks(c, y) && Grid.DigTicks(c, y, pick, 15) < 0) return -1;
                    wet |= Grid.Damp(c, y);
                }
                if (!wet) return k;
            }
            return -1;
        }

        public bool Tick(Player p, in MoveStats stats, ref Inputs io, Runner legs = null)
        {
            Spot here = Runner.Where(p);
            int pick = Pack.BestPick(p);
            bool under = Grid.HeadUnder(p);
            if (!active)
            {
                if (!under || p.breath > p.breathMax * 0.55f || pick < 0 || p.lavaWet || Main.GameUpdateCount < again || Pack.FillerSlot(p) < 0) return false;
                int best = -1, cost = 999;
                for (int k = -2; k <= 2; k++)
                {
                    if (k != 0 && (Grid.Blocks(here.X + k, here.Y) || Grid.Blocks(here.X + k + 1, here.Y) || Grid.Blocks(here.X + k, here.Y - 1) || Grid.Blocks(here.X + k + 1, here.Y - 1))) continue;
                    int r = Rise(here.X + k, here.Y, p.inventory[pick].pick);
                    if (r >= 0 && r + System.Math.Abs(k) < cost) { cost = r + System.Math.Abs(k); best = here.X + k; }
                }
                // Swimming on is quicker as long as the path comes out before the air is gone. Building up takes about forty ticks a row.
                if (best >= 0 && Tune.Breath > 0f && legs != null)
                {
                    int dry = legs.DryIn(), left = Runner.AirLeft(p); bool hurry = left < cost * 60 + 300;
                    // Between two paths for a moment: no reason to panic with air to spare.
                    blind = dry > 9999 ? blind + 1 : 0; if (Tune.Dive > 0f && legs.Through(p, dry)) return false;
                    if (dry * 1.3f + 100f < left && (Tune.Dive > 0f || dry < cost * 60 + 240) || !hurry && blind < 90) return false;
                }
                if (best < 0) { again = Main.GameUpdateCount + 60; return false; }
                active = true; column = best; ticks = quiet = 0; lowest = here.Y;
                BotLog.Write($"out of breath at {here}, going straight up, {cost} to go", true);
            }
            if (here.Y < lowest) { lowest = here.Y; quiet = 0; }
            bool breathing = !under && p.velocity.Y == 0f;
            if (breathing) quiet = 0;
            if (breathing && p.breath >= p.breathMax * 0.95f) { active = false; BotLog.Write("got its breath back", true); return false; }
            if (++ticks > 60 * 60 || ++quiet > 60 * 7 || p.lavaWet) { active = false; again = Main.GameUpdateCount + 180; return false; }

            io = new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(column), stats.Slow) };
            if (breathing) return true;
            // Overhead first.
            if (p.velocity.Y == 0f)   // in the air it would let go of the block it is about to place
            for (int y = here.Y - 2; y >= here.Y - 4; y--)
                for (int x = column; x <= column + 1; x++)
                    if (Grid.Blocks(x, y))
                    {
                        if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; }
                        return true;
                    }
            // Then up, with a block underfoot.
            int filler = Pack.FillerSlot(p);
            if (filler < 0) { io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return true; }
            bool ready = Pack.Hold(p, filler);
            io.Jump = p.velocity.Y == 0f ? p.releaseJump && ready : p.jump > 0;
            int below = (int)System.Math.Ceiling((p.position.Y + p.height) / 16f - 0.01f);   // the first row entirely under its feet
            if (p.velocity.Y != 0f && ready)
                for (int x = column; x <= column + 1; x++)
                    if (!Grid.Blocks(x, below) && (Grid.Blocks(x, below + 1) || Grid.Blocks(x - 1, below) || Grid.Blocks(x + 1, below)) && p.position.Y + p.height <= below * 16)
                    { io.Aim = new Vector2(x * 16 + 8, below * 16 + 8); io.Use = true; break; }
            return true;
        }
    }
}
