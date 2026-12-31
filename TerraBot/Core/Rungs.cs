using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Branden's way up a building: hook the platform overhead, jump off the line and stand on it, and the next one. The planner only knows how to stack blocks there; this takes over where that would begin, if the way leads past the platform anyway.
    /// </summary>
    public sealed class Rungs
    {
        enum At { Ready, Thrown, Up, Hop } At state; int ticks, node; uint rest, seen; Point hold; float hoped; readonly Dictionary<Point, uint> bad = new();
        public bool Busy => state != At.Ready && Main.GameUpdateCount - seen <= 2; public static int Climbs, Misses; public static float Saved;

        /// <summary>True while it steers. land: the step of the way to go on with, -1: none yet, -2: ended up somewhere else.</summary>
        public bool Tick(Player p, List<PathStep> steps, int index, ref Inputs io, out int land)
        {
            land = -1; uint now = Main.GameUpdateCount; if (state != At.Ready && now - seen > 2) state = At.Ready; if (Tune.Rungs <= 0f || p.dead) return false;
            if (state == At.Ready)
            {
                if (now < rest || p.velocity.Y != 0f || p.wet || p.grappling[0] >= 0 || index >= steps.Count || steps[index].Kind != Move.Pillar || !Find(p, steps, index)) return false;
                state = At.Thrown; ticks = 0; seen = now; io = new Inputs { Hook = true, Aim = Middle }; return true;
            }
            seen = now; ticks++; io = new Inputs { Aim = Middle }; if (Environment.GetEnvironmentVariable("TB_FLY") != null) BotLog.Write($"  rung {state} {ticks} y {p.Center.Y / 16f - hold.Y:0.0} v {p.velocity.Y:0.0} grap {p.grappling[0]} jump {p.jump} rel {p.releaseJump}");
            if (state == At.Thrown)
            {
                if (p.grappling[0] >= 0) { state = At.Up; ticks = 0; return true; } if (ticks < 40) return true; Miss("no hold", p); return false;
            }
            if (state == At.Up)
            {
                // The jump off the line only comes once the pull is over: with any speed left it just lets go.
                bool there = p.velocity.Y == 0f && ticks > 2; if (!there && ticks < 80) return true;
                if (!there || p.Center.Y > hold.Y * 16 + 40) { Miss("hangs too low", p); io.Jump = p.releaseJump; return true; }
                io.Jump = p.releaseJump; if (io.Jump) { state = At.Hop; ticks = 0; } return true;
            }
            io.Jump = p.Bottom.Y > hold.Y * 16 - 10; if (ticks > 150) { Miss("hop", p); land = -2; return false; }
            if (p.velocity.Y != 0f || ticks < 4) return true; Spot here = Runner.Where(p); state = At.Ready; rest = now + 4;
            if (Math.Abs(here.Y + 1 - hold.Y) > 1) { Miss("came down elsewhere", p); land = -2; return false; }
            Climbs++; Saved += hoped; land = node < steps.Count && steps[node].To.Equals(here) ? node : -2; return true;
        }
        Vector2 Middle => new(hold.X * 16 + 8, hold.Y * 16 + 8);
        void Miss(string why, Player p) { BotLog.Write($"rung at {hold}: {why}, {state} {ticks} ticks, me {p.Center / 16}, v {p.velocity}"); bad[hold] = Main.GameUpdateCount + 1800; state = At.Ready; rest = Main.GameUpdateCount + 60; Misses++; }

        bool Find(Player p, List<PathStep> steps, int index)
        {
            float reach = Zip.Reach(p.miscEquips[4]) - 12f; if (reach <= 0f) return false; Spot here = Runner.Where(p); float best = 30f; bool any = false;
            for (int x = here.X - 2; x <= here.X + 3; x++) for (int y = here.Y - 4; y > here.Y - 4 - reach / 16f; y--)
            {
                if (!Grid.InBounds(x, y)) break; Tile t = Main.tile[x, y]; if (!t.HasUnactuatedTile || !Main.tileSolid[t.TileType]) continue; if (!TileID.Sets.Platforms[t.TileType]) break;
                // The first one overhead in this column. Room to stand on it, and nothing in the body's way there.
                Point at = new(x, y); if (bad.TryGetValue(at, out uint u) && Main.GameUpdateCount < u) break;
                Vector2 to = new Vector2(x * 16 + 8, y * 16 + 8) - p.Center; float far = to.Length(); if (far > reach) break; if (!Zip.Hit(p.Center, to / far, reach, out Vector2 got) || (int)(got.X / 16f) != x || (int)(got.Y / 16f) != y) break;
                bool free = true; int l = Math.Min(x, here.X), r = Math.Max(x, here.X + 1); for (int i = l; i <= r && free; i++) for (int j = y - 3; j <= here.Y; j++) { Tile q = Main.tile[i, j]; if (q.HasUnactuatedTile && Main.tileSolid[q.TileType] && !TileID.Sets.Platforms[q.TileType] || q.LiquidAmount > 0) { free = false; break; } } if (!free) break;
                float cost = 0f; int k = index; for (; k < steps.Count && k < index + 60; k++) { cost += steps[k].Cost; Spot s = steps[k].To; if (s.Y == y - 1 && Math.Abs(s.X - x) <= 3) break; if (s.Y < y - 1) { k = 9999; break; } } if (k >= steps.Count || k >= index + 60) break;
                float gain = cost - 45f - far / 8f; if (gain > best) { best = gain; hold = at; node = k; hoped = gain; any = true; } break;
            }
            return any;
        }
    }
}
