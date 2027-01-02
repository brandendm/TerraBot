using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>Next to a tree that can be chopped.</summary>
    public class TreeGoal : Goal
    {
        public readonly HashSet<Point> Skip = new();
        public static bool Trunk(int x, int y) =>
            Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Trees
            && Main.tile[x, y + 1].HasTile && Main.tile[x, y + 1].TileType != TileID.Trees && Grid.Solid(x, y + 1)
            && Main.tile[x, y - 1].HasTile && Main.tile[x, y - 1].TileType == TileID.Trees;

        public Point? Near(Spot s)
        {
            for (int k = 0; k <= 3; k++)
                for (int dy = 1; dy >= -2; dy--)
                {
                    if (Trunk(s.X - k, s.Y + dy) && !Skip.Contains(new Point(s.X - k, s.Y + dy))) return new Point(s.X - k, s.Y + dy);
                    if (Trunk(s.X + 1 + k, s.Y + dy) && !Skip.Contains(new Point(s.X + 1 + k, s.Y + dy))) return new Point(s.X + 1 + k, s.Y + dy);
                }
            return null;
        }
        public override bool Done(Spot s) => Near(s).HasValue;
        public override float Estimate(Spot s) => 0f;
        public override int Heading(Spot s) => 1;
    }

    public class StoneGoal : Goal
    {
        public static bool Is(int x, int y) => Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Stone && WorldGen.CanKillTile(x, y);
        public override bool Done(Spot s)
        {
            int n = 0;
            for (int k = 1; k <= 3; k++) for (int y = s.Y - 2; y <= s.Y + 1; y++) { if (Is(s.X - k, y)) n++; if (Is(s.X + 1 + k, y)) n++; }
            return n >= 4;
        }
        public override float Estimate(Spot s) => 0f;
        public override int Heading(Spot s) => 1;
    }

    /// <summary>
    /// Getting equipped: wood, a workbench, then the best weapon and armor the pack can make.
    /// Uses the game's own recipes and pays for everything with real materials.
    /// </summary>
    public class Gear
    {
        enum Phase { Chop, Collect, Stone, Bench, Craft, Pack, Done }
        const int WoodWanted = 125, MaxTicks = 60 * 60 * 5;

        readonly Runner legs = new();
        Phase phase = Phase.Chop;
        TreeGoal trees = new();
        Point tree, bench;
        int ticks, phaseTicks, cooldown, empty;
        public string Doing = "";
        public bool Finished => phase == Phase.Done;
        public Runner Legs => legs;

        public static bool IsWood(Item i) => i.type is ItemID.Wood or ItemID.BorealWood or ItemID.RichMahogany or ItemID.Ebonwood or ItemID.Shadewood or ItemID.PalmWood;
        public static int Wood(Player p) => Core.Pack.Count(p, IsWood);
        static bool IsBench(Item i) => i.createTile == TileID.WorkBenches;

        /// <summary>Worth stopping for? Not if there is already a bow with arrows and some armor on.</summary>
        public static bool Wanted(Player p) => Core.Pack.BowSlot(p) < 0 || p.armor[1].IsAir;

        StoneGoal rocks;
        static int Stones(Player p) => Core.Pack.Count(p, i => i.type is ItemID.StoneBlock or ItemID.EbonstoneBlock or ItemID.CrimstoneBlock);

        /// <summary>Only the arrows are missing, and the pack has what they take.</summary>
        /// <summary>Just chop until there is this much wood.</summary>
        public static Gear ForWood(int amount) => new() { wanted = amount, woodOnly = true };
        /// <summary>Wood, stone, and then arrows from it.</summary>
        public static Gear ForQuiver(int amount) => new() { wanted = amount };
        int wanted = WoodWanted; bool woodOnly;

        public static Gear ForArrows(Player p)
        {
            if (Core.Pack.Slot(p, i => i.useAmmo == AmmoID.Arrow) < 0 || Core.Pack.Count(p, i => i.ammo == AmmoID.Arrow) > 60) return null;
            // A workbench that got left behind is only ten wood. Without this it once stood in hell with hundreds of stone, and no arrows.
            if (Stones(p) < 3 || Wood(p) < (Core.Pack.Slot(p, IsBench) < 0 ? 13 : 3)) return null;
            return new Gear { phase = Phase.Bench };
        }

        static Point? StoneNear(Player p, Spot s)
        {
            for (int k = 1; k <= 3; k++)
                for (int y = s.Y - 2; y <= s.Y + 1; y++)
                    foreach (int x in new[] { s.X - k, s.X + 1 + k })
                        if (StoneGoal.Is(x, y)) return new Point(x, y);
            return null;
        }

        void Go(Phase next) { phase = next; phaseTicks = 0; BotLog.Write("gear: " + next); }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs();
            ticks++; phaseTicks++;
            if (cooldown > 0) cooldown--;
            legs.Stats = stats; legs.Synchronous = sync;
            Spot here = Runner.Where(p);
            bool ground = p.velocity.Y == 0f;

            switch (phase)
            {
                case Phase.Chop:
                    Doing = $"getting wood ({Wood(p)}/{wanted})";
                    if (Wood(p) >= wanted || ticks > MaxTicks) { Go(woodOnly ? Phase.Done : Phase.Stone); break; }
                    if (ground && trees.Near(here) is Point t)
                    {
                        int axe = Core.Pack.Slot(p, i => i.axe > 0);
                        if (axe < 0) { Go(Phase.Stone); break; }
                        if (tree != t) { tree = t; phaseTicks = 0; }
                        if (phaseTicks > 600) { trees.Skip.Add(t); break; }
                        io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow);
                        if (Core.Pack.Hold(p, axe)) { io.Aim = new Vector2(t.X * 16 + 8, t.Y * 16 + 8); io.Use = true; }
                        break;
                    }
                    if (tree != default && !TreeGoal.Trunk(tree.X, tree.Y) && ground) { Go(Phase.Collect); legs.Begin(new ColumnGoal(tree.X, 0)); break; }
                    if (legs.Want != trees || legs.Finished) legs.Begin(trees);
                    io = legs.Tick(p);
                    if (legs.Current == null && ++empty > 900) { BotLog.Write("gear: no more trees in reach"); Go(woodOnly ? Phase.Done : Phase.Stone); }
                    else if (legs.Current != null) empty = 0;
                    break;

                case Phase.Collect:
                    Doing = "picking up wood";
                    io = legs.Tick(p);
                    if (legs.Finished || phaseTicks > 240) { tree = default; Go(Phase.Chop); legs.Begin(trees); }
                    break;

                case Phase.Stone:
                    Doing = "getting stone for arrows";
                    if (Stones(p) >= 14 || phaseTicks > 60 * 75) { Go(Phase.Bench); break; }
                    if (ground && StoneNear(p, here) is Point st)
                    {
                        io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow);
                        if (Core.Pack.Hold(p, Core.Pack.BestPick(p))) { io.Aim = new Vector2(st.X * 16 + 8, st.Y * 16 + 8); io.Use = true; }
                        break;
                    }
                    if (legs.Want != rocks || legs.Finished) { rocks = new StoneGoal(); legs.Begin(rocks); }
                    io = legs.Tick(p);
                    if (legs.Current == null && ++empty > 600) Go(Phase.Bench); else if (legs.Current != null) empty = 0;
                    break;

                case Phase.Bench:
                    Doing = "setting up a workbench";
                    if (phaseTicks > 900) { Go(Phase.Done); break; }
                    // Look first: the one just put down is not in the bag any more, and making another eats the wood for the arrows.
                    if (FindBench(here) is Point b) { bench = b; Go(Phase.Craft); break; }
                    if (Core.Pack.Slot(p, IsBench) < 0 && !Make(p, r => IsBench(r.createItem))) { Go(Phase.Done); break; }
                    if (!ground) break;
                    if (BenchSpot(here) is Point at)
                    {
                        if (++benchTries > 70) { badSpots.Add(at); benchTries = 0; }
                        io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow);
                        if (Core.Pack.Hold(p, Core.Pack.Slot(p, IsBench))) { io.Aim = new Vector2(at.X * 16 + 8, at.Y * 16 + 8); io.Use = true; }
                    }
                    else
                    {
                        // No flat bit here, wander on a little.
                        if (legs.Want is not ColumnGoal || legs.Finished || phaseTicks == 1) legs.Begin(new ColumnGoal(here.X + (phaseTicks < 450 ? 6 : -12), 1));
                        io = legs.Tick(p);
                    }
                    break;

                case Phase.Craft:
                    Doing = "crafting";
                    if (cooldown > 0) break;
                    p.AdjTiles();
                    if (CraftNext(p)) { cooldown = 12; phaseTicks = 0; }
                    else if (phaseTicks > 30) Go(Phase.Pack);
                    break;

                case Phase.Pack:
                    Doing = "taking the workbench along";
                    if (FindBench(here) is Point k && phaseTicks < 300 && Core.Pack.Hold(p, Core.Pack.BestPick(p))) { io.Aim = new Vector2(k.X * 16 + 8, k.Y * 16 + 8); io.Use = true; }
                    else if (phaseTicks > 60) Go(Phase.Done);
                    break;
            }
            return io;
        }

        static Point? FindBench(Spot s)
        {
            for (int x = s.X - 3; x <= s.X + 4; x++)
                for (int y = s.Y - 2; y <= s.Y + 1; y++)
                    if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.WorkBenches) return new Point(x, y);
            return null;
        }

        int benchTries;
        readonly HashSet<Point> badSpots = new();

        Point? BenchSpot(Spot s)
        {
            foreach (int x in new[] { s.X + 2, s.X - 2, s.X, s.X + 3, s.X - 3 })
            {
                bool ok = !badSpots.Contains(new Point(x, s.Y));
                for (int k = 0; k < 2; k++)
                {
                    Tile t = Main.tile[x + k, s.Y];
                    ok &= (!t.HasTile || Main.tileCut[t.TileType]) && Grid.Solid(x + k, s.Y + 1) && Main.tile[x + k, s.Y + 1].Slope == 0 && !Main.tile[x + k, s.Y + 1].IsHalfBlock;
                }
                if (ok) return new Point(x, s.Y);
            }
            return null;
        }

        // ---- crafting ----

        public static float Shot(Player p)
        {
            float best = 0f;
            for (int i = 0; i < 50; i++) if (p.inventory[i].useAmmo == AmmoID.Arrow) best = Math.Max(best, p.inventory[i].damage);
            return best;
        }

        /// <summary>Metal on all three slots.</summary>
        /// <summary>On the way to the underworld every bar goes into armor until the target is met; tools and swords wait.</summary>
        public static bool ArmorFirst;
        public static bool Armored(Player p) => ArmorFirst ? p.statDefense >= Caver.StrongDefense : p.armor[0].defense >= 2 && p.armor[1].defense >= 3 && p.armor[2].defense >= 2;

        public static int ArrowsWanted => Main.hardMode && Tune.Fletch > 0f ? (int)Tune.Fletch : 400;

        public static bool CraftNext(Player p)
        {
            if (Core.Pack.BowSlot(p) < 0 && Core.Pack.Slot(p, i => i.useAmmo == AmmoID.Arrow) < 0 && Best(p, i => i.useAmmo == AmmoID.Arrow, i => i.damage, 0)) return true;
            if (Core.Pack.Count(p, i => i.ammo == AmmoID.Arrow) < ArrowsWanted && Best(p, i => i.ammo == AmmoID.Arrow && i.stack >= 20, i => i.damage, 0)) return true;
            if (Ore.EvilBow(p) > Shot(p) && Best(p, i => i.type is ItemID.DemonBow or ItemID.TendonBow, i => i.damage, Shot(p))) return true;
            // One solid pickaxe and one solid bow, then every bar goes into armor. Nicer tools can wait.
            bool armored = Armored(p);
            int pick = Core.Pack.BestPick(p), power = pick < 0 ? 0 : p.inventory[pick].pick;
            if ((power < 40 || armored) && Best(p, i => i.pick > 0, i => i.pick, power + 3)) return true;
            float shot = Shot(p);
            if ((shot < 8 || armored) && Best(p, i => i.useAmmo == AmmoID.Arrow, i => i.damage, shot + 1)) return true;
            // Chest first: it gives the most.
            if (Best(p, i => i.bodySlot >= 0 && i.defense > 0, i => i.defense, p.armor[1].defense)) return Wear(p, 1);
            if (Best(p, i => i.legSlot >= 0 && i.defense > 0, i => i.defense, p.armor[2].defense)) return Wear(p, 2);
            if (Best(p, i => i.headSlot >= 0 && i.defense > 0, i => i.defense, p.armor[0].defense)) return Wear(p, 0);
            float now = 0f;
            for (int i = 0; i < 50; i++) if (Sword(p.inventory[i])) now = Math.Max(now, p.inventory[i].damage);
            return Best(p, i => Sword(i) && (armored || i.type is ItemID.WoodenSword or ItemID.BorealWoodSword or ItemID.EbonwoodSword or ItemID.ShadewoodSword or ItemID.RichMahoganySword), i => i.damage, now);
        }

        static bool Sword(Item i) => !i.IsAir && i.damage > 0 && i.useStyle == ItemUseStyleID.Swing && i.pick == 0 && i.axe == 0 && i.hammer == 0 && i.useAmmo <= 0 && i.CountsAsClass(DamageClass.Melee);

        static bool Best(Player p, Predicate<Item> want, Func<Item, float> value, float mustBeat)
        {
            Recipe best = null; float top = mustBeat;
            for (int i = 0; i < Recipe.numRecipes; i++)
            {
                Recipe r = Main.recipe[i];
                if (r.createItem.IsAir || !want(r.createItem)) continue;
                float v = value(r.createItem);
                if (v > top && CanMake(p, r)) { top = v; best = r; }
            }
            return best != null && Create(p, best);
        }

        public static bool Make(Player p, Predicate<Recipe> want, bool quiet = false)
        {
            for (int i = 0; i < Recipe.numRecipes; i++)
                if (!Main.recipe[i].createItem.IsAir && want(Main.recipe[i]) && CanMake(p, Main.recipe[i])) return Create(p, Main.recipe[i], quiet);
            return false;
        }

        static bool CanMake(Player p, Recipe r)
        {
            if (r.Disabled || r.requiredItem.Count == 0) return false;
            foreach (int t in r.requiredTile) if (t >= 0 && !p.adjTile[t]) return false;
            foreach (Condition c in r.Conditions) if (!c.IsMet()) return false;
            foreach (Item need in r.requiredItem)
            {
                int have = 0;
                for (int i = 0; i < 58; i++)
                {
                    Item it = p.inventory[i];
                    if (!it.IsAir && (it.type == need.type || r.AcceptedByItemGroups(it.type, need.type))) have += it.stack;
                }
                if (have < need.stack) return false;
            }
            return true;
        }

        static bool Create(Player p, Recipe r, bool quiet = false)
        {
            Item made = r.createItem.Clone();
            r.Create();
            string name = made.Name; int made1 = made.stack;
            Item left = p.GetItem(p.whoAmI, made, GetItemSettings.InventoryUIToInventorySettings);
            if (!left.IsAir) p.QuickSpawnItem(p.GetSource_Misc("TerraBot crafting"), left, left.stack);
            if (!quiet) BotLog.Write($"crafted {name} x{made1}", true);
            PutOnArmor(p);
            return true;
        }

        static bool Wear(Player p, int slot) => true;   // picked up next tick, put on by PutOnArmor

        /// <summary>Wear anything better than what is on, whether crafted or found.</summary>
        public static void PutOnArmor(Player p)
        {
            for (int i = 0; i < 50; i++)
            {
                Item it = p.inventory[i];
                if (it.IsAir || it.defense <= 0 || it.accessory || it.vanity) continue;
                int slot = it.headSlot >= 0 ? 0 : it.bodySlot >= 0 ? 1 : it.legSlot >= 0 ? 2 : -1;
                if (slot < 0 || p.armor[slot].defense >= it.defense) continue;
                BotLog.Write("wearing " + it.Name, true);
                Utils.Swap(ref p.inventory[i], ref p.armor[slot]);
            }
        }
    }

    /// <summary>Walls itself in with blocks to heal when badly hurt.</summary>
    public class Shelter
    {
        /// <summary>Tried as the default: it finished fewer runs than pushing on through the night.</summary>
        public static bool SitOutNights = false;
        bool active, night; int ticks, noBlocks, open, best, lost; Spot spot;
        public bool Active => active;
        public string Doing => night ? "sitting out the night" : "healing in shelter";
        public void Reset() => active = false;
        /// <summary>Close up and heal right here, wherever here is.</summary>
        public void Force(Player p) { active = true; night = false; full = true; ticks = 0; open = 0; spot = Runner.Where(p); best = p.statLife; lost = 0; }
        bool full;

        public bool Tick(Player p, Fighter f, in MoveStats stats, ref Inputs io)
        {
            float hp = p.statLife / (float)p.statLifeMax2;
            if (f.Rolling && Tune.Trap > 0f) { active = false; return false; }   // half a shelter stops no boulder, and there is no jumping in it
            if (!active)
            {
                // Go early when nothing is around, late when something is.
                bool dark = SitOutNights && !Main.dayTime && Main.time < 28000 && p.position.Y / 16f < Main.worldSurface;
                if ((!dark && hp > Math.Min(f.NearestDistance > 220f ? 0.6f : 0.45f, (Tune.HealAt + Habits.Heal) / p.statLifeMax2)) && !(Tune.Steel > 0f && Main.hardMode && hp < Tune.Steel && f.NearestDistance > 220f && Toll.Near(p) > p.statLife) || p.velocity.Y != 0f || p.wet || Pack.FillerCount(p) < 9 || Main.GameUpdateCount < noBlocks) return false;
                if (f.NearestDistance < 70f) return false;         // too late to build, dodge first
                if (Tune.Open > 0f && f.Diggers > 0) return false;   // walls keep no worm out, they only keep it in
                Spot s = Runner.Where(p);
                for (int x = s.X - 1; x <= s.X + 2; x++) for (int y = s.Y - 3; y <= s.Y + 1; y++) if (Grid.Hurts(x, y)) return false;
                for (int x = s.X - 6; x <= s.X + 7; x++) for (int y = s.Y - 7; y <= s.Y + 3; y++) if (Grid.InBounds(x, y) && Grid.BadLiquid(x, y)) return false;   // lava finds its way in
                if (!Grid.Solid(s.X, s.Y + 1) && !Grid.Solid(s.X + 1, s.Y + 1)) return false;
                // On the surface at night they keep coming faster than a box goes up. Moving on is safer, unless it is desperate.
                if (!dark && !Main.dayTime && s.Y < Main.worldSurface && hp > 0.3f) return false;
                active = true; ticks = 0; open = 0; spot = s; best = p.statLife; lost = 0; full = false;
                night = dark;
                BotLog.Write(dark ? "night on the surface, walling in until morning" : $"hurt ({p.statLife} hp), walling in to heal", true);
            }
            ticks++;
            Spot here = Runner.Where(p);
            // Shoved over a tile: build here instead.
            if (p.velocity.Y == 0f && !here.Equals(spot)) { spot = here; open = 0; }
            bool closed = true;
            foreach (Point c in Walls(spot)) closed &= Grid.Solid(c.X, c.Y);
            open = closed ? 0 : open + 1;
            // Losing life in here means something gets through the walls: worms, spells, sand. Get out.
            if (p.statLife > best) best = p.statLife;
            else if (p.statLife < best - 4) { if (closed) lost += best - p.statLife; best = p.statLife; }
            bool leaky = lost > 25;
            bool broken = p.wet || leaky || Tune.Open > 0f && !night && f.Diggers > 0 || open > 60 * (int)Tune.BoxTime || Pack.FillerCount(p) == 0 && !closed;
            bool enough = night ? Main.dayTime && hp > 0.6f : hp > (full ? 0.92f : Math.Min(0.85f, Tune.HealTo / p.statLifeMax2)) || ticks > 60 * 120;
            if (enough || broken)
            {
                active = false;
                noBlocks = (int)Main.GameUpdateCount + (leaky ? 1800 : broken ? (int)Tune.BoxAgain * 60 : 600);
                BotLog.Write(leaky ? "something gets into this shelter, leaving" : broken ? "shelter failed" : $"healed to {p.statLife} hp in {ticks / 60}s");
                return false;
            }
            if (!closed && (f.NearestDistance < 65f || p.velocity.Y != 0f)) return false;   // fight it off, then carry on building
            io = new Inputs { Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(spot.X), stats.Slow) };
            foreach (Point c in Walls(spot))
            {
                if (Grid.Solid(c.X, c.Y)) continue;
                int slot = Pack.FillerSlot(p);
                if (slot < 0) break;
                if (Pack.Hold(p, slot)) { io.Aim = new Vector2(c.X * 16 + 8, c.Y * 16 + 8); io.Use = true; }
                break;
            }
            return true;
        }

        static IEnumerable<Point> Walls(Spot s)
        {
            for (int k = -1; k < 3; k++) { yield return new Point(s.X - 1, s.Y - k); }
            for (int k = -1; k < 3; k++) { yield return new Point(s.X + 2, s.Y - k); }
            yield return new Point(s.X - 1, s.Y - 3); yield return new Point(s.X, s.Y - 3);
            yield return new Point(s.X + 1, s.Y - 3); yield return new Point(s.X + 2, s.Y - 3);
            yield return new Point(s.X, s.Y + 1); yield return new Point(s.X + 1, s.Y + 1);
        }
    }
}
