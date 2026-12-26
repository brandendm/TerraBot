using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>A broad dry piece of ground in the underworld, on one side of the world.</summary>
    public class BankGoal : Goal
    {
        readonly int column;
        readonly System.Collections.Generic.List<Point> avoid;
        public BankGoal(int column, System.Collections.Generic.List<Point> avoid) { this.column = column; this.avoid = avoid; }

        /// <summary>Solid ground on both sides, no lava on top of it, and room to fight.</summary>
        public static bool Good(int x, int y, int half)
        {
            for (int k = -half; k <= half + 1; k++)
            {
                if (!Ground(x + k, y - 2, 7)) return false;
                if (Math.Abs(k) <= 2) for (int h = 0; h < 6; h++) if (Grid.Blocks(x + k, y - h)) return false;
            }
            return true;
        }
        /// <summary>Falling from here lands on something solid before it lands in lava.</summary>
        public static bool Ground(int x, int y, int depth)
        {
            for (int d = 0; d <= depth; d++)
            {
                if (!Grid.InBounds(x, y + d) || Grid.BadLiquid(x, y + d)) return false;
                if (Grid.Solid(x, y + d)) return !Grid.Hurts(x, y + d);
            }
            return false;
        }
        public override bool Done(Spot s) => s.Y > Main.UnderworldLayer + 15 && Math.Abs(s.X - column) < 350 && Good(s.X, s.Y, 7) && Airy(s.X, s.Y)
            && Grid.Solid(s.X, s.Y + 1) && Grid.Solid(s.X + 1, s.Y + 1) && Shaft(s.X, s.Y) && !avoid.Exists(a => s.X >= a.X && s.X <= a.Y);

        /// <summary>Clear air above, for the pillar the bridge starts from.</summary>
        static bool Shaft(int x, int y)
        {
            int top = y + 1 - Math.Clamp(y + 1 - Main.UnderworldLayer - 45, 5, 28);
            for (int k = -1; k <= 2; k++) for (int b = top - 4; b < y; b++) if (Grid.Blocks(x + k, b) || Grid.BadLiquid(x + k, b)) return false;
            return true;
        }

        /// <summary>The open hall of the underworld, not a pocket in its roof: demons need air to come through.</summary>
        static bool Airy(int x, int y)
        {
            int open = 0;
            for (int k = -30; k <= 30; k += 3) for (int h = 3; h <= 24; h += 3) if (Grid.InBounds(x + k, y - h) && !Grid.Solid(x + k, y - h)) open++;
            return open >= 125;   // of 168
        }
        public override float Estimate(Spot s) => Deep.Cost(Main.UnderworldLayer + 40 - s.Y) + Math.Max(0, Math.Abs(s.X - column) - 60) * 5.4f;
        public override int Heading(Spot s) => Math.Sign(column - s.X);
        public override float Greed => 2.5f;
    }

    /// <summary>
    /// Goes down to the underworld with enough blocks, has the bridge built, and hunts on it for a Guide Voodoo Doll.
    /// The demon is only shot while there is solid ground under it: a doll in lava starts the Wall of Flesh on the spot.
    /// </summary>
    public class HellRun : IJob
    {
        public const int BlocksWanted = 850, Sticks = 20;
        readonly Runner legs = new();
        PickUp fetch;
        /// <summary>The bridge under construction, and the finished one.</summary>
        public Bosses.WallBridge Building { get; private set; }
        Bosses.WallBridge done;
        Point bank;
        public Bosses.WallFight Fight { get; private set; }
        int fights;
        static int Dynamite(Player p) => Pack.Count(p, i => i.type == ItemID.Dynamite);
        /// <summary>Stretches of hell (first and last column) where a bridge failed.</summary>
        readonly System.Collections.Generic.List<Point> bad = new();
        public Runner Legs => fetch?.Legs ?? Building?.Legs ?? Fight?.Legs ?? legs;
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "heading for the underworld";
        int ticks, column = -1, tries, deaths, resumes, resting, hunted, walk, moves, lastSay, quarry, tunnel, noQuarry, quarryHad, quarryGain;
        Point block; int blockTicks;
        readonly System.Collections.Generic.HashSet<Point> no = new();

        /// <summary>Walls keep nothing out down there: fireballs, sickles and bone serpents all go through.</summary>
        public bool AllowShelter => Main.LocalPlayer.position.Y / 16f < Main.UnderworldLayer - 45;

        /// <summary>Stuck for too long: try a bit to the side.</summary>
        public void GiveUp()
        {
            if (Building != null || done != null) return;
            fetch = null; tunnel = 0; noQuarry = ticks + 60 * 60;
            column = Math.Clamp(column + (++moves % 2 == 0 ? 60 : -60) * (1 + moves / 2), 420, Main.maxTilesX - 420);
            legs.Begin(new BankGoal(column, bad));
        }

        public static bool HasDoll(Player p) => Pack.Slot(p, i => i.type == ItemID.GuideVoodooDoll) >= 0;
        static bool InHell(Player p) => p.position.Y / 16f > Main.UnderworldLayer + 10;

        /// <summary>Where to try next.</summary>
        void Elsewhere(Point from)
        {
            int lo = Math.Min(Building.From, Building.To), hi = Math.Max(Building.From, Building.To);
            if (lo <= 0) lo = hi = from.X;
            bad.Add(new Point(lo - 25, hi + 25));
            bool left = from.X < Main.maxTilesX / 2;
            // Start past whatever stopped it, as long as a whole bridge still fits. Otherwise the other half of the world.
            column = left ? hi + 90 : lo - 90;
            if (left ? column > Main.maxTilesX / 2 - 40 : column < Main.maxTilesX / 2 + 40) column = left ? Main.maxTilesX / 2 + 300 : Main.maxTilesX / 2 - 300;
            BotLog.Write($"trying again around column {column}", true);
        }

        /// <summary>Would a doll dropped here end up on the ground?</summary>
        public static bool DollSafe(NPC n)
        {
            int x = (int)(n.Center.X / 16f), y = (int)(n.Center.Y / 16f);
            for (int k = -5; k <= 5; k++) if (!BankGoal.Ground(x + k, y, 70)) return false;
            return true;
        }

        static bool LavaNear(Spot s)
        {
            for (int x = s.X - 12; x <= s.X + 13; x++) for (int y = s.Y - 14; y <= s.Y + 4; y++) if (Grid.InBounds(x, y) && Grid.BadLiquid(x, y)) return true;
            return false;
        }

        static int Doll(Player p)
        {
            for (int i = 0; i < Main.maxItems; i++)
                if (Main.item[i].active && Main.item[i].type == ItemID.GuideVoodooDoll && Vector2.Distance(Main.item[i].Center, p.Center) < 1100f) return i;
            return -1;
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++;
            Stash.BlocksKept = BlocksWanted;
            legs.Stats = stats; legs.Synchronous = sync; legs.AvoidNights = true;
            Spot here = Runner.Where(p);
            if (ticks % 120 == 0) { Stash.WearAccessories(p); Stash.MakeRoom(p); }
            if (column < 0)
            {
                // The bridge runs through the middle and out the other side, so there is no need to go far out,
                // and the edges of the world are where the jungle and the dungeon are.
                column = here.X < Main.maxTilesX / 2 ? Main.maxTilesX / 2 - 300 : Main.maxTilesX / 2 + 300;
                BotLog.Write($"going to the underworld around column {column} with {Pack.FillerCount(p)} blocks", true);
            }

            if (Building != null && Building.Length > 30 && p.GetModPlayer<BotPlayer>().Runner.Deaths > deaths && resumes < 6)
            {
                // Died on the job. The deck is still there: go back and carry on.
                if (!OnDeck(Building, here)) return Return(Building, p, here, 12);
                deaths = p.GetModPlayer<BotPlayer>().Runner.Deaths; resumes++;
                Building.Resume(); legs.Forget();
                BotLog.Write($"back on the bridge at {Building.Length} tiles, carrying on", true);
            }
            if (Building != null)
            {
                var io = Building.Tick(p, stats, sync);
                Doing = Building.Doing;
                if (Building.Finished)
                {
                    if (Building.Complete) { done = Building; BotLog.Write($"bridge done after {ticks / 3600} min", true); }
                    else if (tries >= 6) { Finished = true; BotLog.Write("six bridges failed, giving up", true); }
                    else { quarry = 0; Elsewhere(bank); }
                    Building = null; legs.Forget();
                }
                return io;
            }

            bool doll = HasDoll(p);
            if (doll && fetch != null) { BotLog.Write("got the Guide Voodoo Doll", true); fetch = null; legs.Forget(); }
            if (fetch == null && !doll && Doll(p) >= 0) { fetch = new PickUp(); BotLog.Write("a doll dropped, going for it", true); }
            if (fetch != null)
            {
                Doing = "fetching the doll";
                var io = fetch.Tick(p, stats, sync);
                if (fetch.Finished) { fetch = null; legs.Forget(); }
                return io;
            }

            if (Fight != null)
            {
                var io = Fight.Tick(p, stats, sync);
                Doing = Fight.Doing;
                if (!Fight.Finished) return io;
                BotLog.Write($"Wall of Flesh {(Fight.Won ? "defeated" : "not beaten: " + Fight.Doing)} after {ticks / 3600} min, fight {fights}, dynamite left {Dynamite(p)}, life {p.statLife}", true);
                if (Fight.Won) Finished = true;
                Fight = null; legs.Forget();
                return default;
            }
            if (done != null) return Hunt(p, here, stats);

            int have = Pack.FillerCount(p);
            // Blocks come from the caves above; there is plenty of lava and little else further down.
            if (InHell(p) || have >= BlocksWanted || quarry > 60 * 60 * 14 || here.Y < Main.rockLayer - 40) tunnel = 0;
            else if (tunnel == 0 && ticks > noQuarry && have < BlocksWanted - 40 && here.Y > Main.rockLayer + 15 && here.Y < Main.UnderworldLayer - 60)
            { tunnel = here.X < Main.maxTilesX / 2 ? 1 : -1; quarryHad = have; quarryGain = ticks; }
            if (tunnel != 0)
            {
                quarry++;
                if (have > quarryHad) { quarryHad = have; quarryGain = ticks; }
                if (ticks - quarryGain < 60 * 20) return Quarry(p, here, stats, have);
                BotLog.Write($"no blocks coming in at {here}, going further down first");
                tunnel = 0; noQuarry = ticks + 60 * 40; legs.Forget();
            }

            // Don't walk into hell half dead. Healing is far easier up here.
            if (!InHell(p) && here.Y > Main.UnderworldLayer - 70 && p.statLife < p.statLifeMax2 * 0.85f && resting < 60 * 90 && p.velocity.Y == 0f && !p.wet && !LavaNear(here))
            { resting++; Doing = "catching its breath above hell"; return default; }
            if (InHell(p)) resting = 0;

            if (!InHell(p) || legs.Want is BankGoal && !legs.Finished || p.velocity.Y == 0f && !new BankGoal(here.X, bad).Done(here))
            {
                Doing = InHell(p) ? "looking for solid ground in hell" : "digging down to hell";
                if (legs.Want is not BankGoal || legs.Finished) legs.Begin(new BankGoal(column, bad));
                return legs.Tick(p);
            }

            // Decide with both feet on the ground, or a jump off a failed bridge counts as arriving.
            if (p.velocity.Y != 0f) return default;

            // Solid ground, enough blocks: build.
            Building = new Bosses.WallBridge();
            deaths = p.GetModPlayer<BotPlayer>().Runner.Deaths; resumes = 0;
            tries++; bank = new Point(here.X, here.Y);
            BotLog.Write($"building the bridge, try {tries}, {have} blocks, life {p.statLife}/{p.statLifeMax2}", true);
            return default;
        }

        static bool OnDeck(Bosses.WallBridge b, Spot here) =>
            here.X > Math.Min(b.From, b.To) + 3 && here.X < Math.Max(b.From, b.To) - 3 && Math.Abs(here.Y + 1 - b.DeckAt(here.X)) <= (Main.LocalPlayer.velocity.Y == 0f ? 1 : 7);

        Inputs Return(Bosses.WallBridge b, Player p, Spot here, int margin)
        {
            Doing = "going back to the bridge";
            int lo = Math.Min(b.From, b.To) + margin, hi = Math.Max(b.From, b.To) - margin;
            int x = InHell(p) ? Math.Clamp(here.X, lo, hi) : b.From < b.To ? lo : hi;
            if (!InHell(p) && here.Y > Main.UnderworldLayer - 70 && p.statLife < p.statLifeMax2 * 0.85f && resting < 60 * 90 && p.velocity.Y == 0f && !p.wet && !LavaNear(here))
            { resting++; Doing = "catching its breath above hell"; return default; }
            if (InHell(p)) resting = 0;
            if (legs.Want is not SpotGoal g || legs.Finished || InHell(p) && Math.Abs(g.Target.X - x) > 60) legs.Begin(new SpotGoal(x, b.DeckAt(x) - 1, 1));
            return legs.Tick(p);
        }

        /// <summary>Up and down the finished bridge. Whatever drops above it lands on it.</summary>
        Inputs Hunt(Player p, Spot here, in MoveStats stats)
        {
            int lo = Math.Min(done.From, done.To) + 40, hi = Math.Max(done.From, done.To) - 40;
            bool on = OnDeck(done, here);
            if (HasDoll(p) && on && Dynamite(p) >= Sticks && NPC.AnyNPCs(NPCID.Guide) && fights < 5 && Main.wofNPCIndex < 0)
            {
                // Start from an end, so all of it is runway, and in good health.
                Doing = "getting ready for the Wall";
                int end = here.X < Main.maxTilesX / 2 ? lo - 30 : hi + 30;
                if (Math.Abs(here.X - end) > 4) { var go = new Inputs { Dir = Math.Sign(end - here.X) }; if (Math.Abs(p.velocity.X) < 0.1f) go.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return go; }
                if (p.statLife < p.statLifeMax2 * 0.9f && ++resting < 60 * 60) return default;
                resting = 0; fights++;
                Fight = Bosses.WallFight.Create(p, done);
                return default;
            }
            if (HasDoll(p) && on && (Dynamite(p) < Sticks || !NPC.AnyNPCs(NPCID.Guide) || fights >= 5))
            {
                Finished = true;
                BotLog.Write($"ready for the Wall after {ticks / 3600} min: doll, bridge of {done.Length} tiles, {Pack.FillerCount(p)} blocks, life {p.statLife}/{p.statLifeMax2}, defense {p.statDefense}, arrows {Pack.Count(p, i => i.ammo == AmmoID.Arrow)}, Guide {(NPC.AnyNPCs(NPCID.Guide) ? "alive" : "dead")}", true);
                return default;
            }
            // When a dodge puts us on top of a house, walk off it toward the
            // route instead of repeatedly trying to path through its roof.
            if(!on && InHell(p) && here.X>=lo && here.X<=hi && here.Y+1<done.DeckAt(here.X) &&
               done.DeckAt(here.X)-here.Y<14 && !p.wet && !LavaGuard.Recently)
            {
                Doing="descending to the bridge";
                int dir=walk==0?Math.Sign((lo+hi)/2-here.X):walk;
                return new Inputs {Dir=dir,Down=true,Jump=p.velocity.X==0 && p.velocity.Y==0 && p.releaseJump};
            }
            if (!on) return Return(done, p, here, 40);
            var bot=p.GetModPlayer<BotPlayer>();
            bot.Fighter.LongShots=true;
            p.GetModPlayer<Bosses.DollAim>().Patrol(this);
            hunted++;
            if (hunted % 60 == 0) { Stash.Sip(p, BuffID.Battle); Stash.Sip(p, BuffID.ObsidianSkin); }   // twice the monsters, and none of the lava
            // Carry fire damage into the hunt without spending our last torches.
            if(hunted%30==1 && Pack.Count(p,i=>i.type==ItemID.Torch)>5 &&
                Pack.Count(p,i=>i.type==ItemID.WoodenArrow)>=10)
                Gear.Make(p,r=>r.createItem.type==ItemID.FlamingArrow);
            Doing = "hunting for a Voodoo Demon";
            if (walk == 0) walk = 1;
            if (here.X >= hi) walk = -1; else if (here.X <= lo) walk = 1;
            foreach (NPC n in Main.ActiveNPCs)
                if (n.type == NPCID.VoodooDemon && ticks - lastSay > 1200 && Vector2.Distance(n.Center, p.Center) < 900f)
                { lastSay = ticks; BotLog.Write($"Voodoo Demon, {(DollSafe(n) ? "over the bridge" : "over lava, holding fire")}", true); }
            // Keep sweeping to turn over spawns. Follow visible carriers until
            // they reach the deck. Never chase one past the end of the bridge.
            int move=walk;
            float best=float.MaxValue;
            foreach(var n in Main.ActiveNPCs)
            {
                if(n.type!=NPCID.VoodooDemon)continue;
                var d=n.Center-p.Center;
                if(Math.Abs(d.X)>Math.Min(940,Main.screenWidth/2) || Math.Abs(d.Y)>Math.Min(520,Main.screenHeight/2) ||
                   d.LengthSquared()>=best)continue;
                best=d.LengthSquared();
                bool clear=DollSafe(n) && Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height);
                move=clear && Math.Abs(d.X)<180 ? -Math.Sign(d.X) : Math.Sign(d.X);
                if(here.X<=lo && move<0 || here.X>=hi && move>0)move=walk;
            }
            // Never bounce between a step and the end margin. Enter the long
            // interior section before treating steep steps as turnarounds.
            bool inward=here.X<lo+95 && move>0 || here.X>hi-95 && move<0;
            bool climb=false;
            for(int j=1;j<=9;j++)
            {
                int x=here.X+move*j, y=done.DeckAt(x);
                if(Math.Abs(y-here.Y)>20)break;
                int step=done.DeckAt(x-move)-y;
                if(!Grid.Hurts(x,y) && !Grid.Lava(x,y-1) && !Grid.Lava(x,y-2))
                {
                    if(inward && step>1 && j<=4)climb=true;
                    if(inward || Math.Abs(step)<=1)continue;
                }
                if(x>lo && x<hi)walk=move=-move;
                break;
            }
            if(!inward && hunted%120==0 && p.velocity.Y==0 && Math.Abs(p.velocity.X)<0.1f)
                walk=move=-walk;
            var io = new Inputs { Dir = move };
            // Steps in the deck.
            if ((climb || Math.Abs(p.velocity.X) < 0.1f && hunted % 20 > 10) && p.velocity.Y == 0f) io.Jump = p.releaseJump;
            else if (p.jump > 0) io.Jump = true;
            return io;
        }

        /// <summary>A tunnel five tiles high: everything falls to the floor and is picked up on the way through.</summary>
        Inputs Quarry(Player p, Spot here, in MoveStats stats, int have)
        {
            Doing = $"quarrying blocks ({have}/{BlocksWanted})";
            int pick = Pack.BestPick(p), d = tunnel;
            if (pick >= 0 && p.velocity.Y == 0f && !p.wet)
                for (int k = 0; k <= 3; k++)
                    for (int h = 4; h >= 0; h--)
                    {
                        var t = new Point(d > 0 ? here.X + 1 + k : here.X - k, here.Y - h);
                        if (no.Contains(t) || !Grid.InBounds(t.X, t.Y) || !Grid.Blocks(t.X, t.Y) || Main.tile[t.X, t.Y].TileType == TileID.Platforms) continue;
                        if (Grid.DigTicks(t.X, t.Y, p.inventory[pick].pick, 15) < 0 || Grid.Damp(t.X, t.Y - 1) || Grid.Damp(t.X + d, t.Y)) { no.Add(t); continue; }
                        if (block != t) { block = t; blockTicks = 0; }
                        if (++blockTicks > 240) { no.Add(t); continue; }
                        var io = new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow) };
                        if (Pack.Hold(p, pick)) { io.Aim = new Vector2(t.X * 16 + 8, t.Y * 16 + 8); io.Use = true; }
                        return io;
                    }
            int to = Math.Clamp(here.X + d * 4, 380, Main.maxTilesX - 380);
            if (legs.Want is not CaveGoal || legs.Finished) legs.Begin(new CaveGoal(to, here.Y));
            return legs.Tick(p);
        }
    }
}
