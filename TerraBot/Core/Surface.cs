using System;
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
        bool bob; int bobs, lost; uint bobRest;
        /// <summary>Nothing overhead, and air no more than four rows above the head.</summary>
        static bool Close(Spot h) { for (int k = 0; k <= 4; k++) { int y = h.Y - 2 - k; if (Grid.Blocks(h.X, y) || Grid.Blocks(h.X + 1, y)) return false; if (Main.tile[h.X, y].LiquidAmount < 60 && Main.tile[h.X + 1, y].LiquidAmount < 60) return true; } return false; }
        /// <summary>Where the head was dry last, and when.</summary>
        static Vector2 dry; static uint dryAt, asked; static bool can;
        /// <summary>Ticks it takes by the hook from here to the last air, give or take; 0: no hook, or that air is too far away.</summary>
        public static int ByHook(Player p)
        {
            if (Tune.Yoyo <= 0f || Tune.Line <= 0f || dry == default || Main.GameUpdateCount - dryAt > 2400) return 0; float range = Zip.Reach(p.miscEquips[4]), pull = Zip.Speed(p.miscEquips[4]); if (range <= 0f) return 0;
            float up = p.position.Y - dry.Y, side = Math.Abs(p.position.X - dry.X); if (up < -48f || up > 1100f || side > 110f) return 0; if (Main.GameUpdateCount - asked > 20) { asked = Main.GameUpdateCount; can = p.GetModPlayer<BotPlayer>().Line.Can(p); } if (!can && !p.GetModPlayer<BotPlayer>().Line.Climbing) return 0; float far = Math.Max(0f, up) + side; return (int)(far / (pull * .7f) + (1 + far / (range * .8f)) * 45f);
        }
        static bool Shut(int x, int y) => Grid.Blocks(x, y) || Grid.Blocks(x + 1, y) || Grid.Blocks(x, y - 1) || Grid.Blocks(x + 1, y - 1);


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
            if (!under) { dry = p.position; dryAt = Main.GameUpdateCount; } int hook = under ? ByHook(p) : 0; if (hook > 0 && !p.lavaWet) { var line = p.GetModPlayer<BotPlayer>().Line; if (Runner.AirLeft(p) > hook * 1.3f + 200) { if (!active) return false; } else if (line.Air(p, ref io)) { active = false; return true; } else if (line.Climbing) return false; }
            // Under its own lid: the air is a jump away.
            if (Tune.Plug > 0f)
            {
                if (bob && (p.breath >= p.breathMax * 0.95f || p.lavaWet || ++bobs > 900)) { bob = false; if (bobs > 900) bobRest = Main.GameUpdateCount + 300; }
                if (!bob && under && p.breath < p.breathMax * 0.5f && Main.GameUpdateCount > bobRest && Close(here)) { bob = true; bobs = 0; active = false; BotLog.Write($"a breath right above at {here}, breath {p.breath}"); }
                if (bob && !active) { if (!Close(here) && under) { if (++lost > 90) { bob = false; bobRest = Main.GameUpdateCount + 300; } } else lost = 0; if (bob) { io = new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow), Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0 }; return true; } }
            }
            // The hook pulls four times as fast as anything else under water.
            if (under && p.breath < p.breathMax * 0.45f && !p.lavaWet && p.GetModPlayer<BotPlayer>().Line.Air(p, ref io)) { active = false; return true; }
            if (!active)
            {
                if (!under || p.breath > p.breathMax * 0.55f || pick < 0 || p.lavaWet || Main.GameUpdateCount < again || Pack.FillerSlot(p) < 0) return false;
                int best = -1, cost = 999;
                int[] ends = { -2, 2 };
                foreach (int s in new[] { -1, 1 }) for (int q = 0; q <= 2; q++) if (q > 0 && Shut(here.X + s * q, here.Y)) { ends[s < 0 ? 0 : 1] = s * (q - 1); break; }
                for (int k = ends[0]; k <= ends[1]; k++)
                {
                    if (k != 0 && Shut(here.X + k, here.Y)) continue;
                    int r = Rise(here.X + k, here.Y, p.inventory[pick].pick);
                    if (r >= 0 && r + System.Math.Abs(k) < cost) { cost = r + System.Math.Abs(k); best = here.X + k; }
                }
                // It knows a way out that the air lasts for: no digging up through the roof.
                if (Tune.Lungs > 0f && best >= 0 && legs != null) { int left = Runner.AirLeft(p), dry = legs.DryIn(); blind = dry > 9999 ? blind + 1 : 0; if (!legs.NeedsAir(p) && left > cost * 60 + 120 || dry <= 9999 && dry * 1.15f + 60f < left || dry > 9999 && blind < 60 && left > cost * 60 + 300) return false; }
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
