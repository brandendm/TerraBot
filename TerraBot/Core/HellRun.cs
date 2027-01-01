using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>A broad dry piece of ground in the underworld, on one side of the world.</summary>
    public class BankGoal : Goal
    {
        /// <summary>How far down in hell the bridge may start. High up under the roof hardly anything comes by.</summary>
        public static int Lowest = 42;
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
        public override bool Done(Spot s) => s.Y > Main.UnderworldLayer + Lowest && Math.Abs(s.X - column) < 350 && Good(s.X, s.Y, 7) && Airy(s.X, s.Y)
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
        public override float Estimate(Spot s) => Deep.Cost(Main.UnderworldLayer + 40 - s.Y) + Math.Max(0, Math.Abs(s.X - column) - 60) * 5.4f + Out(s.X);
        /// <summary>How far it still is out of a stretch that didn't work.</summary>
        float Out(int x) { foreach (var a in avoid) if (x >= a.X && x <= a.Y) return Math.Min(x - a.X, a.Y - x) * 4f + 40f; return 0f; }
        public override int Heading(Spot s) => Math.Sign(column - s.X);
        public override float Greed => 2.5f;
    }

    /// <summary>
    /// Goes down to the underworld with enough blocks, has the bridge built, and hunts on it for a Guide Voodoo Doll.
    /// The demon is only shot while there is solid ground under it: a doll in lava starts the Wall of Flesh on the spot.
    /// </summary>
    public class HellRun : IJob
    {
        public const int Sticks = 20;
        public static int BlocksWanted => (int)Tune.Blocks;
        readonly Runner legs = new();
        PickUp fetch;
        /// <summary>The bridge under construction, and the finished one.</summary>
        public Bosses.WallBridge Building { get; private set; }
        Bosses.WallBridge done;
        public Bosses.WallBridge Bridge => done;
        Point bank;
        public Bosses.WallFight Fight { get; private set; }
        int following, givenUp;
        Camp camp; bool camped;
        int launchFails; bool launchEnd; int lip, lipWide, lipAt = -9999, lipFor, lipWas; bool lipNone;
        int errands, roof, planned, paceTicks, paceX, paceWas;
        readonly System.Collections.Generic.List<int> lips = new(); int fights, missed, endX, endTicks, endPlan, endTotal;
        /// <summary>Twenty can do it, a fight takes about thirty. With the money for more in the bag, get them.</summary>
        int Needed(Player p) => errands < 2 && Dynamite(p) >= Sticks && Dynamite(p) < (Tune.Lean > 0f ? 24 : 28) && Market.Purse(p) >= (30 - Dynamite(p)) * 2100L && NPC.AnyNPCs(NPCID.Demolitionist) ? 28 : Sticks;
        /// <summary>The same for dropping the Guide himself. Waiting for more only makes sense if it also goes and gets it.</summary>
        int Plenty(Player p) => Tune.Settled >= 1f ? Math.Min(24, Needed(p)) : Tune.Settled > 0f ? Sticks : Needed(p);
        static int Dynamite(Player p) => Pack.Count(p, i => i.type == ItemID.Dynamite);
        /// <summary>Stretches of hell (first and last column) where a bridge failed.</summary>
        readonly System.Collections.Generic.List<Point> bad = new();
        public Runner Legs => shop?.Legs ?? wood?.Legs ?? fetch?.Legs ?? Building?.Legs ?? Fight?.Legs ?? legs;
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "heading for the underworld";
        int ticks, column = -1, tries, deaths, resumes, resting, hunted, walk, moves, lastSay, quarry, tunnel, noQuarry, quarryHad, quarryGain;
        Point block; int blockTicks;
        readonly System.Collections.Generic.HashSet<Point> no = new();

        /// <summary>Walls keep nothing out down there: fireballs, sickles and bone serpents all go through.</summary>
        public bool AllowShelter => Fight == null && Main.wofNPCIndex < 0 && (Buddy.Me.position.Y / 16f < Main.UnderworldLayer - 45 || Tune.HellBox > 1f && !HasDoll(Buddy.Me) && (Buddy.Me.GetModPlayer<BotPlayer>().Shelter.Active || Buddy.Me.potionDelay > 300 || Pack.Count(Buddy.Me, i => i.healLife > 0 && i.potion) == 0) || Tune.HellBox > 0f && done != null && fetch == null && !HasDoll(Buddy.Me) && (Buddy.Me.GetModPlayer<BotPlayer>().Shelter.Active || Buddy.Me.potionDelay > 0 || Pack.Count(Buddy.Me, i => i.healLife > 0 && i.potion) == 0) && OnDeck(done, Runner.Where(Buddy.Me)));

        /// <summary>The Wall has been beaten on this much bridge many times over.</summary>
        static int Enough => (int)(Tune.Span * 0.808f);

        readonly Trail trail = new(); bool below; int arrivedAt, shortStays;
        readonly System.Collections.Generic.List<int> graves = new();
        int search, areas, died, lastX, trek;
        /// <summary>While there is no bridge yet: dying again and again in one place, or finding no place at all, means somewhere else.</summary>
        void Restless(Player p, Spot here)
        {
            if (done != null || Building != null) { search = 0; return; }
            // On the way there doesn't count, or it turns around every time before it gets anywhere.
            if (InHell(p) && !p.dead && (Math.Abs(here.X - column) < 130 || ++trek % 5 == 0)) search++;
            bool cursed = false;
            foreach (int g in graves) { int n = 0; foreach (int o in graves) if (Math.Abs(o - g) < 90) n++; if (n >= 3) { cursed = true; bad.Add(new Point(g - 60, g + 60)); graves.RemoveAll(o => Math.Abs(o - g) < 90); break; } }
            if (!cursed && search < 60 * 75) return;
            search = 0;
            int mid = Main.maxTilesX / 2, half = Main.maxTilesX / 2 - 480;
            // Far side, near side, and further out each time.
            if (areas >= 6) { areas = 0; bad.Clear(); }
            int far = Math.Min(half, 350 + 220 * (areas / 2));
            trail.Forget("off to another place");
            column = mid + (areas++ % 2 == 0 == here.X < mid ? far : -far);
            BotLog.Write($"{(cursed ? "keeps dying here" : "no good spot around here")}, heading for column {column}", true);
            legs.Begin(new BankGoal(column, bad));
        }

        /// <summary>Stuck for too long: try a bit to the side.</summary>
        public void GiveUp()
        {
            if (Building != null || done != null) return;
            fetch = null; tunnel = 0; noQuarry = ticks + 60 * 60; trail.Forget("stuck");
            column = Math.Clamp(column + (++moves % 2 == 0 ? 60 : -60) * (1 + moves / 2), 420, Main.maxTilesX - 420);
            legs.Begin(new BankGoal(column, bad));
        }

        /// <summary>The bridge isn't there yet: enough to do without dynamite.</summary>
        public bool Fresh => done == null && !finishedOnce; bool finishedOnce => errands > 0;
        int bedSaid = -99999; /// <summary>With the Guide's room there already (practice starts).</summary>
        internal static HellRun With(Lodge room) => new() { lodge = room };
        public static bool HasDoll(Player p) => Pack.Slot(p, i => i.type == ItemID.GuideVoodooDoll) >= 0;
        static bool InHell(Player p) => p.position.Y / 16f > Main.UnderworldLayer + 10;

        /// <summary>Bridge first, dynamite later.</summary>
        public bool Scout;
        int deckAt = -9999;
        Lodge lodge; Shaft shaft; int relays;
        public bool Riding => shaft is { Riding: true };
        Haunt haunt;
        int footing;
        /// <summary>Nothing to land on in this column for a good while.</summary>
        static bool Drops(int x, int y)
        {
            for (int k = 1; k <= 16; k++) if (!Grid.InBounds(x, y + k) || Grid.Support(x, y + k) || Grid.Support(x + 1, y + k)) return false;
            return true;
        }

        Point lastAt; int detours, roamTicks, roamLo, roamHi;
        /// <summary>Own way down next time, starting well to the side of the place that keeps killing it.</summary>
        void Around(Player p, Point at)
        {
            if (done != null || Building != null) return;
            column = Math.Clamp(at.X + (detours++ % 2 == 0 == at.X < Main.maxTilesX / 2 ? 140 : -140) * (1 + detours / 2), 420, Main.maxTilesX - 420);
            BotLog.Write($"that way down is deadly, trying around column {column}", true);
            legs.Forget();
        }

        int bogY, bogX, bogTicks, asideX, asideTicks, bogs;
        /// <summary>Rock it can't dig, water, a pocket without a way on: after a few minutes without getting any deeper, somewhere else entirely.</summary>
        bool Bogged(Player p, Spot here)
        {
            if (Trapped(p, here)) return true;
            if (asideTicks > 0)
            {
                asideTicks--;
                if (Math.Abs(here.X - asideX) < 25 || asideTicks == 0) { asideTicks = 0; bogY = 0; bogTicks = 0; legs.Forget(); return false; }
                Doing = "looking for another way down";
                int level = (int)Math.Min(here.Y, Main.rockLayer);
                if (legs.Want is not SpotGoal g || g.Target.X != asideX || legs.Finished) legs.Begin(new SpotGoal(asideX, level, 20));
                return true;
            }
            if (here.Y > bogY + 6 || Math.Abs(here.X - bogX) > 70) { bogY = here.Y; bogX = here.X; bogTicks = 0; return false; }
            if (Tune.Lips <= 0f && here.Y < Main.worldSurface || tunnel != 0 || ++bogTicks < 60 * 60 * 4) return false;
            BotLog.Map("no deeper for four minutes", here.X, here.Y, 24, 16);
            int side = bogs++ % 2 == 0 == here.X < Main.maxTilesX / 2 ? 1 : -1;
            asideX = column = Math.Clamp(here.X + side * (160 + 60 * bogs), 420, Main.maxTilesX - 420); asideTicks = 60 * 60 * 5; bogTicks = 0;
            if (Math.Abs(here.X - trapX) < 60) traps++; else { traps = 1; trapX = here.X; }
            trail.Forget("no way on from there"); BotLog.Write($"not getting any deeper around {here}, trying around column {column}", true); legs.Forget();
            return true;
        }

        int traps, trapX = -9999, trapTicks;
        /// <summary>
        /// Twice in the same hole: rock the pickaxe can't break all around, and nothing left to climb out with. The mirror if there is one.
        /// Otherwise dynamite, which either makes a way out or has it wake up at home; both beat two hours in there.
        /// </summary>
        bool Trapped(Player p, Spot here)
        {
            if (Tune.Lips <= 0f || traps < 2 || Math.Abs(here.X - trapX) >= 60 || here.Y < Main.worldSurface) { if (trapTicks > 0) { traps = 0; column = Math.Clamp(trapX + (trapX < Main.maxTilesX / 2 ? 260 : -260), 420, Main.maxTilesX - 420); bogY = bogTicks = asideTicks = 0; trail.Forget("it ends in a trap"); legs.Forget(); BotLog.Write($"out of the trap, going down around column {column} instead", true); } trapTicks = 0; return false; }
            int mirror = Pack.Slot(p, i => i.type is ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion), stick = mirror >= 0 ? mirror : Pack.Slot(p, i => i.type == ItemID.Dynamite);
            if (stick < 0) stick = Pack.Slot(p, i => i.type == ItemID.Bomb); if (stick < 0) return false;
            if (trapTicks++ == 0) BotLog.Write($"trapped at {here}: {(mirror >= 0 ? "home with the mirror" : "blowing a way out")}", true);
            Doing = "getting out of a trap"; escape = default;
            if (mirror >= 0 ? trapTicks < 600 : trapTicks % 600 < 40) if (p.velocity.Y == 0f && Pack.Hold(p, stick)) escape = new Inputs { Aim = p.Bottom + new Vector2(0, 8), Use = p.itemAnimation == 0 && p.releaseUseItem };
            if (trapTicks > 60 * 45) { traps = 0; trapTicks = 0; }
            return true;
        }
        Inputs escape;

        /// <summary>The doll is there, and nothing under this bridge to burn it in: another one, on the other side of the world.</summary>
        void NoLava(Player p)
        {
            int lo = Math.Min(done.From, done.To), hi = Math.Max(done.From, done.To); bad.Add(new Point(lo - 25, hi + 25));
            int from = Runner.Where(p).X, best = int.MaxValue; column = (lo + hi) / 2 < Main.maxTilesX / 2 ? Main.maxTilesX / 2 + 300 : Main.maxTilesX / 2 - 300;
            for (int x = 440; x < Main.maxTilesX - 440; x += 20)
                if (Math.Abs(x - from) < best && !bad.Exists(b => x >= b.X - 20 && x <= b.Y + 20) && Bosses.WallFight.LavaBy(x)) { best = Math.Abs(x - from); column = x; }
            BotLog.Write($"no lava under this bridge to drop the doll in, building another around column {column}", true);
            WorldNotes.Bridge = null; WorldNotes.Camped = false; done = null; camp = null; camped = false; lips.Clear(); lip = lipFor = lipWas = launchFails = fights = 0; lipAt = -9999; lipNone = false; quarry = 0; legs.Forget();
        }

        /// <summary>Where to try next.</summary>
        void Elsewhere(Point from)
        {
            WorldNotes.Bridge = null;
            int lo = Math.Min(Building.From, Building.To), hi = Math.Max(Building.From, Building.To);
            if (lo <= 0) lo = hi = from.X;
            bad.Add(new Point(lo - 25, hi + 25));
            bool left = from.X < Main.maxTilesX / 2;
            // Start past whatever stopped it, as long as a whole bridge still fits. Otherwise the other half of the world.
            column = left ? hi + 90 : lo - 90;
            if (left ? column > Main.maxTilesX / 2 - 40 : column < Main.maxTilesX / 2 + 40) column = left ? Main.maxTilesX / 2 + 300 : Main.maxTilesX / 2 - 300;
            BotLog.Write($"trying again around column {column}", true);
        }

        /// <summary>
        /// Everything is ready for the Wall. A doll that burns in lava while the Guide lives wakes it, so from now on
        /// a Voodoo Demon over lava is the best one there is.
        /// </summary>
        public bool Ready { get; private set; }
        /// <summary>Is this the moment to kill that one? Either the doll can be picked up, or it may burn.</summary>
        public static bool Shoot(NPC n) => DollSafe(n) || Buddy.Me.GetModPlayer<BotPlayer>().Job is HellRun { Ready: true };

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

        /// <summary>One that can't be reached is not worth the rest of the game.</summary>
        static int chasedDoll = -1, dollTicks;
        static void Fetching(Player p)
        {
            int i = Doll(p); if (i < 0) return;
            if (i != chasedDoll) { chasedDoll = i; dollTicks = 0; }
            if (++dollTicks == 60 * 150) BotLog.Write("can't get to that doll, hunting for another", true);
        }
        static int Doll(Player p)
        {
            for (int i = 0; i < Main.maxItems; i++)
                if (Main.item[i].active && Main.item[i].type == ItemID.GuideVoodooDoll && Vector2.Distance(Main.item[i].Center, p.Center) < 1100f && !(i == chasedDoll && dollTicks > 60 * 150)) return i;
            return -1;
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++;
            Stash.BlocksKept = BlocksWanted;
            legs.Stats = stats; legs.Synchronous = sync; legs.AvoidNights = true;
            Spot here = Runner.Where(p);
            if (ticks % 18000 == 1) BotLog.Write($"supplies: {Pack.Count(p, i => i.ammo == AmmoID.Arrow)} arrows, {Gear.Wood(p)} wood, {Pack.Count(p, i => i.type == ItemID.StoneBlock)} stone, {Pack.Count(p, i => i.healLife > 0 && i.potion)} potions, {Pack.FillerCount(p)} blocks");
            if (ticks % 120 == 0) { Stash.WearAccessories(p); Stash.MakeRoom(p); }
            BankGoal.Lowest = areas < 2 ? 42 : 15;   // no such place around: then higher up will have to do
            if (column < 0 && done == null && Building == null && WorldNotes.OldBridge() is { Length: > 30 } old)
            {
                bank = new Point(old.From, old.DeckAt(old.From) - 1); column = old.From; tries = 1;
                if (old.Length >= Enough) { done = old; camped = WorldNotes.Camped; BotLog.Write($"there is a bridge here already, {old.Length} tiles: using that", true); }
                else { Building = old; deaths = -1; BotLog.Write($"there is a bridge here already, {old.Length} tiles: finishing that one", true); }
                died = p.GetModPlayer<BotPlayer>().Runner.Deaths;
            }
            if (column < 0)
            {
                // The bridge runs through the middle and out the other side, so there is no need to go far out,
                // and the edges of the world are where the jungle and the dungeon are.
                column = here.X < Main.maxTilesX / 2 ? Main.maxTilesX / 2 - 300 : Main.maxTilesX / 2 + 300;
                BotLog.Write($"going to the underworld around column {column} with {Pack.FillerCount(p)} blocks", true);
                died = p.GetModPlayer<BotPlayer>().Runner.Deaths;
            }
            int deathsNow = p.GetModPlayer<BotPlayer>().Runner.Deaths;
            if (deathsNow > died)
            {
                died = deathsNow; shopped = false; if (!below) { trail.Close(false); trail.Died(lastAt); if (trail.Deadly(lastAt)) Around(p, lastAt); } else if (ticks - arrivedAt < 60 * 60 && ++shortStays >= 2) { shortStays = 0; trail.Forget("it leads somewhere deadly"); } else if (ticks - arrivedAt >= 60 * 60) shortStays = 0; below = false;
                if (lastX > 0) graves.Add(lastX); if (shaft is { Finished: false }) shaft = null;
                // Long enough already: no walking back for the last bit.
                if (Building != null && Building.Length >= Enough) { done = Building; Building = null; legs.Forget(); BotLog.Write($"died, but {done.Length} tiles of bridge will do", true); BotLog.Write($"bridge done after {ticks / 3600} min", true); }
            }
            if (!p.dead) { lastX = InHell(p) ? here.X : 0; lastAt = new Point(here.X, here.Y); }
            if (!p.dead) { if (!InHell(p)) { trail.Record(here); below = false; } else if (!below) { below = true; arrivedAt = ticks; trail.Close(true); } }
            Restless(p, here);

            if (Building != null && Building.Length > 30 && p.GetModPlayer<BotPlayer>().Runner.Deaths > deaths && resumes < 6)
            {
                // Died on the job. The deck is still there: go back and carry on.
                if (!OnDeck(Building, here)) return Return(Building, p, here, 12);
                deaths = p.GetModPlayer<BotPlayer>().Runner.Deaths; resumes++;
                Building.Resume(); legs.Forget();
                BotLog.Write($"back on the bridge at {Building.Length} tiles, carrying on", true);
            }
            if (Building != null && Main.wofNPCIndex < 0 && (lodge = lodge == null || !lodge.On(Building) ? new Lodge() : lodge).Build(p, here, Building, stats, sync, legs, OnDeck(Building, here), false, out Inputs room)) { Doing = lodge.Doing; return room; }
            if (Building != null && Early(p, here, stats, sync, out Inputs early)) return early;
            if (Building != null)
            {
                var io = Building.Tick(p, stats, sync);
                Doing = Building.Doing;
                if (Building.Finished)
                {
                    if (Building.Complete || Building.Length >= Enough) { if (!Building.Complete) BotLog.Write($"{Building.Length} tiles will do", true); done = Building; BotLog.Write($"bridge done after {ticks / 3600} min", true); }
                    else if (tries >= 20) { Finished = true; BotLog.Write("twenty bridges failed, giving up", true); }
                    else { quarry = 0; Elsewhere(bank); }
                    Building = null; legs.Forget();
                }
                return io;
            }

            bool doll = HasDoll(p); if (doll || Main.item.Length > 0 && chasedDoll >= 0 && !Main.item[chasedDoll].active) { chasedDoll = -1; dollTicks = 0; }
            if (doll && fetch != null) { BotLog.Write("got the Guide Voodoo Doll", true); fetch = null; legs.Forget(); }
            // Its own doll on the way into the lava is not one to go after. Only when it missed.
            if (Fight is { Dropped: true } && Main.wofNPCIndex < 0 && !doll && Doll(p) >= 0) { if (++missed > 60 * 15) { missed = 0; lips.Add(Fight.Lip); launchFails++; if (fights > 0) fights--; Fight = null; var it = Main.item[Doll(p)]; int ix = (int)(it.Center.X / 16f), iy = (int)(it.Center.Y / 16f); BotLog.Write($"the doll missed the lava, picking it up again, it is at ({ix},{iy}) v {it.velocity} wet {it.wet} lava {it.lavaWet}", true); BotLog.Map("missed", ix, iy, 14, 8); } } else missed = 0;
            if (Fight == null && fetch == null && !doll && Doll(p) >= 0) { fetch = new PickUp(); BotLog.Write("a doll dropped, going for it", true); }
            if (fetch != null)
            {
                Doing = "fetching the doll"; Fetching(p); if (dollTicks > 60 * 150 && Doll(p) < 0) { fetch = null; legs.Forget(); return default; }
                var io = fetch.Tick(p, stats, sync);
                if (fetch.Finished) { fetch = null; legs.Forget(); }
                return io;
            }

            Ready = done != null && Fight == null && fights < 12 && Main.wofNPCIndex < 0 && OnDeck(done, here) && Dynamite(p) >= Sticks && p.statLife >= p.statLifeMax2 * (Tune.Fresh > 0f ? 0.7f : 0.55f) && (Tune.Fresh <= 0f || p.potionDelay < 120) && NPC.AnyNPCs(NPCID.Guide);
            if (done != null && Fight == null && Main.wofNPCIndex >= 0 && InHell(p) && !p.dead)
            {
                fights++; BotLog.Write($"the Wall of Flesh woke up, {Dynamite(p)} dynamite, life {p.statLife}", true);
                Fight = Bosses.WallFight.Join(p, done);
            }
            if (Fight != null)
            {
                var io = Fight.Tick(p, stats, sync);
                Doing = Fight.Doing;
                if (!Fight.Finished) return io;
                BotLog.Write($"Wall of Flesh {(Fight.Won ? "defeated" : "not beaten: " + Fight.Doing)} after {ticks / 3600} min, fight {fights}, dynamite left {Dynamite(p)}, life {p.statLife}", true);
                if (Fight.Won) { Finished = true; if (Tune.Spoils > 0f && Main.hardMode && !p.dead) p.GetModPlayer<BotPlayer>().Later.Enqueue(new Spoils()); if (Tune.Beyond > 0f && Main.hardMode) { var on = p.GetModPlayer<BotPlayer>().Later; foreach (var j in Coffers.Onward()) on.Enqueue(j); } else if (Tune.Molten > 0f && Main.hardMode && !p.dead && Molten.Worth(p)) p.GetModPlayer<BotPlayer>().Later.Enqueue(new Molten()); }
                else if (!Fight.Dropped && HasDoll(p) && launchFails < (Tune.Lips > 0f ? 30 : 6)) { launchFails++; fights--; if (Tune.Lips > 0f && Fight.Aim != 0 && Fight.Doing != "off the bridge") lips.Add(Fight.Aim); }   // never got going, so try from the other end
                Fight = null; legs.Forget();
                return default;
            }
            if (done != null) return Hunt(p, here, stats);

            if (Tune.Errand > 0f && Scout && done == null && Building == null && !p.dead && !InHell(p) && here.Y < Main.worldSurface && Math.Abs(here.X - Main.spawnTileX) < 60 && p.velocity.Y == 0f && Dynamite(p) < Sticks && NPC.AnyNPCs(NPCID.Demolitionist) && Market.Purse(p) >= Sticks * 2000L)
            {
                Finished = true; BotLog.Write("woke up at home, and the Demolitionist is here by now: dynamite first, that saves a trip", true);
                var bot = p.GetModPlayer<BotPlayer>(); bot.Later.Enqueue(new Market(15)); bot.Later.Enqueue(new HellRun { column = column });
                return default;
            }
            if (Tune.Rearm > 0f && (shaft == null || shaft.Finished) && Rearm(p, here, out Inputs shopping)) { if (!p.dead) return shopping; }
            if (shaft == null && !InHell(p) && here.Y < Main.worldSurface && Building == null && Shaft.Ready(p)) { shaft = new Shaft(); legs.Forget(); }
            if (shaft is { Finished: true } && relays < 6 && ticks % 20 == 0 && !InHell(p) && Building == null && Shaft.Again(p, here) is Shaft next) { shaft = next; relays++; legs.Forget(); }
            if (shaft is { Finished: false }) { var dive = shaft.Tick(p, stats, legs, column); Doing = shaft.Doing; if (shaft.Finished) { legs.Forget(); if (shaft.Column > 0) column = shaft.Column; } return dive; }

            int have = Pack.FillerCount(p);
            // Straight down through solid rock: two blocks a row, and every row is a row closer to hell. A tunnel sideways gives the same and gets nowhere.
            if (Tune.Sink > 0f && !InHell(p) && have < BlocksWanted && here.Y > Main.worldSurface + 20 && here.Y < Main.UnderworldLayer - 70 && p.velocity.Y == 0f && !p.wet && !p.dead && ticks > noSink)
            {
                bool Rock(int rows)
                {
                    for (int x = here.X - 1; x <= here.X + 2; x++) for (int y = here.Y; y <= here.Y + rows + 2; y++)
                    {
                        if (Grid.Damp(x, y)) return false; if (y == here.Y || y > here.Y + rows || x < here.X || x > here.X + 1) continue;
                        if (Grid.Blocks(x, y) && Grid.DigTicks(x, y, p.inventory[Pack.BestPick(p)].pick, 10) < 0) return false; if (y > here.Y + 1 && !Grid.Blocks(x, y)) return false;
                    }
                    return Grid.Blocks(here.X, here.Y + 1) || Grid.Blocks(here.X + 1, here.Y + 1);
                }
                if (Pack.BestPick(p) >= 0 && Rock(sinking > 0 ? 5 : 12))
                {
                    if (sinking == 0) { sinkFrom = here.Y; sinkHad = have; legs.Forget(); tunnel = 0; } if (here.Y != sinkRow) { sinkRow = here.Y; sinkStuck = 0; } sinking = 90;
                    if (++sinkStuck > 60 * 6) { noSink = ticks + 60 * 20; sinking = 0; }
                    else
                    {
                        Doing = $"digging straight down ({have}/{BlocksWanted})"; int x = Grid.Blocks(here.X, here.Y + 1) ? here.X : here.X + 1; var down = new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow) };
                        if (Pack.Hold(p, Pack.BestPick(p))) { down.Aim = new Vector2(x * 16 + 8, here.Y * 16 + 24); down.Use = true; }
                        return down;
                    }
                }
            }
            if (sinking > 0) { if (--sinking > 60 && p.velocity.Y != 0f) { Doing = $"digging straight down ({have}/{BlocksWanted})"; return new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow) }; } if (sinking <= 60) { if (here.Y - sinkFrom > 8) BotLog.Write($"dug straight down from {sinkFrom} to {here.Y}, {have - sinkHad} blocks"); sinking = 0; legs.Forget(); } }
            // Blocks come from the caves above; there is plenty of lava and little else further down.
            if (InHell(p) || have >= BlocksWanted || quarry > 60 * 60 * 14 || here.Y < (Tune.Soft > 0f ? Main.worldSurface + 5 : Main.rockLayer - 40)) tunnel = 0;
            else if (tunnel == 0 && ticks > noQuarry && (Tune.Sink <= 0f || here.Y > Main.UnderworldLayer - 60 - Tune.Sink) && have < BlocksWanted - 40 && here.Y > (Tune.Soft > 0f ? Main.worldSurface + 20 : Main.rockLayer + 15) && here.Y < Main.UnderworldLayer - 60)
            {
                int side = here.X < Main.maxTilesX / 2 ? 1 : -1;
                if (Tune.Soft <= 0f) { tunnel = side; quarryHad = have; quarryGain = ticks; }
                else if (ticks % 10 == 0 && p.velocity.Y == 0f)
                {
                    // Dirt and mud take one blow where stone takes two or three. There is some of that along almost every way down; stone only when hell is near.
                    float l = Hardness(p, here, -1), r = Hardness(p, here, 1), best = Math.Min(l, r); bool last = here.Y > Main.UnderworldLayer - 60 - Tune.Soft;
                    if (last || best < 1.45f) { tunnel = last && Math.Abs(l - r) < 0.4f ? side : l < r ? -1 : 1; quarryHad = have; quarryGain = ticks; BotLog.Write($"quarry at {here}, {best:0.0} blows a block going {(tunnel > 0 ? "right" : "left")}, {have} blocks{(last ? ", last chance" : "")}"); }
                }
            }
            else if (tunnel != 0 && Tune.Soft > 0f && ticks % 60 == 0 && here.Y < Main.UnderworldLayer - 60 - Tune.Soft && Hardness(p, here, tunnel, 12) > 1.9f)
            { BotLog.Write($"it gets hard at {here}, further down, {have} blocks"); tunnel = 0; noQuarry = ticks + 60 * 6; legs.Forget(); }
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

            // Short of blocks down here: more of them first. Without, the next bridge ends a few tiles out.
            if (refill != null)
            {
                if (p.dead) { refill = null; legs.Forget(); return default; }
                var more = refill.Tick(p, here, stats, legs, have); Doing = refill.Doing;
                if (refill.Finished) { if (have < Tune.Refill) { bad.Add(new Point(here.X - 60, here.X + 60)); if (++refills >= 6) noRefill = int.MaxValue; } refill = null; legs.Forget(); }
                return more;
            }

            if (!InHell(p) && Bogged(p, here)) return Doing == "getting out of a trap" ? escape : legs.Tick(p);
            if (!InHell(p) || legs.Want is BankGoal && !legs.Finished || p.velocity.Y == 0f && !new BankGoal(here.X, bad).Done(here))
            {
                Doing = InHell(p) ? "looking for solid ground in hell" : "digging down to hell";
                if (!InHell(p) && trail.Follow(legs, p, here)) return legs.Tick(p);
                if (legs.Want is not BankGoal || legs.Finished) legs.Begin(new BankGoal(column, bad));
                return legs.Tick(p);
            }

            // Decide with both feet on the ground, or a jump off a failed bridge counts as arriving.
            if (p.velocity.Y != 0f) return default;

            if (Tune.Refill > 0f && have < Tune.Refill && ticks > noRefill) { refill = new Refill(here, have, (int)Tune.Refill + 150); legs.Forget(); return default; }

            // Solid ground, enough blocks: build.
            Building = new Bosses.WallBridge();
            deaths = p.GetModPlayer<BotPlayer>().Runner.Deaths; resumes = 0;
            tries++; bank = new Point(here.X, here.Y);
            BotLog.Write($"building the bridge, try {tries}, {have} blocks, life {p.statLife}/{p.statLifeMax2}", true);
            return default;
        }

/// <summary>
        /// One in two games a Voodoo Demon turns up while the bridge is still being built. With its doll in the bag there is nothing left to
        /// hunt for later: back onto the finished deck, shoot it there, pick up the doll, and carry on building.
        /// </summary>
        bool Early(Player p, Spot here, in MoveStats stats, bool sync, out Inputs io)
        {
            io = default;
            bool busy = earlyBusy; earlyBusy = false;
            if (Tune.Early <= 0f || p.dead || Building.Length < 40 || Building.Finished || Main.wofNPCIndex >= 0 || HasDoll(p) || !OnDeck(Building, here) && !busy) { if (busy) { fetch = null; Building.Resume(); legs.Forget(); if (HasDoll(p)) BotLog.Write("got the Guide Voodoo Doll", true); } return false; }
            int item = Doll(p), lo = Math.Min(Building.From, Building.To), hi = Math.Max(Building.From, Building.To);
            if (item >= 0 && earlyFetch < 60 * 40)
            {
                int ix = (int)(Main.item[item].Center.X / 16f), iy = (int)(Main.item[item].Center.Y / 16f);
                if (ix > lo && ix < hi && iy <= Building.DeckAt(ix) + 1 && !Main.item[item].lavaWet)
                {
                    earlyFetch++; earlyBusy = true; Doing = "fetching the doll";
                    if (fetch == null) { fetch = new PickUp(); BotLog.Write("a doll dropped while building, going for it", true); }
                    io = fetch.Tick(p, stats, sync); if (fetch.Finished) fetch = null; return true;
                }
            }
            NPC it = null; foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.VoodooDemon && Math.Abs(n.Center.X - p.Center.X) < 1700f && Math.Abs(n.Center.Y - p.Center.Y) < 900f) { it = n; break; }
            if (it == null) { earlyWho = -1; if (busy) { fetch = null; Building.Resume(); legs.Forget(); } return false; }
            if (it.whoAmI != earlyWho) { earlyWho = it.whoAmI; earlyTicks = 0; BotLog.Write("a Voodoo Demon while building: back onto the deck for it", true); }
            // Below the deck, or behind something: not worth more than this.
            bool seen = Collision.CanHitLine(p.position, p.width, p.height, it.position, it.width, it.height);
            earlyTicks += seen ? 1 : 2;
            if (earlyTicks > 60 * Tune.Early) { if (busy) { Building.Resume(); legs.Forget(); } return false; }
            earlyBusy = true; Doing = "hunting, one came by while building";
            p.GetModPlayer<BotPlayer>().Fighter.LongShots = true; p.GetModPlayer<Bosses.DollAim>().Patrol(this);
            int way = Building.To > Building.From ? 1 : -1, post = Math.Clamp(Building.To - way * 24, lo + 8, hi - 8);
            // Comes in low over the lava: further back, so that it is over the deck by the time it is in range.
            float off = it.Center.X - p.Center.X; if (seen && Math.Abs(off) < 150f) post = Math.Clamp(here.X - Math.Sign(off) * 8, lo + 8, hi - 14);
            io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(post), stats.Slow); io.Jump = Hop(p, here, io.Dir);
            return true;
        }
        bool earlyBusy; int earlyFetch, earlyWho = -1, earlyTicks;

                static bool OnDeck(Bosses.WallBridge b, Spot here) =>
            here.X > Math.Min(b.From, b.To) + 3 && here.X < Math.Max(b.From, b.To) - 3 && Math.Abs(here.Y + 1 - b.DeckAt(here.X)) <= (Buddy.Me.velocity.Y == 0f ? 1 : 7);

        Refill refill; int noRefill, refills;
        int sinking, sinkFrom, sinkHad, sinkRow, sinkStuck, noSink;
        int paneless, panelessLast, through, throughLast;
        Market shop; bool shopped; int shopTicks, shopDeaths = -1;
        Gear wood; int woodTrips, woodTicks, nudge, arrivals;
        bool under;
        /// <summary>At home, on whatever trip down: no arrows, nor anything to make them from, means trees first, and the Merchant if he is right here.</summary>
        bool Rearm(Player p, Spot here, out Inputs io)
        {
            io = default;
            // Woke up at home without arrows, or anything to make them from: a few trees first. Unarmed, the way down is hopeless.
            if (wood == null && !InHell(p) && here.Y < Main.worldSurface && (Main.dayTime || Tune.Rearm > 0f && Pack.Count(p, i => i.ammo == AmmoID.Arrow) < 15) && Pack.Count(p, i => i.ammo == AmmoID.Arrow) < 60 && (Gear.Wood(p) < 16 || Tune.Quiver > 0f && Pack.Count(p, i => i.type == ItemID.StoneBlock) < 3) && woodTrips < 5)
            { woodTrips++; woodTicks = 0; wood = Tune.Quiver > 0f ? Gear.ForQuiver(45) : Gear.ForWood(45); BotLog.Write("out of arrows, chopping some wood first", true); }
            // No room for the Guide yet, and too little wood for one: it stands next to the trees now, and down there grow none.
            if (Tune.Logs > 0f && wood == null && done != null && !InHell(p) && here.Y < Main.worldSurface && Main.dayTime && !p.dead && !HasDoll(p) && woodTrips < 5 && (lodge == null ? Gear.Wood(p) < 26 : lodge.Short(p)))
            { woodTrips++; woodTicks = 0; wood = Gear.ForWood(60); BotLog.Write($"only {Gear.Wood(p)} wood for the Guide's room, some trees first", true); }
            if (wood != null)
            {
                if (wood.Finished || ++woodTicks > 60 * 150 || here.Y > Main.worldSurface + 30) { wood = null; legs.Forget(); }
                else { Doing = wood.Doing; io = wood.Tick(p, legs.Stats, legs.Synchronous); return true; }
            }
            // At home anyway, with coins from hell: the Merchant is right here. Not at the price of a long walk.
            if (Tune.Supply > 0f && shop == null && !InHell(p) && here.Y < Main.worldSurface && Math.Abs(here.X - Main.spawnTileX) < 60 && p.velocity.Y == 0f && !p.dead && shopDeaths != p.GetModPlayer<BotPlayer>().Runner.Deaths)
            {
                shopDeaths = p.GetModPlayer<BotPlayer>().Runner.Deaths; NPC d = null; foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.Demolitionist && Math.Abs(n.Center.X / 16f - here.X) < 130f) d = n;
                if (d != null && Dynamite(p) < 28 && Market.Worth(p) >= 5 * 2100L)
                { shopped = true; shop = new Market(0) { CoinTrips = 3 }; shopTicks = 0; BotLog.Write($"supply: {Dynamite(p)} dynamite and worth {Market.Worth(p) / 100} silver, to the Demolitionist while it is here", true); }
            }
            if (shop == null && !shopped && !InHell(p) && here.Y < Main.worldSurface && Math.Abs(here.X - Main.spawnTileX) < 60)
            {
                shopped = true;
                NPC m = null; foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.Merchant && Math.Abs(n.Center.X / 16f - here.X) < 130f) m = n;
                int drinks = Pack.Count(p, i => i.healLife > 0 && i.potion), shots = Pack.Count(p, i => i.ammo == AmmoID.Arrow);
                if (m != null && (drinks < 6 || shots < 120)) { shop = new Market(0) { OnlyGroceries = true }; shopTicks = 0; BotLog.Write($"stopping by the Merchant with {drinks} potions, {shots} arrows and {Market.Purse(p) / 100} silver", true); }
            }
            if (shop != null)
            {
                if (shop.Finished || ++shopTicks > 60 * 60 || InHell(p)) { shop = null; legs.Forget(); }
                else { io = shop.Tick(p, legs.Stats, legs.Synchronous); Doing = shop.Doing; return true; }
            }
            return false;
        }
        Inputs Return(Bosses.WallBridge b, Player p, Spot here, int margin)
        {
            Doing = "going back to the bridge";
            if (Rearm(p, here, out Inputs shopping)) return shopping;
            // Arrived, and still not quite on the deck (a step, a block on top of it): walk on towards the middle.
            if (nudge > 0)
            {
                nudge--;
                int dir = Math.Sign((b.From + b.To) / 2 - here.X); if (dir == 0) dir = 1;
                return new Inputs { Dir = dir, Jump = Math.Abs(p.velocity.X) < 0.1f && p.velocity.Y == 0f ? p.releaseJump : p.jump > 0 };
            }
            if (InHell(p) && legs.Want is SpotGoal && legs.Finished && ++arrivals >= 3) { arrivals = 0; nudge = 60; legs.Forget(); return default; }
            int lo = Math.Min(b.From, b.To) + margin, hi = Math.Max(b.From, b.To) - margin;
            int x = InHell(p) ? Math.Clamp(here.X, lo, hi) : b.From < b.To ? lo : hi;
            if (!InHell(p) && here.Y > Main.UnderworldLayer - 70 && p.statLife < p.statLifeMax2 * 0.85f && resting < 60 * 90 && p.velocity.Y == 0f && !p.wet && !LavaNear(here))
            { resting++; Doing = "catching its breath above hell"; return default; }
            if (InHell(p)) resting = 0;
            if (!InHell(p) && trail.Follow(legs, p, here)) return legs.Tick(p);
            // A crater in the deck: the route along the bridge leads down through it. In there it is off the bridge, and going back to the nearest piece of deck means the side it came from.
            // It went down and up again on that side for fifty minutes. A route to somewhere else on the bridge is a way back as good as any.
            if (Tune.Through > 0f && InHell(p) && legs.Want is SpotGoal on2 && !legs.Finished && on2.Target.X >= Math.Min(b.From, b.To) && on2.Target.X <= Math.Max(b.From, b.To) && Math.Abs(on2.Target.Y + 1 - b.DeckAt(on2.Target.X)) <= 3
                && here.X > lo && here.X < hi && Math.Abs(here.Y - b.DeckAt(here.X)) < 45)
            {
                if (ticks - throughLast > 60 * 5) through = 0; throughLast = ticks;
                if (++through < 60 * 40) return legs.Tick(p);
            }
            if (legs.Want is not SpotGoal g || legs.Finished || InHell(p) && Math.Abs(g.Target.X - x) > 60) legs.Begin(new SpotGoal(x, b.DeckAt(x) - 1, 1));
            return legs.Tick(p);
        }

        /// <summary>Up and down the finished bridge. Whatever drops above it lands on it.</summary>
        int widow, barren;
        Inputs Hunt(Player p, Spot here, in MoveStats stats)
        {
            int lo = Math.Min(done.From, done.To) + (int)Tune.Rim, hi = Math.Max(done.From, done.To) - (int)Tune.Rim;
            if (lodge is { Stands: true }) { if (lodge.Way > 0) lo = Math.Max(lo, lodge.Edge + 6); else hi = Math.Min(hi, lodge.Edge - 6); }
            if (lodge is { Shy: true }) { if (lodge.Way > 0) lo = Math.Min(hi - 40, Math.Max(lo, lodge.Edge + 75)); else hi = Math.Max(lo + 40, Math.Min(hi, lodge.Edge - 75)); }
            if (lodge != null && ticks % 1800 == 0) BotLog.Write($"the Guide: {lodge.State(p)}, {Dynamite(p)} dynamite of {Plenty(p)}, {Market.Purse(p) / 100} silver");
            bool on = OnDeck(done, here);
            // Hopping about under the bridge brings its feet near the deck for a moment. That's not on it: two minds about where to go is how it stays there for good.
            if (p.velocity.Y == 0f) under = !on && here.Y > done.DeckAt(here.X); else if (under) on = false;
            // The same the other way round: up on a bump in the deck for a moment it is still on the bridge. Forgetting the way there each time kept it hopping on one spot for hours.
            if (on) deckAt = ticks;
            else if (Tune.Bump > 0f && HasDoll(p) && !under && ticks - deckAt < 300 && here.X > lo && here.X < hi && done.DeckAt(here.X) - 1 - here.Y is >= 0 and <= 6) on = true;
            // Woke up in the camp: shut the door, get well, then out again.
            if (camp is { Slept: true } && camp.Within(here) && Main.wofNPCIndex < 0)
            {
                var io2 = new Inputs();
                if (p.statLife < p.statLifeMax2 * 0.92f && resting < 60 * 150)
                {
                    resting++; Doing = "getting well at the camp";
                    if (camp.Shut(p, stats, ref io2)) { if (p.potionDelay == 0 && p.statLife < p.statLifeMax2 - 60 && Pack.Count(p, i => i.healLife > 0 && i.potion) > 5) p.QuickHeal(); }
                    return io2;
                }
                Doing = "leaving the camp";
                if (camp.Open(p, stats, ref io2)) io2.Dir = camp.Out;
                return io2;
            }
            // On its way to the Guide's room a step in the deck doesn't count as off the bridge, or two minds about where to go keep it there.
            bool onto = on || Tune.Anew > 0f && lodge is { Trekking: true } && !under && here.X > Math.Min(done.From, done.To) && here.X < Math.Max(done.From, done.To) && done.DeckAt(here.X) - here.Y is > 0 and < 16;
            // The Guide has moved in over the lava: nothing to hunt for.
            if (!HasDoll(p) && Main.wofNPCIndex < 0 && (lodge = lodge == null || !lodge.On(done) ? new Lodge() : lodge).Build(p, here, done, stats, legs.Synchronous, legs, onto, true, out Inputs late)) { Doing = lodge.Doing; return late; }
            if (lodge != null && onto && !HasDoll(p) && Main.wofNPCIndex < 0 && (Dynamite(p) >= Plenty(p) || Tune.Settled > 0f && lodge.Evicting) && (Tune.Fresh <= 0f || Tune.Settled > 1f && lodge.Lives || p.potionDelay < 120 && p.statLife >= p.statLifeMax2 * 0.7f || lodge.Evicting) && lodge.Evict(p, here, done, stats, legs, out Inputs evict)) { Doing = lodge.Doing; return evict; }
            if (HasDoll(p) && on && Dynamite(p) >= Needed(p) && NPC.AnyNPCs(NPCID.Guide) && fights < 5 && Main.wofNPCIndex < 0)
            {
                // Dynamite falls straight through the windows, so they are bricked up first.
                if (closing < 60 * 100 && Brick(p, here, stats, out Inputs brick)) { closing++; return brick; }
                // Start from an end, so all of it is runway, and in good health.
                Doing = "getting ready for the Wall";
                int end = camp is { Slept: true } ? (camp.Side > 0 ? lo - 30 : hi + 30) : (launchFails == 0 ? here.X < Main.maxTilesX / 2 : launchEnd) ? lo - 30 : hi + 30;   // away from the camp, it would be in the way
                if (Tune.Lips > 0f)
                {
                    if (ticks - lipAt > 60 * 20 || lipFor != lips.Count) { lipAt = ticks; lipFor = lips.Count; if (!Bosses.WallFight.Pick(done, end < (lo + hi) / 2 ? 1 : -1, camp is { Slept: true }, lips, out lip, out lipWide)) { if (!lipNone) { lipNone = true; BotLog.Write("no lava anywhere along this bridge that would do", true); } } else if (lip != lipWas) { lipWas = lip; BotLog.Write($"the doll goes in at {lip}, {lipWide} wide, bridge {done.From} to {done.To}"); } }
                    if (lip != 0) end = lip; else if (launchFails >= 2) { NoLava(p); return default; }
                }
                if (Math.Abs(here.X - endX) > 3) { endX = here.X; endTicks = 0; } else endTicks++;
                if (Math.Abs(here.X - end) < 60) endTotal++;
                // Something in the way at the very end (lava, a house): from here is fine too.
                bool closeEnough = p.velocity.Y == 0f && Math.Abs(here.X - end) < (Tune.Lips > 0f && lip != 0 ? 12 : 60) && (endTicks > 60 * 5 || endTotal > 60 * 40);
                // A step too high to hop: let the planner find the way.
                if (Math.Abs(here.X - end) >= (Tune.Lips > 0f && lip != 0 ? 12 : 60) && endTicks > 60 * 4) endPlan = 60 * 20;
                if (endPlan > 0 && Math.Abs(here.X - end) > 4)
                {
                    endPlan--; int goalX = Math.Clamp(end, Math.Min(done.From, done.To) + 4, Math.Max(done.From, done.To) - 4);
                    if (legs.Want is not SpotGoal eg || legs.Finished || eg.Target.X != goalX) legs.Begin(new SpotGoal(goalX, done.DeckAt(goalX) - 1, 2));
                    if (endPlan == 0) legs.Forget();
                    return legs.Tick(p);
                }
                if (Math.Abs(here.X - end) > 4 && !closeEnough) { var go = new Inputs { Dir = Math.Sign(end - here.X) }; if (Math.Abs(p.velocity.X) < 0.1f) go.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return go; }
                if ((p.statLife < p.statLifeMax2 * 0.97f || p.potionDelay > 0) && ++resting < 60 * (Tune.Lips > 0f && p.statLife < p.statLifeMax2 * 0.9f ? 210 : 75)) return default;   // hurt, three in four fights are won; well, nine in ten. Full life, and a potion that can be drunk
                resting = endTotal = closing = 0; fights++; launchEnd = here.X >= Main.maxTilesX / 2;
                Fight = Bosses.WallFight.Create(p, done); Fight.Avoid = lips; Fight.Span = launchFails < 2 ? 10 : launchFails < 4 ? 5 : 3; Fight.Reach = launchFails < 4 ? 110 : 420; if (Tune.Lips > 0f && lip != 0) { Fight.Aim = lip; Fight.Span = lipWide; }
                return default;
            }
            // Came down before there was anybody to buy dynamite from. The bridge and the room are there, and by now so is he.
            if (Scout && !HasDoll(p) && Main.wofNPCIndex < 0 && Dynamite(p) < Sticks && NPC.AnyNPCs(NPCID.Demolitionist) && p.velocity.Y == 0f && Walk.Mirror(p) >= 0)
            {
                Finished = true; BotLog.Write($"early: the bridge is there and so is the Demolitionist, home for dynamite", true);
                var bot1 = p.GetModPlayer<BotPlayer>();
                foreach (var j in new IJob[] { Trips.WalkHome(), new Market(15), new HellRun { done = done, lodge = lodge, camp = camp, camped = Tune.Bunk > 0f ? camp is { Slept: false } : camp is not { Slept: true }, column = column, errands = errands + 1 } }) bot1.Later.Enqueue(j);
                return default;
            }
            // Everything but the dynamite, and that can be had: go and get it. Hunting for a doll it doesn't need took one game twenty minutes.
            if (Tune.Settled >= 1f && !Scout && errands < 3 && on && !HasDoll(p) && Main.wofNPCIndex < 0 && lodge is { Lives: true, Evicting: false } && Dynamite(p) < Plenty(p) && Market.Purse(p) >= (Plenty(p) - Dynamite(p)) * 2100L && NPC.AnyNPCs(NPCID.Demolitionist) && p.velocity.Y == 0f && Walk.Mirror(p) >= 0)
            {
                Finished = true; BotLog.Write($"the Guide is in his room and only {Dynamite(p)} dynamite: home for more", true);
                var bot3 = p.GetModPlayer<BotPlayer>();
                foreach (var j in new IJob[] { Trips.WalkHome(), new Market(15), new HellRun { done = done, lodge = lodge, camp = camp, camped = Tune.Bunk > 0f ? camp is { Slept: false } : camp is not { Slept: true }, column = column, errands = errands + 1 } }) bot3.Later.Enqueue(j);
                return default;
            }
            if (HasDoll(p) && on && (Dynamite(p) < Needed(p) || !NPC.AnyNPCs(NPCID.Guide)))
            {
                Finished = true;
                string missing = Dynamite(p) < Needed(p) ? $"only {Dynamite(p)} dynamite" : "the Guide is dead";
                if (errands >= 12) { BotLog.Write($"doll and bridge are ready but {missing}, and the shop was no help", true); return default; }
                // Not a reason to stop: home, shop, wait for the Guide to move back in, and down again to the same bridge.
                BotLog.Write($"doll and bridge are ready but {missing}: going home for it", true);
                var bot0 = p.GetModPlayer<BotPlayer>();
                bot0.Later.Enqueue(Trips.WalkHome());
                bot0.Later.Enqueue(new Market(15));
                bot0.Later.Enqueue(new AwaitGuide());
                bot0.Later.Enqueue(new HellRun { done = done, lodge = lodge, camp = camp, camped = Tune.Bunk > 0f ? camp is { Slept: false } : camp is not { Slept: true }, column = column, errands = errands + 1 });
                return default;
            }
            // A lost fight costs the Guide his life, and somebody else may have his old room by now. Without him the Wall can't be woken at all, doll or no doll, and he only comes by day, to a room of his own.
            // The same trip when there was no wood for his room down here: another ten minutes of hoping for a demon is worth less than a few trees.
            if (Tune.Widow > 0f && Main.wofNPCIndex < 0 && !Scout && errands < 12 && p.velocity.Y == 0f && Walk.Mirror(p) >= 0)
            {
                bool gone = !NPC.AnyNPCs(NPCID.Guide); if (!gone) widow = 0; else if (Main.dayTime) widow++;
                bool bare = !gone && !HasDoll(p) && lodge is { Bare: true } && Gear.Wood(p) < 34; if (bare) barren++; else barren = 0;
                if (widow > 60 * 150 || barren > 60 * 60 * 6 && errands < 4)
                {
                    Finished = true; BotLog.Write(gone ? "the Guide is dead and isn't coming back by himself: home, to see to a room for him" : "no wood for the Guide's room and no demon: home for some trees", true);
                    var bot2 = p.GetModPlayer<BotPlayer>(); bot2.Later.Enqueue(Trips.WalkHome());
                    if (Dynamite(p) < Needed(p)) bot2.Later.Enqueue(new Market(15)); if (gone) bot2.Later.Enqueue(new AwaitGuide());
                    bot2.Later.Enqueue(new Chop(80)); bot2.Later.Enqueue(new HellRun { done = done, lodge = bare ? null : lodge, column = column, errands = errands + 1 });
                    return default;
                }
            }
            // Shut in upstairs in a ruin on the bridge: walking off it and hunting took turns running into the same wall for half an hour.
            if (Tune.Seek > 0f && InHell(p) && Main.wofNPCIndex < 0 && here.X >= lo && here.X <= hi)
            {
                int above = done.DeckAt(here.X) - 1 - here.Y;
                if (Math.Abs(here.X - shutX) > 5 || above <= 1 && p.velocity.Y == 0f) { shutX = here.X; shut = 0; } else if (above < 16 && !p.wet) shut++;
                if (shut > 60 * 4 && outTicks == 0)
                {
                    outX = 0; for (int k = 3; k < 60 && outX == 0; k++) foreach (int x in new[] { here.X + k, here.X - k }) { int y = done.DeckAt(x) - 1; if (x > lo && x < hi && Grid.Support(x, y + 1) && !Grid.Hurts(x, y + 1) && !Grid.Blocks(x, y) && !Grid.Blocks(x + 1, y) && !Grid.Blocks(x, y - 1) && !Grid.Blocks(x, y - 2)) { outX = x; break; } }
                    shut = -60 * 15; if (outX != 0) { outTicks = 60 * 12; legs.Forget(); BotLog.Write($"shut in above the bridge at {here}, planning a way down to {outX}"); }
                }
                if (outTicks > 0)
                {
                    outTicks--; Doing = "getting back down to the bridge";
                    if (above <= 1 && p.velocity.Y == 0f || outTicks == 0) { outTicks = 0; legs.Forget(); }
                    else { if (legs.Want is not SpotGoal og || legs.Finished || og.Target.X != outX) legs.Begin(new SpotGoal(outX, done.DeckAt(outX) - 1, 2)); return legs.Tick(p); }
                }
            }
            else outTicks = 0;
            // When a dodge puts us on top of a house, walk off it toward the
            // route instead of repeatedly trying to path through its roof.
            if(!on && InHell(p) && here.X>=lo && here.X<=hi && here.Y+1<done.DeckAt(here.X) &&
               done.DeckAt(here.X)-here.Y<14 && !p.wet && !LavaGuard.Recently && roof<60*8 && Main.GameUpdateCount-p.GetModPlayer<BotPlayer>().LastHot>60*20)
            {
                roof++;
                Doing="descending to the bridge";
                int dir=walk==0?Math.Sign((lo+hi)/2-here.X):walk;
                return new Inputs {Dir=dir,Down=true,Jump=p.velocity.X==0 && p.velocity.Y==0 && p.releaseJump};
            }
            // Back from a trip home, which took a hole in the bedroom wall: mend it.
            if (camp is { Slept: true, Finished: true } && on && Main.wofNPCIndex < 0 && ticks % 60 == 0 && camp.Mends < 5 && !camp.Works(p)) { camp.Mend(); camped = false; BotLog.Write("the bedroom has a hole in it, mending", true); }
            // Set up camp first. After that, dying only costs a few seconds.
            if (Tune.Bunk > 0f && camp == null && Carpenter.HasBed(p) && ticks % 1800 == 0 && ticks - bedSaid > 60 * 300) { bedSaid = ticks; BotLog.Write($"a bed in the bag and no room for it yet: camped {camped}, ready {Camp.Ready(p)}, {Pack.Count(p, i => i.createWall > 0)} walls, {Pack.FillerCount(p)} blocks, on the bridge {on}, wall {Main.wofNPCIndex}"); }
            if (camp == null && !camped && Camp.Ready(p) && Main.wofNPCIndex < 0 && on)
            {
                camp = Camp.Plan(done, here);
                if (camp == null) { camped = true; BotLog.Write("no room for a camp", true); }
            }
            if (camp != null && !camp.Finished && !camped)
            {
                if (on || camp.Inside(here))
                {
                    if (camp.Near(here)) { var c = camp.Tick(p, stats); Doing = camp.Doing; if (camp.Finished) { camped = true; WorldNotes.Camped = camp.Slept; } return c; }
                    Doing = "going to the camp site";
                    if (legs.Want is not SpotGoal cg || cg.Target.X != camp.Site.X || cg.Target.Y != camp.Site.Y || legs.Finished) legs.Begin(new SpotGoal(camp.Site.X, camp.Site.Y, 3));
                    return legs.Tick(p);
                }
            }
            if (on) roof = 0; else if (roof >= 60 * 8 && ++roof > 60 * 60) roof = 0;   // walking off it doesn't work here: let the route planner do it
            if (!on) return Return(done, p, here, 40);
            if (camp is { Slept: true } && !camp.Inside(here)) resting = 0;
            var bot=p.GetModPlayer<BotPlayer>();
            bot.Fighter.LongShots = Pack.Count(p, i => i.ammo == AmmoID.Arrow) > 120;   // running dry down here ends the hunt
            p.GetModPlayer<Bosses.DollAim>().Patrol(this);
            hunted++;
            if (hunted % 60 == 0) { Stash.Sip(p, BuffID.Battle); Stash.Sip(p, BuffID.ObsidianSkin); }   // twice the monsters, and none of the lava
            // Carry fire damage into the hunt without spending our last torches.
            if(hunted%30==1 && Pack.Count(p,i=>i.type==ItemID.Torch)>5 &&
                Pack.Count(p,i=>i.type==ItemID.WoodenArrow)>=10)
                Gear.Make(p,r=>r.createItem.type==ItemID.FlamingArrow);
            Doing = "hunting for a Voodoo Demon";
            if (Tune.Haunt > 0f)
            {
                haunt ??= new Haunt(done, lo, hi); haunt.Think();
                haunt.Watch(p, done.DeckAt(here.X)); if (haunt.Done) { lo = Math.Max(lo, haunt.From); hi = Math.Min(hi, haunt.To); }
            }
            if (walk == 0) walk = 1;
            // Out of its own box again: the planner digs the way, running into the wall doesn't.
            if (Grid.Blocks(here.X - 1, here.Y) && Grid.Blocks(here.X + 2, here.Y) && Grid.Blocks(here.X, here.Y - 3)) planned = Math.Max(planned, 60 * 6);
            // Whatever appears, appears just off screen, and what appears behind a runner never catches up. Staying in one place is no good
            // either: then the room under the bridge fills up and nothing new comes. So on, a bit back, and on again.
            if (stretch == 0) { stretch = walk; stretchX = here.X; }
            if (Tune.Leg > 0f && planned == 0)
            {
                bool back = walk != stretch;
                if ((here.X - stretchX) * walk > (back ? Tune.Back : Tune.Leg)) { walk = -walk; stretchX = here.X; if (Tune.Back <= 0f) stretch = walk; }
            }
            if (here.X >= hi) { if (walk > 0) stretchX = here.X; walk = stretch = -1; } else if (here.X <= lo) { if (walk < 0) stretchX = here.X; walk = stretch = 1; }
            foreach (NPC n in Main.ActiveNPCs)
                if (n.type == NPCID.VoodooDemon && ticks - lastSay > 1200 && Vector2.Distance(n.Center, p.Center) < 900f)
                { lastSay = ticks; BotLog.Write($"Voodoo Demon, {(DollSafe(n) ? "over the bridge" : Ready ? "over lava, and that will do" : "over lava, holding fire")}", true); }
            var patch = new Inputs();
            if (Mend(p, here, ref patch)) return patch;
            if (Glaze(p, here, stats, out Inputs glaze)) return glaze;
            if (Window(p, here, stats, out Inputs window)) return window;
            // Given up on one is not given up on the next.
            if (Tune.Seek > 0f) { int one = -1; foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.VoodooDemon) { one = n.whoAmI; break; } if (one >= 0 && one != chased) { chased = one; following = 0; givenUp = 0; windowRest = Math.Min(windowRest, 60); } else if (one < 0) chased = -1; }
            // Keep sweeping to turn over spawns. Follow visible carriers until
            // they reach the deck. Never chase one past the end of the bridge.
            int move=walk;
            float best=float.MaxValue;
            foreach(var n in Main.ActiveNPCs)
            {
                if(n.type!=NPCID.VoodooDemon || following>60*25)continue;
                var d=n.Center-p.Center; bool far=Tune.Seek>0f && Math.Abs(d.X)>400f && Math.Abs(d.X)<Tune.Seek && Math.Abs(d.Y)<900f;
                if(!far && !Shoot(n))continue;
                if(!far && (Math.Abs(d.X)>Math.Min(940,Main.screenWidth/2) || Math.Abs(d.Y)>Math.Min(520,Main.screenHeight/2)) ||
                   d.LengthSquared()>=best)continue;
                best=d.LengthSquared();
                bool clear=Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height);
                move=clear && Math.Abs(d.X)<180 ? -Math.Sign(d.X) : Math.Sign(d.X);
                if(here.X<=lo && move<0 || here.X>=hi && move>0)move=walk;
            }
            // Between two steep steps it would patrol the same bit of deck for an hour. What lives under that never leaves, takes
            // all the room there is for monsters, and nothing new is born. Over the step with the planner, then, to the far end.
            if (Tune.Roam > 0f && best == float.MaxValue)
            {
                if (roamTicks == 0) roamLo = roamHi = here.X;
                roamLo = Math.Min(roamLo, here.X); roamHi = Math.Max(roamHi, here.X);
                if (++roamTicks >= 60 * 150)
                {
                    if (roamHi - roamLo < Math.Min(Tune.Roam, (hi - lo) * 0.7f) && planned == 0)
                    {
                        planned = 60 * 90; walk = stretch = hi - here.X > here.X - lo ? 1 : -1; stretchX = here.X; legs.Forget();
                        BotLog.Write($"only been between {roamLo} and {roamHi} lately, off to the other end");
                    }
                    roamTicks = 0;
                }
            }
            // Steps and holes in the deck can keep it going back and forth on the same few tiles, and then nothing new ever spawns.
            if (paceTicks == 0) paceLo = paceHi = here.X; paceLo = Math.Min(paceLo, here.X); paceHi = Math.Max(paceHi, here.X);
            // A step in the deck between it and the demon: running into that for a minute is how most of them got away. Over it with the planner.
            if (Tune.Seek > 0f && best < float.MaxValue)
            {
                if (Math.Abs(here.X - chaseX) > 5) { chaseX = here.X; chaseStill = 0; } else chaseStill++;
                if (chaseStill > 75 && chasePlan == 0 && move != 0) { chasePlan = 60 * 8; chaseTo = 0; foreach (int far in new[] { 24, 34, 46, 14 }) { int x = Math.Clamp(here.X + move * far, lo, hi), y = done.DeckAt(x) - 1; if (Math.Abs(x - here.X) > 8 && !Grid.Blocks(x, y) && !Grid.Blocks(x, y - 1) && !Grid.Hurts(x, y + 1)) { chaseTo = x; break; } } if (chaseTo == 0) { chasePlan = 0; chaseStill = -120; } }
                if (chasePlan > 0)
                {
                    chasePlan--; if (legs.Want is not SpotGoal cg || legs.Finished || cg.Target.X != chaseTo) legs.Begin(new SpotGoal(chaseTo, done.DeckAt(chaseTo) - 1, 2));
                    if (Math.Abs(here.X - chaseTo) < 4 || chasePlan == 0) { chasePlan = 0; chaseStill = 0; legs.Forget(); }
                    else return legs.Tick(p);
                }
            }
            else if (chasePlan > 0) { chasePlan = 0; legs.Forget(); }
            if (best < float.MaxValue) { paceTicks = 0; paceX = here.X; }
            else if (planned > 0)
            {
                planned--;
                int target = walk > 0 ? hi : lo;
                if (Math.Abs(here.X - target) < 6) { walk = -walk; planned = 0; legs.Forget(); }
                else
                {
                    if (legs.Want is not SpotGoal pg || legs.Finished || pg.Target.X != target) legs.Begin(new SpotGoal(target, done.DeckAt(target) - 1, 2));
                    if (planned == 0) legs.Forget();
                    return legs.Tick(p);
                }
            }
            else if (++paceTicks >= 60 * 15)
            {
                if (paceHi - paceLo < 25) { planned = 60 * 60; walk = hi - here.X > here.X - lo ? 1 : -1; BotLog.Write($"not getting anywhere at {here}, planning a route along the bridge, deck {done.DeckAt(here.X)}, going {(walk > 0 ? "right" : "left")}"); if (Math.Abs(here.X - paceWas) < 25) BotLog.Map("again no progress on the bridge", here.X, here.Y, 16, 12); paceWas = here.X; }
                paceTicks = 0; paceX = here.X;
            }
            // One that can't be reached (under the deck, inside a house) is not worth the rest of the day.
            if(best<float.MaxValue)following++; else if(following>0 && (following<=60*25 || ++givenUp>60*40)){following=0;givenUp=0;}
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
            // The deck may be gone where it used to be. In the air, over nothing: back to where there was footing.
            if (p.velocity.Y == 0f) footing = here.X;
            else if (Tune.Holes > 0f && footing > 0 && Drops(here.X + Math.Sign(p.velocity.X), here.Y) && Drops(here.X + move, here.Y) && Drops(here.X + move * 2, here.Y))
                return new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(footing), stats.Slow), Jump = p.jump > 0 };
            var io = new Inputs { Dir = move };
            // Steps in the deck.
            if ((climb || Math.Abs(p.velocity.X) < 0.1f && hunted % 20 > 10) && p.velocity.Y == 0f) io.Jump = p.releaseJump;
            else if (p.jump > 0) io.Jump = true;
            return io;
        }

        /// <summary>A piece of the Guide's room.</summary>
        public static bool Room(int x, int y) => !Main.gameMenu && Buddy.Me.active && Buddy.Me.GetModPlayer<BotPlayer>().Job is HellRun { lodge: { } l } && l.Part(x, y);
        /// <summary>The finished deck. The route planner may not dig through it.</summary>
        public static bool Deck(int x, int y)
        {
            if (Main.gameMenu || !Buddy.Me.active || Buddy.Me.GetModPlayer<BotPlayer>().Job is not HellRun hr) return false;
            if (hr.lodge != null && hr.lodge.Part(x, y) && !hr.lodge.Around(Buddy.Me) && !HasDoll(Buddy.Me)) return true;
            if (hr.done is not { } b) return false;
            return x > Math.Min(b.From, b.To) && x < Math.Max(b.From, b.To) && y == b.DeckAt(x);
        }

        /// <summary>Holes in the deck within reach. Falling through one costs minutes, during the Wall it costs the fight.</summary>
        bool Mend(Player p, Spot here, ref Inputs io)
        {
            if (p.velocity.Y != 0f || !OnDeck(done, here) || p.itemAnimation > 0 && p.HeldItem.createTile < 0) return false;
            int slot = Pack.FillerSlot(p);
            if (slot < 0) return false;
            for (int k = -4; k <= 5; k++)
            {
                int x = here.X + k, y = done.DeckAt(x);
                if (glazing > 0 && x >= glazing && x < glazing + Glass) continue;
                if (windowAt > 0 && !windowDone && x >= windowAt && x < windowAt + Pane) continue; if (lodge != null && lodge.Dug(x)) continue;   // that one is on purpose
                if (x <= Math.Min(done.From, done.To) + 1 || x >= Math.Max(done.From, done.To) - 1 || Math.Abs(y - here.Y - 1) > 3) continue;
                if (Main.tile[x, y].HasTile && !Main.tileCut[Main.tile[x, y].TileType] || Main.tile[x, y].LiquidAmount > 0 && Main.tile[x, y].LiquidType != LiquidID.Water) continue;
                if (!Grid.Support(x - 1, y) && !Grid.Support(x + 1, y) && !Grid.Solid(x, y + 1)) continue;
                if (x >= here.X && x <= here.X + 1 && p.Bottom.Y > y * 16 + 1) continue;
                if (mend != x) { mend = x; mendTicks = 0; }
                if (++mendTicks > 90) continue;
                Doing = "mending the bridge";
                if (Pack.Hold(p, slot)) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; }
                return true;
            }
            return false;
        }
        int mend, mendTicks;
        const int Glass = 5;
        int glazing, glazeTicks; bool planned8; readonly System.Collections.Generic.List<int> panes = new(), finished = new();
        /// <summary>Is the deck level and free around these columns, above and below?</summary>
        bool Clear(int x, int wide)
        {
            int y = done.DeckAt(x);
            if (x < Math.Min(done.From, done.To) + 12 || x + wide > Math.Max(done.From, done.To) - 12) return false;
            for (int k = -1; k <= wide; k++)
            {
                if (done.DeckAt(x + k) != y || !Grid.Support(x + k, y)) return false;
                for (int h = 1; h <= 3; h++) if (Grid.Blocks(x + k, y - h)) return false;
                for (int h = 1; h <= 5 && k >= 0 && k < wide; h++) if (Grid.Blocks(x + k, y + h)) return false;
            }
            return true;
        }
        /// <summary>Small platform windows all along the bridge, put in on the way past.</summary>
        bool Glaze(Player p, Spot here, in MoveStats stats, out Inputs io)
        {
            io = default;
            if (Tune.Glass <= 0f || HasDoll(p)) { glazing = 0; return false; }
            if (!planned8)
            {
                planned8 = true; int lo = Math.Min(done.From, done.To) + 45, hi = Math.Max(done.From, done.To) - 45, n = (int)Tune.Glass;
                for (int i = 0; i < n; i++) { int c = lo + (hi - lo) * (2 * i + 1) / (2 * n); for (int k = 0; k < 20; k++) if (Clear(c + k, Glass)) { panes.Add(c + k); break; } else if (Clear(c - k, Glass)) { panes.Add(c - k); break; } }
            }
            if (glazing == 0) foreach (int x in panes) if (!finished.Contains(x) && Math.Abs(x + 2 - here.X) < 6 && OnDeck(done, here) && p.velocity.Y == 0f) { glazing = x; glazeTicks = 0; break; }
            if (glazing == 0) return false;
            int deck = done.DeckAt(glazing), next = -1;
            for (int k = 0; k < Glass; k++) if (!Grid.Platform(glazing + k, deck)) { next = glazing + k; break; }
            int planks = Pack.Slot(p, i => i.createTile == TileID.Platforms);
            if (next < 0 || ++glazeTicks > 60 * 15 || Math.Abs(here.X - glazing) > 25 || planks < 0 && (Gear.Wood(p) < 5 || !Gear.Make(p, r => r.createItem.createTile == TileID.Platforms)))
            { finished.Add(glazing); if (next >= 0) BotLog.Write($"no window at {glazing}, {Gear.Wood(p)} wood"); glazing = 0; return false; }
            Doing = "hunting, putting in a window";
            float stand = Steer.ColumnX(next - 3);
            if (Math.Abs(p.position.X - stand) > 10f || p.velocity.Y != 0f)
            {
                io.Dir = Steer.To(p.position.X, p.velocity.X, stand, stats.Slow);
                io.Jump = Hop(p, here, io.Dir);
                return true;
            }
            io.Aim = new Vector2(next * 16 + 8, deck * 16 + 8);
            io.Use = Pack.Hold(p, Grid.Blocks(next, deck) ? Pack.BestPick(p) : Pack.Slot(p, i => i.createTile == TileID.Platforms));
            return true;
        }

        int closing;
        /// <summary>Every bit of platform in the deck becomes a block again.</summary>
        bool Brick(Player p, Spot here, in MoveStats stats, out Inputs io)
        {
            io = default; windowAt = 0; windowDone = false;
            if (Pack.FillerCount(p) < 20) return false;
            Doing = "bricking up the windows";
            if (Mend(p, here, ref io)) { Doing = "bricking up the windows"; return true; }
            int x = 0;
            for (int c = Math.Min(done.From, done.To) + 2; c < Math.Max(done.From, done.To) - 1; c++)
                if (Grid.Platform(c, done.DeckAt(c)) && (x == 0 || Math.Abs(c - here.X) < Math.Abs(x - here.X))) x = c;
            if (x == 0) { if (closing > 0) BotLog.Write($"windows bricked up in {closing / 60}s"); closing = 60 * 100; return false; }
            // From the side, on something solid.
            int side = here.X <= x ? -1 : 1, stand = side < 0 ? x - 3 : x + 2;
            float to = Steer.ColumnX(stand);
            if (Math.Abs(p.position.X - to) > 10f || p.velocity.Y != 0f) { io.Dir = Steer.To(p.position.X, p.velocity.X, to, stats.Slow); io.Jump = Hop(p, here, io.Dir); return true; }
            if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(x * 16 + 8, done.DeckAt(x) * 16 + 8); io.Use = true; }
            return true;
        }

        /// <summary>Close under the deck, wanting up.</summary>
        bool Pinned(NPC n) { float gap = n.position.Y - (done.DeckAt((int)(n.Center.X / 16f)) + 1) * 16f; return gap > -20f && gap < 70f; }

        /// <summary>Only a real step in the way is worth a jump: hopping under a low beam goes nowhere.</summary>
        static bool Hop(Player p, Spot here, int dir)
        {
            if (p.velocity.Y != 0f) return p.jump > 0;
            int x = dir > 0 ? here.X + 2 : here.X - 1;
            return p.releaseJump && dir != 0 && Math.Abs(p.velocity.X) < 0.5f && (Grid.Blocks(x, here.Y) || Grid.Blocks(x, here.Y - 1));
        }
        readonly System.Collections.Generic.HashSet<Point> air = new(); readonly System.Collections.Generic.Queue<Point> flood = new();
        /// <summary>The open air around that one, as far as the screen goes: a window is only good if it opens into it.</summary>
        void Flood(NPC n)
        {
            air.Clear(); flood.Clear(); var c = new Point((int)(n.Center.X / 16f), (int)(n.Center.Y / 16f)); flood.Enqueue(c); air.Add(c);
            int w = Main.screenWidth / 32, h = Main.screenHeight / 32 + 10;
            while (flood.Count > 0)
            {
                Point q = flood.Dequeue();
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var r = new Point(q.X + dx, q.Y + dy);
                    if (Math.Abs(r.X - c.X) > w || Math.Abs(r.Y - c.Y) > h || !Grid.InBounds(r.X, r.Y) || Grid.Blocks(r.X, r.Y) || r.Y == done.DeckAt(r.X) || !air.Add(r)) continue;
                    flood.Enqueue(r);
                }
            }
        }

        int Pane = 8;
        /// <summary>Busy putting the window in. Hands off the bow, except for what is right on top of it.</summary>
        public bool Glazing => glazing > 0 || Doing.StartsWith("hunting through") && windowAt > 0 && !windowDone;
        readonly System.Collections.Generic.List<int> blind = new(); int noShot;
        int lastNoPane; int stretch, stretchX, paceLo, paceHi;
        int shut, shutX, outX, outTicks;
        int chased = -1, chaseX, chaseStill, chasePlan, chaseTo;
        int windowAt, windowTicks, windowRest; bool windowDone;
        /// <summary>
        /// A Voodoo Demon that got under the bridge can't come up and can't be hit. So eight blocks of the deck become platforms:
        /// arrows and wings go through, feet don't. Its doll burns in the lava below, and that is what wakes the Wall.
        /// </summary>
        bool Window(Player p, Spot here, in MoveStats stats, out Inputs io)
        {
            io = default;
            if (windowRest > 0) { windowRest--; return false; }
            NPC below = null;   // before everything is ready it still lets the carrier up, where the doll can be picked up
            if (OnDeck(done, here))
                foreach (NPC n in Main.ActiveNPCs)
                    if (n.type == NPCID.VoodooDemon && Math.Abs(n.Center.X - p.Center.X) < Main.screenWidth / 2 && n.Center.Y > p.Bottom.Y + 8f && n.Center.Y - p.Center.Y < Main.screenHeight / 2) { below = n; break; }
            if (below == null) { windowTicks = 0; noShot = 0; return false; }
            void Leave()
            {
                // It follows from below. Far enough away the game lets go of it, and a new one can come.
                BotLog.Write("can't get at that Voodoo Demon, leaving it", true);
                windowTicks = noShot = 0; windowRest = 60 * 60 * 3; blind.Clear(); windowAt = 0;
                walk = here.X - Math.Min(done.From, done.To) > Math.Abs(done.To - done.From) / 2 ? -1 : 1; planned = 60 * 60; following = 60 * 25 + 1; givenUp = -60 * 60 * 2; legs.Forget();
            }
            if (++windowTicks > 60 * 110) { Leave(); return false; }
            if (windowDone && Collision.CanHitLine(p.position, p.width, p.height, below.position, below.width, below.height)) noShot = Math.Max(0, noShot - 20);
            else if (windowDone && ++noShot > (Pinned(below) && Math.Abs(below.Center.X / 16f - windowAt - Pane / 2) > 9 ? 60 * 8 : 60 * 35)) { noShot = 0; blind.Add(windowAt); windowAt = 0; if (blind.Count >= 6) { Leave(); return false; } }
            bool Fits(int x)
            {
                int y = done.DeckAt(x);
                foreach (int o in blind) if (Math.Abs(o - x) < Pane) return false;
                if (x < Math.Min(done.From, done.To) + 12 || x + Pane > Math.Max(done.From, done.To) - 12) return false;
                for (int k = -1; k <= Pane; k++)
                {
                    if (done.DeckAt(x + k) != y || !Grid.Support(x + k, y)) return false;
                    for (int h = 1; h <= 3; h++) if (Grid.Blocks(x + k, y - h)) return false;
                    for (int h = 1; h <= (Pane == 8 ? 5 : 3) && k >= 0 && k < Pane; h++) if (Grid.Blocks(x + k, y + h)) return false;
                }
                return true;
            }
            if (windowAt == 0 || Math.Abs(windowAt - here.X) > 110)
            {
                windowAt = 0; windowDone = false;
                // Right over it: it presses up against the deck and comes through by itself.
                int over = Pinned(below) ? (int)(below.Center.X / 16f) - Pane / 2 : here.X;
                Flood(below); bool Opens(int x) => air.Contains(new Point(x + 3, done.DeckAt(x) + 2)) && air.Contains(new Point(x + 1, done.DeckAt(x) + 2));
                // Eight wide where there is room, five where there isn't.
                foreach (int wide in new[] { 8, 5 }) { Pane = wide; for (int k = 0; k < 90 && windowAt == 0; k++) { if (Fits(over + k) && Opens(over + k)) windowAt = over + k; else if (Fits(over - k) && Opens(over - k)) windowAt = over - k; } if (windowAt != 0) break; }
                if (windowAt == 0)
                {
                    if (paneless == 0 || ticks - panelessLast > 60 * 20) paneless = ticks; panelessLast = ticks;   // nothing to open anywhere near, for so many seconds: this one stays down there, and keeps the bot walking above it
                    if (blind.Count > 0 || Tune.Shun > 0f && ticks - paneless > 60 * Tune.Shun) { paneless = 0; Leave(); } else { windowRest = 90; if (ticks - lastNoPane > 1200) { lastNoPane = ticks; int fit = 0, opens = 0; for (int q = here.X - 90; q < here.X + 90; q++) { if (Fits(q)) fit++; if (Opens(q)) opens++; } BotLog.Write($"no place for a window near {here}, Voodoo Demon at {(int)(below.Center.X / 16f)},{(int)(below.Center.Y / 16f)}, {fit} fit, {opens} open, air {air.Count}, blind {blind.Count}, over {over}"); } } return false; }
                foreach (int g in finished) if (Math.Abs(g - windowAt) < 35 && !blind.Exists(o => Math.Abs(o - g) < Pane) && Grid.Platform(g + 2, done.DeckAt(g)) && Opens(g - 1)) { windowAt = g - 1; break; }
                BotLog.Write($"Voodoo Demon under the bridge, making a window at {windowAt}", true);
            }
            Doing = "hunting through a window in the bridge";
            int deck = done.DeckAt(windowAt), next = -1;
            for (int k = 0; k < Pane && !windowDone; k++) if (!Grid.Platform(windowAt + k, deck)) { next = windowAt + k; break; }
            if (next < 0) windowDone = true;
            int planks = Pack.Slot(p, i => i.createTile == TileID.Platforms);
            if (!windowDone && planks < 0 && !Gear.Make(p, r => r.createItem.createTile == TileID.Platforms))
            { BotLog.Write("nothing to make platforms from", true); windowRest = 60 * 600; return false; }
            float stand = Steer.ColumnX(windowDone ? windowAt + Pane / 2 - 1 : next - 3);
            if (Math.Abs(p.position.X - stand) > 10f || p.velocity.Y != 0f)
            {
                io.Dir = Steer.To(p.position.X, p.velocity.X, stand, stats.Slow);
                io.Jump = Hop(p, here, io.Dir);
                return true;
            }
            if (windowDone) return true;   // the aim is DollAim's business
            io.Aim = new Vector2(next * 16 + 8, deck * 16 + 8);
            io.Use = Pack.Hold(p, Grid.Blocks(next, deck) ? Pack.BestPick(p) : Pack.Slot(p, i => i.createTile == TileID.Platforms));
            return true;
        }

        /// <summary>Blows it takes for a block in the tunnel ahead, on average. A stretch that is mostly air counts as hard.</summary>
        static float Hardness(Player p, Spot here, int way, int far = 30)
        {
            int pick = Pack.BestPick(p); if (pick < 0) return 99f; int n = 0; float sum = 0f;
            for (int k = 1; k <= far; k++) for (int h = 0; h <= 4; h++)
            {
                int x = here.X + way * k + (way > 0 ? 1 : 0), y = here.Y - h; if (!Grid.InBounds(x, y) || x < 380 || x > Main.maxTilesX - 380 || Grid.Lava(x, y)) return 99f;
                if (!Grid.Blocks(x, y) || Main.tile[x, y].TileType == TileID.Platforms) continue; int d = Grid.DigTicks(x, y, p.inventory[pick].pick, 10); if (d < 0) { sum += 6f; continue; } n++; sum += d / 10f;
            }
            return n < far * 5 * 0.6f ? 99f : sum / n;
        }

        /// <summary>A tunnel five tiles high: everything falls to the floor and is picked up on the way through.</summary>
        Inputs Quarry(Player p, Spot here, in MoveStats stats, int have)
        {
            Doing = $"quarrying blocks ({have}/{BlocksWanted})";
            int pick = Pack.BestPick(p), d = tunnel;
            // A spider nest ahead: the other way, or further down when there is one on both sides.
            if (Tune.Spiders > 0f && ticks % 15 == 0)
            {
                bool Nest(int way) { for (int k = 0; k <= 14; k++) for (int h = -1; h <= 5; h += 2) if (Grid.InBounds(here.X + way * k, here.Y - h) && Main.tile[here.X + way * k, here.Y - h].WallType == Terraria.ID.WallID.SpiderUnsafe) return true; return false; }
                if (Nest(d)) { if (Nest(-d)) { tunnel = 0; noQuarry = ticks + 60 * 25; legs.Forget(); return default; } tunnel = d = -d; legs.Forget(); }
            }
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
