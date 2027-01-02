using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Obsidian in sight on the way to somewhere else. Every hellstone bar takes a piece, and hell has none. With a gold or platinum pickaxe it is mined;
    /// fewer than half the games have one by then, and for the others a bomb gets it out just as well.
    /// </summary>
    public class Glass
    {
        const int SightX = 58, SightY = 32, Near = 7;
        enum Phase { Go, Dig, Throw, Away, Collect }
        public readonly Runner Legs = new();
        public bool Busy { get; private set; }
        public string Doing => phase switch { Phase.Dig => "mining obsidian", Phase.Away => "away from the bomb", Phase.Collect => "picking up obsidian", _ => "going for obsidian" };
        /// <summary>How much is in the bag.</summary>
        public static int Has(Player p) => Pack.Count(p, i => i.type == ItemID.Obsidian);
        readonly Dictionary<Point, (int n, uint until)> not = new(); readonly HashSet<Point> no = new(), seen = new();
        Phase phase; Point target; bool mines; int ticks, allowed, since, start, bombs, digTicks, idle, noWay; bool weighed; uint looked; Point block;

        static int Bomb(Player p) => Pack.Slot(p, i => i.type == ItemID.Bomb);
        static bool Tile(int x, int y) => Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Obsidian;
        void Go(Phase f) { phase = f; since = idle = 0; Legs.Forget(); }

        /// <summary>True while it has the controls.</summary>
        public bool Tick(Player p, in MoveStats stats, bool sync, ref Inputs io)
        {
            if (Tune.Obsidian <= 0f || p.dead) { Stop(); return false; }
            Legs.Stats = stats; Legs.Synchronous = sync; Legs.AvoidNights = true;
            Spot here = Runner.Where(p); bool ground = p.velocity.Y == 0f; int pick = Pack.BestPick(p); bool able = pick >= 0 && p.inventory[pick].pick >= 55;
            if (!Busy)
            {
                if (!ground || p.wet || p.chest >= 0 || p.statLife < p.statLifeMax2 * 0.5f || Main.GameUpdateCount - looked < 45 || here.Y < Main.worldSurface || Has(p) >= Tune.Obsidian || !able && Bomb(p) < 0) return false;
                looked = Main.GameUpdateCount; mines = able && Look(here, p.inventory[pick].pick); if (!mines && (Bomb(p) < 0 || !Look(here, 0))) return false;
                Busy = true; weighed = false; ticks = noWay = 0; start = Has(p); allowed = 60 * 25; no.Clear(); Go(Phase.Go); Begin(mines);
            }
            since++;
            // It mostly lies where water came down on lava, so under water. A breath is enough for a few pieces.
            string why = ++ticks > allowed ? "took too long" : Grid.HeadUnder(p) && p.breath < p.breathMax * 0.4f || Legs.Goal is AirGoal ? "out of breath" : p.lavaWet ? "in lava" : Legs.Pacing >= 4 ? "pacing up and down" : null;
            if (why != null) { int got = Has(p) - start; GiveUp($"{why}, {phase}, {ticks / 60} s, got {got}"); return false; }
            switch (phase)
            {
                case Phase.Go:
                    if (ground && (mines ? new ReachGoal(target).Done(here) : Math.Abs(here.X - target.X) <= 1 && Math.Abs(here.Y - target.Y) <= 1)) { bombs = Pack.Count(p, i => i.type == ItemID.Bomb); Go(mines ? Phase.Dig : Phase.Throw); return true; }
                    if (Legs.Want == null || Legs.Finished) Begin(mines);
                    io = Legs.Tick(p);
                    if (!weighed && Legs.Current != null)
                    {
                        weighed = true; float need = Legs.Left(); int n = Around(target, mines ? Near : 4);
                        if (!Legs.Reaches || need > 60f * (Tune.Drench > 1f && Glaze.On ? 15f + Math.Min(20, n) * 8f : 5f + Math.Min(20, n) * 2f)) { GiveUp($"{n} pieces, would take {need / 60:0} s"); return false; }
                        BotLog.Write($"obsidian at {target}, {n} pieces, {need / 60:0} s away, {(mines ? "mining it" : "with a bomb")}, {Has(p)} so far", true); allowed = ticks + (int)(need * 2.2f) + 60 * 45;
                    }
                    noWay = Legs.Current == null && ground ? noWay + 1 : 0; if (noWay > 120) { GiveUp("no way to it"); return false; }
                    return true;
                case Phase.Dig:
                    if (Has(p) >= Tune.Obsidian) { Go(Phase.Collect); return true; }
                    if (Next(here, p.inventory[pick].pick) is not Point t) { Go(Phase.Collect); return true; }
                    if (!new ReachGoal(t).Done(here) || !ground)
                    {
                        if (Legs.Want is not ReachGoal g || g.At != t || Legs.Finished) Legs.Begin(new ReachGoal(t));
                        if (++idle > 60 * 6) { no.Add(t); idle = 0; } io = Legs.Tick(p); return true;
                    }
                    Legs.Forget(); idle = 0; if (block != t) { block = t; digTicks = 0; } if (++digTicks > 60 * 4) { no.Add(t); return true; }
                    io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow);
                    if (Pack.Hold(p, pick)) { io.Aim = new Vector2(t.X * 16 + 8, t.Y * 16 + 8); io.Use = true; }
                    return true;
                case Phase.Throw:
                    int b = Bomb(p); if (Pack.Count(p, i => i.type == ItemID.Bomb) < bombs) { Go(Phase.Away); return true; }
                    if (b < 0 || since > 60 * 4) { GiveUp("no bomb to throw"); return false; }
                    if (p.itemAnimation == 0 && Pack.Hold(p, b)) { io.Aim = p.Bottom + new Vector2(0f, 24f); io.Use = true; }
                    return true;
                case Phase.Away:
                    Projectile lit = null; foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.type == ProjectileID.Bomb) lit = q;
                    if (lit == null && since > 20 || since > 60 * 6) { Go(Phase.Collect); return true; }
                    int bx = lit == null ? target.X : (int)(lit.Center.X / 16f), by = lit == null ? target.Y : (int)(lit.Center.Y / 16f);
                    if (new ClearGoal(bx, by, 9).Done(here) && ground) { Legs.Forget(); return true; }
                    if (Legs.Want is not ClearGoal || Legs.Finished) Legs.Begin(new ClearGoal(bx, by, 10));
                    io = Legs.Tick(p); return true;
                default:
                    Item best = null; float d = 60 * 16;
                    foreach (Item it in Main.ActiveItems) if (it.type == ItemID.Obsidian && (!it.lavaWet || Tune.Pails > 0f) && Vector2.Distance(it.Center, p.Center) < d && !no.Contains(new Point(it.whoAmI, -1))) { best = it; d = Vector2.Distance(it.Center, p.Center); }
                    if (best == null || since > 60 * 25)
                    {
                        if (best == null && since < 40) return true;
                        BotLog.Write($"got {Has(p) - start} obsidian in {ticks / 60} s, {Has(p)} now", true); if (Has(p) == start) Mark(4); else Mark(1); Stop(); return false;
                    }
                    if (d < 44f && ground && ++idle % 45 == 44) Stash.TossOne(p);
                    if (since % (60 * 7) == 0) { no.Add(new Point(best.whoAmI, -1)); return true; }
                    int ix = (int)(best.Center.X / 16f), iy = (int)(best.Center.Y / 16f);
                    // In the lava it doesn't burn. From the edge it comes flying when it is close enough.
                    if (best.lavaWet) { var q = new Point(ix, iy); if (new BankOfGoal(q, 2, 2, 2).Done(here) && ground) { Legs.Forget(); if (++idle > 60 * 3) { no.Add(new Point(best.whoAmI, -1)); idle = 0; } return true; } if (Legs.Want is not BankOfGoal w || Math.Abs(w.At.X - ix) + Math.Abs(w.At.Y - iy) > 1 || Legs.Finished) Legs.Begin(new BankOfGoal(q, 2, 2, 2)); io = Legs.Tick(p); return true; }
                    if (Legs.Want is not SpotGoal s || Math.Abs(s.Target.X - ix) > 1 || Math.Abs(s.Target.Y - iy) > 1 || Legs.Finished) Legs.Begin(new SpotGoal(ix, iy, 1));
                    io = Legs.Tick(p); return true;
            }
        }

        void Begin(bool mines) => Legs.Begin(mines ? new ReachGoal(target) : new SpotGoal(target.X, target.Y, 1));
        void Mark(int by) { int n = not.TryGetValue(target, out var o) ? o.n + by : by; not[target] = (n, Main.GameUpdateCount + (uint)(60 * 12 * n)); }
        void GiveUp(string why) { Mark(ticks > 60 * 20 && Has(Buddy.Me) == start ? 4 : 1); BotLog.Write($"leaving the obsidian at {target}: {why}"); Stop(); }
        public void Stop() { if (Busy) { Busy = false; Legs.Forget(); } }

        public static int Around(Point q, int r) { int n = 0; for (int x = q.X - r; x <= q.X + r; x++) for (int y = q.Y - r; y <= q.Y + r; y++) if (Tile(x, y)) n++; return n; }

        /// <summary>The next piece of the same vein.</summary>
        Point? Next(Spot here, int pick)
        {
            Point? best = null; int d = 99;
            for (int x = target.X - Near; x <= target.X + Near; x++) for (int y = target.Y - Near; y <= target.Y + Near; y++)
            {
                int far = Math.Abs(x - here.X) + Math.Abs(y - here.Y) + (y > here.Y ? 6 : 0);
                // Not what it stands on, with lava underneath.
                if (y > here.Y && x >= here.X - 1 && x <= here.X + 2 && (Grid.Lava(x, y + 1) || Grid.Lava(x, y + 2) || Grid.Lava(x, y + 3))) continue;
                if (far < d && Tile(x, y) && !no.Contains(new Point(x, y)) && Grid.DigTicks(x, y, pick, 10) > 0) { d = far; best = new Point(x, y); }
            }
            return best;
        }

        /// <summary>Room for the body and something to stand on.</summary>
        static bool Stands(int x, int y)
        {
            if (!Grid.Support(x, y + 1) && !Grid.Support(x + 1, y + 1)) return false;
            for (int i = 0; i < 2; i++) for (int h = 0; h < 3; h++) if (Grid.Blocks(x + i, y - h) || Grid.Damp(x + i, y - h)) return false;
            return true;
        }

        bool Look(Spot here, int pick)
        {
            float best = 0f; bool any = false;
            bool Off(int x, int y) { foreach (var q in not) if (Math.Abs(q.Key.X - x) <= 3 && Math.Abs(q.Key.Y - y) <= 3 && (q.Value.n >= 4 || Main.GameUpdateCount < q.Value.until)) return true; return false; }
            for (int x = here.X - SightX; x < here.X + SightX; x++) for (int y = here.Y - SightY; y < here.Y + SightY; y++)
            {
                if (!Tile(x, y)) continue; if (seen.Add(new Point(x, y)) && seen.Count % 10 == 0) BotLog.Write($"obsidian: {seen.Count} pieces seen so far"); int n = Around(new Point(x, y), pick > 0 ? Near : 4); if (n < 4) continue;
                Point at = new(x, y);
                if (pick > 0) { if (Grid.DigTicks(x, y, pick, 10) <= 0) continue; }
                else
                {
                    // The bomb goes off where it stands: a place right next to as much of it as there is.
                    bool found = false; for (int k = 0; k < 9 && !found; k++) for (int j = -3; j <= 3 && !found; j++) { int a = x + (k % 2 == 0 ? k / 2 : -(k + 1) / 2) , b = y + j; if (Grid.InBounds(a, b) && Math.Abs(a - x) <= 3 && Stands(a, b)) { at = new Point(a, b); found = true; } }
                    if (!found || (n = Around(at, 3)) < 5) continue;
                }
                float v = Math.Min(n, 20) * 3f - Math.Abs(at.X - here.X) * 0.6f - Math.Abs(at.Y - here.Y) + 60f; if (v <= best || Off(at.X, at.Y)) continue;
                best = v; target = at; any = true;
            }
            return any;
        }
    }
}
