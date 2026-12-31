using System;
using System.Diagnostics;
using Terraria;
using Terraria.ModLoader;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>
    /// Runs extra whole game ticks per frame while the bot plays. Enemies, time of day, mining and everything else
    /// speed up together, so nothing in the run changes except how long you wait for it.
    /// </summary>
    [Autoload(Side = ModSide.Client)]
    public class FastForward : ModSystem
    {
        public static int Speed = 1;
        public static float Actual = 1f;
        static ModKeybind key;

        public override void Load()
        {
            key = KeybindLoader.RegisterKeybind(Mod, "FastForward", "F");
            On_Main.DoUpdateInWorld += Extra;
        }

        public override void Unload() { key = null; Speed = 1; }
        public override void OnWorldLoad() => Speed = 1;

        public const int Most = 64;
        /// <summary>1, 2, 4 and so on up to 64, then back to 1.</summary>
        public static void Next() { int n = 1; while (n <= Speed) n *= 2; Speed = n > Most ? 1 : n; }

        /// <summary>Set once a frame is on the screen: only then are more ticks added, or a slow computer would never get to draw one.</summary>
        static bool drawn; static readonly Stopwatch since = Stopwatch.StartNew(), second = Stopwatch.StartNew(); static int ticks;
        public override void PostDrawInterface(Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch) { drawn = true; since.Restart(); }

        public override void PostUpdateInput() { if (!Main.gameMenu && key.JustPressed) Next(); }

        static void Extra(On_Main.orig_DoUpdateInWorld orig, Main self, Stopwatch sw)
        {
            orig(self, sw); ticks++;
            if (second.ElapsedMilliseconds >= 1000) { Actual = ticks / 60f / (second.ElapsedMilliseconds / 1000f); ticks = 0; second.Restart(); }
            if (Speed <= 1 || Main.gameMenu || Main.netMode != Terraria.ID.NetmodeID.SinglePlayer) return;
            if (!drawn && since.ElapsedMilliseconds < 200) return; drawn = false;
            var bot = Main.LocalPlayer.GetModPlayer<BotPlayer>();
            var clock = Stopwatch.StartNew(); double room = Speed <= 8 ? 11 : Math.Min(40, 11 + (Speed - 8) * 0.8);
            // Leave time to draw, and don't race ahead while the bot is still thinking: that would waste game time.
            for (int done = 1; done < Speed && clock.Elapsed.TotalMilliseconds < room && bot.Mode == BotMode.Running && !bot.Runner.Waiting; done++) { orig(self, sw); ticks++; }
        }
    }
}
