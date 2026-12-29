using System;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// The last word on every move. If this tick's keys leave no way at all of staying out of lava, other keys are pressed instead.
    /// It only steps in at the last moment, so planned jumps and bridges over lava go on as before.
    /// </summary>
    public static class LavaGuard
    {
        static bool near; static uint looked, stepped;
        static readonly int[] holds = { 0, 4, 8, 15 };
        public static int Saves { get; private set; }
        /// <summary>It had to step in within the last few seconds: whoever is steering should find another way.</summary>
        public static bool Recently => stepped != 0 && Main.GameUpdateCount - stepped < 360;

        static bool Look(Player p)
        {
            int x = (int)(p.Center.X / 16f), y = (int)(p.Bottom.Y / 16f);
            for (int r = y - 6; r < y + 60; r++)
                for (int c = x - 28; c <= x + 28; c++)
                    if (Grid.InBounds(c, r) && Main.tile[c, r].LiquidAmount > 0 && Main.tile[c, r].LiquidType == Terraria.ID.LiquidID.Lava) return true;
            return false;
        }

        /// <summary>From here, pressing dir until it lands and then braking: does it stay dry?</summary>
        static bool Ends(Ghost g, int dir, int hold)
        {
            for (int t = 0; t < 110; t++)
            {
                bool ground = g.Vel.Y == 0f;
                if (ground && t > 0 && Math.Abs(g.Vel.X) < 0.25f) return true;
                int d = ground ? (Math.Abs(g.Vel.X) < 0.25f ? 0 : -Math.Sign(g.Vel.X)) : dir;
                g.Step(d, !ground && t < hold);
                if (Collision.LavaCollision(g.Pos, Ghost.W, Ghost.H)) return false;
            }
            return true;
        }

        static bool Safe(Player p, in MoveStats stats, int dir, bool jump, bool down)
        {
            Ghost g = Ghost.From(p, stats);
            g.Step(dir, jump, down);
            if (Collision.LavaCollision(g.Pos, Ghost.W, Ghost.H)) return false;
            foreach (int h in holds)
            {
                if (h > 0 && !jump) break;
                if (Ends(g, dir, h) || Ends(g, 0, h) || Ends(g, dir >= 0 ? -1 : 1, h) || dir == 0 && Ends(g, 1, h)) return true;
            }
            return false;
        }

        public static Inputs Check(Player p, in MoveStats stats, Inputs io)
        {
            var line = p.GetModPlayer<BotPlayer>().Line; if (line.Busy) return io;
            if (Tune.Guard <= 0f || p.lavaWet || p.wet || p.dead || p.lavaImmune) return io;
            if (Main.GameUpdateCount - looked >= 8) { looked = Main.GameUpdateCount; near = Look(p); }
            if (!near || Safe(p, stats, io.Dir, io.Jump, io.Down)) return io;
            foreach (bool jump in new[] { io.Jump, !io.Jump })
                for (int k = 0; k < 3; k++)
                {
                    int dir = k == 0 ? 0 : k == 1 ? (io.Dir > 0 ? -1 : 1) : (io.Dir > 0 ? 1 : -1);
                    if (!Safe(p, stats, dir, jump, false)) continue;
                    if (Main.GameUpdateCount - stepped > 120) { Saves++; BotLog.Write($"stopped short of lava at {Runner.Where(p)} while {p.GetModPlayer<BotPlayer>().Doing}"); }
                    stepped = Main.GameUpdateCount;
                    io.Dir = dir; io.Jump = jump; io.Down = false;
                    return io;
                }
            // No key helps: the hook, then.
            if (p.velocity.Y != 0f) line.Start(p, ref io);
            return io;
        }
    }
}
