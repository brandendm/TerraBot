using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    public enum Biome { Any, Evil, Jungle, Snow, Desert, Hallow, Ocean, Dungeon }
    public enum Layer { Surface, Under, Cavern, Hell }
    public readonly record struct Place(Biome B, Layer L);
    public enum How { Mine, Hunt, Altar, Sticks }

    /// <summary>One way to get an item out of the world.</summary>
    public class Way
    {
        public How How; public int Item; public int[] Tiles = Array.Empty<int>(); public int Pick, Altars; public bool Hard;
        public Place At; public HashSet<int> Prey;   // null: anything that dies there
        /// <summary>Rough seconds for one, once there.</summary>
        public float Each;
        /// <summary>Rows below the top of its layer where most of it lies.</summary>
        public int Deep;
        /// <summary>1 only in the corruption, 2 only in the crimson.</summary>
        public int Side;
        /// <summary>Bombs and dynamite break it too.</summary>
        public bool Blast;
    }

    /// <summary>
    /// What the game itself says about where things come from: recipes, drops, where monsters live (from the bestiary), and what has to be dug. The only facts written down here
    /// are where the ores lie and which pickaxe they take.
    /// </summary>
    public static class Book
    {
        public static readonly Dictionary<int, List<Way>> Ways = new();
        public static readonly Dictionary<int, List<Recipe>> Recipes = new();
        public static readonly List<int> Picks = new();
        static readonly Dictionary<int, List<int>> makers = new();   // station tile -> items that put it down
        public static float[] Cost = Array.Empty<float>();
        static string key = ""; static bool read;
        public const float Never = 1e8f;
        /// <summary>Seconds for one kill, all in all.</summary>
        const float Kill = 9f;

        /// <summary>Only one of the two is in a world, or they are as good as each other.</summary>
        static readonly int[][] Twins = { new[] { (int)TileID.Iron, TileID.Lead }, new[] { (int)TileID.Copper, TileID.Tin }, new[] { (int)TileID.Silver, TileID.Tungsten }, new[] { (int)TileID.Gold, TileID.Platinum }, new[] { (int)TileID.Cobalt, TileID.Palladium }, new[] { (int)TileID.Mythril, TileID.Orichalcum }, new[] { (int)TileID.Adamantite, TileID.Titanium }, new[] { (int)TileID.Demonite, TileID.Crimtane } };
        public static int[] Twin(int tile) { foreach (var t in Twins) if (t.Contains(tile)) return t; return new[] { tile }; }

        static void Add(Way w) { if (!Ways.TryGetValue(w.Item, out var l)) Ways[w.Item] = l = new(); l.Add(w); }
        static void Dig(int tile, int item, int pick, Biome b, Layer l, float each, int deep = 40, int altars = 0) => Add(new Way { How = How.Mine, Item = item, Tiles = Twin(tile), Pick = pick, At = new(b, l), Each = each, Deep = deep, Altars = altars, Hard = altars > 0 });

        static void Read()
        {
            if (read) return; read = true;
            Dig(TileID.Stone, ItemID.StoneBlock, 0, Biome.Any, Layer.Under, 0.5f, 10); Dig(TileID.Dirt, ItemID.DirtBlock, 0, Biome.Any, Layer.Surface, 0.4f); Dig(TileID.ClayBlock, ItemID.ClayBlock, 0, Biome.Any, Layer.Under, 2f, 5);
            Dig(TileID.Mud, ItemID.MudBlock, 0, Biome.Jungle, Layer.Under, 0.5f); Dig(TileID.Sand, ItemID.SandBlock, 0, Biome.Desert, Layer.Surface, 0.5f); Dig(TileID.Cobweb, ItemID.Cobweb, 0, Biome.Any, Layer.Cavern, 1.5f);
            foreach (var (t, i) in new[] { (TileID.Copper, ItemID.CopperOre), (TileID.Tin, ItemID.TinOre), (TileID.Iron, ItemID.IronOre), (TileID.Lead, ItemID.LeadOre) }) Dig(t, i, 0, Biome.Any, Layer.Under, 4f);
            foreach (var (t, i) in new[] { (TileID.Silver, ItemID.SilverOre), (TileID.Tungsten, ItemID.TungstenOre), (TileID.Gold, ItemID.GoldOre), (TileID.Platinum, ItemID.PlatinumOre) }) Dig(t, i, 0, Biome.Any, Layer.Cavern, 5f);
            Dig(TileID.Demonite, ItemID.DemoniteOre, 55, Biome.Any, Layer.Cavern, 30f); Dig(TileID.Crimtane, ItemID.CrimtaneOre, 55, Biome.Any, Layer.Cavern, 30f);
            Dig(TileID.Ash, ItemID.AshBlock, 0, Biome.Any, Layer.Hell, 0.5f, 10);
            // Hellstone gives in to dynamite once the Wall is dead. Obsidian lies about in the lower caves, 150 to 500 pieces a world, a dozen or more in one place.
            Dig(TileID.Hellstone, ItemID.Hellstone, 65, Biome.Any, Layer.Hell, 3f); Dig(TileID.Obsidian, ItemID.Obsidian, 55, Biome.Any, Layer.Cavern, 12f, 200); Dig(TileID.Hellforge, ItemID.Hellforge, 65, Biome.Any, Layer.Hell, 120f);
            Ways[ItemID.Obsidian][0].Blast = true;
            Dig(TileID.Cobalt, ItemID.CobaltOre, 100, Biome.Any, Layer.Cavern, 6f, 60, 1); Dig(TileID.Palladium, ItemID.PalladiumOre, 100, Biome.Any, Layer.Cavern, 6f, 60, 1);
            Dig(TileID.Mythril, ItemID.MythrilOre, 110, Biome.Any, Layer.Cavern, 7f, 140, 2); Dig(TileID.Orichalcum, ItemID.OrichalcumOre, 110, Biome.Any, Layer.Cavern, 7f, 140, 2);
            Dig(TileID.Adamantite, ItemID.AdamantiteOre, 150, Biome.Any, Layer.Cavern, 9f, 220, 3); Dig(TileID.Titanium, ItemID.TitaniumOre, 150, Biome.Any, Layer.Cavern, 9f, 220, 3);
            Dig(TileID.Chlorophyte, ItemID.ChlorophyteOre, 200, Biome.Jungle, Layer.Cavern, 9f, 80);
            foreach (int wood in new[] { (int)ItemID.Wood }) Add(new Way { How = How.Mine, Item = wood, Tiles = new[] { (int)TileID.Trees }, At = new(Biome.Any, Layer.Surface), Each = 1f });
            // Not in any list of one monster: in hardmode everything that dies deep down there may leave a soul.
            Add(new Way { How = How.Hunt, Item = ItemID.SoulofNight, At = new(Biome.Evil, Layer.Cavern), Each = Kill / 0.2f, Hard = true });
            Add(new Way { How = How.Hunt, Item = ItemID.SoulofLight, At = new(Biome.Hallow, Layer.Cavern), Each = Kill / 0.2f, Hard = true });
            Drops();

            foreach (var l in Ways.Values) foreach (var w in l) if (Prices.Known.TryGetValue($"{w.How} {w.Item} {w.At.B} {w.At.L}", out float real)) w.Each = real; else if (w.How == How.Hunt) w.Each *= 2.5f;   // hunts took that much longer than they look on paper

            for (int i = 0; i < Recipe.numRecipes; i++)
            {
                Recipe r = Main.recipe[i]; if (r.Disabled || r.createItem.IsAir || r.Conditions.Count > 0 || r.requiredItem.Count == 0) continue;
                if (!Recipes.TryGetValue(r.createItem.type, out var l)) Recipes[r.createItem.type] = l = new(); l.Add(r);
            }
            for (int i = 1; i < ItemLoader.ItemCount; i++)
            {
                Item it = ContentSamples.ItemsByType[i]; if (it.createTile >= 0) { if (!makers.TryGetValue(it.createTile, out var l)) makers[it.createTile] = l = new(); l.Add(i); }
                if (it.pick > 0 && !it.channel) Picks.Add(i);
            }
        }

        static void Drops()
        {
            if (Main.BestiaryDB == null || Main.ItemDropsDB == null) return;
            var lives = new Dictionary<Place, int>(); var sum = new Dictionary<(int, Place), (float rate, HashSet<int> who)>();
            for (int n = 1; n < NPCID.Count; n++)
            {
                NPC s = ContentSamples.NpcsByNetId[n]; if (s.boss || s.friendly || s.townNPC || s.damage <= 0 || s.dontTakeDamage || s.lifeMax >= 1500) continue;
                var at = Homes(n); if (at.Count == 0) continue; foreach (var h in at) lives[h] = lives.GetValueOrDefault(h) + 1;
                var list = new List<DropRateInfo>(); foreach (var rule in Main.ItemDropsDB.GetRulesForNPCID(n, false)) rule.ReportDroprates(list, new DropRateInfoChainFeed(1f));
                foreach (var d in list)
                {
                    if (d.dropRate < 0.01f || d.conditions != null && d.conditions.Any(c => !c.CanShowItemDropInUI())) continue;
                    foreach (var h in at) { var k = (d.itemId, h); if (!sum.TryGetValue(k, out var v)) v = (0f, new()); v.rate += d.dropRate * (d.stackMin + d.stackMax) / 2f; v.who.Add(n); sum[k] = v; }
                }
            }
            foreach (var ((item, at), (rate, who)) in sum) Add(new Way { Side = at.B != Biome.Evil ? 0 : who.All(z => Evils(z) == 1) ? 1 : who.All(z => Evils(z) == 2) ? 2 : 0, How = How.Hunt, Item = item, At = at, Prey = who, Each = Kill * Math.Max(1f, lives[at] / rate * 0.5f) });
        }

        static int Evils(int type) { int s = 0; foreach (var i in Main.BestiaryDB.FindEntryByNPCID(type).Info) if (i is SpawnConditionBestiaryInfoElement e) { string k = e.GetDisplayNameKey(); if (k.Contains("Corrupt")) s |= 1; if (k.Contains("Crimson")) s |= 2; } return s; }

        /// <summary>Where the bestiary says it lives. Nothing for guests of an event.</summary>
        static List<Place> Homes(int type)
        {
            var l = new List<Place>(); var e = Main.BestiaryDB.FindEntryByNPCID(type); if (e?.Info == null) return l;
            foreach (var i in e.Info) if (i is SpawnConditionBestiaryInfoElement s)
            {
                string k = s.GetDisplayNameKey(); if (k.StartsWith("Bestiary_Events") || k.StartsWith("Bestiary_Invasions")) return new();
                Place? p = k[(k.IndexOf('.') + 1)..] switch
                {
                    "TheCorruption" or "Crimson" => new Place(Biome.Evil, Layer.Surface), "UndergroundCorruption" or "UndergroundCrimson" => new Place(Biome.Evil, Layer.Cavern),
                    "Surface" => new Place(Biome.Any, Layer.Surface), "Underground" => new Place(Biome.Any, Layer.Under), "Caverns" => new Place(Biome.Any, Layer.Cavern), "TheUnderworld" => new Place(Biome.Any, Layer.Hell),
                    "Jungle" => new Place(Biome.Jungle, Layer.Surface), "UndergroundJungle" => new Place(Biome.Jungle, Layer.Cavern), "Snow" => new Place(Biome.Snow, Layer.Surface), "UndergroundSnow" => new Place(Biome.Snow, Layer.Cavern),
                    "Desert" => new Place(Biome.Desert, Layer.Surface), "UndergroundDesert" => new Place(Biome.Desert, Layer.Cavern), "TheHallow" => new Place(Biome.Hallow, Layer.Surface), "UndergroundHallow" => new Place(Biome.Hallow, Layer.Cavern),
                    "Ocean" => new Place(Biome.Ocean, Layer.Surface), "TheDungeon" => new Place(Biome.Dungeon, Layer.Cavern), _ => null
                };
                if (p is { } q && !l.Contains(q)) l.Add(q);
            }
            return l;
        }

        /// <summary>Tiles that do the work of this station.</summary>
        public static int[] Same(int tile) => tile switch { TileID.Anvils => new[] { (int)TileID.Anvils, TileID.MythrilAnvil }, TileID.Furnaces => new[] { (int)TileID.Furnaces, TileID.Hellforge, TileID.AdamantiteForge }, TileID.Hellforge => new[] { (int)TileID.Hellforge, TileID.AdamantiteForge }, _ => new[] { tile } };
        public static List<int> Makers(int tile) => makers.TryGetValue(tile, out var l) ? l : new();

        /// <summary>What may stand for this ingredient, itself first.</summary>
        public static IEnumerable<int> Alike(Recipe r, int type)
        {
            yield return type; foreach (int g in r.acceptedGroups) if (RecipeGroup.recipeGroups.TryGetValue(g, out var rg) && rg.ContainsItem(type)) foreach (int v in rg.ValidItems) if (v != type) yield return v;
        }

        /// <summary>Which of the two evils this world has, once it has been there: 1 corruption, 2 crimson.</summary>
        public static int Side => world == Main.worldID ? side : 0; static int side, world;
        public static void Saw(Player p) { if (Side == 0 && p.ZoneCorrupt != p.ZoneCrimson) { side = p.ZoneCorrupt ? 1 : 2; world = Main.worldID; } }
        public static bool Blasts(Way w) => w.Blast || w.Item == ItemID.Hellstone && Main.hardMode;
        public static bool Open(Way w) => (!w.Hard || Main.hardMode) && (w.Side == 0 || Side == 0 || w.Side == Side);
        /// <summary>Seconds for one of each item from an empty bag, as the world stands. Worked out again when the world changes.</summary>
        public static void Refresh()
        {
            Read(); string k = $"{Main.hardMode} {Side}"; if (k == key) return; key = k;
            var c = new float[ItemLoader.ItemCount]; Array.Fill(c, Never);
            foreach (var (i, l) in Ways) foreach (var w in l) if (Open(w)) c[i] = Math.Min(c[i], w.Each);
            // Stones in the way of a stone: again until nothing gets cheaper.
            for (int round = 0; round < 12; round++)
            {
                bool any = false;
                foreach (var (i, l) in Recipes) foreach (var r in l)
                {
                    float t = 1f; foreach (var need in r.requiredItem) { float b = Never; foreach (int a in Alike(r, need.type)) b = Math.Min(b, c[a]); t += b * need.stack; if (t >= Never) break; }
                    foreach (int s in r.requiredTile) if (s >= 0) { float b = Never; foreach (int e in Same(s)) foreach (int m in Makers(e)) b = Math.Min(b, c[m]); t += b >= Never ? Never : b * 0.1f; }
                    t /= r.createItem.stack; if (t < c[i] - 0.01f && t < Never) { c[i] = t; any = true; }
                }
                if (!any) break;
            }
            Cost = c;
        }
    }
}
