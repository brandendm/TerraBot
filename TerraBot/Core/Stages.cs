using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terraria;
using Terraria.ID;
using I = Terraria.ID.ItemID;
using N = Terraria.ID.NPCID;

namespace TerraBot.Core
{
    /// <summary>
    /// The game cut into nine stages, and for each what can be had there and what it really costs: the minutes of work less the minutes it saves on the way that is left. So the slow thing that pays is cheap, and what is impossible is not there at all.
    /// The same numbers go to data/stages.csv, for a planner or a network. Savings with "measured" come from test games; the rest follows from damage, defense and what lies ahead, and is an estimate.
    /// </summary>
    public static class Stages
    {
        public enum Kind { Weapon, Armor, Ammo, Moving, Other, Tool, Potion }
        public static readonly string[] Kinds = { "Weapons", "Armor", "Ammo", "Moving", "Other gear", "Tools", "Potions" };
        public sealed class Stage
        {
            public string Name = "", Until = ""; public Worth.Step Step; public string[] Seen = Array.Empty<string>(); public int[] Foes = Array.Empty<int>(), Guide = Array.Empty<int>();
            /// <summary>Life of the bosses in front of it, the damage a second and the defense one comes with, minutes the stage takes, minutes a point of defense saves.</summary>
            public float Life, Hits, Guard, Minutes, Point;
        }
        static int[] A(params int[] l) => l;
        public static readonly Stage[] All =
        {
            new() { Name = "Day one, up top", Until = "until it goes into the caves", Step = Worth.Step.Start, Seen = A2("wall/geared", "far/geared"), Life = 0f, Hits = 8f, Guard = 0f, Minutes = 4f, Point = 0.05f, Guide = A(I.WoodHelmet, I.WoodBreastplate, I.WoodGreaves, I.WoodenBow, I.Blowpipe, I.Shuriken, I.Grenade, I.FlamingArrow) },
            new() { Name = "The caves", Until = "until it is strong enough for hell", Step = Worth.Step.Caves, Seen = A2("wall/m20", "far/m20"), Foes = A(N.KingSlime, N.EyeofCthulhu), Life = 4800f, Hits = 12f, Guard = 2f, Minutes = 22f, Point = 0.12f, Guide = A(I.FossilHelm, I.FossilShirt, I.FossilPants, I.Boomstick, I.Minishark, I.BloodRainBow, I.GoldBow, I.FrostburnArrow, I.UnholyArrow, I.HermesBoots, I.SandstorminaBottle, I.ShinyRedBalloon, I.AnkletoftheWind, I.BandofRegeneration, I.SharkToothNecklace) },
            new() { Name = "Hell and the Wall", Until = "until the Wall of Flesh is dead", Step = Worth.Step.Dungeon, Seen = A2("wall/bridge", "far/bridge"), Foes = A(N.EaterofWorldsHead, N.BrainofCthulhu, N.QueenBee, N.SkeletronHead, N.WallofFlesh), Life = 8000f, Hits = 20f, Guard = 6f, Minutes = 18f, Point = 0.18f, Guide = A(I.NecroHelmet, I.NecroBreastplate, I.NecroGreaves, I.StarCannon, I.BeesKnees, I.MoltenFury, I.HellwingBow, I.PhoenixBlaster, I.HellfireArrow, I.MeteorShot, I.LightningBoots, I.ObsidianShield) },
            new() { Name = "Fresh hardmode", Until = "until it has altars broken and a good weapon", Step = Worth.Step.Altars, Seen = A2("far/m80", "far/won"), Foes = A(N.QueenSlimeBoss), Life = 0f, Hits = 28f, Guard = 6f, Minutes = 30f, Point = 1.1f, Guide = A(I.CobaltMask, I.CobaltBreastplate, I.CobaltLeggings, I.DaedalusStormbow, I.CobaltRepeater, I.HolyArrow, I.CrystalBullet, I.RangerEmblem, I.FairyWings) },
            new() { Name = "The mechanical bosses", Until = "until all three are dead", Step = Worth.Step.Adamantite, Seen = A2("far/destroyer", "far/repeater"), Foes = A(N.TheDestroyer, N.Retinazer, N.Spazmatism, N.SkeletronPrime), Life = 151000f, Hits = 90f, Guard = 20f, Minutes = 50f, Point = 0.7f, Guide = A(I.TitaniumMask, I.TitaniumBreastplate, I.TitaniumLeggings, I.OnyxBlaster, I.DaedalusStormbow, I.AdamantiteRepeater, I.DartRifle, I.HolyArrow, I.IchorArrow, I.CrystalBullet, I.FrozenWings, I.LightningBoots, I.RangerEmblem, I.StarVeil, I.AnkhShield) },
            new() { Name = "Plantera", Until = "until Plantera is dead", Step = Worth.Step.Mechs, Foes = A(N.Plantera), Life = 30000f, Hits = 150f, Guard = 40f, Minutes = 20f, Point = 0.35f, Guide = A(I.HallowedHelmet, I.HallowedPlateMail, I.HallowedGreaves, I.Megashark, I.ChlorophyteShotbow, I.DaedalusStormbow, I.PulseBow, I.ChlorophyteBullet, I.IchorArrow, I.TerrasparkBoots, I.Jetpack, I.AvengerEmblem) },
            new() { Name = "Golem", Until = "until Golem is dead", Step = Worth.Step.Plantera, Foes = A(N.Golem), Life = 39000f, Hits = 220f, Guard = 48f, Minutes = 10f, Point = 0.25f, Guide = A(I.ShroomiteHelmet, I.ShroomiteBreastplate, I.ShroomiteLeggings, I.VenusMagnum, I.SniperRifle, I.StakeLauncher, I.VenomArrow, I.ChlorophyteBullet, I.Hoverboard, I.MasterNinjaGear) },
            new() { Name = "Cultist and pillars", Until = "until the pillars are down", Step = Worth.Step.Late, Foes = A(N.DukeFishron, N.HallowBoss, N.CultistBoss, N.LunarTowerVortex), Life = 112000f, Hits = 300f, Guard = 55f, Minutes = 15f, Point = 0.25f, Guide = A(I.ShroomiteHelmet, I.ShroomiteBreastplate, I.ShroomiteLeggings, I.Tsunami, I.Xenopopper, I.DD2BetsyBow, I.ElectrosphereLauncher, I.VenomArrow, I.ChlorophyteBullet, I.BetsyWings, I.FishronWings, I.DestroyerEmblem) },
            new() { Name = "Moon Lord", Until = "the end of the run", Step = Worth.Step.Cultist, Foes = A(N.MoonLordCore), Life = 145000f, Hits = 380f, Guard = 60f, Minutes = 10f, Point = 0.25f, Guide = A(I.ShroomiteHelmet, I.ShroomiteBreastplate, I.ShroomiteLeggings, I.Phantasm, I.VortexBeater, I.Xenopopper, I.VenomArrow, I.ChlorophyteBullet, I.BetsyWings, I.MasterNinjaGear, I.SuperHealingPotion) },
        };
        static string[] A2(params string[] l) => l;

        // ---- what the bot has there, from the test games ----
        public sealed class Typical_ { public int Games, Life, Defense, Minute; public List<(int Item, int Many)> Items = new(); }
        static readonly Dictionary<int, Typical_> has = new();
        /// <summary>Null: it hasn't been there often enough.</summary>
        public static Typical_ Bot(int stage)
        {
            if (has.TryGetValue(stage, out var t)) return t; foreach (string key in All[stage].Seen)
            {
                string line = Typical.Lines.FirstOrDefault(l => l.StartsWith(key + "|")); if (line == null) continue; var c = line.Split('|'); if (c.Length < 10) continue; t = new Typical_ { Games = int.Parse(c[1]), Life = int.Parse(c[2]) };
                void Add(int item, int many) { if (item > 0) t.Items.Add((item, many)); } foreach (string s in (c[5] + "," + c[6] + "," + c[7]).Split(',', StringSplitOptions.RemoveEmptyEntries)) { int i = int.Parse(s); Add(i, 1); if (i > 0) t.Defense += ContentSamples.ItemsByType[i].defense; }
                foreach (string s in c[9].Split(',', StringSplitOptions.RemoveEmptyEntries)) { var q = s.Split(':'); int i = int.Parse(q[0]); Item it = ContentSamples.ItemsByType[i]; if (it.damage > 0 || it.pick > 0 || it.potion || it.type is I.Dynamite or I.Bomb || it.buffType > 0) Add(i, int.Parse(q[1])); } break;
            }
            return has[stage] = t;
        }

        // ---- what a thing is good for ----
        public static Kind? Of(Item i)
        {
            if (i.pick > 0 || i.type is I.Dynamite or I.Bomb or I.StickyBomb or I.StickyDynamite or I.MagicMirror or I.IceMirror or I.CellPhone or I.Pwnhammer || i.hammer >= 80) return Kind.Tool; if (i.shoot > 0 && Main.projHook[i.shoot] || i.wingSlot > 0 || moving.ContainsKey(i.type)) return Kind.Moving; if (i.ammo > 0 && i.damage > 0) return Kind.Ammo; if (i.damage > 0 && !i.accessory && i.axe == 0 && i.useStyle != ItemUseStyleID.None) return Kind.Weapon;
            if ((i.headSlot >= 0 || i.bodySlot >= 0 || i.legSlot >= 0) && i.defense > 0 && !i.accessory) return Kind.Armor; if (i.accessory && !i.vanity) return Kind.Other; if (i.healLife > 0 && i.potion || potions.ContainsKey(i.type)) return Kind.Potion; return null;
        }
        /// <summary>Minutes saved in an hour of the run by getting about better. Only the hook is measured (81 to 177 seconds in a game of 45 minutes).</summary>
        static readonly Dictionary<int, float> moving = new()
        {
            [I.HermesBoots] = 5f, [I.FlurryBoots] = 5f, [I.SailfishBoots] = 5f, [I.SandBoots] = 5f, [I.RocketBoots] = 4f, [I.SpectreBoots] = 7f, [I.LightningBoots] = 7.5f, [I.FrostsparkBoots] = 8f, [I.TerrasparkBoots] = 9f, [I.CloudinaBottle] = 2f, [I.BlizzardinaBottle] = 2.4f, [I.SandstorminaBottle] = 3f, [I.CloudinaBalloon] = 2.6f, [I.BundleofBalloons] = 4f, [I.ShinyRedBalloon] = 1f, [I.LuckyHorseshoe] = 1f, [I.ObsidianHorseshoe] = 1.2f, [I.BlueHorseshoeBalloon] = 3f, [I.FlyingCarpet] = 3f, [I.AnkletoftheWind] = 1.2f, [I.Aglet] = 0.6f, [I.MasterNinjaGear] = 4f, [I.Tabi] = 2f, [I.LavaCharm] = 2.5f, [I.LavaWaders] = 3f, [I.WaterWalkingBoots] = 0.8f, [I.Flipper] = 1f, [I.DivingGear] = 1.4f, [I.Magiluminescence] = 3f, [I.ClimbingClaws] = 0.8f, [I.ShoeSpikes] = 0.8f, [I.TigerClimbingGear] = 1.6f, [I.FrogLeg] = 1.2f, [I.FeralClaws] = 0.1f, [I.SlimySaddle] = 1.5f
        };
        /// <summary>Minutes saved in an hour with the buff on all the time.</summary>
        static readonly Dictionary<int, float> potions = new() { [I.SwiftnessPotion] = 2.5f, [I.IronskinPotion] = 1.5f, [I.RegenerationPotion] = 1f, [I.ArcheryPotion] = 2f, [I.EndurancePotion] = 2f, [I.LifeforcePotion] = 1.5f, [I.WrathPotion] = 1.5f, [I.RagePotion] = 1.5f, [I.MiningPotion] = 2.5f, [I.SpelunkerPotion] = 4f, [I.ObsidianSkinPotion] = 2f, [I.GravitationPotion] = 3f, [I.FeatherfallPotion] = 0.8f, [I.NightOwlPotion] = 0.2f, [I.ShinePotion] = 0.3f, [I.HunterPotion] = 0.4f, [I.GillsPotion] = 0.8f, [I.TeleportationPotion] = 0.3f, [I.RecallPotion] = 1f, [I.PotionOfReturn] = 1.2f };
        static readonly Dictionary<int, float> other = new() { [I.BandofRegeneration] = 1f, [I.ObsidianShield] = 1.5f, [I.CobaltShield] = 1f, [I.AnkhShield] = 3f, [I.RangerEmblem] = 4f, [I.AvengerEmblem] = 4f, [I.DestroyerEmblem] = 5f, [I.CrossNecklace] = 3f, [I.StarVeil] = 3.5f, [I.CharmofMyths] = 2f, [I.PhilosophersStone] = 1f, [I.MagicQuiver] = 3.5f, [I.MoltenQuiver] = 4f, [I.StalkersQuiver] = 4f, [I.SharkToothNecklace] = 1f, [I.StingerNecklace] = 1.4f, [I.SniperScope] = 3f, [I.ReconScope] = 4f, [I.HoneyComb] = 0.6f, [I.PanicNecklace] = 0.6f, [I.FrozenTurtleShell] = 2f, [I.FrozenShield] = 3f, [I.PaladinsShield] = 1.5f, [I.AncientChisel] = 2.5f, [I.PortableStool] = 0.2f, [I.Toolbelt] = 0.4f, [I.EoCShield] = 3f };
        /// <summary>Several shots at once: the numbers of the item itself don't show it.</summary>
        static readonly Dictionary<int, float> many = new() { [I.DaedalusStormbow] = 3f, [I.Tsunami] = 5f, [I.Phantasm] = 5f, [I.ChlorophyteShotbow] = 2.5f, [I.Boomstick] = 3.5f, [I.Shotgun] = 3.5f, [I.OnyxBlaster] = 3.5f, [I.TacticalShotgun] = 5f, [I.QuadBarrelShotgun] = 4f, [I.Xenopopper] = 4f, [I.HellwingBow] = 1.4f, [I.BeesKnees] = 2f, [I.MiniNukeI] = 1.5f, [I.VortexBeater] = 1.3f, [I.BloodRainBow] = 2.5f, [I.DD2BetsyBow] = 4f, [I.FairyQueenRangedItem] = 4f, [I.StarCannon] = 1.4f, [I.StakeLauncher] = 1.3f };

        /// <summary>Hits a second against one boss, with the arrows or bullets of that stage. Seven of ten land.</summary>
        static float Force(Item i, Stage s) { float shot = i.useAmmo > 0 ? s.Step >= Worth.Step.Altars ? 12f : s.Step >= Worth.Step.Dungeon ? 9f : 6f : 0f; return (i.damage + shot) * many.GetValueOrDefault(i.type, 1f) * 60f / Math.Max(6, Math.Max(i.useTime, i.useAnimation > 0 && !i.autoReuse && i.useAmmo == 0 ? i.useAnimation : i.useTime) + i.reuseDelay) * 0.7f; }

        /// <summary>Minutes it saves from this stage to the end of the next one: by then there is something better.</summary>
        public static (float Minutes, string Why) Saves(Item i, int stage)
        {
            Stage s = All[stage]; Stage next = stage + 1 < All.Length ? All[stage + 1] : null; float hours = (s.Minutes + (next?.Minutes ?? 0f)) / 60f, rest = All.Skip(stage).Sum(q => q.Minutes) / 60f;
            switch (Of(i))
            {
                case Kind.Weapon:
                    {
                        float f = Force(i, s), now = s.Hits; if (f <= now) return (0f, "no better than what one has there"); float life = s.Life + (next != null ? next.Life * 0.35f : 0f); if (i.consumable && i.maxStack > 1) life *= 0.4f;
                        // Three tries at a boss, and a third of the way is spent on ordinary enemies.
                        float gain = life / now * (1f - now / f) * 3f / 60f + s.Minutes * 0.2f * (1f - now / f); return (gain, $"about {f:0} damage a second, where {now:0} is usual");
                    }
                case Kind.Ammo: { float g = (i.damage - 6f) / Math.Max(12f, s.Hits / 3f); if (g <= 0f) return (0f, "no better than wooden arrows"); return (Math.Min(12f, (s.Life / s.Hits * 3f / 60f + s.Minutes * 0.1f) * Math.Min(1f, g)), "more damage with every shot"); }
                case Kind.Armor: { float over = i.defense - s.Guard / 3f; return over <= 0f ? (0f, "no better than what one has there") : (over * s.Point, $"{over:0} more defense than usual there: fewer deaths"); }
                case Kind.Moving:
                    if (i.shoot > 0 && Main.projHook[i.shoot]) return (3f * rest * (Zip.Reach(i) > 480f ? 1.4f : 1f), "measured: a hook saves one and a half to three minutes in a game of 45"); if (i.wingSlot > 0) return (stage >= 3 && stage <= 4 ? 30f : 6f * rest + 5f, stage <= 4 ? "measured: with wings the network beat the Twins 11 times of 12, without them never" : "getting out of the way of every boss"); return (moving.GetValueOrDefault(i.type) * rest, "gets about faster for the rest of the run");
                case Kind.Other: { float v = other.GetValueOrDefault(i.type); if (v == 0f && i.defense > 0) v = i.defense * 0.3f; return (v * (stage < 2 ? 0.5f : 1f) * rest, v > 0f ? "helps for the rest of the run" : "of no use to a bow"); }
                case Kind.Potion: { if (potions.TryGetValue(i.type, out float v)) return (v / 60f * 6f * (stage >= 3 ? 1.6f : 1f), "one drink, while it lasts"); float better = i.healLife - (stage < 3 ? 50f : stage < 7 ? 100f : 150f); return (better <= 0f && stage > 2 ? 0f : 0.25f + i.healLife / 300f, "a death less now and then"); }
                case Kind.Tool:
                    if (i.type is I.Dynamite or I.StickyDynamite) return (stage <= 3 ? 0.8f : 0.2f, "digs a hole that takes a pickaxe a minute"); if (i.type is I.Bomb or I.StickyBomb) return (stage <= 3 ? 0.35f : 0.1f, "digs faster than a pickaxe"); if (i.type is I.MagicMirror or I.IceMirror or I.CellPhone) return (6f * rest, "home at once, every time"); if (i.type == I.Pwnhammer || i.hammer >= 80) return (stage == 3 ? 25f : 0f, "nothing in hardmode goes on without breaking altars");
                    int has = stage < 1 ? 35 : stage < 3 ? 45 : stage == 3 ? 55 : stage == 4 ? 110 : stage == 5 ? 180 : 200; if (i.pick <= has) return (0f, "no better than what one has there"); float open = stage == 3 && i.pick >= 100 ? 25f : stage == 4 && i.pick >= 150 ? 15f : stage == 5 && i.pick >= 200 ? 12f : stage == 6 && i.pick >= 210 ? 30f : 0f; return ((i.pick - has) * 0.06f * Math.Min(1f, 20f / Math.Max(1, i.useTime)) + open, open > 0f ? "opens the next ore" : "digs faster");
            }
            return (0f, "");
        }
        /// <summary>Minutes of work there; of arrows and bullets, for four hundred.</summary>
        static float Work(int item, int stage) { float w = Worth.At(item, All[stage].Step); return w < Worth.Impossible && ContentSamples.ItemsByType[item].ammo > 0 && ContentSamples.ItemsByType[item].maxStack > 1 ? w * 400f : w; }
        /// <summary>What it really costs there, in minutes: work less savings. Below zero it pays. Worth.Impossible if it can't be had.</summary>
        public static float Net(int item, int stage) { float w = Work(item, stage); if (w >= Worth.Impossible) return w; return w - Saves(ContentSamples.ItemsByType[item], stage).Minutes; }

        public sealed class Offer { public int Item; public Kind Kind; public float Work, Saves, Net; public bool Shoots; }
        static readonly Dictionary<int, List<Offer>> lists = new();
        /// <summary>Everything possible there that is of any use, the best bargain first.</summary>
        public static List<Offer> Offers(int stage)
        {
            if (lists.TryGetValue(stage, out var l)) return l; l = new(); for (int i = 1; i < I.Count; i++) { Item it = ContentSamples.ItemsByType[i]; if (I.Sets.Deprecated[i] || Of(it) is not Kind k) continue; float w = Work(i, stage); if (w >= Worth.Impossible) continue; float s = Saves(it, stage).Minutes; if (s < 0.05f) continue; l.Add(new Offer { Item = i, Kind = k, Work = w, Saves = s, Net = w - s, Shoots = k == Kind.Weapon ? it.useAmmo == AmmoID.Arrow || it.useAmmo == AmmoID.Bullet : k != Kind.Ammo || it.ammo == AmmoID.Arrow || it.ammo == AmmoID.Bullet }); }
            return lists[stage] = l.OrderBy(o => o.Net).ToList();
        }
        public static List<string> Say(int item, int stage)
        {
            float w = Work(item, stage); if (w >= Worth.Impossible) return new() { "Impossible at this stage" }; var (s, why) = Saves(ContentSamples.ItemsByType[item], stage); float n = w - s;
            var l = new List<string> { n < 0f ? $"Pays for itself: {Min(-n)} won" : $"Costs {Min(n)} more than it saves", $"{Min(w)} of work{(Of(ContentSamples.ItemsByType[item]) == Kind.Ammo ? " for 400" : "")}, saves about {Min(s)}" }; if (why != "") l.Add(char.ToUpper(why[0]) + why[1..]); if (Worth.Of(item) is { How: not "" } p) l.Add(p.How); return l;
        }
        static string Min(float m) => m < 1f ? $"{m * 60f:0} s" : m < 90f ? $"{m:0.#} min" : $"{m / 60f:0.0} h";
        public static string Table() { var l = new List<string> { "stage,stage_name,id,name,kind,ranged,work,saves,net" }; for (int s = 0; s < All.Length; s++) foreach (var o in Offers(s)) l.Add(string.Create(CultureInfo.InvariantCulture, $"{s},{All[s].Name.Replace(",", "")},{o.Item},{I.Search.GetName(o.Item)},{o.Kind},{(o.Shoots ? 1 : 0)},{o.Work:0.00},{o.Saves:0.00},{o.Net:0.00}")); return string.Join("\n", l) + "\n"; }
        public static void Forget() { lists.Clear(); has.Clear(); }
    }
}
