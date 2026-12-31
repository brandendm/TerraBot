using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// What an item costs, in minutes: how far into a run one is before it can be had (the boss or the pickaxe it takes), and the work on top. Worked out from the game's own recipes, drops and shops, with the same seconds the planner uses.
    /// The Wall is measured in test games. The steps after it are estimates until the bot does them regularly.
    /// </summary>
    public static class Worth
    {
        public enum Step { Start, Caves, Evil, Hell, Dungeon, Wall, Altars, Mythril, Adamantite, Mech, Mechs, Plantera, Golem, Late, Cultist, Moon }
        /// <summary>Minutes into a run. Measured: caves, hell and Wall. The rest is a guess.</summary>
        static readonly float[] when = { 0, 4, 25, 26, 40, 43, 60, 68, 76, 95, 120, 140, 150, 155, 165, 185 };
        static readonly string[] name = { "from the start", "after the first caves", "needs a dark altar's boss", "needs hell", "needs Skeletron beaten", "needs the Wall of Flesh beaten", "needs a broken altar", "needs a cobalt pickaxe", "needs a mythril pickaxe", "needs a mechanical boss beaten", "needs all three mechanical bosses beaten", "needs Plantera beaten", "needs Golem beaten", "needs a late boss beaten", "needs the Lunatic Cultist beaten", "needs Moon Lord beaten" };
        public sealed class Price { public Step Step; public HashSet<Step> Needs = new(); public float Base, Money; public float Seconds => Base + Money / Purse(Step); public string How = ""; public Recipe Recipe; public float Minutes => when[(int)Step] + Seconds / 60f; public bool Guess => Step > Step.Wall; }
        static Dictionary<int, Price> all; const float Income = 35f, HardIncome = 250f, Kill = 300f;

        /// <summary>Copper a second: a hardmode enemy pays seven times what an early one does.</summary>
        static float Purse(Step s) => s >= Step.Wall ? HardIncome : Income;
        public static string Name(Step s) => name[(int)s];
        /// <summary>Null: no way known, such as things only found in chests.</summary>
        public static Price Of(int item) { all ??= Work(); return all.GetValueOrDefault(item); }
        public static string Short(Price p) => p == null ? "?" : p.Minutes < 100 ? $"{Math.Max(1, p.Minutes):0}m" : $"{p.Minutes / 60f:0.0}h";
        public static string Clock(float minutes) => minutes < 90 ? $"{Math.Max(1f, minutes):0} min" : $"{minutes / 60f:0.0} hours";
        public static List<string> Say(int item)
        {
            var p = Of(item); if (p == null) return new() { "Cost: no way known to the bot yet, so it counts as impossible." }; var l = new List<string> { $"Cost: about {Clock(p.Minutes)} into a run{(p.Guess ? " (estimate)" : "")}", $"{char.ToUpper(name[(int)p.Step][0])}{name[(int)p.Step][1..]}, then {Clock(p.Seconds / 60f)} of work" }; if (p.How != "") l.Add(p.How); return l;
        }
        /// <summary>A whole outfit: ready when the last piece can be had, and all the work together.</summary>
        public static (float Ready, float Work, int Unknown) Sum(IEnumerable<int> items) { float r = 0f, w = 0f; int u = 0; foreach (int i in items) { var p = Of(i); if (p == null) { u++; continue; } r = Math.Max(r, when[(int)p.Step]); w += p.Seconds / 60f; } return (r + w, w, u); }

        // ---- by stage ----
        /// <summary>What is impossible costs this many minutes: nobody who counts costs, a planner or a network, will ever go for it.</summary>
        public const float Impossible = 1e6f;
        /// <summary>Has this world come that far? Hell and the caves are open from the start.</summary>
        public static bool Reached(Step s) => s switch
        {
            Step.Start or Step.Caves or Step.Hell => true, Step.Evil => NPC.downedBoss2 || Main.hardMode, Step.Dungeon => NPC.downedBoss3, Step.Wall => Main.hardMode, Step.Altars => Main.hardMode && WorldGen.altarCount > 0, Step.Mythril => Main.hardMode && WorldGen.altarCount > 1, Step.Adamantite => Main.hardMode && WorldGen.altarCount > 2,
            Step.Mech => NPC.downedMechBossAny, Step.Mechs => NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3, Step.Plantera => NPC.downedPlantBoss, Step.Golem => NPC.downedGolemBoss, Step.Late => NPC.downedFishron || NPC.downedEmpressOfLight, Step.Cultist => NPC.downedAncientCultist, _ => NPC.downedMoonlord
        };
        /// <summary>Minutes of work from where this world stands; Impossible if a boss or a pickaxe is still missing, or no way is known.</summary>
        public static float Now(int item) => Of(item) is Price p && p.Needs.All(Reached) ? (p.Base + p.Money / Purse(Main.hardMode ? Step.Wall : Step.Start)) / 60f : Impossible;
        /// <summary>The same for a run that has done everything up to that step and nothing after: for practice, where there is no world.</summary>
        public static float At(int item, Step stage) => Of(item) is Price p && p.Step <= stage ? (p.Base + p.Money / Purse(stage)) / 60f : Impossible;
        public static string Table() { var l = new List<string> { "id,name,step,step_name,minutes_into_run,minutes_of_work,damage,use_time,defense,value" }; for (int i = 1; i < ItemID.Count; i++) if (Of(i) is Price p) { Item t = ContentSamples.ItemsByType[i]; l.Add(FormattableString.Invariant($"{i},{ItemID.Search.GetName(i)},{(int)p.Step},{p.Step},{p.Minutes:0.0},{p.Seconds / 60f:0.00},{t.damage},{t.useTime},{t.defense},{t.value}")); } return string.Join("\n", l) + "\n"; }

        static Step Boss(int type) => type switch
        {
            NPCID.KingSlime or NPCID.EyeofCthulhu => Step.Caves, NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail or NPCID.BrainofCthulhu or NPCID.QueenBee or NPCID.Deerclops => Step.Evil, NPCID.SkeletronHead => Step.Dungeon, NPCID.WallofFlesh or NPCID.WallofFleshEye => Step.Wall,
            NPCID.QueenSlimeBoss => Step.Altars, NPCID.TheDestroyer or NPCID.Retinazer or NPCID.Spazmatism or NPCID.SkeletronPrime => Step.Mech, NPCID.Plantera => Step.Plantera, NPCID.Golem or NPCID.GolemHead => Step.Golem, NPCID.DukeFishron or NPCID.HallowBoss => Step.Late, NPCID.CultistBoss => Step.Cultist, NPCID.LunarTowerNebula or NPCID.LunarTowerSolar or NPCID.LunarTowerStardust or NPCID.LunarTowerVortex => Step.Cultist, NPCID.MoonLordCore or NPCID.MoonLordHead => Step.Moon,
            NPCID.DD2Betsy or NPCID.Pumpking or NPCID.IceQueen or NPCID.SantaNK1 or NPCID.Everscream or NPCID.MourningWood => Step.Plantera, NPCID.MartianSaucerCore or NPCID.MartianSaucer => Step.Golem, _ => Step.Start
        };
        static readonly HashSet<int> crypt = new() { NPCID.Paladin, NPCID.Necromancer, NPCID.NecromancerArmored, NPCID.RaggedCaster, NPCID.RaggedCasterOpenCoat, NPCID.DiabolistRed, NPCID.DiabolistWhite, NPCID.SkeletonSniper, NPCID.TacticalSkeleton, NPCID.SkeletonCommando, NPCID.BoneLee, NPCID.DungeonSpirit, NPCID.GiantCursedSkull };
        /// <summary>An ordinary enemy: by where it lives and how strong it is.</summary>
        static Step Mob(NPC n) => crypt.Contains(n.type) || n.type is NPCID.Mothron or NPCID.DeadlySphere or NPCID.DrManFly or NPCID.Nailhead or NPCID.Psycho ? Step.Plantera : n.type is NPCID.Reaper or NPCID.Vampire or NPCID.VampireBat ? Step.Mech : n.type is NPCID.Lihzahrd or NPCID.LihzahrdCrawler or NPCID.FlyingSnake ? Step.Plantera : n.type is NPCID.AngryBones or NPCID.DarkCaster or NPCID.CursedSkull or NPCID.DungeonSlime ? Step.Dungeon : n.type is NPCID.FireImp or NPCID.Demon or NPCID.VoodooDemon or NPCID.Hellbat or NPCID.LavaSlime or NPCID.BoneSerpentHead ? Step.Hell : n.lifeMax >= 230 || n.damage >= 50 || n.defense >= 26 ? Step.Wall : Step.Caves;

        static Step Shop(IEnumerable<Condition> l)
        {
            Step s = Step.Start; void At(Step t) { if (t > s) s = t; } foreach (var c in l)
                if (c == Condition.Hardmode) At(Step.Wall); else if (c == Condition.DownedMechBossAny || c == Condition.DownedTwins || c == Condition.DownedDestroyer || c == Condition.DownedSkeletronPrime) At(Step.Mech); else if (c == Condition.DownedMechBossAll) At(Step.Mechs); else if (c == Condition.DownedPlantera || c == Condition.DownedMourningWood || c == Condition.DownedPumpking || c == Condition.DownedEverscream || c == Condition.DownedSantaNK1 || c == Condition.DownedIceQueen) At(Step.Plantera); else if (c == Condition.DownedGolem || c == Condition.DownedMartians) At(Step.Golem);
                else if (c == Condition.DownedCultist) At(Step.Cultist); else if (c == Condition.DownedMoonLord) At(Step.Moon); else if (c == Condition.DownedSkeletron) At(Step.Dungeon); else if (c == Condition.DownedEowOrBoc || c == Condition.DownedQueenBee) At(Step.Evil); else if (c == Condition.DownedPirates || c == Condition.DownedQueenSlime) At(Step.Altars); else if (c == Condition.DownedEmpressOfLight || c == Condition.DownedDukeFishron) At(Step.Late); else if (c == Condition.DownedGoblinArmy || c == Condition.DownedEyeOfCthulhu || c == Condition.DownedKingSlime) At(Step.Caves);
            return s;
        }
        static Step Seller(int npc) => npc switch { NPCID.Steampunker => Step.Mech, NPCID.Cyborg => Step.Plantera, NPCID.Wizard or NPCID.Truffle or NPCID.Pirate => Step.Wall, NPCID.Clothier or NPCID.Mechanic => Step.Dungeon, NPCID.WitchDoctor => Step.Evil, NPCID.DD2Bartender => Step.Evil, NPCID.PartyGirl or NPCID.Princess => Step.Caves, _ => Step.Caves };
        static Step Ore(Way w) => w.Pick >= 210 ? Step.Plantera : w.Pick >= 200 ? Step.Mechs : w.Pick >= 150 ? Step.Adamantite : w.Pick >= 110 ? Step.Mythril : w.Pick >= 100 ? Step.Altars : w.At.L == Layer.Hell ? Step.Hell : w.Pick >= 55 ? Step.Evil : w.At.L == Layer.Cavern ? Step.Caves : Step.Start;

        static Dictionary<int, Price> Work()
        {
            var d = new Dictionary<int, Price>(); Book.Refresh();
            bool Offer(int item, Step s, float sec, string how, Recipe r = null, HashSet<Step> needs = null, float money = 0f) { if (item <= 0 || !(sec < 1e7f)) return false; var n = new Price { Step = s, Base = Math.Max(ContentSamples.ItemsByType[item].maxStack > 1 ? 0.02f : 1f, sec), Money = money, How = how, Recipe = r, Needs = needs ?? new() { s } }; float many = ContentSamples.ItemsByType[item].maxStack > 1 ? 10f : 1f; float Dear(Price q) => when[(int)q.Step] + many * q.Seconds / 60f;   // of ore or arrows one never needs just one
                if (d.TryGetValue(item, out var o) && Dear(o) <= Dear(n) + 0.02f) return false; d[item] = n; return true; }
            // Dug.
            foreach (var l in Book.Ways.Values) foreach (var w in l) if (w.How == How.Mine) Offer(w.Item, Ore(w), w.Each, "Dug up"); else if (w.How == How.Hunt && w.Prey == null) Offer(w.Item, Step.Wall, w.Each, "From enemies deep down");
            // Dropped: twice as long as on paper for ordinary enemies, five minutes a try for a boss with what it takes to call it.
            for (int t = 1; t < NPCID.Count; t++)
            {
                NPC n = ContentSamples.NpcsByNetId[t]; if (n.friendly || n.townNPC || n.CountsAsACritter) continue; bool boss = Own.Boss(t) || Boss(t) != Step.Start; var list = new List<DropRateInfo>(); foreach (var rule in Main.ItemDropsDB.GetRulesForNPCID(t, false)) rule.ReportDroprates(list, new DropRateInfoChainFeed(1f));
                Step s = boss ? Boss(t) == Step.Start ? Step.Wall : Boss(t) : Mob(n); foreach (var i in list) { if (i.dropRate <= 0f || i.conditions != null && i.conditions.Any(c => c is Conditions.IsExpert or Conditions.IsMasterMode)) continue; float each = Math.Max(1f, i.dropRate * (i.stackMin + i.stackMax) / 2f), rate = Math.Min(1f, i.dropRate); float sec = boss ? Kill / rate / Math.Max(1f, (i.stackMin + i.stackMax) / 2f) : 22f * (n.rarity > 0 || n.type is NPCID.Mimic or NPCID.BigMimicCorruption or NPCID.BigMimicCrimson or NPCID.BigMimicHallow or NPCID.BigMimicJungle ? 12f : 1f) / rate / Math.Max(1f, (i.stackMin + i.stackMax) / 2f); Offer(i.itemId, s, sec, $"Dropped by {Lang.GetNPCNameValue(t)}, {(rate >= 0.995f ? "always" : rate >= 0.1f ? $"{100f * rate:0}% of the time" : $"1 in {1f / rate:0}")}"); }
            }
            // Boss bags hold the same as the bosses drop in classic. Sold.
            foreach (var shop in NPCShopDatabase.AllShops) foreach (var e in shop.ActiveEntries) { var it = e.Item; if (it.IsAir || it.shopSpecialCurrency >= 0) continue; Step s = Shop(e.Conditions); if (Seller(shop.NpcType) > s) s = Seller(shop.NpcType); int cost = it.shopCustomPrice ?? it.value; Offer(it.type, s, it.maxStack > 1 ? 0.05f : 40f, $"Sold by the {Lang.GetNPCNameValue(shop.NpcType)} for {Coins(cost)}", money: cost); }
            // Souls out of the three mechanical bosses, fragments out of the pillars.
            foreach (int soul in new[] { ItemID.SoulofMight, ItemID.SoulofSight, ItemID.SoulofFright }) Offer(soul, Step.Mech, 10f, "From its mechanical boss"); foreach (int f in new[] { ItemID.FragmentNebula, ItemID.FragmentSolar, ItemID.FragmentStardust, ItemID.FragmentVortex }) Offer(f, Step.Cultist, 12f, "From its pillar");
            Offer(ItemID.FallenStar, Step.Start, 25f, "Falls at night"); Offer(ItemID.Gel, Step.Start, 6f, "From slimes"); Offer(ItemID.BottledWater, Step.Start, 5f, ""); foreach (var (h, sec) in new[] { (ItemID.Daybloom, 20f), (ItemID.Blinkroot, 25f), (ItemID.Moonglow, 40f), (ItemID.Waterleaf, 50f), (ItemID.Fireblossom, 60f), (ItemID.Deathweed, 40f), (ItemID.Shiverthorn, 40f) }) Offer(h, Step.Caves, sec, "Picked");
            foreach (int g in new[] { ItemID.Amethyst, ItemID.Topaz, ItemID.Sapphire, ItemID.Emerald, ItemID.Ruby, ItemID.Diamond }) Offer(g, Step.Caves, g is ItemID.Amethyst or ItemID.Topaz ? 12f : 25f, "Dug up"); Offer(ItemID.LifeCrystal, Step.Caves, 120f, "Found in the caves"); Offer(ItemID.JungleSpores, Step.Caves, 15f, "Picked in the jungle"); Offer(ItemID.LifeFruit, Step.Mech, 240f, "Found in the jungle"); Offer(ItemID.Feather, Step.Caves, 40f, "From harpies");
            // Lies about in the world, by biome. Not in any list of the game.
            foreach (var (i, st, sec) in new[] { (ItemID.Ebonwood, Step.Start, 3f), (ItemID.Shadewood, Step.Start, 3f), (ItemID.RichMahogany, Step.Start, 3f), (ItemID.BorealWood, Step.Start, 2f), (ItemID.PalmWood, Step.Start, 3f), (ItemID.AshWood, Step.Hell, 3f), (ItemID.Pearlwood, Step.Wall, 3f), (ItemID.Cactus, Step.Start, 3f), (ItemID.Pumpkin, Step.Caves, 30f), (ItemID.Mushroom, Step.Start, 15f), (ItemID.GlowingMushroom, Step.Caves, 4f), (ItemID.VileMushroom, Step.Start, 12f), (ItemID.ViciousMushroom, Step.Start, 12f), (ItemID.CrystalShard, Step.Wall, 12f), (ItemID.IceBlock, Step.Start, 1f), (ItemID.SnowBlock, Step.Start, 0.5f), (ItemID.EbonstoneBlock, Step.Evil, 1f), (ItemID.CrimstoneBlock, Step.Evil, 1f), (ItemID.PearlstoneBlock, Step.Wall, 1f), (ItemID.Hay, Step.Start, 2f), (ItemID.Coral, Step.Start, 15f), (ItemID.Seashell, Step.Start, 25f), (ItemID.Starfish, Step.Start, 25f), (ItemID.Amber, Step.Caves, 40f), (ItemID.FossilOre, Step.Caves, 15f), (ItemID.Hive, Step.Caves, 3f), (ItemID.HoneyBlock, Step.Caves, 4f), (ItemID.BottledHoney, Step.Caves, 10f), (ItemID.Meteorite, Step.Evil, 5f), (ItemID.Marble, Step.Caves, 1f), (ItemID.Granite, Step.Caves, 1f), (ItemID.Acorn, Step.Start, 3f), (ItemID.Bone, Step.Caves, 12f), (ItemID.StrangePlant1, Step.Caves, 200f), (ItemID.LunarOre, Step.Moon, 5f), (ItemID.LihzahrdPowerCell, Step.Plantera, 120f) }) Offer(i, st, sec, "Lies about in the world");
            foreach (int f in new[] { ItemID.Bass, ItemID.Trout, ItemID.Salmon, ItemID.Tuna, ItemID.RedSnapper, ItemID.AtlanticCod, ItemID.Shrimp, ItemID.NeonTetra, ItemID.ArmoredCavefish, ItemID.Damselfish, ItemID.CrimsonTigerfish, ItemID.FrostMinnow, ItemID.PrincessFish, ItemID.GoldenCarp, ItemID.SpecularFish, ItemID.Prismite, ItemID.VariegatedLardfish, ItemID.FlarefinKoi, ItemID.DoubleCod, ItemID.Honeyfin, ItemID.Obsidifish, ItemID.ChaosFish, ItemID.Ebonkoi, ItemID.Hemopiranha, ItemID.Stinkfish }) Offer(f, f is ItemID.PrincessFish or ItemID.Prismite or ItemID.ChaosFish ? Step.Wall : Step.Caves, 150f, "Fished");
            foreach (int i in new[] { ItemID.Musket, ItemID.TheUndertaker, ItemID.BallOHurt, ItemID.TheRottedFork, ItemID.Vilethorn, ItemID.CrimsonRod, ItemID.BandofStarpower, ItemID.PanicNecklace, ItemID.ShadowOrb, ItemID.CrimsonHeart }) Offer(i, Step.Caves, 900f, "Out of a shadow orb or crimson heart, with luck"); Offer(ItemID.EnchantedSword, Step.Caves, 3000f, "In a sword shrine, with luck"); Offer(ItemID.Trident, Step.Start, 1500f, "In ocean chests, with luck"); Offer(ItemID.BreathingReed, Step.Start, 1500f, "In ocean chests, with luck");
            // Found in chests: minutes of looking.
            foreach (var (i, min) in new[] { (ItemID.HermesBoots, 10f), (ItemID.CloudinaBottle, 14f), (ItemID.BandofRegeneration, 12f), (ItemID.MagicMirror, 10f), (ItemID.ShoeSpikes, 14f), (ItemID.FlareGun, 14f), (ItemID.Extractinator, 20f), (ItemID.Mace, 14f), (ItemID.LuckyHorseshoe, 30f), (ItemID.ShinyRedBalloon, 30f), (ItemID.Starfury, 30f), (ItemID.AnkletoftheWind, 25f), (ItemID.FeralClaws, 25f), (ItemID.Boomstick, 25f), (ItemID.StaffofRegrowth, 30f), (ItemID.IceSkates, 25f), (ItemID.BlizzardinaBottle, 25f), (ItemID.IceBoomerang, 25f), (ItemID.IceBow, 25f), (ItemID.WaterWalkingBoots, 60f), (ItemID.SandstorminaBottle, 35f), (ItemID.FlyingCarpet, 35f), (ItemID.PharaohsMask, 35f), (ItemID.Flipper, 35f), (ItemID.DivingHelmet, 60f), (ItemID.LavaCharm, 60f), (ItemID.SunStone, 40f), (ItemID.WandofSparking, 6f), (ItemID.Spear, 6f), (ItemID.Aglet, 8f), (ItemID.ClimbingClaws, 8f), (ItemID.PortableStool, 8f), (ItemID.Blowpipe, 8f) }) Offer(i, Step.Start, min * 60f, "Found in chests, with luck");
            foreach (int i in new[] { ItemID.Handgun, ItemID.Muramasa, ItemID.CobaltShield, ItemID.AquaScepter, ItemID.BlueMoon, ItemID.MagicMissile, ItemID.Valor, ItemID.BoneWelder }) Offer(i, Step.Dungeon, 900f, "Found in dungeon chests, with luck"); foreach (int i in new[] { ItemID.DarkLance, ItemID.Flamelash, ItemID.FlowerofFire, ItemID.Sunfury, ItemID.HellwingBow, ItemID.TreasureMagnet }) Offer(i, Step.Hell, 600f, "Found in shadow chests, with luck"); foreach (int i in new[] { ItemID.PiranhaGun, ItemID.ScourgeoftheCorruptor, ItemID.VampireKnives, ItemID.RainbowGun, ItemID.StaffoftheFrostHydra, ItemID.StormTigerStaff }) Offer(i, Step.Plantera, 600f, "In a dungeon chest, with its key"); Offer(ItemID.MusketBall, Step.Start, 1f, "Sold by the Merchant's friend, the Arms Dealer");

            // Made: as dear as what goes in. Again until nothing gets cheaper.
            var recipes = new List<Recipe>(); for (int i = 0; i < Recipe.numRecipes; i++) { Recipe r = Main.recipe[i]; if (!r.Disabled && !r.createItem.IsAir && r.requiredItem.Count > 0) recipes.Add(r); }
            for (int round = 0; round < 14; round++)
            {
                bool any = false; foreach (var r in recipes)
                {
                    Step s = Step.Start; float sec = r.createItem.maxStack > 1 ? 0.3f : 2f, money = 0f; bool ok = true; var all_ = new HashSet<Step>(); foreach (var need in r.requiredItem) { Price b = null; foreach (int a in Book.Alike(r, need.type)) if (d.TryGetValue(a, out var q) && (b == null || q.Minutes < b.Minutes)) b = q; if (b == null) { ok = false; break; } if (b.Step > s) s = b.Step; all_.UnionWith(b.Needs); sec += b.Base * need.stack; money += b.Money * need.stack; } if (!ok) continue;
                    foreach (int t in r.requiredTile) { Step u = t switch { TileID.MythrilAnvil => Step.Mythril, TileID.AdamantiteForge => Step.Adamantite, TileID.LunarCraftingStation => Step.Cultist, TileID.Hellforge => Step.Hell, TileID.CrystalBall => Step.Wall, TileID.Autohammer => Step.Plantera, _ => Step.Start }; if (u > s) s = u; all_.Add(u); }
                    any |= Offer(r.createItem.type, s, sec / r.createItem.stack, "Made from " + string.Join(", ", r.requiredItem.Take(5).Select(q => $"{(q.stack > 1 ? q.stack + " " : "")}{Lang.GetItemNameValue(q.type)}")), r, all_, money / r.createItem.stack);
                }
                if (!any) break;
            }
            return d;
        }
        static string Coins(int c) => c >= 1000000 ? $"{c / 1000000f:0.#} platinum" : c >= 10000 ? $"{c / 10000f:0.#} gold" : c >= 100 ? $"{c / 100f:0.#} silver" : $"{c} copper";
        public static void Forget() => all = null;
    }

    /// <summary>In the menu the price stands with everything else about an item.</summary>
    public class PriceTag : GlobalItem
    {
        public override void ModifyTooltips(Item item, List<TooltipLine> lines) { if (!UI.Picker.Open && !UI.Ladder.Open) return; int k = 0; foreach (string s in UI.Ladder.Open ? Stages.Say(item.type, UI.Ladder.At) : Worth.Say(item.type)) lines.Add(new TooltipLine(Mod, "TerraBotCost" + k++, s) { OverrideColor = k == 1 ? Microsoft.Xna.Framework.Color.Gold : Microsoft.Xna.Framework.Color.Silver }); }
    }
}
