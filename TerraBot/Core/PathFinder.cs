using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    public enum Move { Start, Walk, Ascend, Fall, Drop, Bridge, DigDown, Pillar, Jump, Hook }

    /// <summary>A place to stand: X is the left of the two columns the body fills, Y the row its feet are in.</summary>
    public readonly struct Spot : IEquatable<Spot>
    {
        public readonly int X, Y;
        public Spot(int x, int y) { X = x; Y = y; }
        public bool Equals(Spot o) => X == o.X && Y == o.Y;
        public override bool Equals(object o) => o is Spot s && Equals(s);
        public override int GetHashCode() => X * 8192 + Y;
        public override string ToString() => $"({X},{Y})";
    }

    public class PathStep
    {
        public Move Kind;
        public Spot From, To;
        public Point[] Digs = Array.Empty<Point>();
        public Point? Place;
        public float Cost;
        /// <summary>What it really takes. Cost also holds what the planner would rather avoid, and the clock on the last breath must not count that.</summary>
        public float Time;
        /// <summary>Head under water there, counting the water that follows it into the tunnel.</summary>
        public bool Deep;
        public int JumpHold;
        /// <summary>The tile the hook goes for.</summary>
        public Point Anchor; public Vector2 Ray;
    }

    public abstract class Goal
    {
        public abstract bool Done(Spot s);
        public abstract float Estimate(Spot s);
        public abstract int Heading(Spot s);
        public virtual float Greed => 1.25f;
    }

    /// <summary>Get to a column, staying near the surface when that is reasonable.</summary>
    public class ColumnGoal : Goal
    {
        public readonly int X;
        readonly int tolerance;
        readonly Dictionary<int, int> surface = new();
        public ColumnGoal(int x, int tolerance = 2) { X = x; this.tolerance = tolerance; }
        public override bool Done(Spot s) => Math.Abs(s.X - X) <= tolerance;
        public override float Estimate(Spot s)
        {
            if (!surface.TryGetValue(s.X, out int top)) surface[s.X] = top = GroundLevel(s.X);
            return Math.Abs(s.X - X) * 5.4f + Math.Max(0, s.Y - top - 5) * 12f;   // climbing back out is slow
        }
        public override int Heading(Spot s) => Math.Sign(X - s.X);

        /// <summary>Typical height around here, so the floor of a chasm doesn't count as the surface.</summary>
        static int GroundLevel(int x)
        {
            Span<int> h = stackalloc int[13];
            for (int i = 0; i < 13; i++) h[i] = Grid.SurfaceY(x + (i - 6) * 8);
            h.Sort();
            return h[6];
        }
    }

    /// <summary>
    /// What going down costs. Far below, assume digging: with the price of falling, every dug row looked like a loss
    /// and the search flooded everything else before it went down.
    /// </summary>
    public static class Deep
    {
        public static float Cost(int rows) => rows <= 0 ? 0f : Math.Min(rows, 30) * 4f + Math.Max(0, rows - 30) * 15f;
    }

    public class SpotGoal : Goal
    {
        public readonly Spot Target;
        readonly int tolerance;
        public SpotGoal(int x, int y, int tolerance = 1) { Target = new Spot(x, y); this.tolerance = tolerance; }
        public override bool Done(Spot s) => Math.Abs(s.X - Target.X) <= tolerance && Math.Abs(s.Y - Target.Y) <= tolerance;
        public override float Estimate(Spot s)
        {
            int dy = Target.Y - s.Y;
            return Math.Abs(s.X - Target.X) * 5.4f + (dy > 0 ? Deep.Cost(dy) : -dy * 7f);
        }
        public override int Heading(Spot s) => Math.Sign(Target.X - s.X);
        public override float Greed => 2.5f;   // mostly digging, which the estimate undersells
    }

    /// <summary>Back onto a path that is still good.</summary>
    public class RejoinGoal : Goal
    {
        public readonly Dictionary<Spot, int> Steps = new();
        public override bool Done(Spot s) => Steps.ContainsKey(s);
        public override float Estimate(Spot s) => 0f;
        public override int Heading(Spot s) => 1;
    }

    /// <summary>Anywhere the head is out of the water.</summary>
    public class AirGoal : Goal
    {
        // It has to be air already: a pocket dug under water just fills up.
        public override bool Done(Spot s) => !Grid.HeadUnder(s.X, s.Y) && !Grid.Solid(s.X, s.Y - 2) && !Grid.Solid(s.X + 1, s.Y - 2);
        public override float Estimate(Spot s) => 0f;
        public override int Heading(Spot s) => 1;
    }

    /// <summary>Nearest place with a few easy blocks to mine.</summary>
    public class RestockGoal : Goal
    {
        public readonly List<Spot> Used = new();
        readonly Func<Point, bool> wanted;
        readonly Spot from;
        public RestockGoal(Func<Point, bool> wanted, Spot from) { this.wanted = wanted; this.from = from; }
        public override bool Done(Spot s)
        {
            foreach (Spot u in Used) if (Math.Abs(u.X - s.X) <= 2 && Math.Abs(u.Y - s.Y) <= 2) return false;
            int n = 0;
            for (int k = 1; k <= 2; k++)
                for (int row = s.Y; row <= s.Y + 2; row++)
                {
                    if (wanted(new Point(s.X - k, row))) n++;
                    if (wanted(new Point(s.X + 1 + k, row))) n++;
                }
            return n >= 2;
        }
        public override float Estimate(Spot s) => 0f;
        public override int Heading(Spot s) => Math.Sign(s.X - from.X);
    }

    public class PathRequest
    {
        public Spot Start;
        /// <summary>The hook: how far it reaches, how fast it flies and pulls, in pixels. 0 reach: none.</summary>
        public float Reach, Shot = 11f, Pull = 11f;
        /// <summary>Tiles already run in a straight line, signed by direction.</summary>
        public int StartRun;
        public Goal Goal;
        public int Pick = 35, DigTime = 15, Blocks, MaxNodes = 14000;
        public int SafeFall = 22;
        public bool Rough = true;
        /// <summary>Ends of partial paths that only led back again.</summary>
        public List<Spot> Stale;
        /// <summary>Ticks already spent without air.</summary>
        public int AirUsed; /// <summary>How much longer under water a way may take, beyond what is used up already.</summary>
        public int AirMore = 200;
        /// <summary>A path that only gets part of the way must not end under water: that is a dive to nowhere, and then back up for air.</summary>
        public bool StayDry;
        /// <summary>How strongly to favour heading for the goal over finding the very fastest way.</summary>
        public float Greed = 1.25f;
        public MoveStats Stats = MoveStats.Default;
        /// <summary>Extra cost on moves that already failed.</summary>
        public Dictionary<(Spot, Spot), float> Penalties = new();
        public HashSet<Point> Unbreakable = new();
        /// <summary>Extra cost per step out in the open, for nights on the surface.</summary>
        public float Outside;
        /// <summary>Places it has died at more than once lately. Not forbidden, just expensive.</summary>
        public List<(Point At, int Times)> Danger = new();
        /// <summary>Who is about, and what passing each costs (Toll).</summary>
        public List<(Point At, bool Ghost, float Price)> Foes = new();
        /// <summary>Extra ticks for a tile out in the open: hardmode, and nothing to fight back with.</summary>
        /// <summary>Where a fall killed it. No deep drops onto those again, whatever it has on.</summary>
        public List<Point> Falls = new();
    }

    public class PathResult
    {
        public List<PathStep> Steps = new();
        public bool ReachesGoal;
        public int Expanded;
        public double Millis;
        public Spot End;
    }

    /// <summary>
    /// Weighted A* over standing spots. Costs are game ticks, so the cheapest path is the fastest one.
    /// Only reads tiles, so it can run on a background thread.
    /// </summary>
    public class PathFinder
    {
        class Node
        {
            public Spot Spot; public Node Parent; public float G, H; public bool Closed;
            public PathStep Step; public int Blocks, Run, Under; public int PlacedCol = -1; public int Level = 99999;
        }

        const float WalkCost = 5.4f;
        const float WaterFactor = 2.1f;
        const int MaxUnderwater = 500;

        readonly PathRequest rq;
        readonly TileMap map;
        readonly Dictionary<Spot, Node> nodes = new();
        readonly PriorityQueue<Node, float> open = new();
        readonly List<Point> digs = new(12);

        /// <summary>
        /// A jump boiled down to the tiles it sweeps, in order, and the places it could touch down.
        /// Every jump starts from the same spot within a tile, so this only has to be worked out once.
        /// </summary>
        struct Arc { public int Hold; public ArcEvent[] Events; }
        struct ArcEvent { public short X, Y, Right, LandX, Tick; public bool Landing; }
        /// <summary>All jumps to one side as a tree: they start out through the same tiles, and those are looked at once.</summary>
        class Tree
        {
            public ArcEvent[] E; public int[] Off, Child, Next, First; public int[] Hold; public bool Tight;
            public static Tree From(List<Arc> arcs)
            {
                var e = new List<ArcEvent>(); var child = new List<int>(); var next = new List<int>(); var first = new List<int>();
                e.Add(default); child.Add(-1); next.Add(-1); first.Add(0);
                for (int a = 0; a < arcs.Count; a++)
                {
                    int at = 0;
                    foreach (ArcEvent v in arcs[a].Events)
                    {
                        int k = child[at], last = -1;
                        while (k >= 0 && !Same(e[k], v)) { last = k; k = next[k]; }
                        if (k < 0)
                        {
                            k = e.Count; e.Add(v); child.Add(-1); next.Add(-1); first.Add(a);
                            if (last < 0) child[at] = k; else next[last] = k;
                        }
                        at = k;
                    }
                }
                var t = new Tree { E = e.ToArray(), Child = child.ToArray(), Next = next.ToArray(), First = first.ToArray(), Hold = new int[arcs.Count], Off = new int[e.Count] };
                for (int a = 0; a < arcs.Count; a++) t.Hold[a] = arcs[a].Hold;
                t.Tight = true;
                for (int i = 0; i < t.E.Length; i++) { t.Off[i] = t.E[i].Y * TileMap.Row + t.E[i].X; t.Tight &= t.E[i].X > -19 && Math.Max(t.E[i].X, t.E[i].Right) < 19 && t.E[i].Y > -19 && t.E[i].Y < 78; }
                return t;
            }
            static bool Same(in ArcEvent a, in ArcEvent b) => a.X == b.X && a.Y == b.Y && a.Landing == b.Landing && (!a.Landing || a.Right == b.Right && a.LandX == b.LandX && a.Tick == b.Tick);
        }
        Tree[] standing, running;
        readonly (Spot To, int Tick, bool Any)[] lands = new (Spot, int, bool)[15];
        /// <summary>Jumps only depend on how fast the body runs, so they are worked out once and shared.</summary>
        static readonly System.Collections.Concurrent.ConcurrentDictionary<(float, float, float, float, float, int), (Tree[], Tree[])> known = new();

        public PathFinder(PathRequest request)
        {
            rq = request;
            map = new TileMap(rq.Start.X, rq.Start.Y);
            BuildArcs();
        }

        void BuildArcs()
        {
            var key = (rq.Stats.MaxRun, rq.Stats.AccRun, rq.Stats.Accel, rq.Stats.Slow, Player.jumpSpeed, Player.jumpHeight);
            if (known.TryGetValue(key, out var have)) { (standing, running) = have; return; }
            standing = new Tree[2]; running = new Tree[2];
            for (int side = 0; side < 2; side++)
            {
                int d = side == 0 ? -1 : 1;
                List<Arc> still = new(), moving = new();
                foreach (int hold in new[] { 5, 10, 15 })
                {
                    foreach (int dx in new[] { 1, 2, 3, 4, 5 }) still.Add(MakeArc(d, dx, hold, 0f));
                    foreach (int dx in new[] { 4, 6, 7, 8, 9 }) moving.Add(MakeArc(d, dx, hold, rq.Stats.MaxRun * 0.95f));
                }
                standing[side] = Tree.From(still); running[side] = Tree.From(moving);
            }
            if (known.Count > 200) known.Clear();
            known[key] = (standing, running);
        }

        Arc MakeArc(int d, int dx, int hold, float v0)
        {
            var g = new Ghost
            {
                MaxRun = rq.Stats.MaxRun, AccRun = rq.Stats.AccRun, Accel = rq.Stats.Accel, Slow = rq.Stats.Slow,
                Gravity = 0.4f, MaxFall = 10f, JumpSpeed = Player.jumpSpeed, JumpHeight = Player.jumpHeight,
                ReleaseJump = true, Vel = new Vector2(d * v0, 0f)
            };
            g.Pos = new Vector2(6f, 16f * 100 - Ghost.H);   // feet in row 99 of a small imaginary grid
            float x0 = g.Pos.X, lastBottom = g.Bottom;
            var events = new List<ArcEvent>();
            var seen = new HashSet<(int, int)>();
            for (int t = 0; t < 95; t++)
            {
                g.RunAndJump(Steer.To(g.Pos.X, g.Vel.X, x0 + d * dx * 16f, rq.Stats.Slow * 0.5f), t < hold);
                g.Pos += g.Vel;
                int l = (int)Math.Floor((g.Pos.X + 0.5f) / 16f), r = (int)Math.Floor((g.Pos.X + Ghost.W - 0.5f) / 16f);
                int top = (int)(g.Pos.Y / 16f), bot = (int)((g.Bottom - 0.01f) / 16f), row = (int)(g.Bottom / 16f);
                if (g.Bottom > lastBottom && row * 16f >= lastBottom - 0.01f)
                {
                    int lx = (int)Math.Round((g.Pos.X - 6f) / 16f);
                    bool centred = Math.Abs(g.Pos.X - Steer.ColumnX(lx)) <= 7f;
                    events.Add(new ArcEvent { Landing = true, X = (short)l, Right = (short)r, Y = (short)(row - 99), LandX = centred ? (short)lx : short.MinValue, Tick = (short)t });
                }
                for (int cx = l; cx <= r; cx++)
                    for (int cy = top; cy <= bot; cy++)
                        if (seen.Add((cx, cy))) events.Add(new ArcEvent { X = (short)cx, Y = (short)(cy - 99) });
                lastBottom = g.Bottom;
            }
            return new Arc { Hold = hold, Events = events.ToArray() };
        }

        Flow flow; float greed;
        float Guess(Spot s) { float f = flow?.At(s) ?? -1f; return f >= 0f ? f : rq.Goal.Estimate(s); }

        public PathResult Find()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            // Rough is rough: once that led nowhere, the plain estimate gets its turn.
            if (Tune.Flow > 0f && rq.Rough && rq.Goal is SpotGoal or BankGoal or TrailGoal or CaveGoal or ReachGoal && rq.Goal.Estimate(rq.Start) > 350f) { flow = new Flow(rq, map); greed = Tune.FlowGreed * Math.Max(1f, rq.Greed / rq.Goal.Greed); }
            else greed = rq.Greed;
            var start = new Node { Spot = rq.Start, H = Guess(rq.Start), Blocks = rq.Blocks, Run = rq.StartRun, Under = rq.AirUsed, Level = Tune.Dive > 0f ? WaterLevel(rq.Start) : 99999 };
            nodes[start.Spot] = start;
            open.Enqueue(start, start.H);
            Node best = start, goal = null;
            int expanded = 0;
            float bestScore = float.MaxValue;
            while (open.Count > 0 && expanded < rq.MaxNodes)
            {
                Node n = open.Dequeue();
                if (n.Closed) continue;
                n.Closed = true;
                if (rq.Goal.Done(n.Spot)) { goal = n; break; }
                // Best partial result: closest to the goal, with a little weight on what it took to get there.
                float score = n.H + n.G * 0.3f / greed;
                if (score < bestScore && Far(n.Spot) && !Stale(n.Spot) && (Tune.Dive <= 0f || !rq.StayDry || n.Under == 0)) { best = n; bestScore = score; }
                expanded++;
                // The goal is far off and this already leads well towards it: walk that and look further on the way.
                if (expanded >= 3000 && expanded % 200 == 0 && start.H - best.H > 600f && Math.Abs(best.Spot.X - rq.Start.X) + Math.Abs(best.Spot.Y - rq.Start.Y) > 45) break;
                Expand(n);
            }
            Node end = goal ?? best;
            var r = new PathResult { ReachesGoal = goal != null, Expanded = expanded, End = end.Spot };
            for (Node n = end; n.Parent != null; n = n.Parent) r.Steps.Add(n.Step);
            r.Steps.Reverse();
            map.Free();
            r.Millis = sw.Elapsed.TotalMilliseconds;
            return r;
        }

        /// <summary>A partial path has to actually go somewhere, or the bot would sit in a dip forever.</summary>
        bool Far(Spot s) => Math.Abs(s.X - rq.Start.X) + Math.Abs(s.Y - rq.Start.Y) >= 6;

        bool Stale(Spot s) { if (rq.Stale != null) foreach (Spot q in rq.Stale) if (Math.Abs(q.X - s.X) + Math.Abs(q.Y - s.Y) < 5) return true; return false; }

        // ---- moves ----

        void Expand(Node n)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                float side = Sideways(n, d);
                Ascend(n, d);
                if (side > WalkCost * 2.5f && !InWater(n.Spot)) Jumps(n, d);
            }
            Down(n);
            Pillar(n);
            if (rq.Reach > 0f && ((n.Spot.X * 7 + n.Spot.Y * 3) % 3 == 0 || n.Parent == null || n.Step.Kind == Move.Hook)) Hooks(n);
        }

        /// <summary>Walk, step off an edge, or bridge. Returns the cheapest cost found.</summary>
        float Sideways(Node n, int d)
        {
            int x = n.Spot.X, y = n.Spot.Y, nx = x + d, lead = d > 0 ? x + 2 : x - 1;
            digs.Clear();
            float cost = 0f;
            for (int k = 0; k < 3; k++) if (!Clear(lead, y - k, ref cost)) return float.MaxValue;
            if (!Safe(nx, y)) return float.MaxValue;

            if (map.Support(nx, y + 1) || map.Support(nx + 1, y + 1))
            {
                if (map.Hurts(nx, y + 1) || map.Hurts(nx + 1, y + 1)) return float.MaxValue;
                float c = cost + WalkCost;
                Add(n, new Spot(nx, y), Move.Walk, c);
                return c;
            }
            float bestCost = float.MaxValue;
            if (FindLanding(nx, y, false, out int land, out float fall))
            {
                bestCost = cost + WalkCost * 1.6f + fall;
                Add(n, new Spot(nx, land), Move.Fall, bestCost);
            }
            // Standing on the edge: a block under the leading foot, joined to the one under the back foot.
            int near = d > 0 ? x + 1 : x, back = d > 0 ? x : x + 1;
            if (n.Blocks > 0 && (map.Support(back, y + 1) || n.PlacedCol == back) && Free(near, y + 1))
            {
                float c = cost + WalkCost + 11f;
                Add(n, new Spot(nx, y), Move.Bridge, c, new Point(near, y + 1));
                bestCost = Math.Min(bestCost, c);
            }
            return bestCost;
        }

        void Ascend(Node n, int d)
        {
            int x = n.Spot.X, y = n.Spot.Y, nx = x + d, lead = d > 0 ? x + 2 : x - 1;
            if (!map.Solid(lead, y) || map.Hurts(lead, y)) return;
            digs.Clear();
            float cost = 0f;
            if (!Clear(lead, y - 1, ref cost) || !Clear(lead, y - 2, ref cost) || !Clear(lead, y - 3, ref cost)) return;
            if (!Clear(x, y - 3, ref cost) || !Clear(x + 1, y - 3, ref cost)) return;
            if (!Safe(nx, y - 1)) return;
            Add(n, new Spot(nx, y - 1), Move.Ascend, cost + WalkCost + 1.5f);
        }

        void Down(Node n)
        {
            int x = n.Spot.X, y = n.Spot.Y;
            if (n.PlacedCol == x || n.PlacedCol == x + 1) return;   // it would be standing on the block it just put there
            bool solidA = map.Blocks(x, y + 1), solidB = map.Blocks(x + 1, y + 1);
            digs.Clear();
            if (!solidA && !solidB)
            {
                // Only real platforms let you through; tables and the like don't.
                if ((map.Support(x, y + 1) && !Grid.Through(x, y + 1)) || (map.Support(x + 1, y + 1) && !Grid.Through(x + 1, y + 1))) return;
                if (FindLanding(x, y, true, out int land, out float fall))
                    Add(n, new Spot(x, land), Move.Drop, 8f + fall);
                return;
            }
            float cost = 0f;
            if (solidA && !Clear(x, y + 1, ref cost)) return;
            if (solidB && !Clear(x + 1, y + 1, ref cost)) return;
            if (!Safe(x, y + 1)) return;
            if (FindLanding(x, y + 1, false, out int to, out float f))
                Add(n, new Spot(x, to), Move.DigDown, cost + 8f + f);
        }

        void Pillar(Node n)
        {
            int x = n.Spot.X, y = n.Spot.Y;
            if (n.Blocks <= 0) return;
            // Build on the side the trip is heading, so a bridge can start from it.
            int first = rq.Goal.Heading(n.Spot) > 0 ? x + 1 : x, other = first == x ? x + 1 : x;
            int col;
            if (Free(first, y) && (map.Support(first, y + 1) || n.PlacedCol == first)) col = first;
            else if (Free(other, y) && (map.Support(other, y + 1) || n.PlacedCol == other)) col = other;
            else return;
            digs.Clear();
            float cost = 0f;
            for (int k = 3; k <= 4; k++) if (!Clear(x, y - k, ref cost) || !Clear(x + 1, y - k, ref cost)) return;
            if (!Safe(x, y - 1)) return;
            Add(n, new Spot(x, y - 1), Move.Pillar, cost + 34f, new Point(col, y));
        }

        // ---- the hook ----

        static readonly (float X, float Y)[] rays = Rays();
        static (float, float)[] Rays() { var r = new (float, float)[23]; for (int k = 0; k < r.Length; k++) { double a = -Math.PI + 0.05 + k * (Math.PI - 0.1) / (r.Length - 1); r[k] = ((float)Math.Cos(a), (float)Math.Sin(a)); } return r; }
        bool Wide(float cx, float cy) { int l = (int)((cx - 10f) / 16f), r = (int)((cx + 9.9f) / 16f), b = (int)((cy + 20.9f) / 16f); for (int y = (int)((cy - 21f) / 16f); y <= b; y++) for (int x = l; x <= r; x++) if (map.Blocks(x, y)) return false; return true; }
        static bool Holds(int x, int y) { Tile t = Main.tile[x, y]; return t.WallType > 0 || t.HasTile && Main.tileSolid[t.TileType]; }

        /// <summary>To a wall or a ceiling on the line, and there it stands on what is underfoot, or on one block it puts there.</summary>
        void Hooks(Node n)
        {
            if (n.Blocks < 4 || n.Spot.Y > Main.UnderworldLayer - 36 || InWater(n.Spot) || HeadUnder(n.Spot)) return;
            float cx = n.Spot.X * 16f + 16f, cy = (n.Spot.Y + 1) * 16f - 21f;
            foreach (var (rx, ry) in rays)
            {
                Point at = default; float far = 0f;
                for (float d = 0f; d < rq.Reach && at == default; d += 7f)
                {
                    float hx = cx + rx * d, hy = cy + ry * d; int x0 = (int)((hx - 5f) / 16f), x1 = (int)((hx + 5f) / 16f), y0 = (int)((hy - 5f) / 16f), y1 = (int)((hy + 5f) / 16f);
                    for (int x = x0; x <= x1 && at == default; x++) for (int y = y0; y <= y1; y++) if (map.Support(x, y) || Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.MinecartTrack) { at = new Point(x, y); far = d; break; }
                }
                if (at == default || far < 80f || !map.Inside(at.X, at.Y)) continue;
                // The body on the line, a bit at a time, along what is in the way like the real one.
                float bx = cx, by = cy, tx = at.X * 16f + 8f, ty = at.Y * 16f + (Main.tile[at.X, at.Y].IsHalfBlock ? 12f : 8f), way = 0f; bool good = true;
                for (int k = 0; k < 90 && good; k++)
                {
                    float dx = tx - bx, dy = ty - by, l = MathF.Sqrt(dx * dx + dy * dy); if (l < 1f) break; float s = Math.Min(8f, l) / l, ox = bx, oy = by; dx *= s; dy *= s;
                    if (Wide(bx + dx, by)) bx += dx; else if (dx > 0f) bx = Math.Max(bx, MathF.Floor((bx + dx + 10f) / 16f) * 16f - 10f); else bx = Math.Min(bx, MathF.Floor((bx + dx - 10f) / 16f) * 16f + 26f);
                    if (Wide(bx, by + dy)) by += dy; else if (dy > 0f) by = Math.Max(by, MathF.Floor((by + dy + 21f) / 16f) * 16f - 21f); else by = Math.Min(by, MathF.Floor((by + dy - 21f) / 16f) * 16f + 37f);
                    float moved = Math.Abs(bx - ox) + Math.Abs(by - oy); if (moved < 0.5f) break; way += 8f;
                    int c = (int)(bx / 16f), w = (int)(by / 16f); good = map.Inside(c, w - 4) && !map.Bad(c, w) && !map.Bad(c, w + 1) && !map.Wet(c, w) && !map.Hurts(c, w) && !map.Hurts(c, w + 1) && !map.Hurts(c, w - 1);
                }
                if (!good || way < 64f) continue;
                float px = bx - 10f, bottom = by + 21f; int left = (int)((px + 1f) / 16f), right = (int)((px + 19f) / 16f), foot = (int)Math.Ceiling((bottom - 0.5f) / 16f), col = (int)Math.Round((px - 6f) / 16f);
                var to = new Spot(col, foot - 1); if (to.Equals(n.Spot) || Math.Abs(to.X - n.Spot.X) + Math.Abs(to.Y - n.Spot.Y) < 5 || !BodyOpen(col, foot - 1) || !Safe(col, foot - 1)) continue;
                bool stands = map.Support(left, foot) || map.Support(right, foot); Point? block = null;
                if (stands) { if (map.Hurts(left, foot) || map.Hurts(right, foot)) continue; }
                else
                {
                    for (int x = left; x <= right && block == null; x++) if (!Main.tile[x, foot].HasTile && (Holds(x - 1, foot) || Holds(x + 1, foot) || Holds(x, foot + 1) || Main.tile[x, foot].WallType > 0)) block = new Point(x, foot);
                    if (block == null || Village.SomeoneAt(block.Value.X, foot)) continue;
                }
                digs.Clear(); hold = at; along = new Vector2(rx, ry);
                Add(n, to, Move.Hook, far / rq.Shot + way / rq.Pull + (stands ? 8f : 28f), block);
            }
        }
        Point hold; Vector2 along;

        void Jumps(Node n, int d)
        {
            int side = d < 0 ? 0 : 1;
            Leap(n, standing[side]);
            if (n.Run * d >= 4) Leap(n, running[side]);
        }

        void Leap(Node n, Tree t)
        {
            for (int a = 0; a < t.Hold.Length; a++) lands[a].Any = false;
            int mid = t.Tight ? map.Middle(n.Spot.X, n.Spot.Y) : -1;
            for (int k = t.Child[0]; k >= 0; k = t.Next[k]) Follow(n.Spot, t, k, mid);
            for (int a = 0; a < t.Hold.Length; a++)
            {
                if (!lands[a].Any) continue;
                Spot to = lands[a].To; digs.Clear();
                Add(n, to, Move.Jump, lands[a].Tick + 7f + LavaBelow((n.Spot.X + to.X) / 2, Math.Max(n.Spot.Y, to.Y) + 2), null, t.Hold[a]);
            }
        }

        /// <summary>Along one branch of the tree until something is in the way, or it comes down.</summary>
        void Follow(Spot s, Tree t, int k, int mid)
        {
            int x = s.X, y = s.Y;
            while (true)
            {
                ref readonly ArcEvent e = ref t.E[k];
                if (!e.Landing) { if (!(mid >= 0 ? map.OpenAt(mid + t.Off[k], x + e.X, y + e.Y) : map.Open(x + e.X, y + e.Y))) return; }
                else
                {
                    int row = y + e.Y; bool touches = false;
                    if (mid >= 0) { int i = mid + t.Off[k]; for (int c = e.X; c <= e.Right && !touches; c++) touches = map.SupportAt(i + c - e.X, x + c, row); }
                    else for (int c = x + e.X; c <= x + e.Right; c++) touches |= map.Support(c, row);
                    if (touches)
                    {
                        if (e.LandX == short.MinValue) return;
                        int lx = x + e.LandX;
                        if (!map.Support(lx, row) && !map.Support(lx + 1, row)) return;
                        if (map.Hurts(lx, row) || map.Hurts(lx + 1, row)) return;
                        var to = new Spot(lx, row - 1);
                        if (to.Equals(s) || !BodyOpen(lx, row - 1) || !Safe(lx, row - 1)) return;
                        if (row - 1 - y > rq.SafeFall - 6) return;
                        if (Rotten(lx, row)) return;
                        lands[t.First[k]] = (to, e.Tick, true);
                        return;
                    }
                }
                k = t.Child[k];
                if (k < 0) return;
                for (int o = t.Next[k]; o >= 0; o = t.Next[o]) Follow(s, t, o, mid);
            }
        }

        // ---- helpers ----

        /// <summary>A missed jump over lava is a death. A bridge or a detour is nearly always worth it.</summary>
        float LavaBelow(int x, int y)
        {
            for (int r = y; r < y + 40; r++)
            {
                if (!map.Inside(x, r) || map.Support(x, r)) return 0f;
                if (map.Bad(x, r)) return 160f;
            }
            return 0f;
        }

        bool Free(int x, int y) => (!Main.tile[x, y].HasTile || Main.tileCut[Main.tile[x, y].TileType]) && !Village.SomeoneAt(x, y);

        bool Clear(int x, int y, ref float cost)
        {
            if (!map.Inside(x, y) || map.Hurts(x, y) && !map.Solid(x, y)) return false;
            if (!map.Blocks(x, y)) return true;
            if (rq.Unbreakable.Contains(new Point(x, y))) return false;
            int t = map.Dig(x, y, rq.Pick, rq.DigTime);
            if (t < 0) return false;
            cost += t;
            digs.Add(new Point(x, y));
            return true;
        }

        bool BodyOpen(int x, int y)
        {
            for (int k = 0; k < 3; k++) if (map.Blocks(x, y - k) || map.Blocks(x + 1, y - k) || map.Hurts(x, y - k) || map.Hurts(x + 1, y - k)) return false;
            return true;
        }

        bool Snare(int x, int y) => map.Inside(x, y) && map.Hurts(x, y) && Main.tile[x, y].TileType is TileID.PressurePlates or TileID.Detonator or TileID.WeightedPressurePlate;

        bool Safe(int x, int y)
        {
            if (!map.Inside(x, y - 4) || !map.Inside(x + 1, y + 2)) return false;
            for (int k = -1; k < 3; k++) if (map.Bad(x, y - k) || map.Bad(x + 1, y - k)) return false;
            return true;
        }

        bool InWater(Spot s) => map.Wet(s.X, s.Y - 1) || map.Wet(s.X + 1, s.Y - 1);
        /// <summary>The row the water stands at where it is in it, or 99999. A puddle does not count, it is gone after a block or two.</summary>
        int WaterLevel(Spot s)
        {
            int x = map.Damp(s.X, s.Y) || map.Damp(s.X, s.Y - 1) ? s.X : map.Damp(s.X + 1, s.Y) || map.Damp(s.X + 1, s.Y - 1) ? s.X + 1 : -1; if (x < 0) return 99999;
            int y = map.Damp(x, s.Y) ? s.Y : s.Y - 1, top = y; while (y - top < 30 && map.Damp(x, top - 1)) top--;
            int low = y; while (low - top < 4 && map.Damp(x, low + 1)) low++;
            return low - top >= 2 ? top : 99999;
        }
        bool HeadUnder(Spot s) => map.Damp(s.X, s.Y - 2) || map.Damp(s.X + 1, s.Y - 2);

        /// <summary>Nothing but thin ice under both feet in that row: whoever comes down fast goes through it.</summary>
        bool Thin(int x, int r)
        {
            bool a = map.Support(x, r), b = map.Support(x + 1, r);
            return (a || b) && (a ? Grid.Thin(x, r) : !map.Blocks(x, r) && !map.Bad(x, r) && !map.Hurts(x, r)) && (b ? Grid.Thin(x + 1, r) : !map.Blocks(x + 1, r) && !map.Bad(x + 1, r) && !map.Hurts(x + 1, r));
        }
        /// <summary>A jump onto thin ice goes through it too. Only when there is something to land on not far below.</summary>
        bool Rotten(int x, int row)
        {
            if (Tune.Footing <= 0f || !Thin(x, row)) return false;
            for (int r = row + 1; r < row + 12; r++) { if (!map.Inside(x, r + 1) || map.Bad(x, r) || map.Bad(x + 1, r) || map.Hurts(x, r) || map.Hurts(x + 1, r)) return true; if ((map.Support(x, r) || map.Support(x + 1, r)) && !Thin(x, r)) return false; }
            return true;
        }

        /// <summary>Where a body starting in column x with feet at row y comes down.</summary>
        bool FindLanding(int x, int y, bool throughFirst, out int land, out float ticks)
        {
            land = 0; ticks = 0f;
            int waterRow = -1;
            for (int r = y + 1; ; r++)
            {
                if (!map.Inside(x, r + 1) || !map.Inside(x + 1, r + 1)) return false;
                bool passing = throughFirst && r == y + 1;   // dropping through the platform underfoot
                // Fast enough to go through thin ice, four rows down: what counts is what is under it.
                if (!passing && Tune.Footing > 0f && waterRow < 0 && r - y > 4 && Thin(x, r)) { if (r - y > rq.SafeFall) return false; continue; }
                if (!passing && (map.Support(x, r) || map.Support(x + 1, r)))
                {
                    if (map.Hurts(x, r) || map.Hurts(x + 1, r)) return false;
                    land = r - 1;
                    break;
                }
                if (map.Blocks(x, r) || map.Blocks(x + 1, r) || map.Bad(x, r) || map.Bad(x + 1, r)
                    || map.Hurts(x, r) || map.Hurts(x + 1, r)) return false;
                if (waterRow < 0 && map.Wet(x, r)) waterRow = r;
                if (waterRow < 0 && r - y > rq.SafeFall) return false;
                if (r - y > 120) return false;
            }
            if (map.Bad(x, land) || map.Bad(x + 1, land)) return false;
            int dry = (waterRow < 0 ? land : waterRow) - y;
            if (dry > 20) foreach (Point f in rq.Falls) if (Math.Abs(f.X - x) <= 2 && Math.Abs(f.Y - land) <= 3) return false;
            ticks = (float)Math.Sqrt(Math.Max(0, dry) * 16f * 2f / 0.4f);
            if (dry > 8) ticks = 25f + (dry - 8) * 1.6f;
            if (dry > 22) ticks += 40f;   // the hop at the end
            if (waterRow >= 0) ticks += (land - waterRow) * 6.4f + (land - waterRow > 4 ? 150f : 0f);
            if (waterRow >= 0 && land - waterRow > 9) return false;   // too deep to get back out in one breath
            return true;
        }

        /// <summary>What a step over hot ground counts for: more the less life there is to burn.</summary>
        public static float Toast(Player p) => Tune.Toast * (p.statLife < 120 ? 2f : 1f);
        public static bool Toasts(int x, int y) { Tile t = Main.tile[x, y]; return t.HasTile && t.TileType == Terraria.ID.TileID.HellstoneBrick && !t.IsActuated; }

        /// <summary>Room for something to fly or shoot: not a tunnel of its own size.</summary>
        static bool OpenAir(int x, int y)
        {
            if (x < 12 || x > Main.maxTilesX - 12 || y < 12) return false; int n = 0;
            if (!Main.tile[x - 4, y - 1].HasTile) n++; if (!Main.tile[x + 5, y - 1].HasTile) n++; if (!Main.tile[x, y - 6].HasTile) n++; if (!Main.tile[x - 4, y - 5].HasTile) n++; if (!Main.tile[x + 5, y - 5].HasTile) n++;
            return n >= 3;
        }
        void Add(Node from, Spot to, Move kind, float cost, Point? place = null, int hold = 0)
        {
            // Water runs after whoever digs down or sideways out of it. Up to the height it stands at, and only what is open and dry already stays dry.
            int level = Tune.Dive > 0f ? WaterLevel(to) : 99999;
            if (Tune.Dive > 0f && level == 99999 && from.Level < 99999 && digs.Count > 0) level = from.Level;
            bool deep = HeadUnder(to) || level <= to.Y - 2; float real = deep ? cost * 1.6f + 4f : cost;   // half of it is digging, and that goes as fast down there
            if (deep) cost = cost * 3f + 14f;   // slow, and air runs out: bridge over instead
            else if (InWater(to)) cost *= WaterFactor;
            // Don't hop into a pit without the blocks to climb out again.
            int depth = to.Y - from.Spot.Y;
            if (depth > 6 && kind is Move.Fall or Move.Drop or Move.Jump && depth > 6 && from.Blocks < depth) cost += 250f;
            int under = deep ? from.Under + (int)(Tune.Dive > 0f ? real : cost) : 0;
            if (under > (Tune.Dive > 0f ? (int)Tune.Dive : MaxUnderwater) && under > rq.AirUsed + rq.AirMore) return;
            if (rq.Penalties.TryGetValue((from.Spot, to), out float extra)) cost += extra;
            if (rq.Outside > 0f && to.Y < Main.worldSurface && Main.tile[to.X, to.Y - 1].WallType == 0) cost += rq.Outside * Math.Max(1, Math.Abs(to.X - from.Spot.X));
            // A spider nest: webs to get stuck in and what lives there. Only when there is no way around.
            if (Tune.Nest > 0f && Main.tile[to.X, to.Y - 1].WallType == Terraria.ID.WallID.SpiderUnsafe) cost += Tune.Nest * Math.Max(1, Math.Max(Math.Abs(to.X - from.Spot.X), Math.Abs(to.Y - from.Spot.Y)));
            // A pressure plate right next to where it comes down: one step too far and the ceiling explodes.
            if (kind is Move.Jump or Move.Fall or Move.DigDown && Tune.Plates > 0f)
                for (int k = -2; k <= 3; k++) if ((k < 0 || k > 1) && Snare(to.X + k, to.Y)) { cost += Tune.Plates; break; }
            // Hellstone Brick, the floor of every house down there, burns 30 life a second: around it, or over it on a few blocks.
            if (Tune.Toast > 0f && to.Y > Main.UnderworldLayer - 30 && !Buddy.Me.fireWalk && (Toasts(to.X, to.Y + 1) || Toasts(to.X + 1, to.Y + 1))) cost += Toast(Buddy.Me);
            foreach (Point t in map.Prickly) if (t.X >= to.X - 1 && t.X <= to.X + 2 && t.Y >= to.Y - 3 && t.Y <= to.Y + 1) { cost += 130f; break; }
            if (rq.Foes.Count > 0) cost += Toll.At(rq.Foes, to) * Math.Max(1, Math.Max(Math.Abs(to.X - from.Spot.X), Math.Abs(to.Y - from.Spot.Y)));
            if (rq.Danger.Count > 0)
                foreach (var d in rq.Danger) { int often = Math.Min(d.Times, 8) - 1; if (Math.Abs(d.At.X - to.X) < 7 + 4 * (often - 1) && Math.Abs(d.At.Y - to.Y) < 9 + 2 * (often - 1)) { cost += 45f * often; break; } }
            float g = from.G + cost;
            if (nodes.TryGetValue(to, out Node n))
            {
                if (n.Closed || n.G <= g) return;
            }
            else nodes[to] = n = new Node { Spot = to, H = Guess(to) };
            int dir = Math.Sign(to.X - from.Spot.X);
            n.Parent = from; n.G = g; n.Under = under; n.Level = level;
            n.Blocks = from.Blocks - (place.HasValue ? 1 : 0) + (kind == Move.Jump ? 0 : digs.Count);
            n.PlacedCol = place.HasValue ? place.Value.X : -1;
            n.Run = kind == Move.Walk && digs.Count == 0 ? (Math.Sign(from.Run) == dir ? from.Run + dir : dir) : 0;
            n.Step = new PathStep
            {
                Kind = kind, From = from.Spot, To = to, Cost = cost, Time = Tune.Dive > 0f ? real : cost, Deep = deep, Place = place, JumpHold = hold, Anchor = kind == Move.Hook ? this.hold : default, Ray = along,
                Digs = kind == Move.Jump || digs.Count == 0 ? Array.Empty<Point>() : digs.ToArray()
            };
            open.Enqueue(n, g + n.H * greed);
        }
    }
}
