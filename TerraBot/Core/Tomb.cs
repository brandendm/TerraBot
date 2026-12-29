using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// A pyramid in sight: in, down its tunnel to the one chest, and on with whatever it was doing. Four in nine hold a Flying Carpet, four a Sandstorm in a Bottle.
    /// From the edge of a desert it has a look across, one pyramid in five worlds is not worth more than that.
    /// </summary>
    public class Tomb
    {
        public readonly Runner Legs = new(); public bool Busy { get; private set; }
        public string Doing { get; private set; } = "";
        static string world = ""; static bool finished; static int scouted;
        Point tip, chest; int ticks, tries, scoutTo, wait; uint looked;
        const int Limit = 60 * 200;
        public static void Forget() { finished = false; scouted = 0; }

        static bool Brick(int x, int y) => Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.SandstoneBrick;

        /// <summary>Its top, somewhere on screen. Half of them are under the sand altogether.</summary>
        static bool See(Spot here, out Point at)
        {
            at = default; int top = 9999, n = 0;
            for (int x = here.X - 58; x < here.X + 58; x++) for (int y = here.Y - 32; y < here.Y + 32; y++)
                if (Grid.InBounds(x, y) && Brick(x, y) && Main.tile[x, y].WallType is 0 or WallID.SandstoneBrick) { n++; if (y < top) { top = y; at = new Point(x, y); } }
            return n >= 20 && top < 9999;
        }
        /// <summary>Along the tunnel from the top: whatever is open or full of sand in there, until there is the chest.</summary>
        static bool Follow(Point tip, out Point chest)
        {
            chest = default; var seen = new HashSet<Point>(); var next = new Queue<Point>();
            for (int x = tip.X - 45; x <= tip.X + 45; x++) for (int y = tip.Y; y <= tip.Y + 40; y++)
                if (Grid.InBounds(x, y) && Main.tile[x, y].WallType == WallID.SandstoneBrick && !Brick(x, y)) { var q = new Point(x, y); if (seen.Add(q)) next.Enqueue(q); }
            while (next.Count > 0 && seen.Count < 9000)
            {
                Point c = next.Dequeue(); Tile t = Main.tile[c.X, c.Y];
                if (t.HasTile && TileID.Sets.BasicChest[t.TileType]) { chest = new Point(c.X - t.TileFrameX % 36 / 18, c.Y - t.TileFrameY / 18 % 2); return true; }
                foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
                { var q = new Point(c.X + d.X, c.Y + d.Y); if (Grid.InBounds(q.X, q.Y) && Main.tile[q.X, q.Y].WallType == WallID.SandstoneBrick && !Brick(q.X, q.Y) && seen.Add(q)) next.Enqueue(q); }
            }
            return false;
        }
        /// <summary>
        /// The same tunnel, come upon in the caves: it runs down a long way from the pyramid. A stretch of it on screen is enough, it can only lead up to the chest.
        /// </summary>
        static bool Below(Spot here, out Point at, out Point chest)
        {
            at = chest = default; var seen = new HashSet<Point>(); var next = new Queue<Point>(); float near = 1e9f;
            for (int x = here.X - 55; x <= here.X + 55; x++) for (int y = here.Y - 31; y <= here.Y + 31; y++)
                if (Grid.InBounds(x, y) && Main.tile[x, y].WallType == WallID.SandstoneBrick && !Brick(x, y)) { var q = new Point(x, y); seen.Add(q); next.Enqueue(q); float d = Math.Abs(x - here.X) + Math.Abs(y - here.Y); if (d < near) { near = d; at = q; } }
            if (next.Count < 25) return false;
            while (next.Count > 0 && seen.Count < 20000)
            {
                Point c = next.Dequeue(); Tile t = Main.tile[c.X, c.Y];
                if (t.HasTile && TileID.Sets.BasicChest[t.TileType] && t.TileType == TileID.Containers) { chest = new Point(c.X - t.TileFrameX % 36 / 18, c.Y - t.TileFrameY / 18 % 2); return true; }
                foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
                { var q = new Point(c.X + d.X, c.Y + d.Y); if (Grid.InBounds(q.X, q.Y) && Main.tile[q.X, q.Y].WallType == WallID.SandstoneBrick && !Brick(q.X, q.Y) && seen.Add(q)) next.Enqueue(q); }
            }
            return false;
        }
        static float Sand(int from, int way) { int n = 0; for (int k = 1; k <= 55; k++) { int x = from + k * way; if (x < 300 || x > Main.maxTilesX - 300) break; int y = Grid.SurfaceY(x); if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Sand) n++; } return n / 55f; }

        public void Stop(string why = null, bool forGood = false) { if (!Busy) return; if (why != null) BotLog.Write("pyramid: " + why, true); if (forGood) finished = true; Busy = false; Legs.Forget(); }

        public bool Tick(Player p, in MoveStats stats, bool sync, ref Inputs io)
        {
            string w = Main.worldName + Main.ActiveWorldFileData?.UniqueId; if (w != world) { world = w; finished = false; scouted = 0; Busy = false; }
            if (Tune.Tomb <= 0f || finished || p.dead) { Stop(); return false; }
            Spot here = Runner.Where(p); bool ground = p.velocity.Y == 0f; Legs.Stats = stats; Legs.Synchronous = sync;
            if (!Busy)
            {
                if (!ground || p.wet || Main.GameUpdateCount - looked < 45 || here.Y > Main.worldSurface && Tune.Under <= 0f || here.Y > Main.UnderworldLayer - 60 || p.statLife < p.statLifeMax2 * 0.6f || Pack.BestPick(p) < 0) return false;
                looked = Main.GameUpdateCount; chest = default; scoutTo = 0;
                if (Tune.Under > 0f && Below(here, out Point inside, out Point gold)) { tip = inside; chest = gold; BotLog.Write($"pyramid: its tunnel at {tip}, and that leads to a chest at {chest}", true); Legs.Begin(new ReachGoal(chest)); }
                else if (here.Y > Main.worldSurface) return false;
                else if (See(here, out tip)) BotLog.Write($"pyramid: there is one at {tip}", true);
                else
                {
                    // By day only, and each side once.
                    if (!Main.dayTime || Main.time > 40000) return false;
                    foreach (int d in new[] { -1, 1 }) if ((scouted & (d < 0 ? 1 : 2)) == 0 && Sand(here.X, d) > 0.55f) { scouted |= d < 0 ? 1 : 2; scoutTo = here.X + d * 40; tip = new Point(d, 0); break; }
                    if (scoutTo == 0) return false;
                    BotLog.Write($"pyramid: desert to the {(tip.X < 0 ? "left" : "right")}, having a look across", true);
                }
                Busy = true; ticks = tries = wait = 0;
            }
            if (++ticks > Limit) { Stop("taking too long", scoutTo == 0); return false; }
            if (scoutTo != 0)
            {
                Doing = "looking for a pyramid"; int d = tip.X;
                if (ground && ticks % 30 == 0 && See(here, out Point found)) { tip = found; scoutTo = 0; ticks = 0; Legs.Forget(); BotLog.Write($"pyramid: there is one at {tip}", true); return true; }
                if (ticks > 60 * 70 || !Main.dayTime && Main.time > 3000) { Stop("none in this desert"); return false; }
                if (Math.Abs(here.X - scoutTo) < 6) { if (Sand(here.X, d) < 0.35f) { Stop("none in this desert"); return false; } scoutTo = here.X + d * 40; }
                if (Legs.Want is not SpotGoal s || s.Target.X != scoutTo || Legs.Finished) Legs.Begin(new SpotGoal(scoutTo, Grid.SurfaceY(scoutTo) - 1, 4));
                io = Legs.Tick(p); return true;
            }
            Doing = "down into the pyramid";
            if (p.chest >= 0) { Caver.Empty(p); Stop($"got what was in it, {ticks / 60}s", true); return true; }
            if (chest == default)
            {
                if (!Follow(tip, out chest)) { if (++tries > 2) { Stop("no way in that I can see", true); return false; } }
                else { BotLog.Write($"pyramid: the tunnel leads to a chest at {chest}", true); Legs.Begin(new ReachGoal(chest)); }
                return true;
            }
            if (ground && new ReachGoal(chest).Done(here))
            {
                io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow); io.Aim = new Vector2(chest.X * 16 + 16, chest.Y * 16 + 16); io.Interact = ticks % 12 == 0;
                if (++wait > 400) { Stop("the chest won't open", true); return false; } return true;
            }
            if (Legs.Want is not ReachGoal || Legs.Finished) Legs.Begin(new ReachGoal(chest));
            if (Legs.Pacing >= 5) { Stop("can't get to it", true); return false; }
            io = Legs.Tick(p); return true;
        }
    }
}
