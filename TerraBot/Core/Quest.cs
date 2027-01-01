using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Gets any item: works back from it through the game's own recipes and drops to what can be done now, does the cheapest of that, and takes what is in sight on the way.
    /// Nothing in here knows about one particular item.
    /// </summary>
    public class Quest : IJob
    {
        const int SightX = 58, SightY = 32;
        /// <summary>What the running plan needs: not for the trash and not for sale.</summary>
        public static readonly HashSet<int> Keep = new();

        readonly int goal, count; readonly Runner legs = new(); Hardrock altar; readonly Queue<IJob> shopping = new(); int shopped; public Runner Legs => shopping.Count > 0 ? shopping.Peek().Legs : altar?.Legs ?? legs;
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "planning";
        public Blueprint Plan { get; private set; }
        public int Altars { get; set; }
        /// <summary>Seconds after which it lets it be. 0: never.</summary>
        public int Limit; public bool Got { get; private set; }
        public static int Ticks;   // how long planning took, for the rig

        int ticks, bag, seen, since, dir, turns, home, pace, got, picked, idle; bool there; Errand now; Point vein; readonly Hunter hunter = new(); readonly Quiver quiver = new();
        readonly HashSet<Point> skip = new(); readonly Dictionary<string, (int fails, int until)> aside = new();
        bool craft; int floor, row, cooldown, stuck, fetch; readonly HashSet<Point> mine = new();

        /// <summary>The first broken altar pays for a real bow: 30 to 48 ore. Without one it died 28 times an hour out there, with one 11 (31 December).</summary>
        bool arming; int armed;
        int Aim => arming ? WorldGen.SavedOreTiers.Cobalt == TileID.Palladium ? ItemID.PalladiumRepeater : ItemID.CobaltRepeater : goal;
        public Quest(int goal, int count = 1) { this.goal = goal; this.count = count; }

        void End(string why, Player p) { Finished = true; Keep.Clear(); legs.Forget(); BotLog.Write($"quest: {why}, {ticks / 60}s, me at {Runner.Where(p)}", true); }
        static string Name(Errand e) => $"{e.Way.How} {e.Name} {e.Way.At.B} {e.Way.At.L}";
        static string Key(Errand e) => $"{e.Way.How} {e.Way.Item} {e.Way.At.B} {e.Way.At.L}";
        static bool In(Player p, Biome b) => b switch { Biome.Any => true, Biome.Evil => p.ZoneCorrupt || p.ZoneCrimson, Biome.Jungle => p.ZoneJungle, Biome.Snow => p.ZoneSnow, Biome.Desert => p.ZoneDesert || p.ZoneUndergroundDesert, Biome.Hallow => p.ZoneHallow, Biome.Ocean => p.ZoneBeach, _ => p.ZoneDungeon };
        /// <summary>The surface is where the sky is: the game's own line for it lies a hundred rows further down, in the caves.</summary>
        static bool In(int y, Layer l, int x) => l switch { Layer.Surface => y < Main.worldSurface && y < Grid.SurfaceY(x) + 18, Layer.Under => y > Main.worldSurface && y < Main.maxTilesY - 220, Layer.Cavern => y > Main.rockLayer + 5 && y < Main.maxTilesY - 220, _ => y > Main.maxTilesY - 190 };
        static int Row(Way w, int x) => w.At.L switch { Layer.Surface => Grid.SurfaceY(x) - 1, Layer.Under => (int)Main.worldSurface + 10 + w.Deep / 2, Layer.Cavern => Math.Min((int)Main.rockLayer + (w.How == How.Hunt ? (int)Tune.HuntDeep : w.Deep), Main.maxTilesY - 260), _ => Main.maxTilesY - 170 };

        /// <summary>For every errand: ticks spent on it all in all, ticks at the place, how much came of it.</summary>
        public readonly Dictionary<string, (int All, int There, int Got)> Spent = new(); int had = -1; string hadOf = "";
        void Tally(Player p)
        {
            if (now == null) return; string n = Key(now); int c = now.Way.How == How.Altar ? Altars : Pack.Count(p, i => i.type == now.Way.Item || now.Way.Tiles.Length > 1 && now.Way.Tiles.Contains(i.createTile));
            if (hadOf != n || c > had) toHunt = 0; var v = Spent.GetValueOrDefault(n); v.All++; if (there) v.There++; if (hadOf == n && c > had) v.Got += c - had; had = c; hadOf = n; Spent[n] = v;
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Tally(p);
            ticks++; since++; legs.Stats = stats; legs.Synchronous = sync; Spot here = Runner.Where(p); var io = new Inputs(); bool ground = p.velocity.Y == 0f;
            if (Altars < WorldGen.altarCount) Altars = WorldGen.altarCount;   // the game says so each time one breaks
            if (p.dead) { legs.Forget(); there = false; craft = false; return io; }
            if (cooldown > 0) cooldown--;
            if (dir == 0) dir = Main.dungeonX > Main.maxTilesX / 2 ? 1 : -1;
            if (ticks % 20 == 0) { atlas.Note(p, here); int e0 = Book.Side; Book.Saw(p); if (Book.Side != e0) seen = -9999; }
            if (Tune.Arm > 0f && goal == ItemID.MechanicalWorm)
            {
                bool want = Altars > 0 && Gear.Shot(p) < 30f && armed < Tune.Arm * 60; if (arming) armed++;
                if (want != arming && !craft && mine.Count == 0) { arming = want; seen = -9999; BotLog.Write(want ? $"first a real bow: {Lang.GetItemNameValue(Aim)}" : $"bow of {Gear.Shot(p)} after {armed / 60}s, on to the rest", true); }
            }
            if (!craft && mine.Count == 0 && Pack.Count(p, i => i.type == goal) >= count) { Got = true; End($"got {Lang.GetItemNameValue(goal)}", p); return io; }
            if (Limit > 0 && ticks > Limit * 60 && (!craft && mine.Count == 0 || ticks > Limit * 60 + 3600)) { End($"{Lang.GetItemNameValue(goal)} takes too long", p); return io; }
            if (ticks % 120 == 0) Stash.MakeRoom(p);
            if (ticks % 40 == 0 && here.Y > Main.UnderworldLayer - 40) { int f0 = Molten.Forges.Count; Molten.Look(p); if (f0 == 0 && Molten.Forges.Count > 0) { seen = -9999; BotLog.Write($"a Hellforge at {Molten.Forges.First()}", true); } }

            int sum = 17; for (int i = 0; i < 58; i++) { Item it = p.inventory[i]; if (!it.IsAir && !it.IsACoin && it.ammo <= 0) sum = sum * 31 + it.type * 1009 + it.stack; }
            if (Plan == null || sum != bag && ticks - seen > 60 || ticks - seen > 1800)
            {
                bag = sum; seen = ticks; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); var next = Blueprint.For(p, Aim, arming ? 1 : count, Altars, Shop.Where(Standing)); Ticks = (int)((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000 / System.Diagnostics.Stopwatch.Frequency);
                string was = Plan?.ToString()[(Plan.ToString().IndexOf(':') + 1)..], isNow = next.ToString(); if (Plan == null || ticks % 7 == 0 || was != isNow[(isNow.IndexOf(':') + 1)..] && next.Fetch.Count != Plan.Fetch.Count) BotLog.Write($"plan ({Ticks}ms): {isNow}");
                Plan = next; Keep.Clear(); foreach (int u in next.Used) Keep.Add(u);
                if (next.Seconds >= Book.Never) { if (++stuck > 5) { Help.Ask(p.GetModPlayer<BotPlayer>(), "looking for a way to get the next thing, and I know none"); End("no way to get that", p); return io; } }
                else stuck = 0;
                if (now != null) now = next.Fetch.Find(f => Name(f) == Name(now));
            }
            if (craft || mine.Count > 0 || ground && ticks % 20 == 0 && Worth(p) && Next(p) != null) return Make(p, here, ground);
            { string d = Doing; if (quiver.Tick(p, here, legs, ref io, ref d)) { Doing = d; return io; } }

            // What lies about and is wanted, then what is in sight, then the errand itself.
            if (shopping.Count == 0 && fuse <= ticks && Collect(p, ref io)) return io;
            if (shopping.Count == 0 && Dig(p, here, ground, ref io)) return io;
            Choose(p, here);
            // At the shop the plan is made anew as soon as the sticks are in the bag, and then there is no errand for them any more. The trip still has to be finished:
            // as long as it is open nothing else gets chosen, and it stood there for the rest of the game (26 of 100 games past the Wall, 31 December).
            if (now == null && (Tune.Basket <= 0f || shopping.Count == 0)) { Doing = "nothing to do"; return io; }
            // No headway: something else for a while, or the other way.
            if (now != null && since > 60 * Tune.Patience) { string n = Name(now); var (f, _) = aside.GetValueOrDefault(n); aside[n] = (f + 1, ticks + 60 * 180); if (now.Way.How == How.Altar) toAltar = 0; BotLog.Write($"no headway with {n}, set aside", true); there = false; altar = null; now = null; since = 0; legs.Forget(); return io; }

            if (shopping.Count > 0 || now.Way.How == How.Sticks)
            {
                if (shopping.Count == 0) { shopping.Enqueue(Trips.WalkHome()); shopping.Enqueue(new Market(12)); }
                var later = p.GetModPlayer<BotPlayer>().Later; int queued = later.Count;
                var job = shopping.Peek(); io = job.Tick(p, stats, sync); Doing = "shopping: " + job.Doing;
                // No room he would take: the shop wants the houses mended first and then to be asked again. Behind this quest in the queue that never happened, and it asked again every tick.
                if (Tune.Basket > 0f && later.Count > queued && !later.Take(later.Count - queued).Any(j => j is Caver))
                {
                    int n = later.Count - queued; for (int k = 0; k < n; k++) shopping.Enqueue(later.Dequeue());
                    for (int k = 0; k < queued; k++) later.Enqueue(later.Dequeue());   // the rest keeps its order
                }
                since = Math.Min(since, 60 * 60); if (!job.Finished && ++shopped < 60 * 500) return io;
                shopping.Dequeue(); if (shopping.Count == 0 || shopped >= 60 * 500) { shopping.Clear(); shopped = 0; bool any = Bang(p) >= 0; if (!any && now != null) aside[Name(now)] = (1, ticks + 60 * 600); now = null; Plan = null; } return new Inputs();
            }
            if (now.Way.How == How.Altar)
            {
                altar ??= new Hardrock { Only = now.Missing, Map = atlas }; int a0 = altar.Altars; if (!(Tune.Straight > 0f && Altars == 0) && hunter.Tick(p, here, legs, true, true, false, ref io) && Prey(p)) { Doing = "hunting on the way"; since--; return io; }
                io = altar.Tick(p, stats, sync); Doing = altar.Doing; if (altar.Altars > a0) { Altars = WorldGen.altarCount > 0 ? WorldGen.altarCount : Altars + 1; since = 0; seen = -9999; toAltar = 0; }
                // The way back after a death is headway too, for a while: it used to drop the altars half way there.
                if (Tune.Retrace > 0f && ++toAltar < Tune.RetraceMax * 3600 && altar.Headway) since = 0;
                if (altar.Finished) { altar = null; now = null; Plan = null; } return io;
            }
            if (!Travel(p, here, ground, now.Way, ref io)) return io;
            if (now.Way.How == How.Hunt)
            {
                Doing = $"hunting for {now.Name} ({now.Missing} to go)"; if (hunter.Tick(p, here, legs, false, now.Way.Prey != null, now.Way.At.L == Layer.Surface, ref io)) return io;
                if (legs.Want is not CaveGoal && legs.Want is not ColumnGoal || legs.Finished) { pace++; int x = Math.Clamp(home + (pace % 2 == 0 ? (int)Tune.Pace : -(int)Tune.Pace), 380, Main.maxTilesX - 380); legs.Begin(now.Way.At.L == Layer.Surface ? new ColumnGoal(x) : new CaveGoal(x, here.Y)); }
                return legs.Tick(p);
            }
            Doing = "looking for " + now.Name; Edge(here, now.Way.At.B == Biome.Any);
            if (now.Way.Tiles.Contains(TileID.Trees)) { var bot = p.GetModPlayer<BotPlayer>(); if (bot.Gear == null) bot.Gear = Gear.ForWood(Gear.Wood(p) + now.Missing); return io; }
            { int row = Row(now.Way, here.X); if (legs.Want is not CaveGoal c || legs.Finished || Math.Sign(c.X - here.X) != dir) legs.Begin(now.Way.At.L == Layer.Surface ? new ColumnGoal(here.X + dir * 60) : new CaveGoal(Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380), row)); }
            return legs.Tick(p);
        }

        bool Edge(Spot here, bool count) { if (here.X < 420 && dir < 0) { dir = 1; turns++; return true; } if (here.X > Main.maxTilesX - 420 && dir > 0) { dir = -1; turns++; return true; } return false; }

        // ---- which one ----

        static int Power(Player p) { int k = Pack.BestPick(p); return k < 0 ? 0 : p.inventory[k].pick; }
        static int Bang(Player p) { int d = Pack.Slot(p, i => i.type == ItemID.Bomb); return d >= 0 ? d : Pack.Slot(p, i => i.type == ItemID.Dynamite); }
        bool Can(Player p, Way w) { return (w.Pick <= Power(p) || Book.Blasts(w) && Bang(p) >= 0) && w.Altars <= Altars; }
        void Choose(Player p, Spot here)
        {
            if (now != null && ticks % 600 != 0 || Plan == null || shopping.Count > 0) return;
            Errand best = null; float low = 1e9f;
            foreach (var f in Plan.Fetch)
            {
                if (!Can(p, f.Way)) continue; if (aside.TryGetValue(Name(f), out var a) && ticks < a.until) continue;
                float t = f.Way.Each * f.Missing; if (!In(p, f.Way.At.B)) t += atlas.Best(f.Way.At, here, out var kq) || atlas.Above(f.Way.At, here, out kq) ? Math.Abs(kq.X - here.X) * Tune.WayCost : 120f; if (!In(here.Y, f.Way.At.L, here.X)) t += Math.Abs(Row(f.Way, here.X) - here.Y) * Tune.WayCost;
                // Altars bring the ore that everything after them waits for.
                if (f.Way.How == How.Altar) t -= Tune.AltarFirst; if (f.Way.How == How.Sticks) t -= Buddy.Me.position.Y > Main.UnderworldLayer * 16 ? 0f : 300f; if (f.Way.Item is ItemID.RottenChunk or ItemID.Vertebrae) t -= Tune.MeatFirst; if (f.Way.Item == ItemID.SoulofNight) t -= Tune.SoulFirst; if (now != null && Name(now) == Name(f)) t = t > 0f ? t * Tune.Loyal : t - 60f; if (t < low) { low = t; best = f; }
            }
            if (best == null) { if (aside.Count > 0) { foreach (var k in aside.Keys.ToList()) aside[k] = (aside[k].fails, 0); } return; }
            if (now == null || Name(now) != Name(best)) { BotLog.Write($"now: {Name(best)}, {best.Missing} to go", true); there = false; since = 0; legs.Forget(); altar = null; }
            now = best;
        }

        // ---- getting there ----

        /// <summary>True once it is where this is found.</summary>
        bool Travel(Player p, Spot here, bool ground, Way w, ref Inputs io)
        {
            // Well inside before it counts as there, and well outside before it doesn't: on the line itself it went to and fro for minutes.
            var at = w.At; bool biome = In(p, at.B), layer = there ? In(here.Y - 12, at.L, here.X) || In(here.Y + 12, at.L, here.X) || In(here.Y, at.L, here.X) : In(here.Y, at.L, here.X) && (at.L == Layer.Surface || at.L == Layer.Hell || In(here.Y - 14, at.L, here.X));
            if (there && at.B != Biome.Any && w.How != How.Hunt && !biome && ++off < 60 * 10) biome = true;
            if (there && w.How == How.Hunt && at.B != Biome.Any && Math.Abs(here.X - home) < 70 && layer) { off = biome ? 0 : off + 1; if (off < 60 * 15) return true; atlas.Dry(at, home); there = false; off = 0; }
            if (biome && layer && (at.B == Biome.Any || !atlas.IsDry(at, here.X)))
            {
                if (!there) { there = true; off = 0; home = at.B != Biome.Any && atlas.Best(at, here, out var q) && Math.Abs(q.X - here.X) < 90 ? q.X : here.X; BotLog.Write($"there: {at} at {here}, home {home}, {ticks / 60}s", true); }
                return true;
            }
            // Up from deep down: the mirror, not two hundred rows of climbing.
            if (at.L == Layer.Surface && (rising > 0 || ground && here.Y > Grid.SurfaceY(here.X) + 60 && ticks > nextRise && Walk.Mirror(p) >= 0))
            {
                if (++rising > 60 * 6 || here.Y < Grid.SurfaceY(here.X) + 18) { if (rising > 60 * 6) nextRise = ticks + 60 * 60; rising = 0; legs.Forget(); return false; }
                Doing = "home with the mirror"; legs.Forget(); int m = Walk.Mirror(p); if (m >= 0 && Pack.Hold(p, m)) io.Use = p.itemAnimation == 0 && p.releaseUseItem; return false;
            }
            if (legs.Pacing >= 3 && ticks - paced > 60 * 20) { paced = ticks; legs.Forget(); dir = -dir; detour = new Spot(Math.Clamp(here.X + dir * 70, 380, Main.maxTilesX - 380), here.Y); BotLog.Write($"no way on from {here}, round by {detour.X}"); }
            if (detour.X != 0) { if (Math.Abs(here.X - detour.X) <= 4 || ticks - paced > 60 * 45) { detour = default; legs.Forget(); } else { Doing = "another way round"; if (legs.Want is not CaveGoal dg || dg.X != detour.X || legs.Finished) legs.Begin(new CaveGoal(detour.X, detour.Y)); io = legs.Tick(p); return false; } }
            there = false; Doing = $"off to the {at.B} {at.L}".ToLower();
            // Not over the surface by night: werewolves, wraiths.
            if (Main.dayTime || here.Y > Main.worldSurface + 9) under = false; else if (here.Y < Main.worldSurface - 3) under = true;
            if (under && at.L != Layer.Surface) { Doing = "underground for the night"; if (legs.Want is not SpotGoal ng || legs.Finished || ng.Target.Y != (int)Main.worldSurface + 14) legs.Begin(new SpotGoal(Math.Clamp(here.X + dir * 12, 380, Main.maxTilesX - 380), (int)Main.worldSurface + 14, 6)); io = legs.Tick(p); return false; }
            Spot to; bool look = false;
            if (at.B == Biome.Any) { to = new Spot(here.X + 4 * dir, Row(w, here.X)); if (!goingTo.Equals(default(Spot)) && Math.Abs(goingTo.X - here.X) < 90 && Math.Abs(goingTo.Y - to.Y) < 40) to = goingTo; }   // not a new one with every step
            else if (atlas.Best(at, here, out to)) { }
            else if (atlas.Above(at, here, out to)) to = new Spot(to.X, Row(w, to.X));
            else { look = true; to = default; }
            if (!look)
            {
                if (!goingTo.Equals(to)) { goingTo = to; picked = ticks; legs.Forget(); closest = 1e9f; }
                // Still getting nearer, or thrown back by a death: not "nothing here", it hasn't been there yet.
                if (Tune.Retrace > 1f && at.B != Biome.Any && toHunt < Tune.RetraceMax * 3600)
                {
                    float d = Math.Abs(to.X - here.X) + Math.Abs(to.Y - here.Y); toHunt++;
                    if (d > closest + 120) closest = d; if (d < closest - 8 || closest > 1e8f) { closest = d; picked = ticks; since = 0; }
                }
                // Arrived, and it isn't what it was said to be; or no way there.
                if (Math.Abs(here.X - to.X) <= 7 && Math.Abs(here.Y - to.Y) <= 9 && ground || ticks - picked > 60 * 150) { if (at.B != Biome.Any) atlas.Dry(at, to.X); else dir = -dir; goingTo = default; return false; }
                if (legs.Want is not SpotGoal sg || !sg.Target.Equals(to) || legs.Finished) legs.Begin(new SpotGoal(to.X, to.Y, 6)); io = legs.Tick(p); return false;
            }
            // Not seen yet: on to the nearest stretch it hasn't been to.
            Doing = "looking for " + at.B.ToString().ToLower() + " land"; int edge = atlas.Edge(here.X, ref dir); if (atlas.New) since = 0;
            if (edge < 0) { atlas.Forget(); return false; }
            int x = Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380); bool up = Main.dayTime && here.Y < Main.worldSurface;
            if (up ? legs.Want is not ColumnGoal cc || legs.Finished || Math.Sign(cc.X - here.X) != dir : legs.Want is not CaveGoal c || legs.Finished || Math.Sign(c.X - here.X) != dir) legs.Begin(up ? new ColumnGoal(x) : new CaveGoal(x, Tune.Deeper > 0f && at.L == Layer.Cavern ? Row(w, x) : (int)Main.worldSurface + 25));
            io = legs.Tick(p); return false;
        }
        readonly Atlas atlas = new(); int toAltar, toHunt; float closest = 1e9f; bool under; int paced, rising, nextRise; Spot detour; int off; Spot goingTo;

        // ---- taking things ----

        bool Prey(Player p) => Plan != null && Plan.Fetch.Any(f => f.Way.How == How.Hunt && f.Way.Prey != null && f.Way.Prey.Any(Hunter.Meaty));

        int settled;
        /// <summary>Lava next to it or right under it: three pieces of ore aren't worth a life.</summary>
        static bool Hot(Item it) { int x = (int)(it.Center.X / 16), y = (int)(it.Center.Y / 16); if (it.lavaWet) return true; if (Grid.Lava(x, y + 1) || Grid.Lava(x, y + 2) && !Grid.Solid(x, y + 1)) return true; int dry = 0; for (int i = -3; i <= 2; i++) for (int j = -1; j <= 2; j++) { bool ok = Grid.InBounds(x + i, y + j) && Grid.Support(x + i, y + j + 1) && Grid.Support(x + i + 1, y + j + 1); for (int w = -1; w <= 2 && ok; w++) for (int h = -1; h <= 2; h++) if (Grid.Lava(x + i + w, y + j - h) && (w is 0 or 1 || h < 2)) { ok = false; break; } if (ok) dry++; } return dry == 0; }   // it reaches for things over two and a half blocks: somewhere that near one has to be able to stand dry
        bool Collect(Player p, ref Inputs io)
        {
            if (Plan == null) return false; if (Tune.Blasts > 0f && ticks < settled && Fighter.QuietFor(p)) { Doing = "letting the dust settle"; since = 0; return true; } Item best = null; float near = 640f;
            foreach (Item it in Main.ActiveItems) if (!(Tune.Blasts > 0f && Hot(it)) && (Plan.Fetch.Any(f => f.Way.Item == it.type || Keep.Contains(it.type) && f.Way.How == How.Hunt && f.Way.Item == it.type || f.Way.Tiles.Length > 1 && f.Way.Tiles.Contains(it.createTile)))) { float d = Vector2.Distance(it.Center, p.Center); if (d < near && !skip.Contains(new Point(-1 - it.whoAmI, it.type))) { near = d; best = it; } }
            if (best == null) { got = 0; return false; }
            int x = (int)(best.Center.X / 16), y = (int)(best.Center.Y / 16); if (++got > 60 * 12) { got = 0; skip.Add(new Point(-1 - best.whoAmI, best.type)); return false; }
            Doing = "picking up " + best.Name; since = 0; if (legs.Want is not SpotGoal g || Math.Abs(g.Target.X - x) > 2 || Math.Abs(g.Target.Y - y) > 2 || legs.Finished) legs.Begin(new SpotGoal(x, y, 1));
            io = legs.Tick(p); return true;
        }

        Spot nest; int nestOre, nestItem, nestFor, oreWas; Point nestVein; readonly HashSet<Point> duds = new();
        int fuse, ledge, blew, have2; Point lastLit; Point lit; bool swing; int before;
        /// <summary>For what the pickaxe can't break: a stick next to it, and away.</summary>
        bool Blow(Player p, Spot here, bool ground, ref Inputs io)
        {
            var way = Plan.Fetch.Find(f => f.Way.How == How.Mine && f.Way.Tiles.Contains(wantTile))?.Way;
            if (fuse > ticks)
            {
                if (fuse - ticks == 30) { string w = ""; foreach (Projectile q in Main.ActiveProjectiles) if (q.type is ProjectileID.Bomb or ProjectileID.Dynamite) w += $" {q.Center.X / 16:0},{q.Center.Y / 16:0} t{q.timeLeft}"; int n0 = 0; for (int i = -7; i <= 7; i++) for (int j = -7; j <= 7; j++) if (Main.tile[lit.X + i, lit.Y + j].HasTile && Main.tile[lit.X + i, lit.Y + j].TileType == wantTile) n0++; BotLog.Map($"blast for {lit}, {n0} there, sticks at{w}", lit.X, lit.Y, 12, 9); }
                if (fuse - ticks == 1 && Tune.Blasts > 0f) { int left = Rocks(lit); if (oreWas - left <= 0) { duds.Add(new Point(nest.X, nest.Y)); BotLog.Write($"that one took nothing at {lit}, {left} there: not from {nest} again", true); } else BotLog.Write($"took {oreWas - left} pieces of {oreWas}, hoped for {nestOre}"); nestVein = default; vein = default; settled = ticks + 200; }
                Doing = "away from the blast"; since = 0; dug = 0; if (new ClearGoal(lit.X, lit.Y, 13).Done(here)) { legs.Forget(); return true; }
                if (legs.Want is not ClearGoal || legs.Finished) legs.Begin(new ClearGoal(lit.X, lit.Y, 13)); io = legs.Tick(p); return true;
            }
            if (way == null || way.Pick <= Power(p) || !Book.Blasts(way)) return false; int slot = Bang(p); if (slot < 0) { vein = default; seen = -9999; return true; }
            Doing = "blasting " + Lang.GetItemNameValue(way.Item); int have = p.inventory[slot].stack;
            if (Tune.Blasts > 0f)
            {
                if (nestVein != vein || !swing && ++nestFor > 60 * 5) { nestFor = 0; nestVein = vein; if (Blast.Best(vein, here, t => t == wantTile, Pack.Slot(p, i => i.type == ItemID.Bomb) >= 0, Pack.Slot(p, i => i.type == ItemID.Dynamite) >= 0, duds) is { } q) { nest = q.At; nestOre = q.Ore; nestItem = q.Item; } else { nestVein = default; for (int x = vein.X - 2; x <= vein.X + 2; x++) for (int y = vein.Y - 2; y <= vein.Y + 2; y++) skip.Add(new Point(x, y)); vein = default; legs.Forget(); return true; } }
                slot = Pack.Slot(p, i => i.type == nestItem); if (slot < 0) { nestVein = default; swing = false; return true; }
                if (swing && Pack.Count(p, i => i.type is ItemID.Bomb or ItemID.Dynamite) < before) { swing = false; ledge = 0; lit = new Point(here.X, here.Y); oreWas = Rocks(lit); fuse = ticks + (nestItem == ItemID.Bomb ? 200 : 320); BotLog.Write($"lit {(nestItem == ItemID.Bomb ? "a bomb" : "dynamite")} at {here} for {nestOre} pieces, {Pack.Count(p, i => i.type == way.Item)} so far"); return true; }
                if (Math.Abs(here.X - nest.X) <= 0 && here.Y == nest.Y && ground)
                {
                    legs.Forget(); if (Blast.At(here, Blast.Radius(nestItem), t => t == wantTile) is { } l && (l.Ore < 2 || l.Lava > 0)) { duds.Add(new Point(nest.X, nest.Y)); nestVein = default; return true; }
                    if (Pack.Hold(p, slot)) { io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(nest.X), legs.Stats.Slow); io.Aim = p.Bottom + new Vector2(0f, 24f); io.Use = p.itemAnimation == 0 && p.releaseUseItem && Math.Abs(p.velocity.X) < 0.2f; swing = true; before = Pack.Count(p, i => i.type is ItemID.Bomb or ItemID.Dynamite); } return true;
                }
                swing = false; if (legs.Want is not SpotGoal sg || sg.Target.X != nest.X || sg.Target.Y != nest.Y || legs.Finished) legs.Begin(new SpotGoal(nest.X, nest.Y, 0)); if (legs.Pacing >= 2 || legs.Current == null && ++ledge > 60 * 8) { ledge = 0; duds.Add(new Point(nest.X, nest.Y)); nestVein = default; legs.Forget(); return true; } io = legs.Tick(p); return true;
            }
            if (swing) { if (Pack.Count(p, i => i.type is ItemID.Bomb or ItemID.Dynamite) < before) { swing = false; ledge = 0; blew++; if (vein == lastLit && have2 == Pack.Count(p, i => i.type == way.Item) && blew >= 2) { for (int x = vein.X - 3; x <= vein.X + 3; x++) for (int y = vein.Y - 3; y <= vein.Y + 3; y++) skip.Add(new Point(x, y)); blew = 0; } if (vein != lastLit) blew = 0; lastLit = vein; have2 = Pack.Count(p, i => i.type == way.Item); lit = vein; fuse = ticks + (p.inventory[slot].type == ItemID.Bomb ? 200 : 320); BotLog.Write($"lit one at {vein}, me {here}, {Pack.Count(p, i => i.type == way.Item)} so far"); return true; } }
            // From firm ground next to it, dropped at its own feet. Thrown at the ore it rolled off or fell through platforms, 10 to 26 rows too far down.
            if (new FirmGoal(vein).Done(here) && ground) { legs.Forget(); if (Pack.Hold(p, slot)) { io.Aim = p.Bottom + new Vector2(0f, 24f); io.Use = p.itemAnimation == 0 && p.releaseUseItem && Math.Abs(p.velocity.X) < 0.2f; swing = true; before = Pack.Count(p, i => i.type is ItemID.Bomb or ItemID.Dynamite); } return true; }
            swing = false; if (legs.Want is not FirmGoal rg || rg.At != vein || legs.Finished) legs.Begin(new FirmGoal(vein)); if (legs.Pacing >= 2 || legs.Want is FirmGoal && legs.Current == null && ++ledge > 60 * 15) { ledge = 0; for (int x = vein.X - 4; x <= vein.X + 4; x++) for (int y = vein.Y - 4; y <= vein.Y + 4; y++) skip.Add(new Point(x, y)); vein = default; legs.Forget(); return true; } io = legs.Tick(p); return true;
        }

        int Rocks(Point c) { int n = 0; for (int i = -9; i <= 9; i++) for (int j = -9; j <= 9; j++) if (Grid.InBounds(c.X + i, c.Y + j) && Main.tile[c.X + i, c.Y + j].HasTile && Main.tile[c.X + i, c.Y + j].TileType == wantTile) n++; return n; }
        int dug; int wantTile;
        bool Dig(Player p, Spot here, bool ground, ref Inputs io)
        {
            if (Plan == null) return false;
            if (fuse > ticks) return Blow(p, here, ground, ref io);
            if (vein != default && (!Main.tile[vein.X, vein.Y].HasTile || Main.tile[vein.X, vein.Y].TileType != wantTile || !Wanted(p, wantTile) || ++dug > 60 * 40))
            {
                if (dug > 60 * 40) for (int x = vein.X - 5; x <= vein.X + 5; x++) for (int y = vein.Y - 5; y <= vein.Y + 5; y++) skip.Add(new Point(x, y));
                vein = default; legs.Forget();
            }
            if (vein == default && ground && ticks % 10 == 0)
            {
                // On the way to something else only what is close.
                float bd = now != null && now.Way.How == How.Mine && In(here.Y, now.Way.At.L, here.X) ? 1e9f : Tune.Aside; var want = Plan.Fetch.Where(f => f.Way.How == How.Mine && f.Way.Each > 1f && Can(p, f.Way) || f == now && f.Way.How == How.Mine).SelectMany(f => f.Way.Tiles).Where(t => t != TileID.Trees && !(t == TileID.Hellforge && Power(p) < 65)).ToHashSet(); if (want.Count == 0) return false; var weak = Plan.Fetch.Where(f => f.Way.How == How.Mine && f.Way.Pick > Power(p)).SelectMany(f => f.Way.Tiles).ToHashSet(); if (bd < 1e8f && weak.Overlaps(want)) bd = 90f;
                for (int x = here.X - SightX; x < here.X + SightX; x++) for (int y = here.Y - SightY; y < here.Y + SightY; y++)
                {
                    if (!Grid.InBounds(x, y) || !Main.tile[x, y].HasTile || !want.Contains(Main.tile[x, y].TileType) || skip.Contains(new Point(x, y)) || Grid.BadLiquid(x, y - 1)) continue;
                    float d = Math.Abs(x - here.X) + 1.6f * Math.Abs(y - here.Y);
                    // A stick clears seven tiles around it: where most of it is, and not where it falls into lava.
                    if (Tune.Rich > 0f && weak.Contains(Main.tile[x, y].TileType)) { if ((x + y) % 2 != 0) continue; int much = 0, hot = 0; for (int i = -5; i <= 5; i++) for (int j = -5; j <= 5; j++) if (i * i + j * j <= 30) { if (Main.tile[x + i, y + j].HasTile && Main.tile[x + i, y + j].TileType == Main.tile[x, y].TileType) much++; else if (j >= 0 && Grid.Lava(x + i, y + j)) hot++; } d += 60f * Math.Max(0f, 1f - much / 16f) * Tune.Rich + hot * 1.2f * Tune.Rich; if (d >= bd && bd < 1e8f) continue; }
                    if (d < bd) { bd = d; vein = new Point(x, y); wantTile = Main.tile[x, y].TileType; }
                }
                dug = 0;
            }
            if (vein == default) return false;
            if (Blow(p, here, ground, ref io)) return true;
            Doing = "digging up " + Lang.GetItemNameValue(Plan.Fetch.FirstOrDefault(f => f.Way.Tiles.Contains(wantTile))?.Way.Item ?? 0); since = 0;
            if (new ReachGoal(vein).Done(here) && ground) { legs.Forget(); if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(vein.X * 16 + 8, vein.Y * 16 + 8); io.Use = true; } return true; }
            if (legs.Want is not ReachGoal rg || rg.At != vein || legs.Finished) legs.Begin(new ReachGoal(vein)); io = legs.Tick(p); return true;
        }
        bool Wanted(Player p, int tile) => Plan.Fetch.Any(f => f.Way.How == How.Mine && f.Way.Tiles.Contains(tile) && Can(p, f.Way));

        // ---- making things ----

        /// <summary>Setting up shop takes a while: only for what the rest waits for, a pickaxe, a rare station or the goal itself, and when everything for it is there.</summary>
        bool Worth(Player p)
        {
            if (Plan == null) return false; var bag = new Dictionary<int, int>(); for (int i = 0; i < 58; i++) { Item it = p.inventory[i]; if (!it.IsAir) bag[it.type] = bag.GetValueOrDefault(it.type) + it.stack; }
            foreach (var (r, times) in Plan.Craft)
            {
                var b = new Dictionary<int, int>(bag); bool all = true; foreach (var need in r.requiredItem) { int left = need.stack * Math.Max(1, times); foreach (int a in Book.Alike(r, need.type)) { int h = Math.Min(left, b.GetValueOrDefault(a)); if (h > 0) { b[a] -= h; left -= h; } } if (left > 0) { all = false; break; } }
                if (!all) continue; b[r.createItem.type] = b.GetValueOrDefault(r.createItem.type) + r.createItem.stack * Math.Max(1, times); bag = b;
                if (r.createItem.type == Aim || r.createItem.pick > 0 || Book.Cost[r.createItem.type] > 150f && r.createItem.createTile >= 0 && Array.IndexOf(Shop, r.createItem.createTile) >= 0) return true;
            }
            return false;
        }

        /// <summary>The next thing on the list for which everything is in the bag, stations too.</summary>
        Recipe Next(Player p)
        {
            if (Plan == null) return null; p.AdjTiles();
            foreach (var (r, times) in Plan.Craft)
            {
                bool all = true; foreach (var need in r.requiredItem) if (Pack.Count(p, i => Book.Alike(r, need.type).Contains(i.type)) < need.stack * Math.Max(1, times)) { all = false; break; }
                if (!all) continue; foreach (int t in r.requiredTile) if (t >= 0 && !p.adjTile[t] && !Book.Same(t).Any(e => Standing(e) || e == TileID.Hellforge && t != TileID.Furnaces && Molten.Forges.Count > 0 || Pack.Slot(p, i => i.createTile == e) >= 0)) { all = false; break; }
                if (all) return r;
            }
            return null;
        }
        bool Standing(int tile) { foreach (var q in mine) if (Main.tile[q.X, q.Y].HasTile && Main.tile[q.X, q.Y].TileType == tile) return true; return false; }

        /// <summary>What it put down here, so that it is not made twice and comes along again.</summary>
        void Mark()
        {
            if (floor == 0) return; for (int x = floor - 1; x <= floor + 8; x++) for (int y = row - 1; y <= row; y++) if (Main.tile[x, y].HasTile && Array.IndexOf(Shop, (int)Main.tile[x, y].TileType) >= 0) mine.Add(new Point(x, y));
        }
        static readonly int[] Shop = { TileID.Furnaces, TileID.Hellforge, TileID.AdamantiteForge, TileID.Anvils, TileID.MythrilAnvil, TileID.WorkBenches };
        Inputs Make(Player p, Spot here, bool ground)
        {
            var io = new Inputs(); Recipe r = Next(p); if (!craft && r != null) { craft = true; idle = 0; BotLog.Write($"everything there for {r.createItem.Name}"); }
            if (craft && (r == null || ++idle > 60 * 90)) { craft = false; idle = 0; }
            if (!craft)
            {
                // Everything it put down comes along again.
                Doing = "packing up"; Point near = default; float nd = 1e9f; foreach (var q in mine) if (Main.tile[q.X, q.Y].HasTile && Array.IndexOf(Shop, (int)Main.tile[q.X, q.Y].TileType) >= 0) { float d = Math.Abs(q.X - here.X) + Math.Abs(q.Y - here.Y); if (d < nd) { nd = d; near = q; } }
                if (near == default || ++idle > 60 * (Main.tile[near.X, near.Y].TileType == TileID.MythrilAnvil ? 300 : 60)) { if (near == default && idle < 50) { idle++; return io; } mine.Clear(); idle = 0; seen = -9999; legs.Forget(); return io; }
                if (ground && new ReachGoal(near).Done(here)) { legs.Forget(); if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(near.X * 16 + 8, near.Y * 16 + 8); io.Use = true; } return io; }
                if (legs.Want is not ReachGoal rg || rg.At != near || legs.Finished) legs.Begin(new ReachGoal(near)); return legs.Tick(p);
            }
            Doing = "making " + r.createItem.Name; since = 0; p.AdjTiles(); Mark(); int need = -1; foreach (int t in r.requiredTile) if (t >= 0 && !p.adjTile[t]) { need = t; break; }
            if (need < 0) { if (cooldown > 0) return io; cooldown = 6; int type = r.createItem.type; if (Gear.Make(p, q => q == r)) { idle = 0; seen = -9999; } return io; }
            if (Book.Same(need).Contains(TileID.Hellforge) && need != TileID.Furnaces && Pack.Slot(p, i => Book.Same(need).Contains(i.createTile)) < 0 && Molten.Forges.Count > 0)
            {
                var f = Molten.Forges.OrderBy(q => Math.Abs(q.X - here.X) + Math.Abs(q.Y - here.Y)).First(); idle = 0; Doing = "to the Hellforge";
                if (Math.Abs(f.X - here.X) < 55 && Math.Abs(f.Y - here.Y) < 30 && Main.tile[f.X, f.Y].TileType != TileID.Hellforge || ++fetch > 60 * 400) { fetch = 0; Molten.Forges.Remove(f); seen = -9999; return io; }
                if (legs.Want is not SpotGoal wf || Math.Abs(wf.Target.X - f.X) > 2 || legs.Finished) legs.Begin(new SpotGoal(f.X, f.Y, 2)); return legs.Tick(p);
            }
            // It stands already, only out of reach. A rare one is worth any walk, a furnace is not.
            Point stood = default; float sd = 1e9f; foreach (var q in mine.ToList()) if (Main.tile[q.X, q.Y].HasTile && Book.Same(need).Contains(Main.tile[q.X, q.Y].TileType))
            {
                float d = Math.Abs(q.X - here.X) + Math.Abs(q.Y - here.Y); if (d > 120 && need != TileID.MythrilAnvil && need != TileID.AdamantiteForge && need != TileID.Hellforge) { mine.Remove(q); continue; }
                if (d < sd) { sd = d; stood = q; }
            }
            if (stood != default)
            {
                if (++fetch > 60 * 300) { fetch = 0; BotLog.Write($"can't get back to my {need} at {stood}", true); mine.RemoveWhere(q => Math.Abs(q.X - stood.X) < 5); seen = -9999; return io; }
                Doing = "back to where I left " + Lang.GetItemNameValue(Book.Makers(Main.tile[stood.X, stood.Y].TileType).FirstOrDefault()); idle = 0;
                if (legs.Want is not SpotGoal wg || wg.Target.X != stood.X || wg.Target.Y != stood.Y || legs.Finished) legs.Begin(new SpotGoal(stood.X, stood.Y, 2)); return legs.Tick(p);
            }
            fetch = 0;
            if (!ground || FlatGoal.Start(here) is not int s) { if (legs.Want is not FlatGoal || legs.Finished) legs.Begin(new FlatGoal()); return legs.Tick(p); }
            floor = s; row = here.Y; legs.Forget(); int slot = -1, put = need; foreach (int e in Book.Same(need)) { slot = Pack.Slot(p, i => i.createTile == e); if (slot >= 0) { put = e; break; } }
            if (slot < 0) { if (mine.Count > 0) { idle += 60; } return io; }
            int at = put is TileID.Furnaces or TileID.Hellforge or TileID.AdamantiteForge ? s + 1 : put is TileID.Anvils or TileID.MythrilAnvil ? s + 5 : s + 3;
            if (Pack.Hold(p, slot)) { io.Aim = new Vector2(at * 16 + 8, row * 16 + 8); io.Use = true; }
            return io;
        }
    }
}
