using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// The way it went down before. Everything along it is dug already, so the next trip only has to fall, walk and jump.
    /// Loops are cut out while recording: detours, fights and quarries don't become part of the route.
    /// </summary>
    public class Trail
    {
        readonly List<Point> now = new();
        List<Point> best = WorldNotes.Way;
        bool through = WorldNotes.Way.Count > 0;
        int followed, lost;

        /// <summary>Called every tick on the way down.</summary>
        public void Record(Spot here)
        {
            var p = new Point(here.X, here.Y);
            if (now.Count > 0)
            {
                Point l = now[^1]; int far = Math.Max(Math.Abs(l.X - p.X), Math.Abs(l.Y - p.Y));
                if (far < 3) return;
                if (far > 60) now.Clear();   // a mirror, or a new life
            }
            for (int i = 0; i < now.Count - 1; i++)
                if (Math.Abs(now[i].X - p.X) <= 2 && Math.Abs(now[i].Y - p.Y) <= 2) { now.RemoveRange(i + 1, now.Count - i - 1); return; }
            now.Add(p);
        }

        readonly List<Point> graves = new();
        /// <summary>Died on the way down. Twice in the same place is not bad luck: that way is no good, and neither is its lower half.</summary>
        public void Died(Point at)
        {
            int near = 0; foreach (Point g in graves) if (Math.Abs(g.X - at.X) < 40 && Math.Abs(g.Y - at.Y) < 40) near++;
            graves.Add(at);
            if (near == 0 || best.Count == 0) return;
            Forget($"it has died around {at} {near + 1} times"); followed = -1;
        }
        /// <summary>Somewhere to go around: the way there keeps killing it.</summary>
        public bool Deadly(Point at) { int n = 0; foreach (Point g in graves) if (Math.Abs(g.X - at.X) < 40 && Math.Abs(g.Y - at.Y) < 40) n++; return n >= 2; }

        /// <summary>The trip is over: it got there, or died on the way.</summary>
        public void Close(bool arrived)
        {
            if (now.Count > 15 && now[^1].Y > Main.worldSurface && (arrived || !through && (best.Count == 0 || now[^1].Y > best[^1].Y)))
            {
                best = new List<Point>(now); through = arrived; if (arrived) WorldNotes.Way = best;
                BotLog.Write($"remembering the way down: {best.Count} points from {best[0]} to {best[^1]}{(arrived ? "" : ", as far as it got")}");
            }
            now.Clear(); followed = 0;
        }

        public void Forget(string why)
        {
            if (best.Count > 0) BotLog.Write("forgetting the old way down: " + why);
            best.Clear(); now.Clear(); through = false; followed = 0;
        }

        /// <summary>Takes the old way as long as there is some of it left. False: find your own.</summary>
        public bool Follow(Runner legs, Player p, Spot here)
        {
            if (Tune.Trail <= 0f || best.Count == 0 || lost >= 3 || followed < 0) return false;
            if (here.Y > best[^1].Y - 6) { followed = -1; if (legs.Want is TrailGoal) legs.Forget(); return false; }
            // Not getting anywhere on it: something changed.
            if (++followed > 60 * 60 * 5) { followed = -1; lost++; BotLog.Write("the old way down doesn't work any more", true); legs.Forget(); return false; }
            if (legs.Want is not TrailGoal || legs.Finished)
            {
                if (legs.Want is TrailGoal) { followed = -1; legs.Forget(); return false; }
                BotLog.Write($"taking the known way down from {here}", true);
                legs.Begin(new TrailGoal(best));
            }
            return true;
        }
    }

    public class TrailGoal : Goal
    {
        readonly Point[] at; readonly float[] left;
        public TrailGoal(List<Point> way)
        {
            at = way.ToArray(); left = new float[at.Length];
            for (int i = at.Length - 2; i >= 0; i--) left[i] = left[i + 1] + Step(at[i], at[i + 1]);
        }
        /// <summary>Open ground: walking and falling are cheap, up is not.</summary>
        static float Step(Point a, Point b) => Math.Abs(b.X - a.X) * 5.4f + (b.Y > a.Y ? (b.Y - a.Y) * 2.5f : (a.Y - b.Y) * 12f);
        public override bool Done(Spot s) => Math.Abs(s.X - at[^1].X) <= 6 && Math.Abs(s.Y - at[^1].Y) <= 6;
        public override float Estimate(Spot s) => Nearest(s, out _);
        float Nearest(Spot s, out int best)
        {
            float least = float.MaxValue; best = 0;
            for (int i = 0; i < at.Length; i++)
            {
                int dx = Math.Abs(at[i].X - s.X), dy = at[i].Y - s.Y;
                // Off the trail there is rock in between.
                float c = left[i] + (dx <= 3 && Math.Abs(dy) <= 3 ? dx * 5.4f + Math.Abs(dy) * 2.5f : dx * 9f + (dy > 0 ? dy * 15f : -dy * 34f));
                if (c < least) { least = c; best = i; }
            }
            return least;
        }
        public override int Heading(Spot s) { Nearest(s, out int i); int n = Math.Min(i + 4, at.Length - 1); return Math.Sign(at[n].X - s.X); }
    }
}
