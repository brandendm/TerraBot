using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>Making use of what it finds: accessories on, potions drunk when needed, junk out of the way.</summary>
    public static class Stash
    {
        /// <summary>Accessories that help and don't change how the body moves in ways the planner can't predict.</summary>
        static int Worth(int type) => type switch
        {
            ItemID.HermesBoots or ItemID.FlurryBoots or ItemID.SailfishBoots or ItemID.SandBoots => 100,
            ItemID.RangerEmblem when Tune.Badge > 0f => 92,
            ItemID.BandofRegeneration => 90,
            // A second jump. The planner never counts on it for getting up, only for landing softly.
            ItemID.FlyingCarpet when Tune.Hurry > 0f => 95,
            ItemID.SandstorminaBottle when Tune.Hurry > 0f => 72,
            ItemID.BlizzardinaBottle when Tune.Hurry > 0f => 71,
            ItemID.CloudinaBottle when Tune.Hurry > 0f => 70,
            ItemID.LuckyHorseshoe => 80,
            ItemID.CobaltShield => 85,
            ItemID.Shackle => 40,
            ItemID.Aglet => 45,
            ItemID.AnkletoftheWind => 60,
            ItemID.FeralClaws => 30,
            ItemID.SharkToothNecklace => 75,
            ItemID.MagmaStone => 35,
            ItemID.ObsidianSkull => 38,
            _ => 0
        };

        static bool Bottle(int t) => t is ItemID.CloudinaBottle or ItemID.BlizzardinaBottle or ItemID.SandstorminaBottle;
        static bool Boots(int t) => Worth(t) == 100;

        public static void WearAccessories(Player p)
        {
            for (int i = 0; i < 50; i++)
            {
                Item it = p.inventory[i];
                if (it.IsAir || !it.accessory || Worth(it.type) == 0) continue;
                int put = -1, low = Worth(it.type); bool dupe = false;
                for (int s = 3; s < 8; s++)
                {
                    Item on = p.armor[s];
                    if (!on.IsAir && (on.type == it.type || Boots(on.type) && Boots(it.type))) dupe = true;
                    // A bottle keeps the carpet from opening until its jump is used up: one or the other.
                    if (Bottle(it.type) && on.type == ItemID.FlyingCarpet) dupe = true;
                    int v = on.IsAir ? -1 : it.type == ItemID.FlyingCarpet && Bottle(on.type) ? -2 : Worth(on.type);
                    if (v < low) { low = v; put = s; }
                }
                if (dupe || put < 0) continue;
                BotLog.Write("wearing " + it.Name, true);
                Utils.Swap(ref p.inventory[i], ref p.armor[put]);
            }
        }

        static uint nextBuff;

        /// <summary>Another jump left in the air, from a bottle.</summary>
        public static bool Spring(Player p) => p.GetJumpState(ExtraJump.CloudInABottle).Available || p.GetJumpState(ExtraJump.BlizzardInABottle).Available || p.GetJumpState(ExtraJump.SandstormInABottle).Available;
        /// <summary>How deep it may drop: with something to land on softly there is no need to go down in steps.</summary>
        public static int SafeFall(Player p) => Tune.Hurry <= 0f ? 22 : p.noFallDmg ? 100 : p.carpet ? 80 : Bottled(p) ? 80 : 22;
        static bool Bottled(Player p) => p.GetJumpState(ExtraJump.CloudInABottle).Enabled || p.GetJumpState(ExtraJump.BlizzardInABottle).Enabled || p.GetJumpState(ExtraJump.SandstormInABottle).Enabled;

        /// <summary>Whatever makes it faster at what it is doing, the moment it does it.</summary>
        public static void Hurry(Player p, BotPlayer bot)
        {
            if (Tune.Hurry <= 0f || p.dead || Main.GameUpdateCount % 30 != 0) return;
            Zip.Wear(p);
            bool digs = p.itemAnimation > 0 && p.HeldItem.pick > 0, builds = bot.Job is Village || bot.Bridge is { Finished: false };
            if (Math.Abs(p.velocity.X) > 2f) Sip(p, BuffID.Swiftness);
            if (digs) Sip(p, BuffID.Mining);
            if (builds) Sip(p, BuffID.Builder);
        }

        public static void Quaff(Player p) { if (p.QuickHeal_GetItemToUse() != null) p.QuickHeal(); }
        public static void Drink(Player p, Fighter f)
        {
            if ((p.statLife < p.statLifeMax2 * (Fighter.Meek(p) ? 0.55f : Tune.Drink) || Tune.Mortal > 0f && p.statLife < p.statLifeMax2 * 0.75f && f.Mortal(p)) && p.potionDelay == 0 && p.QuickHeal_GetItemToUse() != null)
            {
                int was = p.statLife;
                p.QuickHeal();
                BotLog.Write($"drank a potion, {was} -> {p.statLife} hp", true);
            }
            // Buffs are for when a fight is going badly, not for every slime.
            if (f.NearestDistance < 250f && p.statLife < p.statLifeMax2 * Tune.Sips && Main.GameUpdateCount > nextBuff)
            {
                foreach (int b in Fighting) Sip(p, b);
                nextBuff = Main.GameUpdateCount + 300;
            }
            if (p.breath < p.breathMax * 0.6f && Grid.HeadUnder(Runner.Where(p).X, Runner.Where(p).Y)) Sip(p, BuffID.Gills);
        }

        // Left alone on purpose: Gravitation and Featherfall change how it falls, Calming and Invisibility keep monsters away.
        static readonly int[] Fighting = { BuffID.Ironskin, BuffID.Regeneration, BuffID.Endurance, BuffID.Lifeforce, BuffID.Archery, BuffID.Thorns, BuffID.Rage, BuffID.Wrath };

        /// <summary>Everything that helps in a big fight.</summary>
        public static void Toast(Player p) { foreach (int b in Fighting) Sip(p, b); Sip(p, BuffID.Swiftness); Sip(p, BuffID.ObsidianSkin); }

        /// <summary>One potion for that buff, if there is one in the bag and it isn't active yet.</summary>
        public static bool Sip(Player p, int buff)
        {
            if (p.HasBuff(buff) || p.CCed) return false;
            for (int i = 0; i < 50; i++)
            {
                Item it = p.inventory[i];
                if (it.IsAir || it.buffType != buff || !it.consumable || i == p.selectedItem && p.itemAnimation > 0) continue;
                BotLog.Write($"drank {it.Name}", true);
                p.AddBuff(buff, it.buffTime);
                if (--it.stack <= 0) it.TurnToAir();
                return true;
            }
            return false;
        }

        /// <summary>An Encumbering Stone blocks every pickup while it is switched on. No use for it in either state: into the trash.</summary>
        public static void DropStones(Player p)
        {
            for (int i = 0; i < 50; i++)
            {
                Item it = p.inventory[i];
                if (it.type != ItemID.EncumberingStone && it.type != ItemID.UncumberingStone || p.itemAnimation > 0 && i == p.selectedItem) continue;
                BotLog.Write($"trashed the {it.Name}, it stops me picking things up", true);
                p.trashItem = it.Clone();
                it.TurnToAir();
            }
        }

        /// <summary>Room for something that matters: the cheapest thing in the bag that has no job goes in the trash.</summary>
        public static void TossOne(Player p)
        {
            if (FreeSlots(p) > 0) return;
            int worst = -1; long low = long.MaxValue;
            for (int i = 10; i < 50; i++)
                if (Market.Spare(p, p.inventory[i], i) || !Quest.Keep.Contains(p.inventory[i].type) && !p.inventory[i].favorited && p.inventory[i].createTile >= 0 && !Pack.IsFiller(p.inventory[i]) && p.inventory[i].type != ItemID.Torch && p.inventory[i].type != ItemID.GuideVoodooDoll && p.inventory[i].createTile != TileID.Anvils && !(Main.hardMode && p.inventory[i].createTile is TileID.Furnaces or TileID.MythrilAnvil or TileID.WorkBenches or TileID.Containers) && p.inventory[i].type is not (ItemID.WaterBucket or ItemID.Hellstone or ItemID.HellstoneBar or ItemID.Obsidian))
                { long v = (long)p.inventory[i].value * p.inventory[i].stack; if (v < low) { low = v; worst = i; } }
            if (worst < 0) for (int i = 49; i >= 10; i--) if (Pack.IsFiller(p.inventory[i]) && Pack.FillerCount(p) > 400) { worst = i; break; }
            if (worst < 0) { BotLog.Write("bag full and nothing to spare", true); return; }
            BotLog.Write($"bag full, trashed {p.inventory[worst].Name} x{p.inventory[worst].stack} to make room", true);
            p.trashItem = p.inventory[worst].Clone(); p.inventory[worst].TurnToAir();
        }

        /// <summary>
        /// A full bag picks nothing up, and then every job that collects something goes on forever. Stacks are put together first, then
        /// junk goes, then the cheapest loot. Nothing marked as a favorite and nothing worth real money: that may be somebody's own.
        /// </summary>
        static uint nextFull;
        public static bool NeedRoom(Player p)
        {
            if (FreeSlots(p) > 1) return true;
            for (int i = 0; i < 50; i++) for (int j = i + 1; j < 50; j++)
            {
                Item a = p.inventory[i], b = p.inventory[j];
                if (a.IsAir || b.IsAir || a.type != b.type || a.favorited || b.favorited || a.stack >= a.maxStack || a.prefix != b.prefix || j == p.selectedItem || !Terraria.ModLoader.ItemLoader.CanStack(a, b)) continue;
                int move = Math.Min(b.stack, a.maxStack - a.stack);
                a.stack += move; b.stack -= move; if (b.stack <= 0) b.TurnToAir();
            }
            if (FreeSlots(p) <= 1) MakeRoom(p);
            while (FreeSlots(p) <= 1)
            {
                int worst = -1; long low = 25000;   // sells for half a gold
                for (int i = 10; i < 50; i++)
                {
                    Item it = p.inventory[i];
                    if (i == p.selectedItem || Ore.IsOreOrBar(it.type) || !Market.Spare(p, it, i)) continue;
                    long v = (long)it.value * it.stack; if (v < low) { low = v; worst = i; }
                }
                if (worst < 0) break;
                BotLog.Write($"bag full, trashed {p.inventory[worst].Name} x{p.inventory[worst].stack}", true);
                p.trashItem = p.inventory[worst].Clone(); p.inventory[worst].TurnToAir();
            }
            if (FreeSlots(p) > 0) return true;
            // On a run it has to go on: the cheapest thing without a job goes, whatever it is worth.
            if (p.GetModPlayer<BotPlayer>().FullRun) { TossOne(p); if (FreeSlots(p) > 0) return true; }
            if (Main.GameUpdateCount > nextFull) { nextFull = Main.GameUpdateCount + 60 * 120; BotLog.Write("bag full of things worth keeping: put some in a chest", true); }
            return false;
        }

        public static int FreeSlots(Player p)
        {
            int n = 0;
            for (int i = 10; i < 50; i++) if (p.inventory[i].IsAir) n++;
            return n;
        }

        /// <summary>Bombs and dynamite. Carrying any brings the Demolitionist to town.</summary>
        public static bool Explosive(Item i) => !i.IsAir && ItemID.Sets.ItemsThatCountAsBombsForDemolitionistToSpawn[i.type];

        static bool Keep(Item i) => Quest.Keep.Contains(i.type) || Explosive(i) || Carpenter.Wants(i) ||
            i.damage > 0 || i.defense > 0 || i.accessory || i.healLife > 0 || i.buffType > 0 || i.ammo > 0 || i.potion
            || Buddy.Me.GetModPlayer<BotPlayer>().Job is Village && (i.createWall > 0 || i.createTile is TileID.Platforms or TileID.Chairs)   // it only just made those
            || i.type is ItemID.LifeCrystal or ItemID.Torch or ItemID.Gel or ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion
                or ItemID.StoneBlock or ItemID.Wood or ItemID.BorealWood or ItemID.RichMahogany or ItemID.Ebonwood or ItemID.Shadewood or ItemID.PalmWood or ItemID.Lens or ItemID.FallenStar or ItemID.Rope
            || i.type is ItemID.SuspiciousLookingEye or ItemID.GuideVoodooDoll or ItemID.CopperCoin or ItemID.SilverCoin or ItemID.GoldCoin
            || i.type is ItemID.Hellstone or ItemID.HellstoneBar or ItemID.Obsidian or ItemID.WaterBucket or ItemID.EmptyBucket or ItemID.Pwnhammer or ItemID.MythrilAnvil or ItemID.OrichalcumAnvil or ItemID.SoulofNight or ItemID.SoulofLight or ItemID.RottenChunk or ItemID.Vertebrae or ItemID.MechanicalWorm or ItemID.Chest
            || Ore.IsOreOrBar(i.type) || i.createTile is TileID.WorkBenches or TileID.Furnaces or TileID.Anvils;

        /// <summary>How many building blocks are worth carrying. The bridge through hell needs far more than a cave trip.</summary>
        public static int BlocksKept = 150;

        /// <summary>Throw away the least useful stacks when the bag is nearly full. Keeps one good stack of building blocks.</summary>
        public static void MakeRoom(Player p)
        {
            if (FreeSlots(p) >= 6) return;
            int filler = 0;
            for (int i = 0; i < 50; i++) if (Pack.IsFiller(p.inventory[i])) filler += p.inventory[i].stack;
            for (int i = 49; i >= 10 && FreeSlots(p) < 9; i--)
            {
                Item it = p.inventory[i];
                if (it.IsAir || it.favorited || i == p.selectedItem) continue;
                if (Pack.IsFiller(it) && it.type != ItemID.StoneBlock)
                {
                    // Boss runways are built out of dirt, so always keep a good stack of that.
                    if (filler - it.stack < BlocksKept || it.type == ItemID.DirtBlock && Pack.Count(p, k => k.type == ItemID.DirtBlock) - it.stack < 250) continue;
                    filler -= it.stack;
                }
                else if (Keep(it)) continue;
                BotLog.Write($"trashed {it.Name} x{it.stack}");
                p.trashItem = it.Clone();
                it.TurnToAir();
            }
        }
    }

    /// <summary>The ores worth smithing before the first boss.</summary>
    public static class Ore
    {
        public readonly record struct Kind(int Tile, int Item, int Bar, int PerBar, int Pick, int Rank);
        public static readonly Kind[] All =
        {
            new(TileID.Iron, ItemID.IronOre, ItemID.IronBar, 3, 0, 1),
            new(TileID.Lead, ItemID.LeadOre, ItemID.LeadBar, 3, 0, 1),
            new(TileID.Silver, ItemID.SilverOre, ItemID.SilverBar, 4, 0, 2),
            new(TileID.Tungsten, ItemID.TungstenOre, ItemID.TungstenBar, 4, 0, 2),
            new(TileID.Gold, ItemID.GoldOre, ItemID.GoldBar, 4, 0, 3),
            new(TileID.Platinum, ItemID.PlatinumOre, ItemID.PlatinumBar, 4, 0, 3),
        };

        /// <summary>What broken altars bring.</summary>
        public static readonly Kind[] Hard =
        {
            new(TileID.Cobalt, ItemID.CobaltOre, ItemID.CobaltBar, 3, 100, 5),
            new(TileID.Palladium, ItemID.PalladiumOre, ItemID.PalladiumBar, 3, 100, 5),
            new(TileID.Mythril, ItemID.MythrilOre, ItemID.MythrilBar, 4, 110, 6),
            new(TileID.Orichalcum, ItemID.OrichalcumOre, ItemID.OrichalcumBar, 4, 110, 6),
        };

        /// <summary>What the Eye drops. Good for a bow; its armor needs parts of the next boss.</summary>
        public static readonly Kind[] Evil =
        {
            new(TileID.Demonite, ItemID.DemoniteOre, ItemID.DemoniteBar, 3, 55, 4),
            new(TileID.Crimtane, ItemID.CrimtaneOre, ItemID.CrimtaneBar, 3, 55, 4),
        };
        /// <summary>Damage of the bow those bars would make, or 0 if there are not enough.</summary>
        public static int EvilBow(Player p)
        {
            if (Bars(p, Evil[0]) >= 8) return new Item(ItemID.DemonBow).damage;
            return Bars(p, Evil[1]) >= 8 ? new Item(ItemID.TendonBow).damage : 0;
        }

        public static bool IsTile(int type) { foreach (var k in All) if (k.Tile == type) return true; return false; }
        public static bool IsOreOrBar(int item) { foreach (var k in All) if (k.Item == item || k.Bar == item) return true; foreach (var k in Evil) if (k.Item == item || k.Bar == item) return true; foreach (var k in Hard) if (k.Item == item || k.Bar == item) return true; return false; }

        /// <summary>Bars it has, counting ore as the bars it would become.</summary>
        public static int Bars(Player p, in Kind k)
        {
            int ore = k.Item, bar = k.Bar;
            return Pack.Count(p, i => i.type == bar) + Pack.Count(p, i => i.type == ore) / k.PerBar;
        }
    }
}
