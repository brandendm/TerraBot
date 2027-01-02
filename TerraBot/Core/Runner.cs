using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>The only things the bot can do to the game: the same inputs a player has.</summary>
    public struct Inputs
    {
        public int Dir;
        public bool Jump, Down, Up, Use, Heal, Interact, Hook;
        public Vector2? Aim;
    }

    /// <summary>Remembers where it died, so it stops walking back into the same fight.</summary>
    public static class Deathbed
    {
        static readonly List<(Point At, uint When)> all = new();
        const uint Memory = 60 * 60 * 6;
        public static void Clear() { all.Clear(); Falls.Clear(); }
        /// <summary>Where a fall did it.</summary>
        public static readonly List<Point> Falls = new();
        public static void Add(Spot s) => all.Add((new Point(s.X, s.Y), Main.GameUpdateCount));
        static bool Near(Point a, Point b) => Math.Abs(a.X - b.X) < 10 && Math.Abs(a.Y - b.Y) < 12;

        public static int Times(Point p)
        {
            int n = 0;
            foreach (var d in all) if (Main.GameUpdateCount - d.When < Memory && Near(d.At, p)) n++;
            return n;
        }

        /// <summary>Where it keeps dying, and how often. Twice is a place to be careful; the more often, the wider the berth and the longer it is remembered.</summary>
        public static List<(Point At, int Times)> Bad()
        {
            var bad = new List<(Point At, int Times)>();
            // A lost girl in the caves is a Nymph as soon as anybody gets near her, and she hits harder than all else down there. Wide around her.
            if (Tune.Knot > 0f) foreach (NPC n in Main.ActiveNPCs) if (n.type == Terraria.ID.NPCID.LostGirl) bad.Add((new Point((int)(n.Center.X / 16f), (int)(n.Center.Y / 16f)), 5));
            foreach (var d in all)
            {
                if (bad.Exists(b => Near(b.At, d.At))) continue;
                int now = 0, ever = 0; foreach (var o in all) if (Near(o.At, d.At)) { ever++; if (Main.GameUpdateCount - o.When < Memory) now++; }
                int n = ever >= 3 ? ever : now; if (n >= 2) bad.Add((d.At, n));
            }
            return bad;
        }
    }

    /// <summary>Follows paths: turns each step into inputs, notices when it goes wrong, and plans again.</summary>
    public class Runner
    {
        public Goal Goal { get; private set; }
        /// <summary>What it was sent to do, even while it is off getting air or blocks.</summary>
        public Goal Want => Goal is AirGoal or RestockGoal && mainGoal != null ? mainGoal : Goal;
        public List<PathStep> Steps { get; private set; } = new();
        public int Index { get; private set; }
        public bool Finished { get; private set; }
        public string Doing = "idle";
        public MoveStats Stats = MoveStats.Default;
        public bool Synchronous;
        public static float ThinkTicks;
        int thought, asked;

        // Counters for the log and the overlay.
        public int Plans, Replans, TilesDug, BlocksPlaced, Deaths, Stuck;
        public double PlanMillis;
        /// <summary>Go underground rather than over the surface at night. Only for trips that are headed down anyway.</summary>
        public bool AvoidNights;

        readonly Dictionary<(Spot, Spot), float> penalties = new();
        readonly Dictionary<Point, int> swings = new();
        readonly HashSet<Point> unbreakable = new();
        Task<PathResult> planning;
        bool planAppends;
        Spot planStart;
        bool pathReachesGoal;
        int stepTicks, idleTicks, jumpHold, jumpTicks, fails, emptyPlans;
        bool jumping, landed;
        int runUp;
        Point lastDig;
        int lastUseTime;

        /// <summary>Standing still until the planner answers.</summary>
        public bool Waiting => planning != null && !planning.IsCompleted && Current == null;
        public PathStep Current => Index < Steps.Count ? Steps[Index] : null;

        public void Begin(Goal goal)
        {
            pilot.Drop(); Goal = goal;
            mainGoal = null;
            Finished = false;
            penalties.Clear();
            unbreakable.Clear();
            emptyPlans = 0; Pacing = 0; stale.Clear(); starts.Clear();
            Forget();
            BotLog.Write($"goal set: {Describe(goal)}");
        }

        static string Describe(Goal g) => g switch
        {
            ColumnGoal c => $"column {c.X}",
            SpotGoal s => $"spot {s.Target}",
            RestockGoal => "blocks",
            AirGoal => "air",
            _ => g?.GetType().Name ?? "none"
        };

        /// <summary>Drop the current path, e.g. after the player had control.</summary>
        public void Forget()
        {
            Steps = new List<PathStep>();
            oldTail = null; rejoin = null;
            Index = 0; planning = null; jumping = false; stepTicks = 0; idleTicks = 0; pathReachesGoal = false; landed = false; runUp = 0; offTicks = 0; rewinds = 0;
        }

        /// <summary>
        /// Pushed off the path but the rest of it is still fine: find the short way back on instead of planning it all again.
        /// </summary>
        public void Rejoin(int skip = 0)
        {
            if (Goal == null) { Forget(); return; }
            if (Tune.Hold > 0f && skip == 0)
            {
                // Already working out a way from right here: let it finish. Something behind a wall that made it flinch every few ticks threw each one away, and it stood there for 90 seconds.
                if (Tune.Flinch > 0f && Steps.Count == 0 && planning != null && !planAppends) { Spot now = Where(Buddy.Me); int near = Tune.Flinch > 1f ? 4 : 1; if (Math.Abs(planStart.X - now.X) <= Math.Min(near, 3) && Math.Abs(planStart.Y - now.Y) <= near) return; }   // hopping about on the spot is still that spot
                // Hopping where the route goes on: it comes down again, and then the route is still good.
                if (Tune.Flinch > 1f && Current is { } on && !Grounded(Buddy.Me)) { Spot air = Where(Buddy.Me); if (Math.Abs(on.From.X - air.X) <= 3 && on.From.Y - air.Y is >= 0 and <= 5) { stepTicks = idleTicks = offTicks = 0; return; } }
                // Interrupted again before it was back on the path: what it was heading for is still the same.
                if (Steps.Count == 0 && (oldTail ?? held) is { } keep) { bool r = oldReaches; Forget(); oldTail = held = keep; oldReaches = r; return; }
                // Dodged, and still next to the path: just carry on from there.
                Player p = Buddy.Me; Spot here = Where(p);
                for (int k = Math.Min(Steps.Count - 1, Index + 8); k >= Math.Max(0, Index - 3); k--)
                    if (Grounded(p) && Close(here, Steps[k].From) && Steps[k].Kind is not Move.Jump && (here.X == Steps[k].From.X || !InTheWay(Steps[k].From, out _))) { Index = k; stepTicks = idleTicks = offTicks = runUp = 0; jumping = landed = false; return; }
            }
            if (Steps.Count - Index - skip < 4) { Forget(); return; }
            var tail = Steps.GetRange(Index + skip, Steps.Count - Index - skip);
            bool reaches = pathReachesGoal;
            Forget();
            oldTail = held = tail; oldReaches = reaches;
        }
        List<PathStep> oldTail, held;   // held: what the search for the way back is about
        bool oldReaches;
        RejoinGoal rejoin;

        public static Spot Where(Player p)
        {
            int col = (int)Math.Round((p.position.X - 6f) / 16f);
            int row = (int)Math.Floor((p.position.Y + p.height + 2f) / 16f) - 1;
            return new Spot(col, row);
        }

        public readonly Zip zip = new();
        static bool Grounded(Player p) => p.velocity.Y == 0f;
        int aloft;
        /// <summary>The spot right below, if the ground is at most six rows down.</summary>
        static Spot? Landing(Spot at)
        {
            for (int y = at.Y; y <= at.Y + 6; y++) if (Grid.Support(at.X, y + 1) || Grid.Support(at.X + 1, y + 1)) return new Spot(at.X, y);
            return null;
        }

        public void OnDeath(Player p, string cause, string doing)
        {
            Deaths++;
            Deathbed.Add(Where(p));
            if (cause.StartsWith("fall")) { Spot at = Where(p); Deathbed.Falls.Add(new Point(at.X, at.Y)); }
            BotLog.Write($"died at {Where(p)} while {doing}: {cause}", true);
            Forget();
        }

        /// <summary>
        /// Digging down a hole just wide enough for itself: two blocks over its head, and nothing drops in after it.
        /// Only with more digging down ahead, and only once a hole, unless the lid is gone.
        /// </summary>
        bool Lid(Player p, Spot here, ref Inputs io)
        {
            if (Tune.Cap <= 0f || !Grounded(p) || p.wet && (Tune.Plug <= 0f || p.lavaWet) || lidTicks > 60 * 2 && Main.GameUpdateCount - lidAt < 60 * 8 || Current is not { Kind: Move.DigDown } || Pack.FillerCount(p) < 12) return false;
            for (int k = 1; k <= 3; k++) if (Index + k >= Steps.Count || Steps[Index + k].Kind != Move.DigDown) return false;
            int x = here.X, y = here.Y - 4; if (!Grid.InBounds(x, y - 3)) return false;
            // Its own narrow hole, from the feet to above the lid.
            for (int h = 0; h <= 5; h++) if (!Grid.Solid(x - 1, here.Y - h) || !Grid.Solid(x + 2, here.Y - h)) return false;
            for (int h = 0; h <= 3; h++) if (Grid.Blocks(x, here.Y - h) || Grid.Blocks(x + 1, here.Y - h)) return false;
            int open = Free(x, y) ? x : Free(x + 1, y) ? x + 1 : -1; if (open < 0) return false;
            // Closed further up already?
            if (Free(x, y) && Free(x + 1, y)) for (int h = 1; h <= 60; h++) { if (!Grid.InBounds(x, y - h)) break; if (Grid.Blocks(x, y - h) && Grid.Blocks(x + 1, y - h)) return false; if (!Grid.Solid(x - 1, y - h) || !Grid.Solid(x + 2, y - h)) break; }
            if (Main.GameUpdateCount - lidAt > 60 * 8) lidTicks = 0; lidAt = Main.GameUpdateCount; lidTicks++;
            io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(x), Stats.Slow);
            if (Pack.Hold(p, Pack.FillerSlot(p))) { io.Aim = new Vector2(open * 16 + 8, y * 16 + 8); io.Use = true; }
            return true;
        }
        static bool Free(int x, int y) { Tile t = Main.tile[x, y]; return !t.HasTile && (t.LiquidAmount == 0 || Tune.Plug > 0f && t.LiquidType == Terraria.ID.LiquidID.Water); }
        uint lidAt; int lidTicks;

        /// <summary>The hook's turn. True when it did the steering, or just came down somewhere.</summary>
        bool Swing(Player p, ref Inputs io)
        {
            if (zip.Tick(p, Steps, Index, Stats, ref io, out int land)) { Doing = "swinging on the hook"; idleTicks = stepTicks = offTicks = 0; return true; }
            if (zip.Flop) { zip.Flop = false; if (Current is { Kind: Move.Hook } s) { penalties[(s.From, s.To)] = penalties.GetValueOrDefault((s.From, s.To)) + 600f; Fail(p, "the hook found no hold"); } return false; }
            if (land == -2 && Current is { Kind: Move.Hook } off) { penalties[(off.From, off.To)] = penalties.GetValueOrDefault((off.From, off.To)) + 600f; Forget(); return true; }
            if (land >= 0) { Index = land + 1; stepTicks = idleTicks = offTicks = fails = runUp = 0; jumping = landed = false; return true; }
            if (land == -2) { Rejoin(); return true; }
            return false;
        }

        public readonly Wheel pilot = new();
        public readonly Rungs rungs = new();
        /// <summary>The same for going up a building from platform to platform.</summary>
        bool Rung(Player p, ref Inputs io)
        {
            var mine = io; if (!rungs.Tick(p, Steps, Index, ref mine, out int land) && land == -1) return false; io = mine; Doing = "up through the platforms"; idleTicks = stepTicks = offTicks = 0;
            if (land >= 0) { Index = land + 1; fails = runUp = 0; jumping = landed = false; } else if (land == -2) Rejoin(); return true;
        }

        public Inputs Tick(Player p)
        {
            var io = new Inputs();
            if (Goal == null || Finished) { Doing = "idle"; return io; }

            Spot here = Where(p);
            CollectPlan(p, here);
            if (zip.Busy && Swing(p, ref io)) return io;
            if (rungs.Busy && Rung(p, ref io)) return io;
            bool noAir = Grid.HeadUnder(p);
            if (Goal is not AirGoal && noAir && NeedsAir(p))
            {
                if (Goal is not RestockGoal) mainGoal = Goal;
                Goal = new AirGoal();
                emptyPlans = 0; Forget();
                BotLog.Write("low on air, heading up", true);
            }
            else if (Goal is AirGoal && Grounded(p) && !noAir && p.breath > p.breathMax * 0.8f)
            {
                if (mainGoal != null) { Goal = mainGoal; emptyPlans = 0; Forget(); }
            }
            else if (Goal is AirGoal && Current == null && planning == null && !noAir) { Doing = "catching breath"; return io; }

            if (Goal is RestockGoal && Grounded(p) && (Goal.Done(here) || Pack.FillerCount(p) >= 45))
            {
                stocking = true;
                if (Harvest(p, here, ref io, true)) { Doing = "restocking blocks"; return io; }
                Forget(); emptyPlans = 0;
                // This spot is used up: find the next one until there is a proper stock.
                if (Pack.FillerCount(p) < 45 && restockStops++ < 25 && Main.GameUpdateCount < restockEnds) { ((RestockGoal)Goal).Used.Add(here); return io; }
                Goal = mainGoal;
                if (Pack.FillerCount(p) < restockFrom + 12) restockAfter = Main.GameUpdateCount + 5400;   // slim pickings, stop bothering
                BotLog.Write($"restocked to {Pack.FillerCount(p)} blocks, back to the trip");
            }
            if (Goal is not RestockGoal and not AirGoal && Grounded(p) && Main.GameUpdateCount > restockAfter)
            {
                int have = Pack.FillerCount(p);
                if (emptyPlans >= 4 && planning == null && have < 20) Restock(here, "stuck without blocks");
                else if (have < 25 && BlocksNeeded(45) > have) Restock(here, "not enough blocks for what's ahead");
            }
            if (Goal is RestockGoal && (emptyPlans >= 3 || Main.GameUpdateCount > restockEnds + 1200)) { restockAfter = Main.GameUpdateCount + 5400; Goal = mainGoal; emptyPlans = 0; Forget(); BotLog.Write("found nothing to restock with", true); }
            if (Goal is not RestockGoal and not AirGoal && Grounded(p) && Goal.Done(here))
            {
                Finished = true; Doing = "arrived";
                BotLog.Write($"arrived at {here}", true);
                return io;
            }

            if (!pilot.Busy) Advance(p, here);
            // Somebody new stands on the way ahead: think again. Once for each time it gets worse, not for ever about the same one.
            if (Tune.Tally > 0f && Main.hardMode && Current != null && planning == null && Grounded(p) && !zip.Busy && !jumping && Goal is not AirGoal and not RestockGoal && Main.GameUpdateCount % 30 == 0)
            {
                var foes = Toll.List(p); float t = 0f; if (foes.Count > 0) for (int k = Index; k < Math.Min(Steps.Count, Index + 30); k++) t += Toll.At(foes, Steps[k].To) * Math.Max(1, Math.Abs(Steps[k].To.X - Steps[k].From.X));
                if (t > tolled + Tune.Tally * 0.3f && Main.GameUpdateCount > tollAt) { tollAt = Main.GameUpdateCount + 300; tolled = t; Detours++; if (Detours < 40 || Detours % 20 == 0) BotLog.Write($"toll {t:0} on the way ahead with {p.statLife} life, {foes.Count} about: thinks again"); Forget(); }
                else tolled = Math.Min(tolled, t);
            }
            if (Current == null)
            {
                if (planning == null && (Grounded(p) || p.wet)) StartPlan(p, here, false);
                // Hopping on the spot in a fight it may never be seen standing: think from where it comes down.
                else if (planning == null && Tune.Flinch > 1f && ++aloft > 20 && Landing(here) is { } down) { aloft = 0; StartPlan(p, down, false); }
                Doing = "planning";

                return io;
            }

            // Plan the next stretch before this one runs out.
            if (!pathReachesGoal && planning == null && emptyPlans == 0 && Steps.Count - Index < 30) StartPlan(p, Steps[^1].To, true);

            if (Tune.Wheel > 0f && Goal is not AirGoal and not RestockGoal && !zip.Busy && !rungs.Busy && !jumping || pilot.Busy)
            {
                int at = pilot.Tick(p, here, Steps, Index, Synchronous, ref io); if (at == -2) { Doing = "the network drives"; stepTicks = idleTicks = offTicks = 0; return io; }
                if (at == -3) { Forget(); return io; } if (at >= 0) { Index = Math.Min(at, Steps.Count); stepTicks = idleTicks = offTicks = fails = runUp = 0; jumping = landed = false; return io; }
            }
            if (!noAir && Harvest(p, here, ref io)) { Doing = "gathering blocks"; return io; }
            if (Lid(p, here, ref io)) { if (lidTicks == 1) BotLog.Write($"a lid on the hole at {here}"); Doing = "closing the hole overhead"; return io; }
            Follow(p, here, ref io);
            if (Rung(p, ref io)) return io;
            if (Swing(p, ref io)) return io;
            Watch(p, here);
            if (p.statLife < p.statLifeMax2 * 0.4f && p.potionDelay == 0) io.Heal = true;
            return io;
        }

        /// <summary>What the rest of the plan is supposed to take, in ticks, and whether it gets there.</summary>
        public float Left() { float t = 0f; for (int k = Index; k < Steps.Count; k++) t += Steps[k].Cost; return t; }
        public bool Reaches => pathReachesGoal;
        /// <summary>Ticks until the path it is on gets the head out of the water. Very many if it doesn't.</summary>
        public int DryIn()
        {
            float t = 0f;
            for (int k = Index; k < Steps.Count; k++) { t += Steps[k].Time; if (!(Tune.Dive > 0f ? Steps[k].Deep : Grid.HeadUnder(Steps[k].To.X, Steps[k].To.Y))) return (int)t; if (t > 1400f) break; }
            return 99999;
        }
        /// <summary>The next stretch of hot ground on the way: how many ticks until it, how many on it. False when there is none soon, or the path ends in the middle of it.</summary>
        public bool HotStretch(out float until, out float on)
        {
            until = 0f; on = 0f; bool any = false;
            for (int k = Index; k < Steps.Count && k < Index + 60; k++)
            {
                Spot s = Steps[k].To; bool hot = PathFinder.Toasts(s.X, s.Y + 1) || PathFinder.Toasts(s.X + 1, s.Y + 1);
                if (hot) { any = true; on += Math.Max(5f, Steps[k].Cost - PathFinder.Toast(Buddy.Me)); }
                else if (any) return true;
                else if ((until += Steps[k].Cost) > 60f) return false;
            }
            return false;
        }
        /// <summary>Air left, in ticks: one breath every seven.</summary>
        public static int AirLeft(Player p) => p.breath * 7;
        /// <summary>Time to look for air? Not while the way ahead comes out in time.</summary>
        /// <summary>
        /// Out the other side rather than back: when what is left is no more than what lies behind, and the breath holds, or life makes up for the last bit.
        /// Without air it is two life every seven ticks, and that heals. Turning back means doing all of it again.
        /// </summary>
        public bool Through(Player p, int dry)
        {
            if (dry > 9999) return false; int spent = Math.Max(0, 1400 - AirLeft(p)), life = Math.Max(0, p.statLife - 90) / 2 * 7;
            return dry * 1.15f + 40f < AirLeft(p) + (dry < spent * 1.6f ? Math.Min(life, 260) : 0);
        }
        public bool NeedsAir(Player p)
        {
            if (Surface.ByHook(p) is > 0 and int hook) return AirLeft(p) < hook * 1.3f + 90;
            if (Tune.Lungs > 0f)
            {
                if (p.breath >= p.breathMax * 0.75f) return false; int out_ = DryIn(), air = AirLeft(p); if (Steps.Count <= Index && planning != null && air > 700) return false;   // thinking
                if (out_ <= 9999) return out_ * 1.15f + 60f > air && !Through(p, out_);
                // The goal itself is under water: there, and some way up again.
                if (pathReachesGoal && Steps.Count > Index) { float t = 0f; for (int k = Index; k < Steps.Count; k++) t += Steps[k].Time; return t * 1.15f + 360f > air; }
                return air < 850;
            }
            return p.breath < p.breathMax * 0.75f;
        }

        // ---- planning ----

        void StartPlan(Player p, Spot from, bool append)
        {
            int pick = Pack.BestPick(p);
            var rq = new PathRequest
            {
                Start = from, Goal = Goal, Stats = Stats, SafeFall = Stash.SafeFall(p),
                Pick = pick < 0 ? 0 : p.inventory[pick].pick,
                DigTime = pick < 0 ? 15 : Math.Max(3, (int)(p.inventory[pick].useTime * p.pickSpeed)),
                Blocks = Pack.FillerCount(p), Reach = Tune.Route > 0f && Tune.Hook > 0f ? Math.Max(0f, Zip.Reach(p.miscEquips[4]) - 16f) : 0f, Shot = Math.Max(6f, p.miscEquips[4].shootSpeed), Pull = Zip.Speed(p.miscEquips[4]),
                Rough = emptyPlans == 0, Stale = Pacing > 0 ? new List<Spot>(stale) : null,
                AirMore = Tune.Lungs > 1f ? Math.Max(200, AirLeft(p) + Math.Max(0, p.statLife - 60) / 2 * 7) : 200,
                AirUsed = Goal is AirGoal ? 0 : Grid.HeadUnder(from.X, from.Y) ? Tune.Dive > 0f ? (append ? 560 : Math.Max(0, 1400 - AirLeft(p))) : (append ? 200 : Math.Max(0, 500 - p.breath * 5 / 2)) : 0,
                StayDry = Goal is not AirGoal && emptyPlans < 3 && !Grid.HeadUnder(from.X, from.Y),
                MaxNodes = 14000 << (Want is BankGoal || Pacing > 0 ? 0 : Math.Min(emptyPlans, 2)),
                Greed = Goal.Greed * (1 << Math.Min(emptyPlans, 4)),
                Penalties = new Dictionary<(Spot, Spot), float>(penalties),
                Unbreakable = new HashSet<Point>(unbreakable), Danger = Menace(p), Foes = Main.hardMode ? Toll.List(p) : new(), Falls = Tune.Footing > 0f ? new List<Point>(Deathbed.Falls) : new List<Point>(),
                Outside = Main.dayTime || !AvoidNights ? 0f : Main.bloodMoon ? Tune.BloodNight : Tune.Night
            };
            rejoin = null;
            if (!append && oldTail != null)
            {
                rejoin = new RejoinGoal();
                for (int k = 0; k < Math.Min(oldTail.Count, 70); k++) rejoin.Steps[oldTail[k].To] = k;
                rq.Goal = rejoin; rq.MaxNodes = 2500; rq.Greed = 1f;
            }
            planAppends = append; planStart = from; thought = 0;   // a new question is thought about from the start, as in the real game
            if (Synchronous) planning = Task.FromResult(new PathFinder(rq).Find());
            else planning = Task.Run(() => new PathFinder(rq).Find());
        }

        float tolled; uint tollAt; public static int Detours;
        /// <summary>Where it has died before, and what stands about on the screen and hits hard.</summary>
        static List<(Point, int)> Menace(Player p)
        {
            var l = Deathbed.Bad(); if (Tune.Wary <= 0f || !Main.hardMode) return l; l = new(l);
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.boss || Math.Abs(n.Center.X - p.Center.X) > 960f || Math.Abs(n.Center.Y - p.Center.Y) > 540f) continue;
                if (n.damage - p.statDefense * 0.5f >= p.statLifeMax2 * Tune.Wary) l.Add((new Point((int)(n.Center.X / 16), (int)(n.Bottom.Y / 16) - 1), 3));
            }
            return l;
        }

        /// <summary>How often a plan has led back to where it came from since the last one that got somewhere.</summary>
        public int Pacing { get; private set; }
        readonly List<(Spot At, uint When)> starts = new(); readonly List<Spot> stale = new();

        void CollectPlan(Player p, Spot here)
        {
            if (planning == null) { asked = 0; return; }
            if (!planning.IsCompleted) { if (Tune.Flinch > 0f && ++asked > 60 * 8) { asked = 0; planning = null; rejoin = null; oldTail = held = null; BotLog.Write("the planner has not answered for 8 seconds, asking again", true); } return; }
            asked = 0;
            // Tests plan instantly; this makes them pay for thinking the way the real game does.
            if (ThinkTicks > 0f && Synchronous && ++thought < 1 + planning.Result.Expanded * ThinkTicks) return;
            thought = 0;
            Task<PathResult> t = planning;
            planning = null;
            if (t.IsFaulted) { BotLog.Write("planner error: " + t.Exception?.InnerException, true); return; }
            PathResult r = t.Result;
            Plans++; PlanMillis += r.Millis;
            if (rejoin != null)
            {
                var tail = oldTail; var goal = rejoin; bool reaches = oldReaches;
                rejoin = null; oldTail = held = null;
                if (r.ReachesGoal && tail != null && goal.Steps.TryGetValue(r.End, out int at))
                {
                    Steps = r.Steps; Steps.AddRange(tail.GetRange(at + 1, tail.Count - at - 1));
                    Index = 0; stepTicks = 0; jumping = false; pathReachesGoal = reaches; emptyPlans = 0;
                }
                return;   // otherwise the next tick plans from scratch
            }
            if (r.Expanded <= 60 && !r.ReachesGoal && Village.Home(planStart.X, planStart.Y)) Village.LetOut();
            BotLog.Write($"plan {(planAppends ? "ahead " : "")}{planStart}->{r.End} steps={r.Steps.Count} nodes={r.Expanded} {r.Millis:0}ms goal={r.ReachesGoal}");
            // A partial path only counts if it ends up closer, otherwise it is just pacing back and forth.
            bool gains = r.ReachesGoal || (r.Steps.Count > 0 && Goal.Estimate(r.End) < Goal.Estimate(planStart) - 10f);
            if (!gains && (planAppends || emptyPlans < 5)) { emptyPlans++; return; }
            if (r.Steps.Count == 0)
            {
                emptyPlans++;
                if (emptyPlans == 7) { penalties.Clear(); unbreakable.Clear(); BotLog.Write("no way on from " + planStart + ", clearing what I thought was impossible", true); }
                return;
            }
            emptyPlans = gains ? 0 : emptyPlans + 1;
            // Back to where it just came from: pacing. Those places don't count as progress any more.
            if (!r.ReachesGoal && !planAppends && Tune.Hold > 0f)
            {
                starts.RemoveAll(q => Main.GameUpdateCount - q.When > 1800);
                if (starts.Exists(q => Math.Abs(q.At.X - r.End.X) + Math.Abs(q.At.Y - r.End.Y) < 5)) { Pacing++; if (stale.Count < 24) { stale.Add(r.End); stale.Add(planStart); } }
                starts.Add((planStart, Main.GameUpdateCount));
            }
            else if (r.ReachesGoal) { Pacing = 0; stale.Clear(); starts.Clear(); }
            if (planAppends && Steps.Count > 0 && Steps[^1].To.Equals(planStart)) Steps.AddRange(r.Steps);
            else { Steps = r.Steps; Index = 0; stepTicks = 0; jumping = false; }
            pathReachesGoal = r.ReachesGoal;
            if (Index > 400) { Steps.RemoveRange(0, Index - 5); Index = 5; }
        }

        void Fail(Player p, string why)
        {
            PathStep s = Current;
            Replans++; fails++;
            BotLog.Write($"replan: {why}; at {Where(p)} pos=({p.position.X:0.0},{p.position.Y:0.0}) vel=({p.velocity.X:0.00},{p.velocity.Y:0.00})"
                + (s == null ? "" : $" step={s.Kind} {s.From}->{s.To} ticks={stepTicks} hold={p.HeldItem.Name}/{p.itemAnimation} aim=({Player.tileTargetX},{Player.tileTargetY}) place={s.Place} dig={(FirstDig(s, out Point q) ? q.ToString() : "-")}"));
            if (s != null)
            {
                var key = (s.From, s.To);
                penalties[key] = (penalties.TryGetValue(key, out float old) ? old * 2f : 60f) + 60f;
            }
            bool again = Main.GameUpdateCount - lastFail < 240;
            lastFail = Main.GameUpdateCount;
            if (again) Forget(); else Rejoin(1);
        }

        // ---- following ----

        bool At(Player p, Spot here, PathStep s, float slack)
            => here.Y == s.To.Y && Math.Abs(p.position.X - Steer.ColumnX(s.To.X)) <= slack && Grounded(p);

        void Advance(Player p, Spot here)
        {
            for (int k = Math.Min(Steps.Count - 1, Index + 6); k >= Index; k--)
            {
                PathStep s = Steps[k];
                PathStep next = k + 1 < Steps.Count ? Steps[k + 1] : null;
                bool exact = next != null && next.Kind is Move.DigDown or Move.Drop or Move.Pillar or Move.Hook;
                if (!At(p, here, s, exact ? 6f : 7.9f)) continue;
                if (Clock != null) { string key = s.Kind + (s.Digs.Length > 0 ? " dig" + Math.Min(4, s.Digs.Length) : "") + (s.Place.HasValue ? " place" : ""); var v = Clock.GetValueOrDefault(key); Clock[key] = (v.n + 1, v.t + stepTicks); }
                Index = k + 1; stepTicks = 0; idleTicks = 0; jumping = false; landed = false; fails = 0; runUp = 0;
                return;
            }
        }

        /// <summary>For tests: how long each kind of step takes.</summary>
        public static Dictionary<string, (int n, long t)> Clock;

        void Follow(Player p, Spot here, ref Inputs io)
        {
            PathStep s = Current;
            stepTicks++;
            Doing = s.Kind.ToString().ToLowerInvariant();
            float x = p.position.X, vx = p.velocity.X;
            bool ground = Grounded(p);
            float slow = ground ? Stats.Slow : Stats.Slow * 0.5f;
            float fromX = Steer.ColumnX(s.From.X), toX = Steer.ColumnX(s.To.X);

            bool blocked = FirstDig(s, out _);
            if (Tune.Body > 0f && ground && !blocked && Outdated(p, s) is string gone) { Fail(p, gone); return; }
            if (s.Place is Point need && !Grid.Support(need.X, need.Y) && Pack.FillerCount(p) == 0)
            {
                BotLog.Write("out of blocks, planning without them");
                stocking = true;
                Forget();
                return;
            }
            bool needsBlock = s.Place.HasValue && !Grid.Support(s.Place.Value.X, s.Place.Value.Y);

            switch (s.Kind)
            {
                case Move.Walk:
                case Move.Ascend:
                case Move.Bridge:
                    if (blocked || needsBlock) io.Dir = Steer.To(x, vx, fromX, slow);
                    else if (KeepsGoing(s)) io.Dir = Math.Sign(s.To.X - s.From.X);
                    else io.Dir = Steer.To(x, vx, toX, slow);
                    // The automatic step-up can miss on odd slopes; a small hop always works.
                    if (!blocked && !needsBlock && s.Kind != Move.Bridge && ground && idleTicks > 12) io.Jump = true;
                    if (!ground && jumpTicks++ < 6 && idleTicks > 12) io.Jump = true;
                    // On a slope or half block the feet sit inside the cell to fill: hop and place under them.
                    if (needsBlock && p.position.Y + p.height > s.Place.Value.Y * 16f + 0.5f)
                        io.Jump = ground ? p.releaseJump && Math.Abs(x - fromX) < 6f : jumpTicks < 5;
                    if (ground) jumpTicks = 0;
                    break;

                case Move.Fall:
                    io.Dir = Steer.To(x, vx, blocked ? fromX : toX, slow);
                    break;

                case Move.Drop:
                    io.Dir = Steer.To(x, vx, toX, slow);
                    if (ground ? Math.Abs(x - toX) < 5f : here.Y < s.From.Y + 1) io.Down = true;
                    break;

                case Move.DigDown:
                    io.Dir = Steer.To(x, vx, toX, slow);
                    if (!blocked && ground && Math.Abs(x - toX) < 5f) io.Down = true;
                    break;

                case Move.Pillar:
                    io.Dir = Steer.To(x, vx, toX, slow);
                    if (ground && !blocked && needsBlock && Math.Abs(x - toX) < 6f && Math.Abs(vx) < 1f && p.releaseJump) { io.Jump = true; jumpTicks = 0; }
                    else if (!ground && p.velocity.Y < 0f && ++jumpTicks < Tune.Hop) io.Jump = true;   // two blocks up is enough to put one under the feet
                    break;

                case Move.Hook:   // the throw itself is up to Zip
                    io.Dir = Steer.To(x, vx, fromX, slow);
                    break;

                case Move.Jump:
                    DoJump(p, s, ref io, ground);
                    break;
            }

            // Standing on the water itself: down is the only way in.
            if (ground && (p.waterWalk || p.waterWalk2) && s.Kind is Move.Fall or Move.Drop or Move.DigDown && ground && s.To.Y > here.Y && !Grid.Support(here.X, here.Y + 1) && !Grid.Support(here.X + 1, here.Y + 1) && (Grid.Wet(here.X, here.Y + 1) || Grid.Wet(here.X + 1, here.Y + 1)) && !Grid.BadLiquid(here.X, here.Y + 1) && !Grid.BadLiquid(here.X + 1, here.Y + 1)) io.Down = true;

            if (s.Kind != Move.Hook && (s.Kind != Move.Jump || !jumping)) Work(p, s, ref io);
        }

        /// <summary>The world is not what it was when this step was planned: no use jumping at it. Null when all is well.</summary>
        static string Outdated(Player p, PathStep s)
        {
            if (s.Place is Point c)
            {
                if (s.Kind == Move.Hook || s.Kind is not Move.Pillar and not Move.Bridge || Grid.Support(c.X, c.Y) || Holds(c.X, c.Y)) return null;
                // Nothing to stick the block to. Under the other foot there may be.
                int o = c.X == s.From.X ? s.From.X + 1 : s.From.X;
                if (s.Kind == Move.Pillar && !Grid.Solid(o, c.Y) && Holds(o, c.Y)) { s.Place = new Point(o, c.Y); return null; }
                return "nothing to put a block against";
            }
            if (s.Kind is Move.Walk or Move.Ascend && !p.wet && !p.waterWalk && !p.waterWalk2 && !Grid.Support(s.To.X, s.To.Y + 1) && !Grid.Support(s.To.X + 1, s.To.Y + 1)) return "the floor there is gone";
            return null;
        }
        /// <summary>Does a block stay put here?</summary>
        static bool Holds(int x, int y) => Main.tile[x, y].WallType > 0 || Grid.Support(x - 1, y) || Grid.Support(x + 1, y) || Grid.Support(x, y + 1) || Grid.Support(x, y - 1);

        /// <summary>Busy putting blocks under itself: a bow in the hand now means another hop for nothing.</summary>
        public bool Placing => Current is { Kind: Move.Pillar or Move.Bridge, Place: Point c } && !Grid.Support(c.X, c.Y);

        /// <summary>No need to brake if the next step carries on the same way.</summary>
        bool KeepsGoing(PathStep s)
        {
            if (Index + 1 >= Steps.Count) return false;
            PathStep n = Steps[Index + 1];
            int d = Math.Sign(s.To.X - s.From.X);
            if (n.Kind == Move.Hook || Math.Sign(n.To.X - n.From.X) != d) return false;
            if (n.Kind == Move.Bridge) return Grid.Support(n.Place.Value.X, n.Place.Value.Y);
            return !FirstDig(n, out _);
        }

        void DoJump(Player p, PathStep s, ref Inputs io, bool ground)
        {
            float toX = Steer.ColumnX(s.To.X);
            int d = Math.Sign(s.To.X - s.From.X);
            if (jumping)
            {
                jumpTicks++;
                if (ground && jumpTicks > 2)
                {
                    jumping = false;
                    if (Where(p).Y != s.To.Y || Math.Abs(p.position.X - toX) > 16f) { Fail(p, "landed in the wrong place"); return; }
                    landed = true;
                }
                io.Jump = jumping && jumpTicks < jumpHold;
                io.Dir = Steer.To(p.position.X, p.velocity.X, toX, Stats.Slow * 0.5f);
                return;
            }
            if (landed) { io.Dir = Steer.To(p.position.X, p.velocity.X, toX, Stats.Slow); return; }
            if (!ground) { io.Dir = d; return; }
            if (!p.releaseJump) { io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(s.From.X), Stats.Slow); return; }

            int best = -1, bestTicks = int.MaxValue;
            for (int hold = 3; hold <= Player.jumpHeight + 1; hold += 2)
            {
                int t = TryJump(p, s, toX, hold);
                if (t > 0 && t < bestTicks) { bestTicks = t; best = hold; }
            }
            if (best > 0)
            {
                jumping = true; jumpHold = best; jumpTicks = 0;
                io.Jump = true;
                io.Dir = Steer.To(p.position.X, p.velocity.X, toX, Stats.Slow);
                return;
            }
            // Not from here. First settle on the exact spot; if that isn't enough, back up and take a run at it.
            float x = p.position.X, fromX = Steer.ColumnX(s.From.X);
            if (runUp == 0)
            {
                io.Dir = Steer.To(x, p.velocity.X, fromX, Stats.Slow);
                if (stepTicks > 14) runUp = 1;
            }
            else if (runUp == 1)
            {
                io.Dir = -d;
                // Only as far back as there is floor, with room to stop.
                int row = Where(p).Y + 1, behind = (int)((d > 0 ? x : x + 19f) / 16f);
                bool floor = true;
                for (int k = 1; k <= 2; k++) floor &= Grid.Support(behind - d * k, row);
                if ((fromX - x) * d > 66f || stepTicks > 90 || !floor) runUp = 2;
            }
            else
            {
                io.Dir = d;
                // The run may not end over the edge of something deep.
                if (Tune.Brink > 0f && Brink(p, d)) { io.Dir = -d; Fail(p, "no jump works from here, and it is a long way down"); return; }
                if ((x - fromX) * d > 14f || stepTicks > 200) Fail(p, "no jump works from here");
            }
        }

        /// <summary>Running this way, it could only just stop before a drop that hurts.</summary>
        bool Brink(Player p, int d)
        {
            float v = p.velocity.X * d; if (v <= 0f) return false;
            float back = d > 0 ? p.position.X : p.position.X + p.width, stop = v * v / (2f * Math.Max(0.08f, Stats.Slow)) + v + 2f;
            int row = Where(p).Y + 1;
            // The hind foot is what counts: once that has no floor either, it falls.
            for (float s = 0f; s <= stop; s += 8f)
            {
                int l = (int)((d > 0 ? back + s : back - s - p.width) / 16f), r = (int)((d > 0 ? back + s + p.width : back - s) / 16f); bool floor = false;
                for (int c = l; c <= r && !floor; c++) for (int k = 0; k <= 14 && !floor; k++) floor = Grid.Support(c, row + k) || Grid.Wet(c, row + k) && !Grid.BadLiquid(c, row + k);
                if (!floor) return true;
            }
            return false;
        }

        /// <summary>Plays the jump out on a ghost using the game's own collision. Returns ticks to land, or -1.</summary>
        int TryJump(Player p, PathStep s, float toX, int hold)
        {
            Ghost g = Ghost.From(p, Stats);
            for (int t = 0; t < 110; t++)
            {
                g.Step(Steer.To(g.Pos.X, g.Vel.X, toX, t == 0 ? Stats.Slow : Stats.Slow * 0.5f), t < hold);
                if (t > 1 && g.Vel.Y == 0f)
                {
                    int row = (int)Math.Floor((g.Bottom + 2f) / 16f) - 1;
                    return row == s.To.Y && Math.Abs(g.Pos.X - toX) < 9f ? t : -1;
                }
                if (Collision.up && t < 3) return -1;
            }
            return -1;
        }

        bool FirstDig(PathStep s, out Point dig)
        {
            foreach (Point d in s.Digs) if (Grid.Blocks(d.X, d.Y)) { dig = d; return true; }
            // One column short of where this step starts, and something solid between: that was the step before, and it got skipped.
            if (Tune.Body > 0f && s.Kind is Move.Walk or Move.Ascend or Move.Bridge or Move.Fall && s == Current && Where(Buddy.Me).X != s.From.X && InTheWay(s.From, out dig)) return true;
            // And where it is going: blocks of its own shelter, or whatever fell there since.
            if (Tune.Body > 0f && s == Current && s.Kind is Move.Walk or Move.Ascend or Move.Bridge or Move.Pillar && s == Current && InTheWay(s.To, out dig)) return true;
            dig = default;
            return false;
        }

        /// <summary>Something solid where the body would have to stand.</summary>
        static bool InTheWay(Spot s, out Point tile)
        {
            for (int y = s.Y - 2; y <= s.Y; y++) for (int x = s.X; x <= s.X + 1; x++) if (Tune.Body > 0f && Grid.InBounds(x, y) && Grid.Blocks(x, y)) { tile = new Point(x, y); return true; }
            tile = default; return false;
        }

        void Restock(Spot here, string why)
        {
            mainGoal = Goal; restockAfter = Main.GameUpdateCount + 1200;
            Goal = new RestockGoal(t => DropsFiller(t) && Grid.DigTicks(t.X, t.Y, 35, 15) > 0, here);
            restockStops = 0; restockFrom = Pack.FillerCount(Buddy.Me); restockEnds = Main.GameUpdateCount + 2400;
            emptyPlans = 0; Forget();
            BotLog.Write(why + ", going to get some", true);
        }

        /// <summary>Blocks the next steps will use up.</summary>
        int BlocksNeeded(int steps)
        {
            int n = 0;
            for (int k = Index; k < Math.Min(Steps.Count, Index + steps); k++)
                if (Steps[k].Place is Point c && !Grid.Support(c.X, c.Y)) n++;
            return n;
        }

        /// <summary>
        /// Blocks are what gets the bot out of holes and over gaps, so it keeps a stock. It digs behind itself,
        /// close enough that the drops land in reach, and never in front where it would have to climb back out.
        /// </summary>
        bool Harvest(Player p, Spot here, ref Inputs io, bool anySide = false)
        {
            int have = Pack.FillerCount(p);
            if (have >= 60) stocking = false; else if (have < 30) stocking = true;
            if (!stocking || !Grounded(p) || jumping || (p.wet && !anySide)) return false;
            PathStep s = Current;
            int d = 1;
            if (!anySide)
            {
                if (s == null || (s.Kind is Move.Pillar or Move.Bridge && have > 0)) return false;
                d = Math.Sign(s.To.X - s.From.X);
                if (d == 0) return false;
            }
            if (!harvesting.Equals(default) && !here.Equals(harvesting)) harvesting = default;
            if (!anySide && harvesting.Equals(default) && Math.Abs(here.X - lastHarvest) < 4) return false;

            int pick = Pack.BestPick(p);
            if (pick < 0) return false;
            for (int turn = 0; turn < (anySide ? 2 : 1); turn++, d = -d)
            for (int k = 1; k <= 2; k++)
                for (int row = here.Y; row <= here.Y + 3; row++)
                {
                    var t = new Point(d > 0 ? here.X - k : here.X + 1 + k, row);
                    if (!InReach(p, t, p.inventory[pick].tileBoost) || !DropsFiller(t) || unbreakable.Contains(t)) continue;
                    if (row > here.Y + 1 && Grid.Blocks(t.X, row - 1)) continue;   // top down
                    if (Grid.DigTicks(t.X, t.Y, p.inventory[pick].pick, 15) < 0 || Grid.Wet(t.X, t.Y - 1)) continue;
                    harvesting = here; lastHarvest = here.X;
                    io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), Stats.Slow);
                    Mine(p, t, ref io);
                    return anySide || Current != null;
                }
            harvesting = default;
            return false;
        }

        bool stocking;
        Goal mainGoal;
        uint restockAfter;
        int restockStops, restockFrom;
        uint restockEnds;
        int digTicks, offTicks, rewinds;
        uint lastFail;
        Spot harvesting;
        int lastHarvest = -999;

        static bool DropsFiller(Point t)
        {
            if (!Grid.Solid(t.X, t.Y)) return false;
            switch (Main.tile[t.X, t.Y].TileType)
            {
                case TileID.Dirt: case TileID.Grass: case TileID.CorruptGrass: case TileID.CrimsonGrass: case TileID.HallowedGrass:
                case TileID.Stone: case TileID.Mud: case TileID.JungleGrass: case TileID.ClayBlock: case TileID.SnowBlock: case TileID.IceBlock:
                    return true;
            }
            return false;
        }

        static bool InReach(Player p, Point t, int extra = 0)
        {
            float rx = Player.tileRangeX + extra, ry = Player.tileRangeY + extra;
            return p.position.X / 16f - rx <= t.X && (p.position.X + p.width) / 16f + rx - 1f >= t.X
                && p.position.Y / 16f - ry <= t.Y && (p.position.Y + p.height) / 16f + ry - 2f >= t.Y;
        }

        /// <summary>Mine and place for this step, and for the next few while still moving.</summary>
        void Work(Player p, PathStep s, ref Inputs io)
        {
            for (int k = Index; k < Math.Min(Steps.Count, Index + 5); k++)
            {
                PathStep w = Steps[k];
                // Don't undermine the ground before getting there.
                if (k > Index && w.Kind is Move.DigDown or Move.Pillar or Move.Hook && k != Index) break;
                if (FirstDig(w, out Point dig))
                {
                    if (k > Index && HoldsUp(dig, k)) return;
                    int pick = Pack.BestPick(p);
                    if (pick >= 0 && InReach(p, dig, p.inventory[pick].tileBoost)) Mine(p, dig, ref io);
                    return;
                }
                if (w.Place is Point c && !Grid.Support(c.X, c.Y))
                {
                    if (!InReach(p, c)) return;
                    if (w.Kind == Move.Pillar && p.position.Y + p.height > c.Y * 16f + 0.5f) { Pack.Hold(p, Pack.FillerSlot(p)); return; }
                    if (Pack.Hold(p, Pack.FillerSlot(p))) { io.Aim = Center(c); io.Use = true; }
                    return;
                }
            }
        }

        /// <summary>Is this tile the floor of a step still to come before step k?</summary>
        bool HoldsUp(Point t, int k)
        {
            for (int j = Index; j < k; j++)
            {
                Spot a = Steps[j].To, b = Steps[j].From;
                if (t.Y == a.Y + 1 && (t.X == a.X || t.X == a.X + 1)) return true;
                if (t.Y == b.Y + 1 && (t.X == b.X || t.X == b.X + 1)) return true;
            }
            return false;
        }

        static Vector2 Center(Point t) => new(t.X * 16f + 8f, t.Y * 16f + 8f);

        void Mine(Player p, Point dig, ref Inputs io)
        {
            if (!Pack.Hold(p, Pack.BestPick(p))) return;
            io.Aim = Center(dig);
            io.Use = true;
            digTicks++;
            if (dig != lastDig) { digTicks = 0; if (lastDig != default && !Grid.Blocks(lastDig.X, lastDig.Y)) TilesDug++; lastDig = dig; }
            if (p.toolTime > lastUseTime || digTicks > 500)
            {
                int n = swings[dig] = (swings.TryGetValue(dig, out int o) ? o : 0) + 1;
                if (n > 24 || digTicks > 500)
                {
                    unbreakable.Add(dig); swings.Remove(dig);
                    lastUseTime = p.toolTime;
                    Fail(p, $"tile {Main.tile[dig.X, dig.Y].TileType} at {dig} won't break");
                    io.Use = false;
                    return;
                }
            }
            lastUseTime = p.toolTime;
        }

        // ---- noticing trouble ----

        float hopFrom, hopX, hopY; int hops;
        void Watch(Player p, Spot here)
        {
            PathStep s = Current;
            if (s == null) return;
            bool working = p.itemAnimation > 0 && (FirstDig(s, out _) || s.Place.HasValue);
            if (Math.Abs(p.velocity.X) < 0.3f && Grounded(p) && !working) idleTicks++; else idleTicks = 0;

            // Up and down in one place gets it nowhere: write down why, so it can be fixed.
            if (Grounded(p))
            {
                if (hopFrom != 0f)
                {
                    if (Math.Abs(p.position.X - hopFrom) < 12f && Math.Abs(p.position.Y - hopY) < 4f) hops++; else hops = 0;
                    hopFrom = 0f;
                    if (hops == 3)
                    {
                        FirstDig(s, out Point hd);
                        BotLog.Write($"  HOPPING: {s.Kind} {s.From}->{s.To} pos=({p.position.X:0.0},{p.position.Y:0.0}) ticks={stepTicks} idle={idleTicks} dig={hd} place={s.Place} digs={s.Digs.Length} hold={p.HeldItem.Name} foe={p.GetModPlayer<BotPlayer>().Fighter.Nearest?.TypeName}/{p.GetModPlayer<BotPlayer>().Fighter.NearestDistance:0} next={(Index + 1 < Steps.Count ? Steps[Index + 1].Kind.ToString() : "-")}");
                        Picture(here);
                    }
                }
                hopX = p.position.X; hopY = p.position.Y;
            }
            else if (hopFrom == 0f && p.velocity.Y < 0f) hopFrom = hopX;
            if (stepTicks >= 100 && stepTicks < 110)
            {
                if (stepTicks == 100) Picture(here);
                BotLog.Write($"  slow: {s.Kind} {s.From}->{s.To} pos=({p.position.X:0.00},{p.position.Y:0.00}) vel=({p.velocity.X:0.00},{p.velocity.Y:0.00}) wet={p.wet} L{p.controlLeft} R{p.controlRight} J{p.controlJump} D{p.controlDown} idle={idleTicks}");
            }
            // Ready to drop, and it is standing on something: there is no hole here (any more). And patience goes by what a step takes, not by how much the way was disliked: one drop into deep water was waited for 44 seconds.
            if (Tune.Knot > 0f && s.Kind == Move.Fall && Grounded(p) && idleTicks > 45 && s.Digs.Length == 0 && !p.wet && Math.Abs(p.position.X - Steer.ColumnX(s.To.X)) < 8f && (Grid.Support(here.X, here.Y + 1) || Grid.Support(here.X + 1, here.Y + 1))) { Stuck++; Fail(p, "no hole to drop into"); return; }
            if (stepTicks > (Tune.Knot > 0f ? Math.Min(s.Cost, s.Time * 1.5f + 60f) : s.Cost) * 3f + 120f) { Stuck++; Fail(p, "taking too long"); return; }

            // Slid back out of the step it is supposed to be on.
            if (Grounded(p) && !jumping && runUp == 0)
                offTicks = Close(here, s.From) || Close(here, s.To) ? 0 : offTicks + 1;
            if (offTicks > 20) { Fail(p, "slipped off this step"); return; }

            // Knocked off the path?
            if (!Grounded(p) || jumping) return;
            // Back down where it was a few steps ago: do those again, not the one from up there.
            if (Tune.Body > 0f && !Close(here, s.From) && !Close(here, s.To) && rewinds < 6)
                for (int k = Index - 1; k >= Math.Max(0, Index - 8); k--)
                    if (Close(here, Steps[k].From)) { rewinds++; Index = k; stepTicks = idleTicks = offTicks = runUp = 0; landed = false; return; }
            for (int k = Math.Max(0, Index - 6); k < Math.Min(Steps.Count, Index + 6); k++)
                if (Close(here, Steps[k].From) || Close(here, Steps[k].To)) return;
            if (stepTicks > 6) Fail(p, "off the path");
        }

        /// <summary>The surrounding tiles, for working out from the log what went wrong.</summary>
        static void Picture(Spot c)
        {
            for (int y = c.Y - 6; y <= c.Y + 4; y++)
            {
                var row = new System.Text.StringBuilder("  | ");
                for (int x = c.X - 9; x <= c.X + 10; x++)
                {
                    Tile t = Main.tile[x, y];
                    bool body = x >= c.X && x <= c.X + 1 && y <= c.Y && y > c.Y - 3;
                    char ch = Grid.Solid(x, y) ? (t.IsHalfBlock ? '_' : t.Slope != 0 ? '/' : '#') : Grid.Platform(x, y) ? '=' : Grid.BadLiquid(x, y) ? 'L' : Grid.Wet(x, y) ? '~' : t.HasTile ? (Grid.Blocks(x, y) ? 'w' : ',') : '.';
                    row.Append(body ? (Grid.Blocks(x, y) ? '%' : '@') : ch);
                }
                BotLog.Write(row + (y == c.Y ? $"   <- row {y}, centre column {c.X}" : ""));
            }
        }

        static bool Close(Spot a, Spot b) => Math.Abs(a.X - b.X) <= 1 && a.Y == b.Y;
    }
}
