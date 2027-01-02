using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Twenty pieces of obsidian before going to hell: down to where pools of water and lava lie close together, and along there. What lies in sight is collected
    /// on the way (Glass), buckets are filled and emptied over lava (Pail); this only makes sure that there are buckets and that it passes enough of both.
    /// </summary>
    public class Glaze : IJob
    {
        readonly int limit; Quest pails, pick; bool asked; int ticks, dir, start, down, wait; readonly Runner legs = new();
        public Glaze(int seconds) => limit = seconds * 60;
        public Runner Legs => pick?.Legs ?? pails?.Legs ?? legs; public bool Finished { get; private set; } public string Doing { get; private set; } = "obsidian for the pickaxe after the Wall";
        static int Buckets => (int)Tune.Buckets; const int Need = 20;
        /// <summary>This is what it is out for right now, so it may take longer than on the way to somewhere else.</summary>
        public static bool On => Buddy.Me.GetModPlayer<BotPlayer>().Job is Glaze { Looking: true };
        public bool Looking => asked && pick == null && pails == null && !Finished;
        /// <summary>Pools above this line are water, those below are lava: right there both lie next to each other.</summary>
        static int Row => Tune.LavaRow > 0f ? (int)((Main.rockLayer + Main.maxTilesY) / 2 + Tune.LavaRow) : (int)((Main.rockLayer + Main.UnderworldLayer) / 2) + 40;
        static bool Strong(Player p) { int k = Pack.BestPick(p); return k >= 0 && p.inventory[k].pick >= 55; }
        void End(string why, Player p) { Finished = true; legs.Forget(); BotLog.Write($"glaze: {why}, {ticks / 60}s, {start} pieces before, {Glass.Has(p)} now, {Pail.Poured} poured, me at {Runner.Where(p)}", true); }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            legs.Stats = stats; legs.Synchronous = sync; Spot here = Runner.Where(p); if (p.dead) { legs.Forget(); if (ticks > 0) End("died", p); return default; }
            if (ticks++ == 0) { start = Glass.Has(p); Pail.Pool = Pail.Lake = default; Pail.Poured = 0; } if (Glass.Has(p) >= Need) { End("enough", p); return default; } if (ticks > limit) { End("that takes too long", p); return default; }
            // Obsidian takes a gold or platinum pickaxe. With a weaker one it has to be blown out, and most of it is lost that way.
            if (Tune.Nugget > 0f && !asked && !Strong(p))
            {
                if (pick == null) { if (Tune.Nugget <= 1f) { End("no pickaxe for it", p); return default; } pick = new Quest(WorldGen.SavedOreTiers.Gold == TileID.Platinum ? ItemID.PlatinumPickaxe : ItemID.GoldPickaxe) { Limit = (int)Tune.Nugget }; }
                if (!pick.Finished) { ticks = 1; var io = pick.Tick(p, stats, sync); Doing = "a pickaxe for obsidian: " + pick.Doing; return io; }
                pick = null; Quest.Keep.Clear(); if (!Strong(p)) { End("no pickaxe for it", p); return default; }
            }
            if (pick != null) { pick = null; Quest.Keep.Clear(); }
            if (!asked) { asked = true; int own = Pack.Count(p, i => i.type is ItemID.EmptyBucket or ItemID.WaterBucket); if (own < Buckets) { pails = new Quest(ItemID.EmptyBucket, Buckets - own + Pack.Count(p, i => i.type == ItemID.EmptyBucket)); } }
            if (pails != null) { if (pails.Finished || ticks > limit * 2 / 5) { pails = null; Quest.Keep.Clear(); return default; } var io = pails.Tick(p, stats, sync); Doing = "buckets: " + pails.Doing; return io; }
            Doing = $"looking for water, lava and obsidian ({Glass.Has(p)} of {Need})";
            if (dir == 0) dir = here.X < Main.maxTilesX / 2 ? 1 : -1; if (here.X < 420) dir = 1; else if (here.X > Main.maxTilesX - 420) dir = -1;
            // To and fro between a pool and a lake it knows, instead of on into the unknown.
            int full = Pack.Count(p, i => i.type == ItemID.WaterBucket), empty = Pack.Count(p, i => i.type == ItemID.EmptyBucket); ref Point back = ref Pail.Pool; if (full > 0) back = ref Pail.Lake;
            if (full + empty > 0 && back != default && Math.Abs(back.X - here.X) + Math.Abs(back.Y - here.Y) < 220)
            {
                if (Math.Abs(back.X - here.X) <= 4 && Math.Abs(back.Y - here.Y) <= 4 && ++wait > 60 * 6 || ++wait > 60 * 60) { wait = 0; back = default; legs.Forget(); return default; }
                Doing = $"back to the {(full > 0 ? "lava" : "water")} ({Glass.Has(p)} of {Need})"; if (legs.Want is not SpotGoal sg || sg.Target.X != back.X || sg.Target.Y != back.Y || legs.Finished) legs.Begin(new SpotGoal(back.X, back.Y, 2)); return legs.Tick(p);
            }
            wait = 0;
            if (here.Y < Row - 25 && down++ < 60 * 120) { if (legs.Want is not SpotGoal || legs.Finished) legs.Begin(new SpotGoal(here.X + dir * 6, Row, 12)); return legs.Tick(p); }
            if (legs.Want is not CaveGoal c || legs.Finished || Math.Sign(c.X - here.X) != dir) legs.Begin(new CaveGoal(Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380), Row));
            return legs.Tick(p);
        }
    }
}
