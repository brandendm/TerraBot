using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// The bot as a second character in one's own single player world. The game only lets "my" player act, so while it is the bot's turn "my" player is the bot, with a mouse, keys and windows of its own;
    /// then all of that is put back. Same rules for it as for anybody: enemies and their shots hurt it, and an item goes to whoever is nearer.
    /// </summary>
    public class Buddy : ModSystem
    {
        public const int Slot = 1, Home = 0;
        public static bool On { get; private set; }
        /// <summary>The player the bot steers: the one at the keyboard, or the second one.</summary>
        public static Player Me => On ? Main.player[inside ? seat : Slot] : Main.LocalPlayer;
        /// <summary>More bodies for a race of the movement network, each with a turn of its own. Never saved.</summary>
        static readonly System.Collections.Generic.List<int> mates = new(); static int seat = Slot;
        /// <summary>The one the camera follows.</summary>
        public static Player Shown => On && Duel.Watched is { } r ? r.Body : Me;
        public static BotPlayer Bot => Me.GetModPlayer<BotPlayer>();
        /// <summary>The person has taken over the bot's character; their own one waits.</summary>
        public static bool Driving { get; private set; }
        /// <summary>The person at the keyboard, whoever they are steering.</summary>
        public static Player You => On ? Main.player[Home] : Main.LocalPlayer;
        static bool parked;
        /// <summary>
        /// While the person watches or steers the bot, their own character is out of the game: it stays where it is, nothing sees it, nothing hurts it. Steering, "my" player is simply the bot, so its bag and bar are on the screen.
        /// </summary>
        static void Settle()
        {
            if (!On) return; Player you = Main.player[Home]; bool drive = Bot.Mode == BotMode.PlayerControl;
            if (drive != Driving)
            {
                // Nothing may stay on the cursor or open when the hands change bodies.
                Player from = Main.LocalPlayer; if (!Main.mouseItem.IsAir) { Item left = from.GetItem(Main.myPlayer, Main.mouseItem, GetItemSettings.InventoryUIToInventorySettings); if (!left.IsAir) from.QuickSpawnItem(from.GetSource_Misc("TerraBot"), left, left.stack); Main.mouseItem = new Item(); }
                from.SetTalkNPC(-1); from.chest = -1; Main.playerInventory = false; Main.npcChatText = ""; Main.SetNPCShopIndex(0); own_inv = false; own_shop = 0; own_talk = "";
                Main.myPlayer = drive ? Slot : Home; Driving = drive; Recipe.FindRecipes(true);
            }
            bool park = (drive || UI.Viewer.Follow || UI.Viewer.FreeCam || Duel.On) && !you.dead; if (park != parked) { parked = park; you.ghost = park; you.velocity = Vector2.Zero; you.fallStart = (int)(you.position.Y / 16f); if (!park) you.SetImmuneTimeForAllTypes(120); }
            if (parked) { you.ghost = true; you.immune = true; you.immuneTime = Math.Max(you.immuneTime, 10); }
        }
        public override void PreUpdatePlayers() => Settle();
        /// <summary>The keys steer the camera, not a body.</summary>
        public static bool Loose => On && UI.Viewer.FreeCam;
        /// <summary>The game reads the mouse buttons during the person's own turn. Out of the game there is none, and every button on the screen would be dead.</summary>
        static void Mouse()
        {
            if (!On || !parked) return; Main.mouseLeft = PlayerInput.Triggers.Current.MouseLeft; Main.mouseRight = PlayerInput.Triggers.Current.MouseRight;
            if (!Driving && UI.Viewer.Follow && !UI.Viewer.FreeCam && !Duel.On && PlayerInput.Triggers.JustPressed.Inventory) UI.Viewer.Follow = false;   // Escape leads back
        }

        /// <summary>The person, to where the bot is. Not part of any run: the bot itself never does this.</summary>
        public static void GoTo()
        {
            if (!On || Driving) return; UI.Viewer.Follow = false; Settle(); Player you = Main.player[Home], b = Main.player[Slot]; if (you.dead) return;
            you.RemoveAllGrapplingHooks(); you.Teleport(b.position, 1); you.velocity = Vector2.Zero; you.fallStart = (int)(you.position.Y / 16f); you.SetImmuneTimeForAllTypes(120);
        }
        static bool inside, recipes; static TriggersPack none; static int bad; static PlayerFileData data;

        public override void Load() { On_Player.Update += Turn; On_Projectile.Update += Fly; On_Projectile.Damage += Hit; On_Player.GrabItems += Share; On_Recipe.FindRecipes += Look; }

        /// <summary>Chests the person has opened are theirs: the bot leaves them alone.</summary>
        public static readonly System.Collections.Generic.HashSet<Point> Yours = new();
        public override void PostUpdatePlayers() { Mouse(); if (On && Main.player[Home].chest >= 0 && Main.chest[Main.player[Home].chest] is { } c) Yours.Add(new Point(c.x, c.y)); }
        public override void ClearWorld() => Yours.Clear();

        struct Kept
        {
            int my, mx, my2, tx, ty, rx, ry, shop, cursor; bool ml, mr, mlr, mrr, inv, chat, sign, chest, block, map, smart, smart2; string talk; Item held; Vector2 screen, last; float fade; TriggersPack keys;
            public static Kept Take() => new()
            {
                my = Main.myPlayer, mx = Main.mouseX, my2 = Main.mouseY, tx = Player.tileTargetX, ty = Player.tileTargetY, rx = Player.tileRangeX, ry = Player.tileRangeY, shop = Main.npcShop, cursor = Main.cursorOverride,
                ml = Main.mouseLeft, mr = Main.mouseRight, mlr = Main.mouseLeftRelease, mrr = Main.mouseRightRelease, inv = Main.playerInventory, chat = Main.drawingPlayerChat, sign = Main.editSign, chest = Main.editChest, block = Main.blockInput, map = Main.mapFullscreen,
                smart = Main.SmartCursorWanted_Mouse, smart2 = Main.SmartCursorWanted_GamePad, talk = Main.npcChatText, held = Main.mouseItem, screen = Main.screenPosition, last = Main.screenLastPosition, fade = Main.BlackFadeIn, keys = PlayerInput.Triggers
            };
            public void Give()
            {
                Main.myPlayer = my; Main.mouseX = mx; Main.mouseY = my2; Player.tileTargetX = tx; Player.tileTargetY = ty; Player.tileRangeX = rx; Player.tileRangeY = ry; Main.SetNPCShopIndex(shop); Main.cursorOverride = cursor;
                Main.mouseLeft = ml; Main.mouseRight = mr; Main.mouseLeftRelease = mlr; Main.mouseRightRelease = mrr; Main.playerInventory = inv; Main.drawingPlayerChat = chat; Main.editSign = sign; Main.editChest = chest; Main.blockInput = block; Main.mapFullscreen = map;
                Main.SmartCursorWanted_Mouse = smart; Main.SmartCursorWanted_GamePad = smart2; Main.npcChatText = talk; Main.mouseItem = held; Main.screenPosition = screen; Main.screenLastPosition = last; Main.BlackFadeIn = (int)fade; PlayerInput.Triggers = keys;
            }
        }
        static bool own_inv; static int own_shop; static string own_talk = ""; static Item own_held = new(); static readonly Item[] mate_held = new Item[8];

        /// <summary>Does something as the bot's character.</summary>
        public static void As(Action act, int who = Slot)
        {
            if (!On || inside || Driving) { act(); return; }
            Kept k = Kept.Take(); inside = true; seat = who; Main.myPlayer = who; bool mate = who != Slot;
            PlayerInput.Triggers = none; Main.mouseLeft = Main.mouseRight = false; Main.mouseLeftRelease = Main.mouseRightRelease = true;
            Main.drawingPlayerChat = Main.editSign = Main.editChest = Main.blockInput = Main.mapFullscreen = false; Main.playerInventory = !mate && own_inv; Main.SetNPCShopIndex(mate ? 0 : own_shop); Main.npcChatText = mate ? "" : own_talk; Main.mouseItem = mate ? mate_held[who] ??= new Item() : own_held; Main.cursorOverride = -1;
            try { act(); }
            finally { if (mate) mate_held[who] = Main.mouseItem; else { own_inv = Main.playerInventory; own_shop = Main.npcShop; own_talk = Main.npcChatText; own_held = Main.mouseItem; } k.Give(); inside = false; seat = Slot; if (recipes) { recipes = false; if (Main.playerInventory) Recipe.FindRecipes(true); } }
        }

        static void Turn(On_Player.orig_Update orig, Player p, int i)
        {
            if (On && mates.Contains(i))
            {
                if (Duel.Still || Duel.Out(i)) return;
                try { As(() => orig(p, i), i); } catch (Exception e) { ModContent.GetInstance<TerraBot>().Logger.Error("a racer's turn failed", e); Duel.Drop(i); } return;
            }
            if (On && i == Slot)
            {
                if (Duel.Still || Duel.Out(i)) return;
                var keys = PlayerInput.Triggers; if (Driving && Loose) PlayerInput.Triggers = none;
                try { As(() => orig(p, i)); if (bad > 0 && Main.GameUpdateCount % 10 == 0) bad--; }
                catch (Exception e) { if (bad++ == 0) ModContent.GetInstance<TerraBot>().Logger.Error("the bot's turn failed", e); if (bad > 120) { Main.NewText("TerraBot ran into a problem and has left. Your world is fine; the reason is in the log.", 255, 160, 80); Leave(); } }
                finally { PlayerInput.Triggers = keys; }
                return;
            }
            if (On && i == Home && parked && !p.dead) return;
            orig(p, i);
        }
        static void Fly(On_Projectile.orig_Update orig, Projectile q, int i) { if (On && !inside && !Driving && q.owner == Slot) As(() => orig(q, i)); else if (On && !inside && mates.Contains(q.owner)) { int who = q.owner; As(() => orig(q, i), who); } else orig(q, i); }
        /// <summary>A hostile shot is only held against "my" player: so once for each of the two.</summary>
        static void Hit(On_Projectile.orig_Damage orig, Projectile q)
        {
            orig(q); if (!On || inside || Driving || !q.active || !q.hostile || q.friendly) return; foreach (int k in mates) { Player m = Main.player[k]; if (m.active && !m.dead && !Duel.Out(k) && q.active && Math.Abs(m.Center.X - q.Center.X) < 400f && Math.Abs(m.Center.Y - q.Center.Y) < 400f) As(() => orig(q), k); }
            if (Duel.Out(Slot)) return; Player b = Main.player[Slot]; if (b.active && !b.dead && Math.Abs(b.Center.X - q.Center.X) < 400f && Math.Abs(b.Center.Y - q.Center.Y) < 400f) As(() => orig(q));
        }
        static void Share(On_Player.orig_GrabItems orig, Player p, int i)
        {
            if (On)
            {
                Player b = Main.player[Slot], a = Main.player[Home];
                foreach (Item it in Main.ActiveItems) it.playerIndexTheItemIsReservedFor = !b.dead && (a.dead || parked || Vector2.DistanceSquared(it.Center, b.Center) < Vector2.DistanceSquared(it.Center, a.Center)) ? Slot : a.whoAmI;
                if (mates.Count > 0) foreach (Item it in Main.ActiveItems) { int to = it.playerIndexTheItemIsReservedFor; float far = to == Slot && !Duel.Out(Slot) ? Vector2.DistanceSquared(it.Center, b.Center) : float.MaxValue; foreach (int k in mates) if (!Duel.Out(k) && Vector2.DistanceSquared(it.Center, Main.player[k].Center) is float d && d < far) { far = d; to = k; } it.playerIndexTheItemIsReservedFor = to; }
            }
            orig(p, i);
        }
        static void Look(On_Recipe.orig_FindRecipes orig, bool wait) { if (inside) recipes = true; orig(wait); }

        static string Folder => Path.Combine(Main.SavePath, "TerraBot friend");
        /// <summary>Brings the second character in, next to the first. Each world keeps its own.</summary>
        public static bool Join()
        {
            if (On) return true; if (Main.netMode != NetmodeID.SinglePlayer || Main.myPlayer == Slot) { BotLog.Write("a second character only works in single player", true); return false; }
            Main.LocalPlayer.GetModPlayer<BotPlayer>().Stop();
            string path = Path.Combine(Folder, Main.ActiveWorldFileData.UniqueId + ".plr"); Player b = null; data = null;
            try { Directory.CreateDirectory(Folder); if (File.Exists(path)) { data = Player.LoadPlayer(path, false); b = data.Player; } } catch (Exception e) { BotLog.Write("its old character can't be read: " + e.Message, true); b = null; }
            if (b == null || b.loadStatus != 0)
            {
                b = new Player { name = "TerraBot", difficulty = PlayerDifficultyID.SoftCore, statLifeMax = 100, statLife = 100, hairColor = new Color(60, 160, 90), shirtColor = new Color(40, 120, 80), pantsColor = new Color(55, 65, 130) };
                for (int i = 0; i < b.inventory.Length; i++) b.inventory[i] ??= new Item();
                b.inventory[0].SetDefaults(ItemID.CopperShortsword); b.inventory[1].SetDefaults(ItemID.CopperPickaxe); b.inventory[2].SetDefaults(ItemID.CopperAxe);
                data = new PlayerFileData(path, false) { Metadata = FileMetadata.FromCurrentSettings(FileType.Player), Name = "TerraBot", Player = b };
            }
            Main.player[Slot] = b; b.whoAmI = Slot; b.active = true; b.dead = false; On = true; Driving = parked = false; own_inv = false; own_shop = 0; own_talk = ""; own_held = new Item(); none = new TriggersPack(); none.Initialize(); bad = 0;
            As(() => b.Spawn(PlayerSpawnContext.RecallFromItem));   // not "into the world": that also resets things of the person's own
            BotLog.Open(); BotLog.Write("the bot has joined, as a character of its own", true); return true;
        }

        /// <summary>A body for one test only: never saved.</summary>
        public static void Host(Player b)
        {
            Alone();
            if (On) { Bot.Stop(); Settle(); Main.player[Slot].active = false; } data = null;
            Main.player[Slot] = b; b.whoAmI = Slot; b.active = true; b.dead = false; On = true; Driving = parked = false; own_inv = false; own_shop = 0; own_talk = ""; own_held = new Item(); none = new TriggersPack(); none.Initialize(); bad = 0;
        }

        /// <summary>One more body, in a place of its own among the players.</summary>
        public static void Mate(int k, Player b) { mates.Add(k); Main.player[k] = b; b.whoAmI = k; b.active = true; b.dead = false; mate_held[k] = new Item(); }
        static void Alone() { foreach (int k in mates) { Main.player[k].GetModPlayer<BotPlayer>().Stop(); Main.player[k].active = false; Main.player[k] = new Player { whoAmI = k }; } mates.Clear(); }

        public static void Leave()
        {
            Alone();
            if (!On) return; UI.Viewer.Follow = false; Bot.Stop(); Settle(); try { if (data != null) As(() => typeof(Player).GetMethod("InternalSavePlayerFile", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { data })); }
            catch (Exception e) { ModContent.GetInstance<TerraBot>().Logger.Error("friend not saved", e); }
            Main.player[Slot].active = false; Main.player[Slot] = new Player { whoAmI = Slot }; On = false;
        }
        public override void PreSaveAndQuit() => Leave();
        public override void OnWorldUnload() => Leave();
        public override void Unload() { On = false; BotLog.Close(); }
    }
}
