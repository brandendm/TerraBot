using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using I = Terraria.ID.ItemID;
using N = Terraria.ID.NPCID;

namespace TerraBot.Core
{
    /// <summary>Ready-made fights for the menu: each boss with gear one has at that point, a few silly ones, and the player's own.</summary>
    public static class Fights
    {
        public sealed class Fight
        {
            public string Name = ""; public bool Mine; public (int Type, int Many)[] Foes = Array.Empty<(int, int)>(); public int[] Armor = Array.Empty<int>(), Arms = Array.Empty<int>(), Ammo = Array.Empty<int>(), Worn = Array.Empty<int>(), Extra = Array.Empty<int>(); public int Life = 400; public string Line;
        }

        static int[] A(params int[] l) => l;
        static readonly int[] legs = A(I.HermesBoots, I.CloudinaBottle, I.LuckyHorseshoe), wings = A(I.AngelWings, I.LightningBoots, I.RangerEmblem, I.CrossNecklace, I.LuckyHorseshoe), best = A(I.BetsyWings, I.TerrasparkBoots, I.RangerEmblem, I.MasterNinjaGear, I.CharmofMyths, I.AnkhShield);
        static readonly int[] small = A(I.HealingPotion, I.IronskinPotion, I.RegenerationPotion, I.SwiftnessPotion, I.ArcheryPotion), big = A(I.GreaterHealingPotion, I.IronskinPotion, I.RegenerationPotion, I.SwiftnessPotion, I.ArcheryPotion, I.EndurancePotion), huge = A(I.SuperHealingPotion, I.IronskinPotion, I.RegenerationPotion, I.SwiftnessPotion, I.ArcheryPotion, I.EndurancePotion, I.LifeforcePotion);
        static readonly int[] gold = A(I.GoldHelmet, I.GoldChainmail, I.GoldGreaves), fossil = A(I.FossilHelm, I.FossilShirt, I.FossilPants), necro = A(I.NecroHelmet, I.NecroBreastplate, I.NecroGreaves), molten = A(I.MoltenHelmet, I.MoltenBreastplate, I.MoltenGreaves), adamant = A(I.AdamantiteMask, I.AdamantiteBreastplate, I.AdamantiteLeggings), hallow = A(I.HallowedHelmet, I.HallowedPlateMail, I.HallowedGreaves), chloro = A(I.ChlorophyteHelmet, I.ChlorophytePlateMail, I.ChlorophyteGreaves), shroom = A(I.ShroomiteHelmet, I.ShroomiteBreastplate, I.ShroomiteLeggings), vortex = A(I.VortexHelmet, I.VortexBreastplate, I.VortexLeggings);
        static Fight F(string name, int life, int[] armor, int[] arms, int[] ammo, int[] worn, int[] extra, params (int, int)[] foes) => new() { Name = name, Life = life, Armor = armor, Arms = arms, Ammo = ammo, Worn = worn, Extra = extra, Foes = foes };

        /// <summary>In the order one meets them.</summary>
        public static readonly Fight[] Ready =
        {
            F("King Slime", 200, gold, A(I.GoldBow), A(I.FlamingArrow), legs, small, (N.KingSlime, 1)),
            F("Eye of Cthulhu", 200, gold, A(I.GoldBow), A(I.JestersArrow), legs, small, (N.EyeofCthulhu, 1)),
            F("Eater of Worlds", 300, gold, A(I.DemonBow, I.Grenade), A(I.JestersArrow), legs, small, (N.EaterofWorldsHead, 1)),
            F("Brain of Cthulhu", 300, gold, A(I.TendonBow, I.Boomstick), A(I.JestersArrow, I.MusketBall), legs, small, (N.BrainofCthulhu, 1)),
            F("Queen Bee", 400, fossil, A(I.MoltenFury, I.Minishark), A(I.HellfireArrow, I.MeteorShot), legs, small, (N.QueenBee, 1)),
            F("Skeletron", 400, fossil, A(I.MoltenFury, I.Minishark), A(I.HellfireArrow, I.MeteorShot), legs, small, (N.SkeletronHead, 1)),
            F("Deerclops", 400, necro, A(I.PhoenixBlaster, I.MoltenFury), A(I.MeteorShot, I.HellfireArrow), legs, small, (N.Deerclops, 1)),
            F("Queen Slime", 500, adamant, A(I.DaedalusStormbow), A(I.HolyArrow), wings, big, (N.QueenSlimeBoss, 1)),
            F("The Twins", 500, adamant, A(I.HallowedRepeater, I.DaedalusStormbow), A(I.HolyArrow), wings, big, (N.Retinazer, 1), (N.Spazmatism, 1)),
            F("The Destroyer", 500, adamant, A(I.DaedalusStormbow), A(I.HolyArrow), wings, big, (N.TheDestroyer, 1)),
            F("Skeletron Prime", 500, hallow, A(I.HallowedRepeater, I.Megashark), A(I.HolyArrow, I.CrystalBullet), wings, big, (N.SkeletronPrime, 1)),
            F("All three mechanical bosses at once", 500, hallow, A(I.DaedalusStormbow, I.Megashark), A(I.HolyArrow, I.CrystalBullet), wings, big, (N.Retinazer, 1), (N.Spazmatism, 1), (N.TheDestroyer, 1), (N.SkeletronPrime, 1)),
            F("Plantera", 500, chloro, A(I.Megashark, I.DaedalusStormbow), A(I.ChlorophyteBullet, I.HolyArrow), wings, big, (N.Plantera, 1)),
            F("Golem", 500, chloro, A(I.VenusMagnum, I.Megashark), A(I.ChlorophyteBullet), wings, big, (N.Golem, 1)),
            F("Duke Fishron", 500, shroom, A(I.TacticalShotgun, I.Megashark), A(I.ChlorophyteBullet), best, huge, (N.DukeFishron, 1)),
            F("Empress of Light", 500, shroom, A(I.Tsunami, I.Megashark), A(I.HolyArrow, I.ChlorophyteBullet), best, huge, (N.HallowBoss, 1)),
            F("Lunatic Cultist", 500, shroom, A(I.Tsunami, I.Megashark), A(I.HolyArrow, I.ChlorophyteBullet), best, huge, (N.CultistBoss, 1)),
            F("Moon Lord", 500, shroom, A(I.Phantasm, I.VortexBeater), A(I.HolyArrow, I.ChlorophyteBullet), best, huge, (N.MoonLordCore, 1)),
            F("Moon Lord again, best gear", 500, vortex, A(I.SDMG, I.Phantasm), A(I.MoonlordBullet, I.MoonlordArrow), best, huge, (N.MoonLordCore, 1)),
            F("Zombie night", 200, gold, A(I.GoldBow, I.GoldBroadsword), A(I.FlamingArrow), legs, small, (N.Zombie, 14), (N.DemonEye, 6)),
            F("Bombs only: Eater of Worlds", 400, molten, A(I.Dynamite, I.Bomb, I.StickyBomb, I.Grenade), A(), legs, small, (N.EaterofWorldsHead, 1)),
            F("Every boss before hell at once", 500, vortex, A(I.SDMG, I.Phantasm), A(I.MoonlordBullet, I.MoonlordArrow), best, huge, (N.KingSlime, 1), (N.EyeofCthulhu, 1), (N.EaterofWorldsHead, 1), (N.BrainofCthulhu, 1), (N.QueenBee, 1), (N.SkeletronHead, 1), (N.Deerclops, 1)),
            F("Zenith against Moon Lord and friends", 500, A(I.SolarFlareHelmet, I.SolarFlareBreastplate, I.SolarFlareLeggings), A(I.Zenith), A(), best, huge, (N.MoonLordCore, 1), (N.DukeFishron, 1), (N.HallowBoss, 1)),
        };

        // ---- the player's own ----
        static string Book => Path.Combine(Main.SavePath, "TerraBot-my-fights.txt"); static List<Fight> mine;
        public static List<Fight> Mine
        {
            get
            {
                if (mine != null) return mine; mine = new(); try { if (File.Exists(Book)) foreach (string l in File.ReadAllLines(Book)) { int i = l.IndexOf('|'); if (i > 0 && Own.Parse(l[(i + 1)..].Split('|')) is Fight f) { f.Name = l[..i]; f.Mine = true; f.Line = l; mine.Add(f); } } } catch (Exception) { }
                return mine;
            }
        }
        /// <summary>His own first, then the ready ones.</summary>
        public static List<Fight> All(string find) => Mine.Concat(Ready).Where(f => find == "" || f.Name.Contains(find, StringComparison.OrdinalIgnoreCase) || f.Foes.Any(q => Lang.GetNPCNameValue(q.Type).Contains(find, StringComparison.OrdinalIgnoreCase))).ToList();
        static void Write() { try { File.WriteAllLines(Book, Mine.Select(f => f.Line)); } catch (IOException) { } }
        public static string Save()
        {
            string name = Own.Title.Replace('|', ' '); if (Own.Arms.Count > 0) name += ", " + Lang.GetItemNameValue(Own.Arms[0]); if (name.Length > 60) name = name[..60]; string line = name + "|" + string.Join("|", Own.Lines());
            if (Mine.Any(f => f.Line == line)) return "already saved"; var g = Own.Parse(Own.Lines()); if (g == null) return "nothing to save"; g.Name = name; g.Mine = true; g.Line = line; Mine.Insert(0, g); Write(); return "saved";
        }
        public static void Drop(Fight f) { if (f.Mine && Mine.Remove(f)) Write(); }
    }

    /// <summary>While the person builds a fight or picks a challenge, nothing hurts the character and nothing goes for it. Never for a character the bot is playing: that would be a cheat in a run.</summary>
    public class Haven : ModPlayer
    {
        static uint until;
        /// <summary>The menu says so in every picture it draws; it ends by itself soon after the last.</summary>
        public static void Hold() => until = Main.GameUpdateCount + 20;
        public static bool For(Player p) => p.whoAmI == Main.myPlayer && Main.GameUpdateCount < until && !Duel.On && (Buddy.On ? p.whoAmI != Buddy.Slot : p.GetModPlayer<BotPlayer>().Mode == BotMode.Off);
        bool On => For(Player);
        public override bool ImmuneTo(Terraria.DataStructures.PlayerDeathReason source, int cooldown, bool dodgeable) => On;
        public override bool CanBeHitByNPC(NPC npc, ref int slot) => !On;
        public override bool CanBeHitByProjectile(Projectile q) => !On;
        public override void PostUpdateMiscEffects() { if (!On) return; Player.noKnockback = true; Player.breath = Player.breathMax; Player.fallStart = (int)(Player.position.Y / 16f); }
        public override void UpdateBadLifeRegen() { if (On) { Player.lifeRegen = Math.Max(Player.lifeRegen, 0); Player.lifeRegenTime = Math.Max(Player.lifeRegenTime, 0); } }
        public override bool PreKill(double damage, int dir, bool pvp, ref bool sound, ref bool gore, ref Terraria.DataStructures.PlayerDeathReason source) => !On;
    }

    public class Unseen : GlobalNPC
    {
        public override void EditSpawnRate(Player p, ref int rate, ref int most) { if (Haven.For(p) || Duel.Quiet) most = 0; }
        /// <summary>Whoever was after the sheltered one goes for somebody else close by, or waits.</summary>
        public override bool PreAI(NPC n)
        {
            if (n.friendly || n.townNPC || n.CountsAsACritter || n.target < 0 || n.target >= Main.maxPlayers || !Haven.For(Main.player[n.target])) return true;
            foreach (Player o in Main.ActivePlayers) if (o.whoAmI != n.target && !o.dead && !o.ghost && Microsoft.Xna.Framework.Vector2.DistanceSquared(o.Center, n.Center) < 1600f * 1600f) { n.target = o.whoAmI; return true; }
            n.velocity.X *= 0.9f; if (n.noGravity) n.velocity.Y *= 0.9f; n.timeLeft = Math.Max(n.timeLeft, 60); return false;
        }
    }
}
