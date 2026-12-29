using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// The hook. While it follows a path, every throw that might skip a piece of it is played out first: out goes the hook, it pulls, it lets go,
    /// and where it lands has to be on the path, further on, and sooner than on foot. Anything that shoots a hook counts, whatever it is called.
    /// </summary>
    public class Zip
    {
        int flying, hop;   // ticks on the carpet after letting go, or after a jump
        enum At { Ready, Thrown, Pulled, Perch, Free }
        At state; int rest, ticks, dir, turn, still; float hoped; uint seen;
        List<PathStep> table; int count; float[] left; readonly Dictionary<Spot, int> on = new();
        public static int Throws, Landed, Missed; public static float Saved; float before; uint thrownAt; int from;

        public static bool IsHook(Item i) => !i.IsAir && i.shoot > 0 && Main.projHook[i.shoot];
        static float Range(int t) => t switch
        {
            13 or 396 or 865 => 300f, 32 or 331 or 372 => 400f, 73 or 74 => 440f, 165 => 375f, 256 => 350f, 315 or 935 or 446 => 500f, 322 or 332 => 550f,
            >= 646 and <= 649 => 550f, 652 => 600f, >= 486 and <= 489 => 480f, >= 230 and <= 235 => 300f + (t - 230) * 30f, 753 => 420f, _ => 300f
        };
        static float Pull(int t) => t switch { 315 => 14f, 487 => 12f, >= 646 and <= 649 => 16f, _ => 11f };
        static float Score(Item i) => IsHook(i) && i.shoot is not 935 and not 403 and not 865 and not 652 and not 446 ? Range(i.shoot) * Math.Min(i.shootSpeed, 20f) : 0f;   // those that work in a way of their own stay in the bag

        public static float Reach(Item i) => Score(i) > 0f ? Range(i.shoot) : 0f;
        public static float Speed(Item i) => Pull(i.shoot);
        /// <summary>The best one goes where hooks go. With the makings at hand and an anvil near, makes one.</summary>
        public static void Wear(Player p)
        {
            if (Tune.Hook <= 0f || p.grappling[0] >= 0) return;
            Item on = p.miscEquips[4]; int best = -1; float top = Score(on);
            for (int k = 0; k < 50; k++) if (Score(p.inventory[k]) > top) { top = Score(p.inventory[k]); best = k; }
            if (best >= 0) { BotLog.Write($"got a hook: {p.inventory[best].Name}", true); Utils.Swap(ref p.inventory[best], ref p.miscEquips[4]); return; }
            if (top <= 0f && Gems(p) >= 15) { p.AdjTiles(); if (p.adjTile[TileID.Anvils]) Gear.Make(p, r => Score(r.createItem) > 0f); }
        }

        /// <summary>Fifteen of one kind make a hook.</summary>
        public static int Gem(int tile) => tile switch { TileID.Sapphire => ItemID.Sapphire, TileID.Ruby => ItemID.Ruby, TileID.Emerald => ItemID.Emerald, TileID.Topaz => ItemID.Topaz, TileID.Amethyst => ItemID.Amethyst, TileID.Diamond => ItemID.Diamond, _ => 0 };
        public static bool IsGem(int item) => item is >= ItemID.Sapphire and <= ItemID.Diamond;
        public static int Gems(Player p) { int most = 0; for (int g = ItemID.Sapphire; g <= ItemID.Diamond; g++) most = Math.Max(most, Pack.Count(p, i => i.type == g)); return most; }
        public static bool Wanted(Player p) => Tune.Hook > 0f && Tune.Gems > 0f && !IsHook(p.miscEquips[4]) && Gems(p) < 15;
        static Projectile Mine(Player p) { foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.aiStyle == 7) return q; return null; }

        /// <summary>Something else took over in the middle of it: let go.</summary>
        public bool Loose(Player p) => p.grappling[0] >= 0 && Main.GameUpdateCount != seen;
        /// <summary>From the throw until it lands nobody else steers.</summary>
        public bool Busy => state != At.Ready && Main.GameUpdateCount - seen <= 2;
        readonly Dictionary<Point, uint> bad = new(); Point tied;
        /// <summary>A throw the route asked for (set), and whether the last one came to nothing.</summary>
        bool set; public bool Flop; public static int Planned;
        public void Drop() { state = At.Ready; rest = 30; }

        void Learn(List<PathStep> steps)
        {
            if (steps == table && steps.Count == count) return;
            table = steps; count = steps.Count; left = new float[count + 1]; on.Clear();
            for (int k = count - 1; k >= 0; k--) { left[k] = left[k + 1] + steps[k].Cost; on.TryAdd(steps[k].To, k); }
        }

        /// <summary>True while it does the steering. land is the step it came down on, or -2 when it came down beside the path.</summary>
        public bool Tick(Player p, List<PathStep> steps, int index, in MoveStats stats, ref Inputs io, out int land)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); bool r = Work(p, steps, index, stats, ref io, out land);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; Calls++; Ms += ms; Worst = Math.Max(Worst, ms); if (ms > 2) Slow++;
            return r;
        }
        public static long Calls, Slow; public static double Ms, Worst;
        bool Work(Player p, List<PathStep> steps, int index, in MoveStats stats, ref Inputs io, out int land)
        {
            land = -1; Item hook = p.miscEquips[4]; bool rope = Tune.Hook > 0f && Score(hook) > 0f, rug = Tune.Glide > 0f && p.carpet && !Stash.Spring(p); if (!rope && !rug || index >= steps.Count) { state = At.Ready; return false; }
            if (Main.GameUpdateCount - seen > 2) state = At.Ready; seen = Main.GameUpdateCount; Learn(steps); if (rest > 0) rest--; if (state == At.Ready) set = false; if (set) index = Math.Max(0, from);
            Projectile q = state is At.Thrown or At.Pulled or At.Perch ? Mine(p) : null; float pull = Pull(hook.shoot);
            if (state == At.Thrown)
            {
                if (q == null || q.ai[0] == 1f || ++ticks > 60) { state = At.Ready; rest = 20; Missed++; Flop = set; set = false; return false; }
                if (q.ai[0] != 2f) { io = new Inputs { Dir = dir }; return true; }   // on its way: do just what the plan counted on
                state = At.Pulled; ticks = still = 0;
            }
            if (state == At.Pulled)
            {
                if (q == null || q.ai[0] != 2f || p.grappling[0] < 0 && ticks > 3) { flying = 0; say = $"line gone, {q == null}"; state = At.Free; ticks = 0; return true; }
                ticks++; Ghost g = Ghost.From(p, stats), g0 = g; Vector2 to = q.Center;
                if (ticks == 1 && set) { Tile on = Main.tile[(int)(to.X / 16f), (int)(to.Y / 16f)]; Point a = table[from + 1].Anchor; caught = $"{to.X - a.X * 16 - 8:0.0},{to.Y - a.Y * 16 - 8:0.0} px off, tile {(on.HasTile ? on.TileType : -1)} slope {(int)on.Slope} half {on.IsHalfBlock}, from {p.position.X / 16f:0.00},{p.position.Y / 16f:0.00}"; }
                float now = Release(g, to, pull, index, out int d0), later = float.MaxValue; int d1 = d0;
                for (int k = 1; k <= 40; k++) { if (!Tow(ref g, to, pull)) break; if (k is not (1 or 2 or 4 or 8 or 14 or 22 or 32)) continue; float v = k + Release(g, to, pull, index, out int dk); if (v < later) { later = v; d1 = dk; } }
                float high = Perch(p, g, index, out _, out _) + 30f; bool stay = high < Math.Min(now, later) && high < 9000f;
                still = p.velocity.LengthSquared() < 1f ? still + 1 : 0;
                if (stay && still > 1 && Perch(p, Ghost.From(p, stats), index, out cell, out _) < 9000f) { state = At.Perch; ticks = 0; Climbs++; io = new Inputs(); return true; }
                bool go = stay ? still > 12 || ticks > 90 : now < 9000f && now <= later + 1f || still > 3 || ticks > 90 || !set && now > 9000f && later > 9000f;
                if (go && p.releaseJump) { Release(g0, to, pull, index, out _); flying = glide; hop = 0; say = $"let go after {ticks} at {p.position.X / 16f:0.0},{p.position.Y / 16f:0.0} v {p.velocity.X:0.0},{p.velocity.Y:0.0}, now {now:0} later {later:0} dir {d0} still {still}, line {(q.Center.X - p.Center.X) / 16f:0.0},{(q.Center.Y - p.Center.Y) / 16f:0.0}, aims for {wants}"; io = new Inputs { Jump = true, Dir = d0 }; dir = d0; Release(g, to, pull, index, out _); flying = glide; state = At.Free; ticks = 0; return true; }
                io = new Inputs(); return true;
            }
            if (state == At.Perch)
            {
                ticks++; io = new Inputs(); bool stands = Grid.Support(cell.X, cell.Y);
                if ((stands || ticks > 75 || q == null) && p.releaseJump && p.itemAnimation == 0) { io.Jump = io.Down = true; dir = flying = 0; say = $"stood up at {Runner.Where(p)}, {stands}"; state = At.Free; ticks = 0; perched = stands; return true; }
                // After that, hands off: it lets go only with nothing in use, and one game hung there clicking for two minutes.
                int block = Pack.FillerSlot(p); if (!stands && ticks <= 75 && block >= 0 && Pack.Hold(p, block)) { io.Aim = new Vector2(cell.X * 16 + 8, cell.Y * 16 + 8); io.Use = true; }
                return true;
            }
            if (state == At.Free)
            {
                if (hop > 0 && Environment.GetEnvironmentVariable("TB_FLY") != null) BotLog.Write($"FLY {ticks} {p.position.X:0.0},{p.position.Y:0.0} v {p.velocity.X:0.00},{p.velocity.Y:0.00} jump {p.jump} rel {p.releaseJump} can {p.canCarpet} time {p.carpetTime} ctl {p.controlJump} | {(ticks < plan.Count ? plan[ticks] : "")}");
                ticks++; bool down = p.velocity.Y == 0f && ticks > 1, good = down && on.TryGetValue(Runner.Where(p), out int spot) && spot >= (set ? from + 1 : from);
                if (good || down && ticks > 2 && Math.Abs(p.velocity.X) < 2f || ticks > 150 + flying || p.wet)
                {
                    state = At.Ready; rest = Tune.Yank > 0f && good ? 0 : 6; bool asked = set; int at = on.GetValueOrDefault(Runner.Where(p), -1); bool there = good || at >= 0 && at >= (set ? from + 1 : from); land = there ? at >= index ? at : -1 : -2; Landed++; bool up = perched && !there; perched = false; int got = there ? at : -1;
                    float took = Main.GameUpdateCount - thrownAt, won = there ? before - left[at + 1] - took : -took; Saved += won;
                    if (!up) BotLog.Write($"hook: {from}->{(there ? got.ToString() : "off the path")} of {count}, {took} ticks, saved {won:0}, hoped {hoped:0}; {Throws} thrown, {Missed} missed, {Saved / 60:0}s saved so far, {Ms / Calls:0.000} ms a tick, worst {Worst:0.0}, {Slow} of {Calls} over 2; {(set ? $"PLANNED for {table[from + 1].To} at {table[from + 1].Anchor}, {table[from + 1].Cost:0}; block {table[from + 1].Place}, perch {why}, caught {caught}; " : "")}{say}; down at {Runner.Where(p)} x {p.position.X / 16f:0.00} vy {p.velocity.Y}");
                    if (up) { rest = 2; float worth = Near(Runner.Where(p), from, out int nk); BotLog.Write($"hook: climbed to {Runner.Where(p)}, {took} ticks for {before - worth:0} of the way, {Climbs} climbs"); return false; }
                    if (!there || won < -20f) { rest = 60; if (bad.Count > 60) bad.Clear(); bad[tied] = Main.GameUpdateCount + 60 * 90; }
                    return false;
                }
                io = new Inputs { Dir = dir, Jump = hop > 0 ? ticks < hop || ticks > hop && ticks <= hop + flying : ticks <= flying }; return true;
            }
            // Still tied to something and no swing going on: let go.
            if (p.grappling[0] >= 0) { io = new Inputs { Jump = p.releaseJump }; if (io.Jump) BotLog.Write("hook: still hanging, letting go"); rest = 60; return true; }
            // Hell is one lake of lava: a swing that ends a bit off costs a life there.
            if (p.position.Y / 16f > Main.UnderworldLayer - 30) return false;
            if (steps[index].Kind == Move.Hook)
            {
                // The route itself goes this way: from about where it was worked out, on the run if need be, at the very tile it was worked out for.
                PathStep s = steps[index]; if (!rope || p.velocity.Y != 0f || p.wet || p.itemAnimation > 0 || !p.releaseHook || Mine(p) != null || Math.Abs(p.position.X - Steer.ColumnX(s.From.X)) > 11f || Runner.Where(p).Y != s.From.Y) return false;
                // Where it would catch from right here: the same tile, or one next to it.
                Vector2 me = p.position + new Vector2(10f, 21f), way = new Vector2(s.Anchor.X * 16 + 8, s.Anchor.Y * 16 + 8) - me; way /= Math.Max(1f, way.Length()); bool stood = Math.Abs(p.position.X - Steer.ColumnX(s.From.X)) < 2f && Math.Abs(p.velocity.X) < 0.3f; if (stood) way = s.Ray;
                if (!Hit(me, way, Range(hook.shoot) - 8f, out Vector2 real) || Math.Abs(real.X / 16f - s.Anchor.X - 0.5f) + Math.Abs(real.Y / 16f - s.Anchor.Y - 0.5f) > 1.5f) { Flop = stood; return false; }
                hoped = 0f; before = left[index]; from = index - 1; set = true; thrownAt = Main.GameUpdateCount; Throws++; Planned++; perched = false;
                io = new Inputs { Aim = me + way * 200f, Hook = true }; dir = 0; tied = s.Anchor; state = At.Thrown; ticks = 0; return true;
            }
            if (rest > 0 || p.wet || p.itemAnimation > 0 && p.HeldItem.pick > 0 && p.velocity.Y != 0f || left[index] < 70f || p.grappling[0] >= 0 || Mine(p) != null) return false;
            if (rug && p.velocity.Y == 0f && p.canCarpet && p.releaseJump && Leap(p, steps, index, stats, ref io)) return true;
            if (!rope) return false;
            // One throw a tick. Every other one at the floor further along the path: being dragged over it beats running by far. The rest all round, but for straight down.
            Vector2 mid = p.position + new Vector2(10f, 21f), ray = default; turn = (turn + 1) % 60; float reach = Range(hook.shoot) - 16f;
            PathStep soon = steps[Math.Min(count - 1, index + 6)];
            if (turn % 2 == 1 && soon.To.Y < steps[index].From.Y - 3)
            {
                // The way goes up: look at the walls overhead closely.
                double a = -Math.PI / 2 + (turn / 2 - 14.5) * 0.035; ray = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
            }
            else if (turn % 2 == 0)
            {
                int far = 0, skip = turn / 2 % 5;
                for (int k = Math.Min(count - 1, index + 60); k > index + 4; k--)
                {
                    Spot s = steps[k].To; Vector2 v = new Vector2(s.X * 16 + 16, s.Y * 16 + (Tune.Yank > 0f ? 12 : 22)) - mid; float l = v.Length(); if (l > reach || l < 100f || --skip >= 0) continue;
                    far = k; ray = v / l; break;
                }
                if (far == 0) return false;
            }
            else { double a = -Math.PI / 2 + (turn / 2 * 7 % 30 - 14.5) * (Math.PI * 1.25 / 30); ray = new Vector2((float)Math.Cos(a), (float)Math.Sin(a)); }
            if (!Hit(mid, ray, reach, out Vector2 anchor)) return false;
            Point tile = anchor.ToTileCoordinates(); if (bad.TryGetValue(tile, out uint until) && Main.GameUpdateCount < until) return false;
            float dist = Vector2.Distance(mid, anchor); if (dist < 90f || !Worthwhile(anchor, index)) return false;
            Ghost b = Ghost.From(p, stats); int fly = (int)(dist / hook.shootSpeed) + 1; int run = Math.Sign(io.Dir);
            for (int k = 0; k < fly; k++) b.Step(run, false);
            float best = float.MaxValue;
            for (int k = 1; k <= 45; k++) { if (!Tow(ref b, anchor, pull)) break; if (k % 5 != 0) continue; best = Math.Min(best, k + Release(b, anchor, pull, index, out _)); }
            best = Math.Min(best, 45f + 30f + Perch(p, b, index, out _, out _)); best += fly + 4f; float gain = left[index] - best;
            bool yank = Tune.Yank > 0f && turn % 2 == 0;
            if (yank ? gain < Tune.Yank : gain < Tune.Hook || best > left[index] * 0.8f) return false;
            hoped = gain; before = left[index]; from = index; thrownAt = Main.GameUpdateCount; Throws++;
            io = new Inputs { Aim = mid + ray * 200f, Hook = true, Dir = run }; dir = run; tied = tile; state = At.Thrown; ticks = 0;
            return true;
        }

        string say = "", wants = "";
        /// <summary>On the carpet: it neither rises nor falls, and runs half again as fast.</summary>
        static void Rug(ref Ghost b, in MoveStats s, bool on) { b.MaxRun = s.MaxRun + (on ? 1.5f : 0f); b.AccRun = Math.Max(s.AccRun, b.MaxRun); b.Accel = on ? Math.Max(0.1f, s.Accel) : s.Accel; if (on && b.Vel.Y > -0.4f) b.Vel.Y = -0.400001f; }
        static void Rug(ref Ghost b, in Ghost s, bool on) => Rug(ref b, new MoveStats { MaxRun = s.MaxRun, AccRun = s.AccRun, Accel = s.Accel, Slow = s.Slow }, on);
        readonly List<string> plan = new(); int spin; public static int Flights;
        /// <summary>A jump and off on the carpet: over the gap instead of down and up again, five seconds at most.</summary>
        bool Leap(Player p, List<PathStep> steps, int index, in MoveStats stats, ref Inputs io)
        {
            spin = (spin + 1) % 10; int hold = spin % 2 == 0 ? 7 : 16, air = (spin / 2) switch { 0 => 20, 1 => 50, 2 => 100, 3 => 180, _ => 285 };
            int d = 0; for (int k = index; k < Math.Min(count, index + 40) && d == 0; k++) if (Math.Abs(steps[k].To.X - Runner.Where(p).X) > 5) d = Math.Sign(steps[k].To.X - Runner.Where(p).X); if (d == 0) return false;
            Ghost b = Ghost.From(p, stats); float high = b.Pos.Y; plan.Clear(); plan.Add("");
            for (int t = 1; t < hold + air + 80; t++)
            {
                bool press = t < hold || t > hold && t <= hold + air, fly = press && t > 1 && b.Jump == 0 && b.Vel.Y != 0f;
                Rug(ref b, stats, fly); if (fly) high = b.Pos.Y;
                b.Step(d, press && !fly); high = Math.Min(high, b.Pos.Y); if (Environment.GetEnvironmentVariable("TB_FLY") != null) plan.Add($"{b.Pos.X:0.0},{b.Pos.Y:0.0} v {b.Vel.X:0.00},{b.Vel.Y:0.00}"); if (b.Pos.Y - high > 20 * 16f) return false;
                int col = (int)Math.Round((b.Pos.X - 6f) / 16f), row = (int)Math.Floor((b.Pos.Y + Ghost.H + 2f) / 16f) - 1;
                if (!Grid.InBounds(col, row) || !Grid.InBounds(col + 1, row + 1) || Grid.Wet(col, row) || Grid.Wet(col + 1, row) || Grid.BadLiquid(col, row + 1) || Grid.BadLiquid(col + 1, row + 1)) return false;
                if (b.Vel.Y != 0f) continue; if (Grid.Hurts(col, row + 1) || Grid.Hurts(col + 1, row + 1)) return false;
                if (!on.TryGetValue(new Spot(col, row), out int k) || k <= index) return false;
                float gain = left[index] - left[k + 1] - t; if (gain < Math.Max(25f, Tune.Hook)) return false;
                hoped = gain; before = left[index]; from = index; thrownAt = Main.GameUpdateCount; Flights++; hop = hold; flying = air; dir = d; perched = false; tied = default; say = $"flight {Flights}, jump {hold} air {air}, aims for {col},{row}";
                io = new Inputs { Dir = d, Jump = true }; state = At.Free; ticks = 1; return true;
            }
            return false;
        }
        /// <summary>Where a hook thrown that way takes hold.</summary>
        static bool Hit(Vector2 from, Vector2 ray, float range, out Vector2 at)
        {
            at = default;
            for (float d = Tune.Route > 0f ? 0f : 12f; d < range; d += 6f)
            {
                Vector2 c = from + ray * d; int x0 = (int)((c.X - 5f) / 16f), x1 = (int)((c.X + 5f) / 16f), y0 = (int)((c.Y - 5f) / 16f), y1 = (int)((c.Y + 5f) / 16f);
                for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
                    if (Grid.InBounds(x, y) && Main.tile[x, y].HasUnactuatedTile && (Main.tileSolid[Main.tile[x, y].TileType] || Tune.Route > 0f && Main.tile[x, y].TileType == TileID.MinecartTrack)) { at = new Vector2(x * 16 + 8, y * 16 + 8); return true; }
            }
            return false;
        }

        /// <summary>Is there path near that place that is a good way further on?</summary>
        bool Worthwhile(Vector2 at, int index)
        {
            float here = left[index]; int ax = (int)(at.X / 16f), ay = (int)(at.Y / 16f);
            for (int k = Math.Min(count - 1, index + 120); k > index + 4 && here - left[k] > 50f; k--) { Spot s = table[k].To; if (Math.Abs(s.X - ax) < 14 && s.Y - ay > -4 && s.Y - ay < 16) return true; }
            return false;
        }

        Point cell; bool perched; public static int Climbs;
        /// <summary>The step of the path that a place next to it, at the same height, is as good as.</summary>
        float Near(Spot s, int index, out int node)
        {
            node = -1; float best = 9999f;
            for (int k = index + 1; k < count && k < index + 150; k++) { Spot t = table[k].To; if (Math.Abs(t.X - s.X) <= 4 && Math.Abs(t.Y - s.Y) <= 1 && left[k + 1] < best) { best = left[k + 1]; node = k; } }
            return best;
        }
        /// <summary>
        /// Hanging there, one block goes under its feet, against the wall it hangs on, and it stands: a whole pillar for the price of one block.
        /// </summary>
        string why = "", caught = "";
        float Perch(Player p, Ghost g, int index, out Point at, out int node)
        {
            at = default; node = -1; if (Tune.Climb <= 0f || Pack.FillerCount(p) < 3) { why = "no blocks"; return 9999f; }
            int l = (int)((g.Pos.X + 1f) / 16f), r = (int)((g.Pos.X + Ghost.W - 1f) / 16f), y = (int)Math.Ceiling((g.Bottom - 0.5f) / 16f);
            int col = (int)Math.Round((g.Pos.X - 6f) / 16f); if (!Grid.InBounds(l, y) || Grid.Wet(l, y - 2) || Grid.BadLiquid(l, y) || Grid.BadLiquid(r, y)) { why = $"wet {l},{y}"; return 9999f; }
            for (int x = l; x <= r; x++)
            {
                if (Grid.Support(x, y)) { why = $"stands {x},{y}"; return 9999f; }   // stands already, that is not a climb
                if (at == default && !Main.tile[x, y].HasTile && (Grid.Solid(x - 1, y) || Grid.Solid(x + 1, y) || Grid.Solid(x, y + 1) || Tune.Route > 0f && (Main.tile[x, y].WallType > 0 || Main.tile[x - 1, y].WallType > 0 || Main.tile[x + 1, y].WallType > 0 || Main.tile[x, y + 1].WallType > 0))) at = new Point(x, y);
            }
            if (at == default) { why = $"no cell {l}-{r},{y} {Main.tile[l, y].HasTile} {Main.tile[r, y].HasTile}"; return 9999f; }
            why = $"cell {at.X},{at.Y} col {col}"; if (set && from + 1 < count && Math.Abs(table[from + 1].To.X - col) <= 1 && Math.Abs(table[from + 1].To.Y - y + 1) <= 1) { node = from + 1; return left[from + 2]; }
            return Near(new Spot(col, y - 1), index, out node);
        }

        /// <summary>One tick on the line. False once it gets no further.</summary>
        static bool Tow(ref Ghost g, Vector2 to, float speed)
        {
            Vector2 d = to - (g.Pos + new Vector2(10f, 21f)); float l = d.Length(); Vector2 v = l > speed ? d * (speed / l) : d;
            Vector2 m = Collision.TileCollision(g.Pos, v, Ghost.W, Ghost.H, v.Y > 0f, false, 1); g.Pos += m; int lx = (int)((g.Pos.X + 10f) / 16f), ly = (int)((g.Pos.Y + 40f) / 16f); if (Grid.BadLiquid(lx, ly) || Grid.BadLiquid(lx, ly - 2)) { g.Vel = m; return false; } g.Vel = m; g.Jump = 0; g.ReleaseJump = false;
            return m.LengthSquared() > 1f;
        }

        /// <summary>Letting go right now: ticks from here to the end of the path, by the best way to steer.</summary>
        int glide; static readonly int[] None = { 0 }, Some = { 0, 25, 60, 120, 220 }; int[] Glides => Tune.Glide > 0f && Main.LocalPlayer.carpet && !Stash.Spring(Main.LocalPlayer) ? Some : None;
        float Release(Ghost g, Vector2 to, float pull, int index, out int dir)
        {
            // Letting go keeps the speed of the line. Only when there is no pull up or down left does it turn into a hop.
            Vector2 line = to - (g.Pos + new Vector2(10f, 21f)); float l = line.Length(); g.Vel = l > pull ? line * (pull / l) : line; g.Jump = 0; g.ReleaseJump = false;
            float best = 9999f; dir = 0; glide = 0;
            foreach (int air in Glides) for (int d = -1; d <= 1; d++)
            {
                if (air > 0 && d == 0) continue;
                Ghost b = g; if (b.Vel.Y == 0f) b.Vel.Y = -b.JumpSpeed;
                float high = b.Pos.Y;
                for (int t = 1; t < 65 + air; t++)
                {
                    if (air > 0) { Rug(ref b, g, t > 1 && t <= air); if (t > 1 && t <= air) high = b.Pos.Y; }
                    b.Step(d, false); high = Math.Min(high, b.Pos.Y); if (b.Pos.Y - high > 20 * 16f) break;
                    int col = (int)Math.Round((b.Pos.X - 6f) / 16f), row = (int)Math.Floor((b.Pos.Y + Ghost.H + 2f) / 16f) - 1;
                    if (!Grid.InBounds(col, row) || !Grid.InBounds(col + 1, row + 1) || Grid.Wet(col, row) || Grid.Wet(col + 1, row) || Grid.BadLiquid(col, row + 1) || Grid.BadLiquid(col + 1, row + 1)) break;
                    if (b.Vel.Y != 0f) continue;
                    if (Grid.Hurts(col, row + 1) || Grid.Hurts(col + 1, row + 1)) break;
                    if (on.TryGetValue(new Spot(col, row), out int k) && k > index && Math.Abs(b.Pos.X - Steer.ColumnX(col)) < 7.5f) { float v = t + left[k + 1]; if (v < best) { best = v; dir = d; glide = air; wants = $"{col},{row}"; } break; }
                    if (t > 1 && Math.Abs(b.Vel.X) < 2f) break;
                }
            }
            return best;
        }
    }
}
