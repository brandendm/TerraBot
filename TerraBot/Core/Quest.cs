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

        readonly int goal, count; readonly Runner legs = new(); Hardrock altar; public Runner Legs => altar?.Legs ?? legs;
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "planning";
        public Blueprint Plan { get; private set; }
        public int Altars { get; private set; }
        public static int Ticks;   // how long planning took, for the rig

        int ticks, bag, seen, since, dir, turns, home, pace, got, picked, idle; bool there; Errand now; Point vein, sink; readonly Hunter hunter = new(); readonly Quiver quiver = new();
        readonly HashSet<Point> skip = new(); readonly Dictionary<Biome, int> known = new(); readonly Dictionary<string, (int fails, int until)> aside = new();
        bool craft; int floor, row, cooldown, stuck; readonly HashSet<Point> mine = new();

        public Quest(int goal, int count = 1) { this.goal = goal; this.count = count; }

        void End(string why, Player p) { Finished = true; Keep.Clear(); legs.Forget(); BotLog.Write($"quest: {why}, {ticks / 60}s, me at {Runner.Where(p)}", true); }
        static string Name(Errand e) => $"{e.Way.How} {e.Name} {e.Way.At.B} {e.Way.At.L}";
        static bool In(Player p, Biome b) => b switch { Biome.Any => true, Biome.Evil => p.ZoneCorrupt || p.ZoneCrimson, Biome.Jungle => p.ZoneJungle, Biome.Snow => p.ZoneSnow, Biome.Desert => p.ZoneDesert || p.ZoneUndergroundDesert, Biome.Hallow => p.ZoneHallow, Biome.Ocean => p.ZoneBeach, _ => p.ZoneDungeon };
        static bool In(int y, Layer l) => l switch { Layer.Surface => y < Main.worldSurface, Layer.Under => y > Main.worldSurface && y < Main.maxTilesY - 220, Layer.Cavern => y > Main.rockLayer + 5 && y < Main.maxTilesY - 220, _ => y > Main.maxTilesY - 190 };
        static int Row(Way w, int x) => w.At.L switch { Layer.Surface => Grid.SurfaceY(x) - 1, Layer.Under => (int)Main.worldSurface + 10 + w.Deep / 2, Layer.Cavern => Math.Min((int)Main.rockLayer + (w.How == How.Hunt ? 40 : w.Deep), Main.maxTilesY - 260), _ => Main.maxTilesY - 170 };

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++; since++; legs.Stats = stats; legs.Synchronous = sync; Spot here = Runner.Where(p); var io = new Inputs(); bool ground = p.velocity.Y == 0f;
            if (p.dead) { legs.Forget(); there = false; craft = false; return io; }
            if (cooldown > 0) cooldown--;
            if (dir == 0) dir = Main.dungeonX > Main.maxTilesX / 2 ? 1 : -1;
            foreach (var b in new[] { Biome.Evil, Biome.Jungle, Biome.Snow, Biome.Desert, Biome.Hallow, Biome.Dungeon }) if (ticks % 30 == 0 && In(p, b)) known[b] = here.X;
            if (!craft && mine.Count == 0 && Pack.Count(p, i => i.type == goal) >= count) { End($"got {Lang.GetItemNameValue(goal)}", p); return io; }
            if (ticks % 120 == 0) Stash.MakeRoom(p);

            int sum = 17; for (int i = 0; i < 58; i++) { Item it = p.inventory[i]; if (!it.IsAir && !it.IsACoin && it.ammo <= 0) sum = sum * 31 + it.type * 1009 + it.stack; }
            if (Plan == null || sum != bag && ticks - seen > 60 || ticks - seen > 1800)
            {
                bag = sum; seen = ticks; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); var next = Blueprint.For(p, goal, count, Altars, Shop.Where(Standing)); Ticks = (int)((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000 / System.Diagnostics.Stopwatch.Frequency);
                string was = Plan?.ToString()[(Plan.ToString().IndexOf(':') + 1)..], isNow = next.ToString(); if (Plan == null || ticks % 7 == 0 || was != isNow[(isNow.IndexOf(':') + 1)..] && next.Fetch.Count != Plan.Fetch.Count) BotLog.Write($"plan ({Ticks}ms): {isNow}");
                Plan = next; Keep.Clear(); foreach (int u in next.Used) Keep.Add(u);
                if (next.Seconds >= Book.Never) { if (++stuck > 5) { End("no way to get that", p); return io; } }
                else stuck = 0;
                if (now != null) now = next.Fetch.Find(f => Name(f) == Name(now));
            }
            if (craft || mine.Count > 0 || ground && ticks % 20 == 0 && Next(p) != null) return Make(p, here, ground);
            { string d = Doing; if (quiver.Tick(p, here, legs, ref io, ref d)) { Doing = d; return io; } }

            // What lies about and is wanted, then what is in sight, then the errand itself.
            if (Collect(p, ref io)) return io;
            if (Dig(p, here, ground, ref io)) return io;
            Choose(p, here); if (now == null) { Doing = "nothing to do"; return io; }
            // No headway: something else for a while, or the other way.
            if (since > 60 * 240) { string n = Name(now); var (f, _) = aside.GetValueOrDefault(n); aside[n] = (f + 1, ticks + 60 * 180); BotLog.Write($"no headway with {n}, set aside", true); dir = -dir; there = false; sink = default; altar = null; now = null; since = 0; legs.Forget(); return io; }

            if (now.Way.How == How.Altar)
            {
                altar ??= new Hardrock { Only = now.Missing }; int a0 = altar.Altars; if (hunter.Tick(p, here, legs, true, true, false, ref io) && Prey(p)) { Doing = "hunting on the way"; since--; return io; }
                io = altar.Tick(p, stats, sync); Doing = altar.Doing; if (altar.Altars > a0) { Altars++; since = 0; seen = -9999; }
                if (altar.Finished) { altar = null; now = null; Plan = null; } return io;
            }
            if (!Travel(p, here, ground, now.Way, ref io)) return io;
            if (now.Way.How == How.Hunt)
            {
                Doing = $"hunting for {now.Name} ({now.Missing} to go)"; if (hunter.Tick(p, here, legs, false, now.Way.Prey != null, now.Way.At.L == Layer.Surface, ref io)) return io;
                if (legs.Want is not CaveGoal && legs.Want is not ColumnGoal || legs.Finished) { pace++; int x = Math.Clamp(home + (pace % 2 == 0 ? 22 : -22), 380, Main.maxTilesX - 380); legs.Begin(now.Way.At.L == Layer.Surface ? new ColumnGoal(x) : new CaveGoal(x, here.Y)); }
                return legs.Tick(p);
            }
            Doing = "looking for " + now.Name; Edge(here, now.Way.At.B == Biome.Any);
            if (now.Way.Tiles.Contains(TileID.Trees)) { var bot = p.GetModPlayer<BotPlayer>(); if (bot.Gear == null) bot.Gear = Gear.ForWood(Gear.Wood(p) + now.Missing); return io; }
            { int row = Row(now.Way, here.X); if (legs.Want is not CaveGoal c || legs.Finished || Math.Sign(c.X - here.X) != dir) legs.Begin(now.Way.At.L == Layer.Surface ? new ColumnGoal(here.X + dir * 60) : new CaveGoal(Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380), row)); }
            return legs.Tick(p);
        }

        bool Edge(Spot here, bool count) { if (here.X < 420 && dir < 0) { dir = 1; turns++; return true; } if (here.X > Main.maxTilesX - 420 && dir > 0) { dir = -1; turns++; return true; } return false; }

        // ---- which one ----

        bool Can(Player p, Way w) { int k = Pack.BestPick(p); return w.Pick <= (k < 0 ? 0 : p.inventory[k].pick) && w.Altars <= Altars; }
        void Choose(Player p, Spot here)
        {
            if (now != null && ticks % 600 != 0 || Plan == null) return;
            Errand best = null; float low = 1e9f;
            foreach (var f in Plan.Fetch)
            {
                if (!Can(p, f.Way)) continue; if (aside.TryGetValue(Name(f), out var a) && ticks < a.until) continue;
                float t = f.Way.Each * f.Missing; if (!In(p, f.Way.At.B)) t += known.TryGetValue(f.Way.At.B, out int kx) ? Math.Abs(kx - here.X) * 0.12f : 120f; if (!In(here.Y, f.Way.At.L)) t += Math.Abs(Row(f.Way, here.X) - here.Y) * 0.12f;
                // Altars bring the ore that everything after them waits for.
                if (f.Way.How == How.Altar) t -= 200f; if (now != null && Name(now) == Name(f)) t *= 0.6f; if (t < low) { low = t; best = f; }
            }
            if (best == null) { if (aside.Count > 0) { foreach (var k in aside.Keys.ToList()) aside[k] = (aside[k].fails, 0); } return; }
            if (now == null || Name(now) != Name(best)) { BotLog.Write($"now: {Name(best)}, {best.Missing} to go", true); there = false; sink = default; since = 0; legs.Forget(); altar = null; }
            now = best;
        }

        // ---- getting there ----

        /// <summary>True once it is where this is found.</summary>
        bool Travel(Player p, Spot here, bool ground, Way w, ref Inputs io)
        {
            bool biome = In(p, w.At.B), layer = In(here.Y, w.At.L); int row = Row(w, there && w.How == How.Hunt ? home : here.X);
            if (biome && layer && (!there || Math.Abs(here.X - home) < 60 || w.How == How.Mine)) { if (!there) { there = true; sink = default; home = Math.Clamp(here.X + (w.At.B == Biome.Any ? 0 : dir * 40), 380, Main.maxTilesX - 380); BotLog.Write($"there: {w.At} at {here}, {ticks / 60}s", true); } return true; }
            Doing = $"off to the {w.At.B} {w.At.L}".ToLower();
            if (there && Math.Abs(here.X - home) < 200 && w.How == How.Hunt) { if (legs.Want is not SpotGoal s0 || s0.Target.X != home || legs.Finished) { if (++idle > 6) { idle = 0; there = false; } legs.Begin(new SpotGoal(home, row, 8)); } io = legs.Tick(p); return false; }
            there = false;
            // Down or up in one go, whatever the edge of it says on the way.
            if (biome && sink == default && !layer) { sink = new Point(Math.Clamp(here.X + (w.At.B == Biome.Any ? 4 : 30) * dir, 380, Main.maxTilesX - 380), row); picked = ticks; legs.Forget(); }
            if (sink != default)
            {
                if (Math.Abs(here.Y - sink.Y) <= 8 && Math.Abs(here.X - sink.X) <= 8 || ticks - picked > 60 * 120) { bool done = ticks - picked <= 60 * 120; sink = default; legs.Forget(); if (!biome || !done) known.Remove(w.At.B); return false; }
                if (legs.Want is not SpotGoal sg || sg.Target.X != sink.X || legs.Finished) legs.Begin(new SpotGoal(sink.X, sink.Y, 6)); io = legs.Tick(p); return false;
            }
            if (known.TryGetValue(w.At.B, out int kx)) { if (Math.Abs(kx - here.X) < 12) known.Remove(w.At.B); else dir = Math.Sign(kx - here.X); }
            Edge(here, true);
            { int x = Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380); if (known.TryGetValue(w.At.B, out kx) && Math.Abs(kx - here.X) < 90) x = kx;
              bool up = w.At.L == Layer.Surface && here.Y < Main.worldSurface; if (up ? legs.Want is not ColumnGoal cc || legs.Finished || Math.Sign(cc.X - here.X) != dir : legs.Want is not CaveGoal c || legs.Finished || Math.Sign(c.X - here.X) != dir) legs.Begin(up ? new ColumnGoal(x) : new CaveGoal(x, Math.Max(here.Y, (int)Main.worldSurface))); }
            io = legs.Tick(p); return false;
        }

        // ---- taking things ----

        bool Prey(Player p) => Plan != null && Plan.Fetch.Any(f => f.Way.How == How.Hunt && f.Way.Prey != null && f.Way.Prey.Any(Hunter.Meaty));

        bool Collect(Player p, ref Inputs io)
        {
            if (Plan == null) return false; Item best = null; float near = 640f;
            foreach (Item it in Main.ActiveItems) if (Plan.Fetch.Any(f => f.Way.Item == it.type || Keep.Contains(it.type) && f.Way.How == How.Hunt && f.Way.Item == it.type || f.Way.Tiles.Length > 1 && f.Way.Tiles.Contains(it.createTile))) { float d = Vector2.Distance(it.Center, p.Center); if (d < near && !skip.Contains(new Point(-1 - it.whoAmI, it.type))) { near = d; best = it; } }
            if (best == null) { got = 0; return false; }
            int x = (int)(best.Center.X / 16), y = (int)(best.Center.Y / 16); if (++got > 60 * 12) { got = 0; skip.Add(new Point(-1 - best.whoAmI, best.type)); return false; }
            Doing = "picking up " + best.Name; since = 0; if (legs.Want is not SpotGoal g || Math.Abs(g.Target.X - x) > 2 || Math.Abs(g.Target.Y - y) > 2 || legs.Finished) legs.Begin(new SpotGoal(x, y, 1));
            io = legs.Tick(p); return true;
        }

        int dug; int wantTile;
        bool Dig(Player p, Spot here, bool ground, ref Inputs io)
        {
            if (Plan == null) return false;
            if (vein != default && (!Main.tile[vein.X, vein.Y].HasTile || Main.tile[vein.X, vein.Y].TileType != wantTile || !Wanted(p, wantTile) || ++dug > 60 * 40))
            {
                if (dug > 60 * 40) for (int x = vein.X - 5; x <= vein.X + 5; x++) for (int y = vein.Y - 5; y <= vein.Y + 5; y++) skip.Add(new Point(x, y));
                vein = default; legs.Forget();
            }
            if (vein == default && ground && ticks % 10 == 0)
            {
                // On the way to something else only what is close.
                float bd = now != null && now.Way.How == How.Mine && In(here.Y, now.Way.At.L) ? 1e9f : 45f; var want = Plan.Fetch.Where(f => f.Way.How == How.Mine && f.Way.Each > 1f && Can(p, f.Way) || f == now && f.Way.How == How.Mine).SelectMany(f => f.Way.Tiles).Where(t => t != TileID.Trees).ToHashSet(); if (want.Count == 0) return false;
                for (int x = here.X - SightX; x < here.X + SightX; x++) for (int y = here.Y - SightY; y < here.Y + SightY; y++)
                {
                    if (!Grid.InBounds(x, y) || !Main.tile[x, y].HasTile || !want.Contains(Main.tile[x, y].TileType) || skip.Contains(new Point(x, y)) || Grid.BadLiquid(x, y - 1)) continue;
                    float d = Math.Abs(x - here.X) + 1.6f * Math.Abs(y - here.Y); if (d < bd) { bd = d; vein = new Point(x, y); wantTile = Main.tile[x, y].TileType; }
                }
                dug = 0;
            }
            if (vein == default) return false;
            Doing = "digging up " + Lang.GetItemNameValue(Plan.Fetch.FirstOrDefault(f => f.Way.Tiles.Contains(wantTile))?.Way.Item ?? 0); since = 0;
            if (new ReachGoal(vein).Done(here) && ground) { legs.Forget(); if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(vein.X * 16 + 8, vein.Y * 16 + 8); io.Use = true; } return true; }
            if (legs.Want is not ReachGoal rg || rg.At != vein || legs.Finished) legs.Begin(new ReachGoal(vein)); io = legs.Tick(p); return true;
        }
        bool Wanted(Player p, int tile) => Plan.Fetch.Any(f => f.Way.How == How.Mine && f.Way.Tiles.Contains(tile) && Can(p, f.Way));

        // ---- making things ----

        /// <summary>The next thing on the list for which everything is in the bag, stations too.</summary>
        Recipe Next(Player p)
        {
            if (Plan == null) return null;
            foreach (var (r, times) in Plan.Craft)
            {
                bool all = true; foreach (var need in r.requiredItem) if (Pack.Count(p, i => Book.Alike(r, need.type).Contains(i.type)) < need.stack * Math.Max(1, times)) { all = false; break; }
                if (!all) continue; foreach (int t in r.requiredTile) if (t >= 0 && !p.adjTile[t] && !Book.Same(t).Any(e => Standing(e) || Pack.Slot(p, i => i.createTile == e) >= 0)) { all = false; break; }
                if (all) return r;
            }
            return null;
        }
        bool Standing(int tile) { foreach (var q in mine) if (Main.tile[q.X, q.Y].HasTile && Main.tile[q.X, q.Y].TileType == tile) return true; return false; }

        static readonly int[] Shop = { TileID.Furnaces, TileID.Hellforge, TileID.AdamantiteForge, TileID.Anvils, TileID.MythrilAnvil, TileID.WorkBenches };
        Inputs Make(Player p, Spot here, bool ground)
        {
            var io = new Inputs(); Recipe r = Next(p); if (!craft && r != null) { craft = true; idle = 0; BotLog.Write($"everything there for {r.createItem.Name}"); }
            if (craft && (r == null || ++idle > 60 * 90)) { craft = false; idle = 0; }
            if (!craft)
            {
                // Everything it put down comes along again.
                Doing = "packing up"; Point near = default; float nd = 1e9f; foreach (var q in mine) if (Main.tile[q.X, q.Y].HasTile && Array.IndexOf(Shop, (int)Main.tile[q.X, q.Y].TileType) >= 0) { float d = Math.Abs(q.X - here.X) + Math.Abs(q.Y - here.Y); if (d < nd) { nd = d; near = q; } }
                if (near == default || ++idle > 60 * 100) { if (near == default && idle < 50) { idle++; return io; } mine.Clear(); idle = 0; seen = -9999; legs.Forget(); return io; }
                if (ground && new ReachGoal(near).Done(here)) { legs.Forget(); if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(near.X * 16 + 8, near.Y * 16 + 8); io.Use = true; } return io; }
                if (legs.Want is not ReachGoal rg || rg.At != near || legs.Finished) legs.Begin(new ReachGoal(near)); return legs.Tick(p);
            }
            Doing = "making " + r.createItem.Name; since = 0; p.AdjTiles(); int need = -1; foreach (int t in r.requiredTile) if (t >= 0 && !p.adjTile[t]) { need = t; break; }
            if (need < 0) { if (cooldown > 0) return io; cooldown = 6; int type = r.createItem.type; if (Gear.Make(p, q => q == r)) { idle = 0; seen = -9999; } return io; }
            if (!ground || FlatGoal.Start(here) is not int s) { if (legs.Want is not FlatGoal || legs.Finished) legs.Begin(new FlatGoal()); return legs.Tick(p); }
            floor = s; row = here.Y; legs.Forget(); int slot = -1, put = need; foreach (int e in Book.Same(need)) { slot = Pack.Slot(p, i => i.createTile == e); if (slot >= 0) { put = e; break; } }
            if (slot < 0) { if (mine.Count > 0) { idle += 60; } return io; }
            int at = put is TileID.Furnaces or TileID.Hellforge or TileID.AdamantiteForge ? s + 1 : put is TileID.Anvils or TileID.MythrilAnvil ? s + 5 : s + 3;
            if (Pack.Hold(p, slot)) { io.Aim = new Vector2(at * 16 + 8, row * 16 + 8); io.Use = true; } for (int x = s - 1; x <= s + 8; x++) if (Main.tile[x, row].HasTile && Main.tile[x, row].TileType == put) mine.Add(new Point(x, row));
            for (int x = s - 1; x <= s + 8; x++) for (int y = row - 1; y <= row; y++) if (Main.tile[x, y].HasTile && Array.IndexOf(Shop, (int)Main.tile[x, y].TileType) >= 0) mine.Add(new Point(x, y));
            return io;
        }
    }
}
