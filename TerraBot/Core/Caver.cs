using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.UI;

namespace TerraBot.Core
{
    /// <summary>Anywhere the hands can reach this tile from.</summary>
    public class ReachGoal : Goal
    {
        public readonly Point At;
        public ReachGoal(Point at) => At = at;
        public override bool Done(Spot s) => At.X >= s.X - 3 && At.X <= s.X + 4 && At.Y >= s.Y - 4 && At.Y <= s.Y + 1;
        public override float Estimate(Spot s)
        {
            int dy = At.Y - s.Y;
            return Math.Max(0, Math.Abs(At.X - s.X) - 3) * 5.4f + (dy > 0 ? dy * 4f : Math.Max(0, -dy - 3) * 7f);
        }
        public override int Heading(Spot s) => Math.Sign(At.X - s.X);
        public override float Greed => 1.8f;
    }

    /// <summary>On solid ground, not a platform, so close to this tile that a stick at the feet breaks it.</summary>
    public class FirmGoal : Goal
    {
        public readonly Point At;
        public FirmGoal(Point at) => At = at;
        public override bool Done(Spot s) => At.X >= s.X - 4 && At.X <= s.X + 5 && At.Y >= s.Y - 5 && At.Y <= s.Y + 4 && Grid.Solid(s.X, s.Y + 1) && Grid.Solid(s.X + 1, s.Y + 1) && !Grid.Platform(s.X, s.Y + 1) && !Grid.Platform(s.X + 1, s.Y + 1);
        public override float Estimate(Spot s) { int dy = At.Y - s.Y; return Math.Max(0, Math.Abs(At.X - s.X) - 4) * 5.4f + (dy > 0 ? Math.Max(0, dy - 4) * 4f : Math.Max(0, -dy - 4) * 7f); }
        public override int Heading(Spot s) => Math.Sign(At.X - s.X);
        public override float Greed => 1.8f;
    }

    /// <summary>Travel sideways through the caves at about this depth.</summary>
    public class CaveGoal : Goal
    {
        readonly int x, depth;
        public int X => x;
        public CaveGoal(int x, int depth) { this.x = x; this.depth = depth; }
        public override bool Done(Spot s) => Math.Abs(s.X - x) <= 2;
        public override float Estimate(Spot s) => Math.Abs(s.X - x) * 5.4f + Math.Max(0, Math.Abs(s.Y - depth) - 25) * 6f;
        public override int Heading(Spot s) => Math.Sign(x - s.X);
        public override float Greed => 2f;
    }

    /// <summary>
    /// Goes down to the caverns and gets strong: chests, life crystals, pots and ore.
    /// It only goes for things a player could see on screen from where it stands.
    /// </summary>
    public class Caver : IJob
    {
        const int SightX = 58, SightY = 32;
        public int MaxTicks = 60 * 60 * 20;
        /// <summary>Set to stay down for money instead: until this much copper is in the bag.</summary>
        public long Coins;
        /// <summary>Or for something explosive, which is what brings the Demolitionist to town. One pot in seven has it.</summary>
        public bool Bombs;

        readonly Runner legs = new();
        public Runner Legs => smith?.Legs ?? legs;
        Smith smith;
        int nextSmith, reroute;
        public string Doing { get; private set; } = "heading down";
        public bool Finished { get; private set; }
        public int Chests, Crystals, Pots, OreMined;
        /// <summary>After something, or at the anvil: not to be called away.</summary>
        public bool Busy => hasTarget || smith != null || fetching > 0 || Buddy.Me.chest >= 0;

        readonly HashSet<Point> done = new();
        readonly Dictionary<Point, int> tries = new(), later = new();
        Point target; int targetTile; bool hasTarget, arrived;
        int ticks, targetTicks, leg, looked = -999, chestWait;
        int dir;
        bool down;
        int jungleTrips, crossX, deaths, paceTicks, paceLo, paceHi;

        static int Depth => (int)Math.Min(Main.rockLayer + 60, Main.UnderworldLayer - 200);

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs();
            ticks++;
            Gear.ArmorFirst = Strong;
            Stash.BlocksKept = Strong ? HellRun.BlocksWanted : 150;
            legs.Stats = stats; legs.Synchronous = sync; legs.AvoidNights = true;
            Spot here = Runner.Where(p);
            bool ground = p.velocity.Y == 0f;
            if (ticks % 120 == 0) { Stash.WearAccessories(p); Stash.MakeRoom(p); }

            // Air before anything else: let the legs find some, and forget about whatever is down here.
            if (Grid.HeadUnder(p) && legs.NeedsAir(p) || legs.Goal is AirGoal)
            {
                if (hasTarget)
                {
                    // Nothing in this pool is worth coming up for again and again.
                    if (Tune.Hold > 0f && (Vein(targetTile) || targetTile == TileID.Pots))
                        for (int x = target.X - 22; x <= target.X + 22; x++) for (int y = Math.Max(here.Y - 2, target.Y - 16); y <= target.Y + 16; y++)
                            if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && (Ore.IsTile(Main.tile[x, y].TileType) || Main.tile[x, y].TileType == TileID.Pots)) done.Add(new Point(x, y));
                    Drop();
                }
                if (legs.Goal is not AirGoal) legs.Begin(new AirGoal());
                Doing = "coming up for air";
                if (p.velocity.Y == 0f && !Grid.HeadUnder(p)) { if (p.breath > p.breathMax * 0.9f) legs.Begin(new CaveGoal(here.X, Depth)); return io; }
                return legs.Tick(p);
            }

            // Use crystals as soon as they are in the bag.
            int crystal = Pack.Slot(p, i => i.type == ItemID.LifeCrystal);
            if (crystal >= 0 && p.ConsumedLifeCrystals < Player.LifeCrystalMax && ground && !Snatch.Save(p))
            {
                if (Doing != "using a life crystal") BotLog.Write("got a life crystal", true);
                Doing = "using a life crystal";
                if (Pack.Hold(p, crystal)) io.Use = p.releaseUseItem;
                return io;
            }

            // A broken crystal still lies there: it isn't had until it is in the bag.
            if (p.chest < 0 && p.ConsumedLifeCrystals < Player.LifeCrystalMax && Dropped(p) is Item heart)
            {
                Doing = "picking up a life crystal";
                if (++fetching > 60 * 25) { fetching = 0; left.Add(heart.whoAmI); BotLog.Write("can't get to that life crystal", true); legs.Forget(); return io; }
                if (Vector2.Distance(heart.Center, p.Center) < 44f && ground && fetching % 45 == 44) Stash.TossOne(p);   // on top of it and still not picked up: the bag is full
                int hx = (int)(heart.Center.X / 16f), hy = (int)(heart.Center.Y / 16f);
                if (legs.Want is not SpotGoal hg || Math.Abs(hg.Target.X - hx) > 1 || Math.Abs(hg.Target.Y - hy) > 1 || legs.Finished) legs.Begin(new SpotGoal(hx, hy, 1));
                return legs.Tick(p);
            }
            if (fetching > 0) { fetching = 0; legs.Forget(); }

            if (p.chest >= 0) { EmptyChest(p); return io; }

            if (smith != null)
            {
                io = smith.Tick(p, stats, sync);
                Doing = smith.Doing;
                if (smith.Finished) { nextSmith = ticks + (smith.Worked ? 600 : 7200); smith = null; legs.Forget(); }
                return io;
            }
            if (ticks > nextSmith && ground && ticks % 60 == 0 && !hasTarget && Smith.Ready(p) && (Tune.Lode <= 0f || !MoreHere(p, here))) { smith = new Smith(); BotLog.Write("enough ore for better armor, setting up to smith", true); return io; }

            if ((Bombs ? Pack.Count(p, Stash.Explosive) > 0 : Coins > 0 ? Market.Purse(p) >= Coins : Enough(p) && !Poor(p) || Late(p)) || ticks > MaxTicks)
            {
                Finished = true; Gear.ArmorFirst = false;
                BotLog.Write($"caving done after {ticks / 3600} min: {Chests} chests, {Crystals} crystals, {Pots} pots, {OreMined} ore, life {p.statLifeMax2}, defense {p.statDefense}, bow {(Pack.BowSlot(p) < 0 ? 0 : p.inventory[Pack.BowSlot(p)].damage)}, arrows {Pack.Count(p, i => i.ammo == AmmoID.Arrow)}, worth {Market.Worth(p) / 10000f:0.0} gold, {poor / 3600f:0.0} min for the money", true);
                return io;
            }

            if (ground && ticks - looked > 45 && !hasTarget && here.Y > Main.worldSurface - 20) { looked = ticks; Look(p, here); }

            if (hasTarget)
            {
                if (!Main.tile[target.X, target.Y].HasTile || Main.tile[target.X, target.Y].TileType != targetTile) { Got(); return io; }
                if (++targetTicks > allowed) { BotLog.Write($"giving up on {Name(targetTile)} at {target}"); Drop(); return io; }
                Doing = "going for " + Name(targetTile);
                if (ground && new ReachGoal(target).Done(here)) { Take(p, here, stats, ref io); return io; }
                if (arrived || legs.Want is not ReachGoal g || g.At != target) { arrived = false; legs.Begin(new ReachGoal(target)); }
                io = legs.Tick(p);
                // The plan says what it takes to get there. Decide now, not after half the digging is done.
                if (Tune.Weigh > 0f && !weighed && legs.Current != null)
                {
                    weighed = true; bool small = Vein(targetTile) || targetTile == TileID.Pots; float need = legs.Left();
                    if (small && (need > 60f * Tune.Weigh || !legs.Reaches)) { skipped++; Skip(need); return io; }
                    allowed = (int)Math.Max(60 * (small ? 12 : 60), need * 2.2f + 600f);
                }
                // No way to it: that shows quickly, no need to stare at it.
                noWay = legs.Current == null && ground ? noWay + 1 : 0;
                if (legs.Pacing >= 4) { BotLog.Write($"only pacing up and down for {Name(targetTile)} at {target}"); Drop(); return io; }
                if (noWay > 300) { noWay = 0; BotLog.Write($"no way to {Name(targetTile)} at {target}"); Drop(); }
                return io;
            }

            // Nothing in sight: keep moving. Back at the top after a death means going down again.
            // But a way across may well lead up over some rock first. Taking that for the top sent it down and up the same shaft for an hour.
            int fell = p.GetModPlayer<BotPlayer>().Runner.Deaths;
            bool top = Tune.Cross > 0f ? fell != deaths && here.Y < Main.rockLayer - 60 || here.Y < Main.worldSurface - 10 : here.Y < Main.rockLayer - 60;
            if (down && top) { down = false; crossX = 0; legs.Forget(); }
            if (!down || !top) deaths = fell;
            if (!down)
            {
                Doing = "heading down to the caves";
                if (here.Y > Main.rockLayer + 20) { down = true; dir = here.X < Main.maxTilesX / 2 ? 1 : -1; if (Tune.Jungle > 0f && jungleTrips++ < 2) dir = Main.dungeonX > Main.maxTilesX / 2 ? -1 : 1; }
                else if (legs.Want is not SpotGoal sg || legs.Finished) legs.Begin(new SpotGoal(here.X, (int)Main.rockLayer + 30, 6));
                else if (Deathbed.Times(new Point(sg.Target.X, here.Y + 10)) >= 2 || Deathbed.Times(new Point(sg.Target.X, here.Y + 40)) >= 2)
                {
                    // Something nasty lives in that shaft. Dig a new one somewhere else.
                    int nx = sg.Target.X + (++reroute % 2 == 0 ? -45 : 45) * (1 + reroute / 2);
                    BotLog.Write($"that shaft keeps killing me, going down at {nx} instead", true);
                    legs.Begin(new SpotGoal(nx, (int)Main.rockLayer + 30, 6));
                }
            }
            if (down)
            {
                Doing = "exploring the caves";
                if (Tune.Dunes > 0f && ticks % 30 == 0 && ticks > nextTurn && ground) Skirt(here);
                if (here.X < 420) dir = 1; else if (here.X > Main.maxTilesX - 420) dir = -1;
                if (Tune.Cross > 0f)
                {
                    // Keeps to where it was going, whatever it looked at on the way. Two minutes on the same bit of cave: the other way.
                    if (paceTicks++ == 0) paceLo = paceHi = here.X; paceLo = Math.Min(paceLo, here.X); paceHi = Math.Max(paceHi, here.X);
                    if (paceHi - paceLo > 60) paceTicks = 0;
                    else if (paceTicks > 60 * 120) { dir = -dir; crossX = 0; paceTicks = 0; nextTurn = ticks + 60 * 60; legs.Forget(); BotLog.Write($"no way on from around {here}, trying {(dir > 0 ? "right" : "left")} instead", true); }
                    if (crossX == 0 || Math.Abs(here.X - crossX) <= 3 || Math.Sign(crossX - here.X) != dir) { crossX = Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380); leg++; }
                    if (legs.Want is not CaveGoal cave || legs.Finished || cave.X != crossX) legs.Begin(new CaveGoal(crossX, Depth));
                }
                else
                if (legs.Want is not CaveGoal || legs.Finished) { leg++; legs.Begin(new CaveGoal(Math.Clamp(here.X + dir * 90, 380, Main.maxTilesX - 380), Depth)); }
            }
            return legs.Tick(p);
        }

/// <summary>Stop as soon as there is enough for the first boss, instead of getting properly equipped.</summary>
        public bool Quick;

        /// <summary>Stay down until it is strong enough for the underworld.</summary>
        public bool Strong;
        public static int StrongLife => (int)Tune.Hearty; public static int StrongDefense => (int)Tune.Plated;

        /// <summary>Fit to fight: a real bow with ammo, some armor, some life. Loot counts are not the point.</summary>
        int poor;
        /// <summary>
        /// Strong enough, but not rich enough for 24 sticks: one game in three came home without the money, and took a quarter of an hour longer for it. A few minutes more down here cost nothing: what everything waits for is the night.
        /// </summary>
        bool Poor(Player p) => Tune.Cash > 0f && Strong && !Main.hardMode && !Market.Stocked() && Market.Worth(p) < Tune.Cash && ++poor < 60 * 60 * 8;
        /// <summary>
        /// The second night is the one to catch: the Guide moves in over the lava, and the Wall falls at minute 40 instead of 72. The bridge takes some 18 minutes from here. So from a certain minute on it goes with what it has: half the money will do, and four minutes later none.
        /// </summary>
        bool Late(Player p)
        {
            if (Tune.Curfew <= 0f || !Strong || Main.hardMode || WorldNotes.Bridge != null || Pack.BowSlot(p) < 0) return false;
            var bot = p.GetModPlayer<BotPlayer>(); if (!bot.FullRun) return false; int t = 0; foreach (int g in bot.GoalTicks) t += g; float min = t / 3600f;
            if (min < Tune.Curfew || min > 30f || p.statLifeMax < 120 && min < Tune.Curfew + 4f || Market.Worth(p) < Tune.Cash * 0.5f && min < Tune.Curfew + 4f) return false;
            BotLog.Write($"late: minute {min:0.0}, off to hell with life {p.statLifeMax}, defense {p.statDefense}, worth {Market.Worth(p) / 10000f:0.0} gold", true); return true;
        }
        int bare; bool gripping;
        /// <summary>Branden: not to hell without something to hold on by. Three games in five have a hook by then without looking for one.</summary>
        bool Bare(Player p) { bool b = Tune.Grip > 0f && Strong && !Main.hardMode && WorldNotes.Bridge == null && !Zip.IsHook(p.miscEquips[4]) && ++bare < 60 * 60 * Tune.Grip; if (b && !gripping) BotLog.Write("ready for hell but for a hook: looking for gems", true); gripping = b; return b; }
        bool Enough(Player p)
        {
            if (Strong) return Fit(p) && !Bare(p); return Fit(p);
        }
        bool Fit(Player p)
        {
            if (Strong) return (p.statLifeMax >= StrongLife && p.statDefense >= StrongDefense || Tune.Sturdy > 0f && p.statLifeMax >= 140 && p.statDefense >= 4 && p.statLifeMax + 15f * p.statDefense >= Tune.Sturdy) && Pack.BowSlot(p) >= 0 && Ore.EvilBow(p) <= Gear.Shot(p);
            int bow = Pack.BowSlot(p);
            if (bow < 0) return false;
            int damage = p.inventory[bow].damage, ammo = Pack.Count(p, i => i.ammo == p.inventory[bow].useAmmo);
            if (Quick)
                return damage >= 8 && ammo >= 250 && p.statDefense >= 4
                    && (damage >= 11 || Pack.Count(p, i => i.type == ItemID.Torch) * 10 + Pack.Count(p, i => i.type == ItemID.FlamingArrow) >= 150);
            return damage >= 9 && ammo >= 200 && p.statDefense >= 7 && p.statLifeMax >= 140;
        }

        /// <summary>A Dead Man's Chest: looks a little different, and is wired to explosives.</summary>
        public static bool Rigged(Tile t) => t.TileType == TileID.Containers2 && t.TileFrameX / 36 == 4;

        static string Name(int tile) => tile switch
        {
            TileID.Heart => "a life crystal", TileID.Pots => "a pot",
            _ when TileID.Sets.BasicChest[tile] => "a chest",
            _ => "ore"
        };

        // ---- the underground desert ----

        int nextTurn, turns;
        static bool Dune(int x, int y)
        {
            int w = Main.tile[x, y].WallType;
            if (w > 0 && (WallID.Sets.Conversion.Sandstone[w] || WallID.Sets.Conversion.HardenedSand[w])) return true;
            int t = Main.tile[x, y].HasTile ? Main.tile[x, y].TileType : -1;
            return t >= 0 && (TileID.Sets.Conversion.Sandstone[t] || TileID.Sets.Conversion.HardenedSand[t]);
        }

        /// <summary>The web-hung wall of a spider nest.</summary>
        public static bool Nested(int x, int y) => Main.tile[x, y].WallType == WallID.SpiderUnsafe || Main.tile[x + 1, y - 1].WallType == WallID.SpiderUnsafe;
        /// <summary>How much of what is on screen to that side is desert, 0 to 1.</summary>
        static float Sand(Spot here, int side)
        {
            int n = 0, of = 0;
            for (int k = 4; k <= SightX; k += 3) for (int h = -SightY + 2; h < SightY; h += 3)
                { int x = here.X + side * k, y = here.Y + h; if (!Grid.InBounds(x, y)) continue; of++; if (Dune(x, y)) n++; }
            return of == 0 ? 0f : n / (float)of;
        }

        /// <summary>Desert ahead: the other way, there is ore everywhere else too.</summary>
        void Skirt(Spot here)
        {
            float ahead = Sand(here, dir), behind = Sand(here, -dir);
            if (ahead < 0.3f || behind > ahead - 0.15f) return;
            if (++turns > 6) return;
            dir = -dir; nextTurn = ticks + 60 * 25; legs.Forget();
            BotLog.Write($"desert ahead ({ahead:P0}, {behind:P0} behind), going {(dir > 0 ? "right" : "left")} instead", true);
        }

        // ---- seeing ----

        void Look(Player p, Spot here)
        {
            float best = float.MaxValue; Point at = default;
            bool oreWanted = OreWanted(p, out int oreRank), gems = Zip.Wanted(p), dunes = Tune.Dunes > 0f, bombs = Pack.Count(p, Stash.Explosive) == 0;
            // The Merchant comes for 50 silver, the Demolitionist only after him: the first coins are what everything waits for.
            float pot = Tune.Silver > 0f && Market.Purse(p) < 5000 && !NPC.AnyNPCs(NPCID.Merchant) ? Tune.Silver : 11f;
            // Him by the first evening, and the dynamite man right after: half the game shorter. For as long as that can still work, coins count for more.
            if (Tune.Dawn > 0f && Main.dayTime && Main.time < 50000 && Market.Purse(p) < 5000 && !NPC.AnyNPCs(NPCID.Merchant)) pot = Math.Max(pot, Tune.Dawn);
            bool rush = Tune.Rush > 0f && Market.Purse(p) < 5000 && !NPC.AnyNPCs(NPCID.Merchant); if (rush) { oreWanted = false; pot = Math.Max(pot, 18f); }
            for (int x = Math.Max(50, here.X - SightX); x < Math.Min(Main.maxTilesX - 50, here.X + SightX); x++)
                for (int y = Math.Max(50, here.Y - SightY); y < Math.Min(Main.maxTilesY - 50, here.Y + SightY); y++)
                {
                    Tile t = Main.tile[x, y];
                    if (!t.HasTile) continue;
                    float dist = Math.Abs(x - here.X) + Math.Abs(y - here.Y) * 1.6f, worth;
                    if (TileID.Sets.BasicChest[t.TileType])
                    {
                        if (t.TileFrameX % 36 != 0 || t.TileFrameY % 36 != 0 || Chest.IsLocked(x, y) || Rigged(t) || Buddy.Yours.Contains(new Point(x, y))) continue;
                        worth = Strong || rush ? 105f : 75f;
                    }
                    else if (t.TileType == TileID.Heart)
                    {
                        if (t.TileFrameX % 36 != 0 || t.TileFrameY % 36 != 0 || p.ConsumedLifeCrystals >= Player.LifeCrystalMax) continue;
                        worth = Strong ? 115f : 95f;
                    }
                    else if (t.TileType == TileID.Pots)
                    {
                        if (t.TileFrameX % 36 != 0 || t.TileFrameY % 36 != 0) continue;
                        worth = Math.Max(pot, bombs ? Bombs ? 70f : 26f : 11f);
                    }
                    else if (gems && Zip.Gem(t.TileType) is int gem and > 0) worth = Tune.Gems * (gripping ? 2.5f : 1f) + 1.5f * Pack.Count(p, i => i.type == gem);
                    else if (oreWanted && Ore.IsTile(t.TileType)) worth = Strong ? OreWorth(p, t.TileType) : p.statDefense < 6 ? 22f : 13f;
                    else continue;
                    if (dunes && Dune(x, y)) worth = t.TileType == TileID.Heart ? worth * 0.5f : TileID.Sets.BasicChest[t.TileType] ? worth * 0.35f : 0f;
                    // Inside a spider nest: only what is worth being chewed on for. A chest there can hold the one hook to be found.
                    if (Tune.Spiders > 0f && Nested(x, y)) worth = TileID.Sets.BasicChest[t.TileType] ? worth * (p.miscEquips[4].IsAir ? 0.6f : 0.3f) : t.TileType == TileID.Heart ? worth * 0.4f : 0f;
                    if (dist > worth || done.Contains(new Point(x, y)) || later.TryGetValue(new Point(x, y), out int wait) && ticks < wait) continue;
                    if (Ore.IsTile(t.TileType) && (Grid.Damp(x, y - 1) || Grid.Damp(x, y - 3) || Grid.Damp(x - 1, y) || Grid.Damp(x + 1, y))) continue;   // no ore is worth drowning for
                    if (Grid.BadLiquid(x, y - 1) || Grid.BadLiquid(x, y) || Grid.Wet(x, y - 1) && Grid.Wet(x, y - 3) && !(t.TileType == TileID.Heart && Snatch.Shallow(x, y))) continue;   // lava, or deep under water
                    // A nearby pot is worth a step, a crystal is worth a detour.
                    float score = dist - worth;
                    if (score < best) { best = score; at = new Point(x, y); }
                }
            if (best == float.MaxValue) return;
            target = at; targetTile = Main.tile[at.X, at.Y].TileType; hasTarget = true; targetTicks = 0; arrived = false; weighed = false; allowed = 60 * (Vein(targetTile) || targetTile == TileID.Pots ? 25 : 110);
            if (targetTile != TileID.Pots && !Vein(targetTile)) BotLog.Write($"spotted {Name(targetTile)} at {at}", true);
        }

        /// <summary>With time to spare, any vein on screen that could still turn into better armor is worth the walk.</summary>
        static float OreWorth(Player p, int tile)
        {
            foreach (var k in Ore.All)
                if (k.Tile == tile)
                    for (int s = 0; s < 3; s++)
                        if (Smith.Defense(k, s) > p.armor[s].defense) return 28f + 9f * k.Rank;
            return 0f;
        }

        static bool OreWanted(Player p, out int rank)
        {
            rank = 0;
            foreach (var k in Ore.All) if (Ore.Bars(p, k) >= 80) return false;
            return p.statDefense < 16;
        }

        /// <summary>Got nowhere for too long: leave this target and go the other way.</summary>
        public void GiveUp()
        {
            if (hasTarget) Drop();
            smith = null; nextSmith = ticks + 3600;
            dir = dir == 0 ? 1 : -dir;
            legs.Begin(new CaveGoal(Math.Clamp(Runner.Where(Buddy.Me).X + dir * 90, 380, Main.maxTilesX - 380), Depth));
        }

        int noWay;

        bool weighed; int allowed, skipped;
        /// <summary>Too much digging from here. It may be close by later on, so it isn't off the list for good.</summary>
        void Skip(float need)
        {
            BotLog.Write($"{Name(targetTile)} at {target} would take {need / 60:0} s, not worth it");
            for (int x = target.X - 5; x <= target.X + 5; x++) for (int y = target.Y - 5; y <= target.Y + 5; y++)
                if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == targetTile) later[new Point(x, y)] = ticks + 60 * 25;
            hasTarget = false; looked = -999; legs.Forget();
        }
        void Drop()
        {
            // The rest of a vein is no easier to get at than the bit that just failed.
            if (Vein(targetTile))
                for (int x = target.X - 5; x <= target.X + 5; x++) for (int y = target.Y - 5; y <= target.Y + 5; y++)
                    if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == targetTile) done.Add(new Point(x, y));
            // Crystals and chests are worth another go: out of breath or cut off once doesn't mean it can't be had.
            int n = tries[target] = tries.GetValueOrDefault(target) + 1;
            if (targetTile == TileID.Heart && n < 4 || TileID.Sets.BasicChest[targetTile] && n < 2) later[target] = ticks + 60 * 8;
            else done.Add(target);
            hasTarget = false; legs.Forget();
        }

        int fetching; readonly HashSet<int> left = new();
        Item Dropped(Player p)
        {
            for (int i = 0; i < Main.maxItems; i++)
            {
                Item it = Main.item[i];
                if (!it.active || it.type != ItemID.LifeCrystal) { left.Remove(i); continue; }
                if (!left.Contains(i) && Math.Abs(it.Center.X - p.Center.X) < 900f && Math.Abs(it.Center.Y - p.Center.Y) < 520f && !Grid.BadLiquid((int)(it.Center.X / 16f), (int)(it.Center.Y / 16f))) return it;
            }
            return null;
        }

        /// <summary>Ore it wants and can get at, a few steps away: that first, then everything is made in one go.</summary>
        bool MoreHere(Player p, Spot here)
        {
            if (!OreWanted(p, out _)) return false;
            for (int x = here.X - 14; x <= here.X + 15; x++) for (int y = here.Y - 12; y <= here.Y + 10; y++)
            {
                if (!Grid.InBounds(x, y) || !Main.tile[x, y].HasTile || !Ore.IsTile(Main.tile[x, y].TileType) || Strong && OreWorth(p, Main.tile[x, y].TileType) <= 0f) continue; var at = new Point(x, y);
                if (done.Contains(at) || later.TryGetValue(at, out int wait) && ticks < wait || Grid.Damp(x, y - 1) || Grid.Damp(x, y - 3) || Grid.Damp(x - 1, y) || Grid.Damp(x + 1, y) || Grid.BadLiquid(x, y - 1)) continue;
                return true;
            }
            return false;
        }
        static bool Vein(int tile) => Ore.IsTile(tile) || Zip.Gem(tile) > 0;
        void Got()
        {
            if (targetTile == TileID.Heart) { Crystals++; BotLog.Write("broke a life crystal loose", true); }
            else if (targetTile == TileID.Pots) Pots++;
            else if (Zip.Gem(targetTile) == 0) OreMined++;
            // Ore comes in veins: look again straight away.
            hasTarget = false; looked = Vein(targetTile) ? -999 : ticks - 20;
            legs.Forget();
        }

        // ---- taking ----

        void Take(Player p, Spot here, in MoveStats stats, ref Inputs io)
        {
            io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow);
            var centre = new Vector2(target.X * 16 + 8, target.Y * 16 + 8);
            if (TileID.Sets.BasicChest[targetTile])
            {
                io.Aim = centre;
                io.Interact = targetTicks % 12 == 0;
                if (++chestWait > 240) { chestWait = 0; BotLog.Write("chest won't open"); Drop(); }
                return;
            }
            if (Vein(targetTile) && Grid.DigTicks(target.X, target.Y, 35, 15) < 0) { Drop(); return; }
            if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = centre; io.Use = true; }
        }

        void EmptyChest(Player p)
        {
            Doing = "looting a chest";
            Empty(p);
            Chests++; chestWait = 0;
            done.Add(target); hasTarget = false; legs.Forget();
        }
        /// <summary>Everything out of the open chest, and on with what can be worn.</summary>
        public static void Empty(Player p)
        {
            Stash.MakeRoom(p);
            Chest c = Main.chest[p.chest];
            var got = new List<string>();
            if (c != null) foreach (Item i in c.item) if (i != null && !i.IsAir) got.Add(i.stack > 1 ? $"{i.Name} x{i.stack}" : i.Name);
            ChestUI.LootAll();
            p.chest = -1;
            Main.playerInventory = false;
            BotLog.Write("chest: " + string.Join(", ", got), true);
            Gear.PutOnArmor(p); Stash.WearAccessories(p);
        }
    }
}
