using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// The movement network at the wheel in real trips (Tune.Wheel). The planner still finds the way; on an open stretch of it the network takes over and runs to a place further along.
    /// It hands back near lava, with enemies close, under water, hurt, or when it is slower than the planner expected. What the network is bad at, digging and lava, the old legs keep.
    /// </summary>
    public sealed class Wheel
    {
        /// <summary>The tick in which a network last held the keys: then the bot's own rules about the hook stay out of it.</summary>
        public static uint Held; public static int Runs, Good; public static double Saved, Worst; static readonly System.Diagnostics.Stopwatch watch = new();
        Mover mover; Task<Mover> maps; Point was; int to, clock, expected, rest; uint last; float life; Spot from, aim; float high;
        public bool Busy => mover != null;
        /// <summary>After the Wall it drives through monsters too: neither a dodge nor a box takes the keys from it.</summary>
        public static bool Bold => Tune.Wheel >= 2f && Main.hardMode;
        public void Drop() { mover = null; maps = null; }

        static bool Foe(Player p, float blocks) { foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && !n.CountsAsACritter && n.damage > 0 && Vector2.Distance(n.Center, p.Center) < blocks * 16f) return true; return false; }
        /// <summary>Lava or something that pricks within so many tiles.</summary>
        static bool Hot(int x, int y, int r, int down)
        {
            for (int j = y - r; j <= y + down; j++) for (int i = x - r; i <= x + r + 1; i++) { if (!WorldGen.InWorld(i, j, 5)) return true; Tile t = Main.tile[i, j]; if (t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava || t.HasTile && (TileID.Sets.TouchDamageImmediate[t.TileType] > 0 || TileID.Sets.TouchDamageHot[t.TileType] || t.TileType == TileID.RollingCactus)) return true; } return false;
        }

        /// <summary>Rows from here down to the next thing that holds, 60 at most.</summary>
        static int Drop(int x, int y) { for (int k = 1; k < 60; k++) { if (!WorldGen.InWorld(x, y + k, 5)) return 0; if (Grid.Support(x, y + k) || Grid.Support(x + 1, y + k)) return k - 1; Tile t = Main.tile[x, y + k]; if (t.LiquidAmount > 100 && t.LiquidType == LiquidID.Water) return 0; } return 60; }
        /// <summary>-1: not its turn. -2: it drives. -3: it gave up, the way has to be found again. Else the step of the plan it has reached.</summary>
        public int Tick(Player p, Spot here, List<PathStep> steps, int index, bool now, ref Inputs io)
        {
            if (Tune.Wheel <= 0f || Tune.Wheel >= 2f && !Main.hardMode) return -1; bool bold = Bold; bool ground = p.velocity.Y == 0f;
            if (mover != null && Main.GameUpdateCount - last > 2) { mover = null; rest = 120; return -3; }   // somebody else had the keys
            if (mover == null && maps != null)
            {
                // The map is drawn on another thread, the old legs walk on meanwhile.
                if (!maps.IsCompleted) return -1; var m = maps.IsCompletedSuccessfully ? maps.Result : null; maps = null; int k = -1; for (int i = index; i < steps.Count; i++) if (steps[i].To.Equals(aim)) { k = i; break; }
                if (m == null || k < index + 6 || !ground || p.wet || p.grappling[0] >= 0 || !bold && Foe(p, 30f) || Math.Abs(here.X - was.X) > 12 || Math.Abs(here.Y - was.Y) > 12 || m.Way(here.X, here.Y - 2) > 2000) { rest = 60; return -1; }
                float t = 0f; for (int i = index; i <= k; i++) t += steps[i].Time; mover = m; from = here; to = k; expected = (int)t; clock = 0; life = p.statLife; high = p.position.Y; Runs++;
            }
            if (mover == null)
            {
                if (rest > 0) { rest--; return -1; } if (!ground || p.wet || p.grappling[0] >= 0 || p.statLife < p.statLifeMax2 * (bold ? .35f : .6f) || here.Y > Main.UnderworldLayer - 40 || steps.Count - index < 12) return -1; rest = 15;
                int best = -1; float time = 0f, sum = 0f; int work = 0;
                for (int k = index; k < steps.Count; k++)
                {
                    PathStep s = steps[k]; Spot q = s.To; if (s.Deep || s.Time < 0f || Math.Abs(q.X - here.X) > 90 || Math.Abs(q.Y - here.Y) > 50 || q.Y > Main.UnderworldLayer - 40 || Hot(q.X, q.Y, bold ? 2 : 4, bold ? 3 : 7)) break; sum += s.Time; if (s.Digs.Length > 0 || s.Place != null) work++; if (work > 3 + (k - index) / (bold ? 2 : 12)) break;
                    if (k - index >= 11 && (Grid.Support(q.X, q.Y + 1) || Grid.Support(q.X + 1, q.Y + 1))) { best = k; time = sum; }
                }
                if (best < 0 || time < Tune.WheelLeast || !bold && Foe(p, 30f)) return -1;
                aim = steps[best].To; was = new Point(here.X, here.Y); watch.Restart(); var fresh = new Mover(aim.X, aim.Y - 2, (int)Main.GameUpdateCount) { Once = true }; fresh.Ready(p); maps = now ? Task.FromResult(fresh.Draw(p)) : Task.Run(() => fresh.Draw(p)); Worst = Math.Max(Worst, watch.Elapsed.TotalMilliseconds); return -1;
            }
            last = Main.GameUpdateCount; clock++; if (ground || p.grappling[0] >= 0 || p.velocity.Y < 0f) high = p.position.Y; bool there = mover.There || Math.Abs(here.X - aim.X) <= 1 && Math.Abs(here.Y - aim.Y) <= 1;
            string why = there ? null : (bold ? p.statLife < p.statLifeMax2 * .25f : p.statLife < life - 25) ? "hurt" : p.wet && Grid.HeadUnder(p) ? "under water" : clock > expected * 1.2f + 120f ? "too slow" : !bold && clock % 3 == 0 && Foe(p, 16f) ? "enemy" : !bold && clock % 3 == 1 && Hot(here.X, here.Y, 3, 6) ? "lava or spikes" : mover.Finished ? "lost" : null;
            if (why == null && p.velocity.Y > 0f && p.position.Y - high > 16f * 15 && !p.noFallDmg && p.wingsLogic <= 0) why = "a deep fall";
            if (there && !ground && clock < expected * 2 + 120) { }   // comes down first
            bool soft = p.noFallDmg || p.wingsLogic > 0; int deep = 0; if (why == null && !soft && p.grappling[0] < 0) { deep = (int)((p.position.Y - high) / 16f) + Drop(here.X + Math.Sign(p.velocity.X) * (ground ? 2 : 1), here.Y); if (ground && deep > 20 && Math.Abs(p.velocity.X) > .5f) why = "a drop ahead"; }
            if (why != null || there && (ground || mover.Finished))
            {
                mover = null; rest = why == null ? 0 : 180; if (why == null) { Good++; Saved += (expected - clock) / 60.0; }
                BotLog.Write($"pilot: {from}->{aim}, {clock} ticks, expected {expected}, {why ?? "there"}; {Good} of {Runs}, {Saved:0}s saved, the game waited {Worst:0.0} ms at worst"); if (p.grappling[0] >= 0) io.Jump = p.releaseJump; return why == null ? to + 1 : -3;
            }
            Inputs keys = mover.Tick(p, default, false); if (mover.Finished) return -2; io = keys;
            // Already over the edge: back to where it stood, as long as it has hardly begun to fall.
            if (!ground && deep > 20 && p.velocity.Y > -2f && Math.Abs(p.velocity.X) > .3f && p.position.Y - high < 80f) { int back = -Math.Sign(p.velocity.X); io.Dir = back; io.Jump = p.velocity.Y < 0f && keys.Jump; } Held = Main.GameUpdateCount; return -2;
        }
    }
}
