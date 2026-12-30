using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>After a boss: walk over whatever useful things it dropped, as far as they are on screen.</summary>
    public class PickUp : IJob
    {
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing => "picking up the loot";
        int ticks, target = -1, chasing, nothing, full;
        readonly HashSet<int> skip = new();

        static bool Good(Item i) => i.active && !i.IsAir && !(Tune.Molten >= 2f && i.lavaWet) && (Ore.IsOreOrBar(i.type) || i.type is Terraria.ID.ItemID.Hellstone or Terraria.ID.ItemID.Obsidian or Terraria.ID.ItemID.Hellforge || i.accessory || i.defense > 0 || i.damage > 0 || i.healLife > 0 || i.type == Terraria.ID.ItemID.GuideVoodooDoll || i.IsACoin);

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++;
            Legs.Stats = stats; Legs.Synchronous = sync;
            if (ticks > 60 * 60 || nothing > 90) { Finished = true; if (nothing <= ticks - 5) BotLog.Write($"picked up the loot: {Pack.Count(p, i => i.type == Ore.Evil[0].Item || i.type == Ore.Evil[1].Item)} demonite or crimtane ore", true); return default; }
            if (target >= 0 && (!Good(Main.item[target]) || ++chasing > 60 * 12)) { if (Good(Main.item[target])) skip.Add(target); target = -1; }
            if (target < 0)
            {
                float best = float.MaxValue;
                for (int i = 0; i < Main.maxItems; i++)
                {
                    Item it = Main.item[i];
                    if (skip.Contains(i) || !Good(it)) continue;
                    float dx = Math.Abs(it.Center.X - p.Center.X), dy = Math.Abs(it.Center.Y - p.Center.Y);
                    bool doll = it.type == Terraria.ID.ItemID.GuideVoodooDoll;   // seen dropping, so it knows where that is
                    if (!doll && (dx > 960 || dy > 540) || doll && dx + dy > 1600f || dx + dy >= best) continue;
                    best = dx + dy; target = i;
                }
                chasing = 0;
                if (target < 0) { nothing++; return default; }
                nothing = 0;
            }
            Item t = Main.item[target];
            // Standing on it and still not picked up: the bag is full.
            if (Vector2.Distance(t.Center, p.Center) < 44f && p.velocity.Y == 0f && ++full > 45) { full = 0; Stash.TossOne(p); }
            int x = (int)(t.Center.X / 16f), y = (int)(t.Center.Y / 16f);
            if (Legs.Want is not SpotGoal g || Math.Abs(g.Target.X - x) > 1 || Math.Abs(g.Target.Y - y) > 1 || Legs.Finished) Legs.Begin(new SpotGoal(x, y, 1));
            return Legs.Tick(p);
        }
    }
}
