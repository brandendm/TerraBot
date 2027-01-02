using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>On firm ground, with this bit of a pool in reach of the hands, also when it lies lower.</summary>
    public class BankOfGoal : Goal
    {
        public readonly Point At;
        readonly int side, up, low;
        public BankOfGoal(Point at, int side = 4, int up = 4, int low = 3) { At = at; this.side = side; this.up = up; this.low = low; }
        public override bool Done(Spot s) => At.X >= s.X - side && At.X <= s.X + side + 1 && At.Y >= s.Y - up && At.Y <= s.Y + low && Grid.Solid(s.X, s.Y + 1) && Grid.Solid(s.X + 1, s.Y + 1)
            && !Grid.BadLiquid(s.X, s.Y) && !Grid.BadLiquid(s.X + 1, s.Y) && !Grid.BadLiquid(s.X - 1, s.Y) && !Grid.BadLiquid(s.X + 2, s.Y) && !Grid.Damp(s.X, s.Y - 2) && !Grid.Damp(s.X + 1, s.Y - 2);
        public override float Estimate(Spot s) => Math.Max(0, Math.Abs(At.X - s.X) - side) * 5.4f + Math.Max(0, Math.Abs(At.Y - s.Y) - low) * 5f;
        public override int Heading(Spot s) => Math.Sign(At.X - s.X);
        public override float Greed => 1.8f;
    }

    /// <summary>
    /// Most games see little or no obsidian. A few buckets out of spare iron, filled at the first pool on the way, are emptied over the first lava with firm ground next to it.
    /// Three pieces a bucket. Glass then goes and gets them.
    /// </summary>
    public class Pail
    {
        const int SightX = 50, SightY = 28;
        public readonly Runner Legs = new();
        public bool Busy { get; private set; }
        public string Doing => pouring ? "pouring water on lava" : "filling buckets";
        readonly Dictionary<Point, uint> not = new(); Point target; bool pouring, weighed; int ticks, allowed, had, idle, noWay, settle; uint looked; public static int Poured;
        /// <summary>Where it last filled one and where it last emptied one.</summary>
        public static Point Pool, Lake;
        static int Empty(Player p) => Pack.Count(p, i => i.type == ItemID.EmptyBucket);
        static int Full(Player p) => Pack.Count(p, i => i.type == ItemID.WaterBucket);
        /// <summary>Buckets it still needs for what is missing.</summary>
        public static int Wanted(Player p) => Tune.Pails <= 0f || Tune.Obsidian <= 0f || Main.hardMode || Glass.Has(p) >= 20 ? 0 : Math.Max(0, Math.Min((int)Tune.Pails, (int)Math.Ceiling((Tune.Obsidian - Glass.Has(p)) / (Tune.Pour > 0f ? 3f : 1.3f))) - Empty(p) - Full(p));

        public bool Tick(Player p, in MoveStats stats, bool sync, ref Inputs io)
        {
            if (Tune.Pails <= 0f || p.dead) { Stop(); return false; }
            Legs.Stats = stats; Legs.Synchronous = sync; Legs.AvoidNights = true; Spot here = Runner.Where(p); bool ground = p.velocity.Y == 0f; int full = Full(p), empty = Empty(p);
            if (!Busy)
            {
                if (full + empty == 0 || !ground || p.chest >= 0 || p.statLife < p.statLifeMax2 * 0.6f || Main.GameUpdateCount - looked < 45 || here.Y < Main.worldSurface) return false;
                looked = Main.GameUpdateCount; bool enough = Glass.Has(p) >= Math.Min(20f, Tune.Obsidian);
                // Pour once all of them are full, or the lava comes first and there is no water left to look for.
                if (enough || !(Tune.Pour > 0f && full > 0 && Look(here, true) || empty > 0 && Look(here, false))) return false;
                Busy = true; weighed = false; ticks = idle = noWay = settle = 0; had = pouring ? full : empty; allowed = 60 * 25; Legs.Begin(new BankOfGoal(target));
            }
            string why = ++ticks > allowed ? "took too long" : Legs.Goal is AirGoal ? "out of breath" : p.lavaWet ? "in lava" : Legs.Pacing >= 4 ? "pacing up and down" : null; if (why != null) { End(p, why); return false; }
            int left = pouring ? full : empty; if (left == 0) { End(p, "done"); return false; }
            if (ground && new BankOfGoal(target).Done(here))
            {
                Legs.Forget(); if (left < had) { had = left; idle = 0; if (pouring) { Lake = new Point(here.X, here.Y); Poured++; if (Tune.Drench > 0f) { settle = ticks + 100; allowed = Math.Max(allowed, ticks + 60 * 8); } } else Pool = new Point(here.X, here.Y); }
                // The water of the last bucket still stands where the next one would go: that is no reason to leave. Enough of it there already: on to picking it up.
                if (ticks < settle) { io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow); return true; }
                if (settle > 0 && Glass.Has(p) + Glass.Around(target, 6) >= Tune.Obsidian) { End(p, $"enough made, {Glass.Around(target, 6)} there"); return false; }
                if (++idle > 90 || !(pouring ? Pourable(target.X, target.Y) : Fillable(target.X, target.Y))) { if (Another(here)) idle = 0; else { End(p, "nothing more in reach"); return false; } }
                io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow); int want = pouring ? ItemID.WaterBucket : ItemID.EmptyBucket;
                if (Pack.Hold(p, Pack.Slot(p, i => i.type == want))) { io.Aim = new Vector2(target.X * 16 + 8, target.Y * 16 + 8); io.Use = p.itemAnimation == 0; }
                return true;
            }
            if (Legs.Want is not BankOfGoal g || g.At != target || Legs.Finished) Legs.Begin(new BankOfGoal(target));
            io = Legs.Tick(p);
            if (!weighed && Legs.Current != null)
            {
                weighed = true; float need = Legs.Left(); if (!Legs.Reaches || need > 60f * (Tune.Drench > 1f && Glaze.On ? 45f : 15f)) { End(p, $"would take {need / 60:0} s"); return false; }
                BotLog.Write($"{(pouring ? "lava" : "water")} at {target}, {need / 60:0} s away, {full} full buckets, {empty} empty, {Glass.Has(p)} obsidian", true); allowed = ticks + (int)(need * 2.2f) + 60 * 20;
            }
            noWay = Legs.Current == null && ground ? noWay + 1 : 0; if (noWay > 120) { End(p, "no way to it"); return false; }
            return true;
        }

        void End(Player p, string why)
        {
            BotLog.Write($"{(pouring ? "pouring" : "filling")} at {target}: {why}, {ticks / 60} s, {Full(p)} full, {Empty(p)} empty"); not[target] = Main.GameUpdateCount + 60 * (uint)(why == "done" ? 5 : 40); Stop();
        }
        public void Stop() { if (Busy) { Busy = false; Legs.Forget(); } }

        /// <summary>Deep enough to fill a bucket.</summary>
        static bool Fillable(int x, int y) => Water(x, y) && !Grid.Blocks(x, y) && (Water(x, y + 1) || Main.tile[x, y].LiquidAmount > 200);
        static bool Water(int x, int y) => Grid.InBounds(x, y) && Main.tile[x, y].LiquidAmount > 100 && Main.tile[x, y].LiquidType == LiquidID.Water;
        /// <summary>Air right over a pool of lava, at least two deep there and four wide.</summary>
        static bool Pourable(int x, int y)
        {
            if (!Grid.InBounds(x, y) || Main.tile[x, y].HasTile || Main.tile[x, y].LiquidAmount > 0) return false; int n = 0;
            for (int d = 1; d <= 3; d++) { if (Tune.Drench > 0f && Main.tile[x, y + d].HasTile && Main.tile[x, y + d].TileType == TileID.Obsidian) { for (int k = -4; k <= 4; k++) for (int j = 0; j <= 1; j++) if (Grid.Lava(x + k, y + d + j) && !Grid.Blocks(x + k, y + d + j) && !Grid.Blocks(x + k, y + d + j - 1)) n++; return n >= 3; } if (Main.tile[x, y + d].HasTile) return false; if (Grid.Lava(x, y + d)) { for (int k = -3; k <= 3; k++) if (Grid.Lava(x + k, y + d) && !Grid.Blocks(x + k, y + d)) n++; return n >= 4 && Main.tile[x, y + d].LiquidAmount > 150; } }
            return false;
        }

        bool Another(Spot here)
        {
            for (int k = 0; k <= 4; k++) for (int s = -1; s <= 1; s += 2) for (int y = here.Y - 4; y <= here.Y + 3; y++)
            { int x = here.X + (s > 0 ? 1 + k : -k); var q = new Point(x, y); if (q != target && new BankOfGoal(q).Done(here) && (pouring ? Pourable(x, y) : Fillable(x, y))) { target = q; return true; } }
            return false;
        }

        bool Look(Spot here, bool lava)
        {
            float best = 1e9f; bool any = false; int pk = Pack.BestPick(Buddy.Me); bool weak = Tune.Drench > 0f && lava && (pk < 0 || Buddy.Me.inventory[pk].pick < 55);
            for (int x = here.X - SightX; x < here.X + SightX; x++) for (int y = here.Y - SightY; y < here.Y + SightY; y++)
            {
                float d = Math.Abs(x - here.X) + 1.5f * Math.Abs(y - here.Y); if (d >= best || !(lava ? Pourable(x, y) : Fillable(x, y))) continue; if (weak && Deep(x, y) && (d += 45f) >= best) continue;
                // Somewhere firm next to it, or every look costs a search for a way.
                bool bank = false; for (int a = x - 5; a <= x + 4 && !bank; a++) for (int b = y - 3; b <= y + 4 && !bank; b++) if (Grid.InBounds(a, b) && Open(a, b) && new BankOfGoal(new Point(x, y)).Done(new Spot(a, b))) bank = true;
                if (!bank) continue; bool off = false; foreach (var q in not) if (Math.Abs(q.Key.X - x) < 8 && Math.Abs(q.Key.Y - y) < 8 && Main.GameUpdateCount < q.Value) { off = true; break; }
                if (off) continue; best = d; target = new Point(x, y); pouring = lava; any = true;
            }
            return any;
        }
        /// <summary>Without a gold pickaxe the pieces are blown out, and what falls into deep lava is out of reach.</summary>
        static bool Deep(int x, int y) { int n = 0; for (int d = 1; d < 12 && !Grid.Blocks(x, y + d); d++) if (Grid.Lava(x, y + d)) n++; return n > 3; }
        static bool Open(int x, int y) { for (int i = 0; i < 2; i++) for (int h = 0; h < 3; h++) if (Grid.Blocks(x + i, y - h)) return false; return true; }
    }
}
