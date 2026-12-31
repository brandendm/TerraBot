using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>
    /// The bot as the second player in somebody's world: two windows on one computer. The game takes no keys in a window that is not in front, asks the server which bosses are dead,
    /// and slows a window in the background down. With one player none of this does anything.
    /// </summary>
    [Autoload(Side = ModSide.Client)]
    public class Together : ModSystem
    {
        static bool Guest => Main.netMode == NetmodeID.MultiplayerClient;
        static bool hard, worm;

        public override void Load() => On_Player.ResetControls += Hold;
        public override void OnWorldLoad() { hard = true; worm = false; }

        /// <summary>In front the game asks the bot right after this. In the background it would leave it at "no key pressed".</summary>
        static void Hold(On_Player.orig_ResetControls orig, Player p)
        {
            orig(p);
            if (!Guest || Main.hasFocus || Main.gameMenu || p.whoAmI != Main.myPlayer) return;
            var bot = p.GetModPlayer<BotPlayer>(); if (bot.Mode == BotMode.Running) bot.SetControls();
        }

        /// <summary>Alone it hears of a kill at once. As a guest it sees the boss go, and the world say so.</summary>
        public override void PostUpdateEverything()
        {
            if (!Guest) return; var bot = Main.LocalPlayer.GetModPlayer<BotPlayer>();
            if (bot.Mode == BotMode.Running && Main.instance.InactiveSleepTime != TimeSpan.Zero) Main.instance.InactiveSleepTime = TimeSpan.Zero;
            if (Main.hardMode && !hard && bot.Wall is { } f) f.End("defeated", true); hard = Main.hardMode;
            bool w = NPC.AnyNPCs(NPCID.TheDestroyer); if (w) worm = true; else if (worm && NPC.downedMechBoss1) { worm = false; if (bot.Job is Core.Bosses.DestroyerFight d) d.Killed(); }
        }
    }
}
