using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>A fight put together by hand: which enemies and how many, what one wears and carries. The lists come from the game itself, so nothing is missing and nothing is typed in here.</summary>
    public static class Own
    {
        public const int MostFoes = 20;
        /// <summary>Enemy and how many.</summary>
        public static readonly Dictionary<int, int> Foes = new();
        /// <summary>Head, body, legs; 0 for none.</summary>
        public static readonly int[] Armor = new int[3];
        public static readonly List<int> Arms = new(), Ammo = new(), Worn = new(), Extra = new();
        public static int Life = 400; public static readonly int[] Lives = { 100, 200, 300, 400, 500 };

        // ---- what there is ----
        static List<int> foes, armor, arms, ammo, worn, extra;
        static readonly Regex part = new(@"(TorchGod|Body\d*|Tail\d*|Legs|Hand|FistLeft|FistRight|Hook|Tentacle|PrimeSaw|PrimeVice|PrimeCannon|PrimeLaser|MoonLordHead|FreeEye|GolemHead|GolemHeadFree|SaucerTurret|SaucerCannon|MartianSaucer|LeechHead|LeechBody|Clone|AncientLight|AncientDoom|Projectile|ForceBubble|Spore|TheHungryII|TheHungry|WallofFlesh|WallofFleshEye|TargetDummy|Portal|Crystal|Bound.*|(?<!Wall)Creeper|PirateShipCannon|DetonatingBubble|ChatteringTeethBomb|SolarFlare|SolarGoop|VileSpit.*|BurningSphere|ChaosBall.*|WaterSphere|FungiSpore|BlazingWheel|SpikeBall|Tumbleweed|DeadlySphere|Sharkron2?|CultistTablet|CultistDevote|CultistArcher.*|BigMimicJungle|EaterofWorldsBody|EaterofWorldsTail)$");
        public static bool Boss(int type) { NPC n = ContentSamples.NpcsByNetId[type]; return n.boss || type is NPCID.EaterofWorldsHead || type < NPCID.Sets.BossHeadTextures.Length && NPCID.Sets.BossHeadTextures[type] >= 0 && n.lifeMax >= 1400; }
        /// <summary>The Wall needs hell and walks through everything, so it isn't in the list; parts of others aren't either.</summary>
        public static List<int> AllFoes => foes ??= ContentSamples.NpcsByNetId.Where(q => q.Key > 0 && q.Value is { friendly: false, townNPC: false } n && n.lifeMax > 5 && n.damage > 0 | Boss(q.Key) && n.aiStyle != 9 && n.aiStyle != 0 | Boss(q.Key) && !n.CountsAsACritter && !part.IsMatch(NPCID.Search.GetName(q.Key))).Select(q => q.Key).OrderByDescending(Boss).ThenBy(t => ContentSamples.NpcsByNetId[t].lifeMax).ThenBy(t => t).ToList();
        static List<int> Items(Func<Item, bool> which) => ContentSamples.ItemsByType.Where(q => q.Key > 0 && !ItemID.Sets.Deprecated[q.Key] && which(q.Value)).Select(q => q.Key).OrderBy(t => ContentSamples.ItemsByType[t].rare).ThenBy(t => t).ToList();
        public static List<int> AllArmor => armor ??= Items(i => (i.headSlot >= 0 || i.bodySlot >= 0 || i.legSlot >= 0) && i.defense > 0 && !i.accessory);
        public static List<int> AllArms => arms ??= Items(i => (i.damage > 0 || Blast(i)) && i.ammo == 0 && i.useStyle != ItemUseStyleID.None && !i.accessory && i.pick == 0 && i.axe == 0 && i.hammer == 0).OrderBy(t => Kind(ContentSamples.ItemsByType[t])).ThenBy(t => ContentSamples.ItemsByType[t].rare).ThenBy(t => t).ToList();
        /// <summary>Bombs and dynamite do their harm through what they throw; the item itself says 0 damage.</summary>
        static bool Blast(Item i) => i.shoot > 0 && i.shoot < ProjectileID.Sets.Explosive.Length && ProjectileID.Sets.Explosive[i.shoot] || i.type is ItemID.Bomb or ItemID.Dynamite or ItemID.StickyBomb or ItemID.StickyDynamite or ItemID.BouncyBomb or ItemID.BouncyDynamite or ItemID.BombFish or ItemID.ScarabBomb or ItemID.DirtBomb or ItemID.DirtStickyBomb or ItemID.WetBomb or ItemID.LavaBomb or ItemID.HoneyBomb or ItemID.DryBomb;
        static int Kind(Item i) => i.damage <= 0 ? 4 : i.CountsAsClass(DamageClass.Ranged) ? 0 : i.CountsAsClass(DamageClass.Melee) ? 1 : i.CountsAsClass(DamageClass.Magic) ? 2 : 3;
        public static List<int> AllAmmo => ammo ??= Items(i => i.ammo > 0 && i.damage > 0 || i.type is ItemID.Gel or ItemID.FallenStar or ItemID.Snowball).OrderBy(t => ContentSamples.ItemsByType[t].ammo).ThenBy(t => ContentSamples.ItemsByType[t].rare).ToList();
        public static List<int> AllWorn => worn ??= Items(i => i.accessory && !i.vanity);
        public static List<int> AllExtra => extra ??= Items(i => i.healLife > 0 && i.potion || i.healMana > 0 || i.buffType > 0 && i.consumable && i.useStyle != ItemUseStyleID.None && !i.accessory || i.shoot > 0 && Main.projHook[i.shoot] || i.mountType >= 0);

        // ---- choosing ----
        public static int Count => Foes.Values.Sum();
        public static void AddFoe(int t) { if (Count < MostFoes) Foes[t] = Foes.GetValueOrDefault(t) + 1; }
        public static void DropFoe(int t) { if (!Foes.TryGetValue(t, out int n)) return; if (n > 1) Foes[t] = n - 1; else Foes.Remove(t); }
        static int Place(Item i) => i.headSlot >= 0 ? 0 : i.bodySlot >= 0 ? 1 : 2;
        static void Flip(List<int> l, int t, int most) { if (l.Remove(t)) return; if (l.Count >= most) l.RemoveAt(0); l.Add(t); }
        /// <summary>A click on something: taken, or put back.</summary>
        public static void Pick(int tab, int t)
        {
            switch (tab) { case 0: AddFoe(t); break; case 1: int k = Place(ContentSamples.ItemsByType[t]); Armor[k] = Armor[k] == t ? 0 : t; break; case 2: Flip(Arms, t, 5); break; case 3: Flip(Ammo, t, 4); break; case 4: Flip(Worn, t, 6); break; case 5: Flip(Extra, t, 10); break; } Keep();
        }
        public static void Unpick(int tab, int t) { if (tab == 0) { DropFoe(t); Keep(); } else if (Has(tab, t)) Pick(tab, t); }
        public static bool Has(int tab, int t) => tab switch { 0 => Foes.ContainsKey(t), 1 => Armor.Contains(t), 2 => Arms.Contains(t), 3 => Ammo.Contains(t), 4 => Worn.Contains(t), _ => Extra.Contains(t) };
        public static List<int> All(int tab) => tab switch { 0 => AllFoes, 1 => AllArmor, 2 => AllArms, 3 => AllAmmo, 4 => AllWorn, _ => AllExtra };
        public static string Name(int tab, int t) => tab == 0 ? Lang.GetNPCNameValue(t) : Lang.GetItemNameValue(t);
        public static void Clear() { Foes.Clear(); Array.Clear(Armor); Arms.Clear(); Ammo.Clear(); Worn.Clear(); Extra.Clear(); Keep(); }

        /// <summary>A weapon without anything to shoot is no use: the best that fits comes along.</summary>
        static int Fitting(Item gun) { int best = 0, top = -1; foreach (int t in AllAmmo) { Item a = ContentSamples.ItemsByType[t]; if (a.ammo == gun.useAmmo && a.rare <= Math.Max(gun.rare, 1) && a.damage > top && !ItemID.Sets.IsAMaterial[0]) { top = a.damage; best = t; } } return best; }

        // ---- the bag ----
        public static bool BotShoots => Arms.Any(t => ContentSamples.ItemsByType[t].useAmmo is int a && (a == AmmoID.Arrow || a == AmmoID.Bullet));
        /// <summary>The bot can use everything in the bag as well as the person: bows and guns only.</summary>
        public static bool Even => Arms.Count > 0 && Arms.All(t => ContentSamples.ItemsByType[t].useAmmo is int a && (a == AmmoID.Arrow || a == AmmoID.Bullet));
        public static void Fill(Player p, Action<int, int> give, bool person)
        {
            p.statLifeMax = Life; p.ConsumedLifeCrystals = Math.Clamp((Math.Min(Life, 400) - 100) / 20, 0, 15); p.ConsumedLifeFruit = Math.Clamp((Life - 400) / 5, 0, 20); p.statLife = Life; p.statManaMax = 200; p.ConsumedManaCrystals = 9; p.statMana = 200;
            for (int i = 0; i < 3; i++) if (Armor[i] > 0) p.armor[i].SetDefaults(Armor[i]); int at = 3; if (Worn.Count > 5) p.extraAccessory = true; foreach (int t in Worn) if (at < 9) p.armor[at++].SetDefaults(t);
            bool stand = !person && !BotShoots; if (stand) { give(ItemID.HallowedRepeater, 1); give(ItemID.HolyArrow, 1998); }
            else foreach (int t in Arms) give(t, ContentSamples.ItemsByType[t].maxStack > 1 ? Math.Min(999, ContentSamples.ItemsByType[t].maxStack) : 1);
            if (!stand) { foreach (int t in Ammo) give(t, 3996); foreach (int t in Arms) { Item g = ContentSamples.ItemsByType[t]; if (g.useAmmo > 0 && !Ammo.Any(a => ContentSamples.ItemsByType[a].ammo == g.useAmmo) && Fitting(g) is int f and > 0) give(f, 1998); } }
            foreach (int t in Extra) { Item i = ContentSamples.ItemsByType[t]; if (i.shoot > 0 && Main.projHook[i.shoot]) p.miscEquips[4].SetDefaults(t); else if (i.mountType >= 0) p.miscEquips[MountID.Sets.Cart[i.mountType] ? 2 : 3].SetDefaults(t); else give(t, i.potion || i.healMana > 0 ? 30 : 5); }
            if (p.miscEquips[4].IsAir) p.miscEquips[4].SetDefaults(ItemID.DualHook);
        }

        // ---- the fight ----
        static int killed; static bool begun; public static int Killed => killed;
        internal static void Death(NPC n) { if (Is(n)) killed++; mine.Remove(n.whoAmI); }
        public static bool Is(NPC n) => Foes.ContainsKey(n.type) || mine.TryGetValue(n.whoAmI, out var m) && m.Type == n.type || n.type is NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail && Foes.ContainsKey(NPCID.EaterofWorldsHead);
        internal static void AtHome(Player p)
        {
            if (Foes.ContainsKey(NPCID.BrainofCthulhu)) p.ZoneCrimson = true; if (Foes.ContainsKey(NPCID.EaterofWorldsHead)) p.ZoneCorrupt = true; if (Foes.ContainsKey(NPCID.Plantera) || Foes.ContainsKey(NPCID.QueenBee)) p.ZoneJungle = true; if (Foes.ContainsKey(NPCID.Deerclops)) p.ZoneSnow = true;
        }
        /// <summary>Nobody slips away: one that left without being killed comes back with the life it had. Five times each, some blow themselves up.</summary>
        static readonly Dictionary<int, (int Type, int Life, int Back)> mine = new(); static int fled;
        internal static void Stay(Player p)
        {
            foreach (int i in mine.Keys.ToArray())
            {
                NPC q = Main.npc[i]; var m = mine[i]; if (q.active) { q.timeLeft = Math.Max(q.timeLeft, NPC.activeTime); mine[i] = (q.type, q.life, m.Back); continue; }
                mine.Remove(i); fled++; BotLog.Write($"own fight: {Lang.GetNPCNameValue(m.Type)} left with {m.Life} life{(m.Back < 5 ? ", back again" : "")}"); if (m.Back >= 5 || m.Life <= 0) continue; int at = Spawn(p, m.Type, i); if (at < Main.maxNPCs) { Main.npc[at].life = Math.Clamp(m.Life, 1, Main.npc[at].lifeMax); mine[at] = (m.Type, m.Life, m.Back + 1); }
            }
        }
        static int Spawn(Player p, int t, int k)
        {
            NPC s = ContentSamples.NpcsByNetId[t]; int side = k % 2 == 0 ? 1 : -1; float x = p.Center.X + side * (Boss(t) ? 900 : 620 + 40 * (k % 8)), y = s.noGravity || s.noTileCollide ? p.Center.Y - 420 : p.Center.Y - 30;
            return NPC.NewNPC(p.GetSource_Misc("TerraBot"), (int)x, (int)y, t, 0, 0f, 0f, 0f, 0f, p.whoAmI);
        }
        /// <summary>A new turn: nobody is there yet, and whoever gets an old place is not one of them.</summary>
        public static void Fresh() { killed = fled = 0; begun = false; mine.Clear(); }
        public static void Begin() { killed = fled = 0; mine.Clear(); begun = true; }
        public static int Left() { int n = 0; foreach (NPC q in Main.ActiveNPCs) if (Is(q) && (q.realLife < 0 || q.realLife == q.whoAmI)) n += q.life; return n; }
        public static bool There() { foreach (NPC q in Main.ActiveNPCs) if (Is(q)) return true; return false; }
        public static bool Won => begun && killed > 0 && !There();
        public static void Come(Player p)
        {
            Begin(); int k = 0; foreach (var (t, n) in Foes.OrderByDescending(f => Boss(f.Key)).ToArray()) for (int i = 0; i < n; i++, k++)
            {
                int at = Spawn(p, t, k); if (at < Main.maxNPCs && t != NPCID.EaterofWorldsHead) mine[at] = (t, Main.npc[at].life, 0);
            }
        }
        public static string Title => Foes.Count == 0 ? "nobody" : string.Join(", ", Foes.Select(f => (f.Value > 1 ? f.Value + "x " : "") + Lang.GetNPCNameValue(f.Key)));

        // ---- kept between games, by name so that a new version doesn't mix them up ----
        static string Book => Path.Combine(Main.SavePath, "TerraBot-own-fight.txt"); static bool read;
        static string Items(IEnumerable<int> l) => string.Join(",", l.Where(t => t > 0).Select(t => ItemID.Search.GetName(t)));
        public static string[] Lines() => new[] { string.Join(",", Foes.Select(f => NPCID.Search.GetName(f.Key) + ":" + f.Value)), Items(Armor), Items(Arms), Items(Ammo), Items(Worn), Items(Extra), Life.ToString() };
        static void Keep() { try { File.WriteAllLines(Book, Lines()); } catch (Exception) { } }
        public static Fights.Fight Parse(string[] l)
        {
            if (l.Length < 7) return null; try
            {
                int[] I(string s) => s.Split(',', StringSplitOptions.RemoveEmptyEntries).Where(n => ItemID.Search.ContainsName(n)).Select(n => ItemID.Search.GetId(n)).ToArray();
                return new Fights.Fight { Foes = l[0].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(f => f.Split(':')).Where(q => NPCID.Search.TryGetId(q[0], out int t) && t > 0).Select(q => (NPCID.Search.GetId(q[0]), int.Parse(q[1]))).ToArray(), Armor = I(l[1]), Arms = I(l[2]), Ammo = I(l[3]), Worn = I(l[4]), Extra = I(l[5]), Life = int.Parse(l[6]) };
            }
            catch (Exception) { return null; }
        }
        public static void Load(Fights.Fight f)
        {
            Clear(); foreach (var (t, n) in f.Foes) Foes[t] = n; foreach (int t in f.Armor) Armor[Place(ContentSamples.ItemsByType[t])] = t; Arms.AddRange(f.Arms); Ammo.AddRange(f.Ammo); Worn.AddRange(f.Worn); Extra.AddRange(f.Extra); Life = f.Life; Keep();
        }
        public static void Remember()
        {
            if (read) return; read = true; try { if (File.Exists(Book) && Parse(File.ReadAllLines(Book)) is Fights.Fight f) Load(f); } catch (IOException) { }
        }

        // ---- nothing of it stays in the world ----
        static readonly FieldInfo[] marks = typeof(NPC).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(f => !f.IsInitOnly && !f.IsLiteral && (f.FieldType == typeof(bool) || f.FieldType == typeof(int)) && Regex.IsMatch(f.Name, "downed|Tower|Lunar|MoonLord|saved|killedBoss|combatBook|unlocked", RegexOptions.IgnoreCase)).ToArray();
        static object[] was; static int[] counts; static bool meteor, hard, rain, eclipse, moon;
        public static void Save() { was = marks.Select(f => f.GetValue(null)).ToArray(); counts = (int[])NPC.killCount.Clone(); meteor = WorldGen.spawnMeteor; hard = Main.hardMode; rain = Main.slimeRain; eclipse = Main.eclipse; moon = Main.bloodMoon; }
        public static void Restore()
        {
            if (was == null) return; for (int i = 0; i < marks.Length; i++) marks[i].SetValue(null, was[i]); Array.Copy(counts, NPC.killCount, Math.Min(counts.Length, NPC.killCount.Length)); WorldGen.spawnMeteor = meteor; Main.hardMode = hard; Main.eclipse = eclipse; Main.bloodMoon = moon; if (!rain && Main.slimeRain) Main.StopSlimeRain(false); was = null;
        }
    }

    /// <summary>What dies in a challenge earns nobody an achievement.</summary>
    public class NoMedals : ModSystem { public override void Load() => Terraria.GameContent.Achievements.On_AchievementsHelper.NotifyNPCKilled += (o, n) => { if (!Duel.On) o(n); }; }
    public class Tally : GlobalNPC { public override void OnHitByProjectile(NPC npc, Projectile q, NPC.HitInfo hit, int done) { if (Duel.On) Duel.Dealt(q.owner, done); } public override void OnHitByItem(NPC npc, Player p, Item item, NPC.HitInfo hit, int done) { if (Duel.On) Duel.Dealt(p.whoAmI, done); } }
    public class OwnDeaths : GlobalNPC { public override void OnKill(NPC npc) { if (Duel.On) Own.Death(npc); } }
}
