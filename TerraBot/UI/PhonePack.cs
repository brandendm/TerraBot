using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.UI
{
    /// <summary>
    /// The pictures for the phone page: a file made from the player's own game, for the player's own phone. It is never sent anywhere. Each picture as PNG, one after the other, then the list of them, then the length of the list.
    /// </summary>
    [Autoload(Side = ModSide.Client)]
    public class PhonePack : ModSystem
    {
        public static string Note = ""; public static bool Busy => jobs != null; static Queue<(string Name, Func<Texture2D> Get)> jobs; static int all; static FileStream file; static string path; static Dictionary<string, long[]> index; static List<int[]> sets;
        public static string Folder => Path.Combine(Main.SavePath, "TerraBot for your phone");
        static Texture2D Own(Asset<Texture2D> a) => a == null || string.IsNullOrEmpty(a.Name) ? null : a.State == AssetState.Loaded ? a.Value : Main.Assets.Request<Texture2D>(a.Name, AssetRequestMode.ImmediateLoad).Value;
        static readonly int[][] Armor =
        {
            new[] { 0, 0, 0 }, new int[] { ItemID.WoodHelmet, ItemID.WoodBreastplate, ItemID.WoodGreaves }, new int[] { ItemID.CopperHelmet, ItemID.CopperChainmail, ItemID.CopperGreaves }, new int[] { ItemID.TinHelmet, ItemID.TinChainmail, ItemID.TinGreaves }, new int[] { ItemID.IronHelmet, ItemID.IronChainmail, ItemID.IronGreaves }, new int[] { ItemID.LeadHelmet, ItemID.LeadChainmail, ItemID.LeadGreaves },
            new int[] { ItemID.SilverHelmet, ItemID.SilverChainmail, ItemID.SilverGreaves }, new int[] { ItemID.TungstenHelmet, ItemID.TungstenChainmail, ItemID.TungstenGreaves }, new int[] { ItemID.GoldHelmet, ItemID.GoldChainmail, ItemID.GoldGreaves }, new int[] { ItemID.PlatinumHelmet, ItemID.PlatinumChainmail, ItemID.PlatinumGreaves }, new int[] { ItemID.AncientIronHelmet, ItemID.CactusBreastplate, ItemID.CactusLeggings }, new int[] { ItemID.CactusHelmet, ItemID.CactusBreastplate, ItemID.CactusLeggings },
            new int[] { ItemID.JungleHat, ItemID.JungleShirt, ItemID.JunglePants }, new int[] { ItemID.MeteorHelmet, ItemID.MeteorSuit, ItemID.MeteorLeggings }, new int[] { ItemID.ShadowHelmet, ItemID.ShadowScalemail, ItemID.ShadowGreaves }, new int[] { ItemID.CrimsonHelmet, ItemID.CrimsonScalemail, ItemID.CrimsonGreaves }, new int[] { ItemID.NecroHelmet, ItemID.NecroBreastplate, ItemID.NecroGreaves }, new int[] { ItemID.FossilHelm, ItemID.FossilShirt, ItemID.FossilPants }, new int[] { ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves },
            new int[] { ItemID.CobaltMask, ItemID.CobaltBreastplate, ItemID.CobaltLeggings }, new int[] { ItemID.PalladiumHelmet, ItemID.PalladiumBreastplate, ItemID.PalladiumLeggings }, new int[] { ItemID.MythrilHat, ItemID.MythrilChainmail, ItemID.MythrilGreaves }, new int[] { ItemID.OrichalcumHelmet, ItemID.OrichalcumBreastplate, ItemID.OrichalcumLeggings }, new int[] { ItemID.AdamantiteMask, ItemID.AdamantiteBreastplate, ItemID.AdamantiteLeggings }, new int[] { ItemID.TitaniumHelmet, ItemID.TitaniumBreastplate, ItemID.TitaniumLeggings },
            new int[] { ItemID.FrostHelmet, ItemID.FrostBreastplate, ItemID.FrostLeggings }, new int[] { ItemID.HallowedHelmet, ItemID.HallowedPlateMail, ItemID.HallowedGreaves }, new int[] { ItemID.ChlorophyteHelmet, ItemID.ChlorophytePlateMail, ItemID.ChlorophyteGreaves }, new int[] { ItemID.ShroomiteHelmet, ItemID.ShroomiteBreastplate, ItemID.ShroomiteLeggings }, new int[] { ItemID.VortexHelmet, ItemID.VortexBreastplate, ItemID.VortexLeggings },
        };
        static Player Dress(int[] s) { var p = new Player { name = "", direction = 1, gravDir = 1f }; p.hair = Main.LocalPlayer.hair; p.hairColor = Main.LocalPlayer.hairColor; p.skinColor = Main.LocalPlayer.skinColor; p.shirtColor = new Color(60, 165, 95); p.underShirtColor = new Color(160, 180, 215); p.pantsColor = new Color(70, 85, 160); p.shoeColor = new Color(110, 75, 45); for (int i = 0; i < 3; i++) if (s[i] > 0) p.armor[i].SetDefaults(s[i]); return p; }

        public static void Begin()
        {
            if (Busy) return;
            try
            {
                Directory.CreateDirectory(Folder); path = Path.Combine(Folder, "terraria pictures.pack"); file = File.Create(path); index = new(); jobs = new(); void Add(string n, Func<Texture2D> g) => jobs.Enqueue((n, g));
                for (int i = 0; i < TileID.Count; i++) { int k = i; Add("t" + k, () => Own(TextureAssets.Tile[k])); } for (int i = 1; i < WallID.Count; i++) { int k = i; Add("w" + k, () => Own(TextureAssets.Wall[k])); } for (int i = 1; i < NPCID.Count; i++) { int k = i; Add("n" + k, () => Own(TextureAssets.Npc[k])); } for (int i = 1; i < ProjectileID.Count; i++) { int k = i; Add("p" + k, () => Own(TextureAssets.Projectile[k])); }
                var it = new Item(); for (int i = 1; i < ItemID.Count; i++) { it.SetDefaults(i); if (it.damage > 0 && !it.noUseGraphic && it.ammo == 0 || it.pick > 0 || it.createTile >= 0 && Main.tileSolid[it.createTile]) { int k = i; Add("i" + k, () => Own(TextureAssets.Item[k])); } }
                for (int i = 0; i < 6; i++) { int k = i; Add("top" + k, () => Own(TextureAssets.TreeTop[k])); Add("branch" + k, () => Own(TextureAssets.TreeBranch[k])); } Add("earth", () => Own(TextureAssets.Background[2]));
                all = jobs.Count; Looks.Order = Armor.Select(Dress).ToArray(); Note = "Collecting the pictures...";
            }
            catch (Exception e) { Fail(e); }
        }
        static void Fail(Exception e) { Note = "That didn't work: " + e.Message; ModContent.GetInstance<TerraBot>().Logger.Warn("pictures for the phone", e); try { file?.Dispose(); } catch (Exception) { } file = null; jobs = null; Looks.Order = null; }
        static void Save(string n, Texture2D t) { if (t == null || t.Width < 1) return; long from = file.Position; t.SaveAsPng(file, t.Width, t.Height); index[n] = new[] { from, file.Position - from }; }
        public override void UpdateUI(GameTime time)
        {
            if (jobs == null) return;
            try
            {
                for (var w = System.Diagnostics.Stopwatch.StartNew(); jobs.Count > 0 && w.ElapsedMilliseconds < 12;) { var (n, get) = jobs.Dequeue(); try { Save(n, get()); } catch (AssetLoadException) { } }
                Note = $"Collecting the pictures: {(all - jobs.Count) * 100 / Math.Max(1, all)}%"; if (jobs.Count > 0 || Looks.Order != null && Looks.Ordered == null) return;
                if (Looks.Ordered is { } r) { Save("people", r); r.Dispose(); } Looks.Ordered = null; Looks.Order = null;
                var b = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["pack"] = 1, ["at"] = index, ["sets"] = Armor, ["npc"] = Main.npcFrameCount.Take(NPCID.Count), ["shot"] = Main.projFrames.Take(ProjectileID.Count) }); file.Write(b); file.Write(BitConverter.GetBytes(b.Length)); long size = file.Length; file.Dispose(); file = null; jobs = null;
                Note = $"Done, {size / 1048576} MB. Get the file onto your phone and load it on the page."; try { Terraria.Utils.OpenFolder(Folder); } catch (Exception) { }
            }
            catch (Exception e) { Fail(e); }
        }
        public override void Unload() { try { file?.Dispose(); } catch (Exception) { } file = null; jobs = null; }
    }
}
