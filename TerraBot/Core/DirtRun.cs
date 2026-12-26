using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Nearest place on the surface with dirt to dig.</summary>
    public class DirtGoal : Goal
    {
        public readonly System.Collections.Generic.List<Spot> Used = new();
        public override bool Done(Spot s)
        {
            foreach (Spot u in Used) if (Math.Abs(u.X - s.X) <= 2 && Math.Abs(u.Y - s.Y) <= 2) return false;
            int n = 0;
            for (int k = 1; k <= 2; k++)
                for (int row = s.Y; row <= s.Y + 2; row++)
                {
                    if (DirtRun.IsDirt(new Point(s.X - k, row))) n++;
                    if (DirtRun.IsDirt(new Point(s.X + 1 + k, row))) n++;
                }
            return n >= 4;
        }
        public override float Estimate(Spot s) => 0f;
        public override int Heading(Spot s) => 1;
    }

    /// <summary>Collects plain dirt from the surface, for building. Ends on ground it hasn't dug up.</summary>
    public class DirtRun : IJob
    {
        readonly int wanted;
        readonly Runner legs = new();
        DirtGoal search;
        Spot digging;
        int ticks, dig, clearX = -1, lastHave = -1, lastGain, moveTo = -1, moves; bool full;
        public Runner Legs => legs;
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "gathering dirt";
        public DirtRun(int wanted = 210) => this.wanted = wanted;

        static int Dirt(Player p) => Pack.Count(p, i => i.type == ItemID.DirtBlock);
        public static bool IsDirt(Point t) => Grid.InBounds(t.X, t.Y) && Grid.Solid(t.X, t.Y) && Main.tile[t.X, t.Y].TileType is TileID.Dirt or TileID.Grass && Grid.DigTicks(t.X, t.Y, 35, 15) > 0;

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs();
            ticks++;
            legs.Stats = stats; legs.Synchronous = sync;
            Spot here = Runner.Where(p);
            bool ground = p.velocity.Y == 0f;
            // Any plain block builds as well as dirt does. A little stone is kept back for arrows.
            int have = Math.Max(Dirt(p), Pack.FillerCount(p) - 50);
            if (ticks % 60 == 1 && !Stash.NeedRoom(p) && Dirt(p) == 0 && !full) full = true;
            Doing = $"gathering dirt ({have}/{wanted})";

            if (have >= wanted || full || moves > 6 || ticks > 60 * 60 * 15)
            {
                // Walk off the diggings, so whatever comes next starts on whole ground.
                if (clearX < 0) { clearX = here.X + (here.X < Main.maxTilesX / 2 ? 14 : -14); legs.Begin(new ColumnGoal(clearX, 1)); BotLog.Write($"gathered {have} dirt"); }
                io = legs.Tick(p);
                if (legs.Finished) Finished = true;
                if (ticks > 60 * 60 * 17) Finished = true;
                return io;
            }

            // No progress for a while: whatever is wrong with this spot, go somewhere else.
            if (have != lastHave) { if (have > lastHave && lastHave >= 0) moves = 0; lastHave = have; lastGain = ticks; }
            if (moveTo < 0 && ticks - lastGain > 600) { moveTo = here.X + (++moves % 2 == 0 ? 30 : -30) * (1 + moves / 2); legs.Begin(new ColumnGoal(moveTo, 2)); BotLog.Write($"no dirt coming in here, moving to {moveTo}"); }
            if (moveTo >= 0)
            {
                io = legs.Tick(p);
                if (legs.Finished || ticks - lastGain > 2400) { moveTo = -1; lastGain = ticks; }
                return io;
            }

            if (ground && !p.wet)
            {
                int pick = Pack.BestPick(p);
                if (pick >= 0)
                    for (int k = 1; k <= 2; k++)
                        for (int row = here.Y; row <= here.Y + 2; row++)
                            foreach (int x in new[] { here.X - k, here.X + 1 + k })
                            {
                                var t = new Point(x, row);
                                if (!IsDirt(t) || row > here.Y + 1 && Grid.Blocks(x, row - 1)) continue;
                                if (!here.Equals(digging)) { digging = here; dig = 0; }
                                if (++dig > 900) goto next;
                                io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow);
                                if (Pack.Hold(p, pick)) { io.Aim = new Vector2(x * 16 + 8, row * 16 + 8); io.Use = true; }
                                return io;
                            }
                next:
                if (here.Equals(digging) && search != null) { search.Used.Add(here); digging = default; legs.Forget(); }
            }
            if (search == null) search = new DirtGoal();
            if (legs.Want != search || legs.Finished) legs.Begin(search);
            return legs.Tick(p);
        }
    }
}
