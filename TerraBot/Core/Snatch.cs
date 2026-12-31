using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>A life crystal in sight on the way to somewhere else: taken along if the plan says it is quick to get to.</summary>
    public class Snatch
    {
        public readonly Runner Legs = new();
        public bool Busy { get; private set; }
        public string Doing => "grabbing a life crystal";
        readonly Dictionary<Point, (int n, uint until)> not = new();
        Point target; bool broken, weighed; int ticks, allowed, noWay, pickup; uint looked;

        /// <summary>
        /// The Nurse asks for one eaten life crystal, and takes the place of the Demolitionist, who comes after her. So by day, with the Merchant in or on his way, the first crystal stays in the bag.
        /// </summary>
        public static bool Save(Player p) => Tune.Hearts > 0f && Main.dayTime && Main.time < 53000 && p.ConsumedLifeCrystals == 0 && p.statLife > 60 && !NPC.AnyNPCs(NPCID.Nurse) && !NPC.AnyNPCs(NPCID.Demolitionist)
            && (NPC.AnyNPCs(NPCID.Merchant) || Market.Purse(p) >= 2500);
        /// <summary>True while it has the controls.</summary>
        public bool Tick(Player p, in MoveStats stats, bool sync, ref Inputs io)
        {
            if (Tune.Snatch <= 0f || p.dead) { Stop(); return false; }
            Legs.Stats = stats; Legs.Synchronous = sync; Legs.AvoidNights = true;
            Spot here = Runner.Where(p); bool ground = p.velocity.Y == 0f;
            bool room = p.ConsumedLifeCrystals < Player.LifeCrystalMax;
            int bag = Pack.Slot(p, i => i.type == ItemID.LifeCrystal);
            if (bag >= 0 && room && ground && !Save(p))
            {
                if (Busy) { BotLog.Write($"got a life crystal on the way, {ticks / 60} s", true); Stop(); }
                if (Pack.Hold(p, bag)) io.Use = p.releaseUseItem;
                return true;
            }
            if (!Busy)
            {
                if (!room || !ground || p.wet || p.chest >= 0 || p.statLife < p.statLifeMax2 * 0.5f || Main.GameUpdateCount - looked < 40 || here.Y < Main.worldSurface - 20) return false;
                looked = Main.GameUpdateCount;
                if (!Look(here)) return false;
                Busy = true; broken = weighed = false; ticks = noWay = pickup = 0; allowed = 60 * 20;
                Legs.Begin(new ReachGoal(target));
            }
            if (++ticks > allowed || Legs.Goal is AirGoal && Tune.Dip <= 0f || Grid.HeadUnder(p) && (Tune.Dip <= 0f || p.breath < p.breathMax * 0.35f) || Legs.Pacing >= 4) { GiveUp("took too long"); return false; }
            if (!broken)
            {
                if (!Main.tile[target.X, target.Y].HasTile || Main.tile[target.X, target.Y].TileType != TileID.Heart) { broken = true; Legs.Forget(); allowed = ticks + 60 * 12; return true; }
                if (ground && new ReachGoal(target).Done(here))
                {
                    io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow);
                    if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(target.X * 16 + 8, target.Y * 16 + 8); io.Use = true; }
                    return true;
                }
                if (Legs.Want is not ReachGoal || Legs.Finished) Legs.Begin(new ReachGoal(target));
                io = Legs.Tick(p);
                if (!weighed && Legs.Current != null)
                {
                    weighed = true; float need = Legs.Left();
                    if (!Legs.Reaches || need > 60f * Tune.Snatch) { GiveUp($"would take {need / 60:0} s"); return false; }
                    BotLog.Write($"life crystal at {target}, {need / 60:0} s away: taking it along", true);
                    allowed = ticks + (int)(need * 2.2f) + 420;
                }
                noWay = Legs.Current == null && ground ? noWay + 1 : 0;
                if (noWay > 120) { GiveUp("no way to it"); return false; }
                return true;
            }
            Item heart = null;
            foreach (Item it in Main.item) if (it.active && it.type == ItemID.LifeCrystal && Vector2.Distance(it.Center, p.Center) < 700f && !Grid.BadLiquid((int)(it.Center.X / 16f), (int)(it.Center.Y / 16f))) heart = it;
            if (heart == null) { if (++pickup > 60) { GiveUp("it is gone"); return false; } return true; }
            if (Vector2.Distance(heart.Center, p.Center) < 44f && ground && ++pickup % 45 == 44) Stash.TossOne(p);
            int hx = (int)(heart.Center.X / 16f), hy = (int)(heart.Center.Y / 16f);
            if (Legs.Want is not SpotGoal g || Math.Abs(g.Target.X - hx) > 1 || Math.Abs(g.Target.Y - hy) > 1 || Legs.Finished) Legs.Begin(new SpotGoal(hx, hy, 1));
            io = Legs.Tick(p);
            return true;
        }

        void GiveUp(string why)
        {
            int n = not.TryGetValue(target, out var o) ? o.n + 1 : 1;
            not[target] = (n, Main.GameUpdateCount + (uint)(60 * 12 * n));   // it may be closer by further on
            BotLog.Write($"leaving the life crystal at {target}: {why}");
            Stop();
        }
        public void Stop() { if (Busy) { Busy = false; Legs.Forget(); } }

        /// <summary>Under water, but the air is close above it: a dive of a few seconds.</summary>
        public static bool Shallow(int x, int y) { for (int k = 1; k <= Tune.Dip; k++) { if (!Grid.InBounds(x, y - k) || Grid.BadLiquid(x, y - k)) return false; if (!Grid.Damp(x, y - k) && !Grid.Blocks(x, y - k)) return true; } return false; }

        bool Look(Spot here)
        {
            int best = 60; bool any = false;
            for (int x = here.X - 58; x < here.X + 58; x++) for (int y = here.Y - 32; y < here.Y + 32; y++)
            {
                if (!Grid.InBounds(x, y)) continue;
                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType != TileID.Heart || t.TileFrameX % 36 != 0 || t.TileFrameY % 36 != 0) continue;
                int d = Math.Abs(x - here.X) + Math.Abs(y - here.Y);
                if (d >= best || not.TryGetValue(new Point(x, y), out var o) && (o.n >= 4 || Main.GameUpdateCount < o.until)) continue;
                if (Grid.BadLiquid(x, y) || Grid.BadLiquid(x, y - 1) || Grid.Wet(x, y - 1) && !Shallow(x, y)) continue;
                best = d; target = new Point(x, y); any = true;
            }
            return any;
        }
    }
}
