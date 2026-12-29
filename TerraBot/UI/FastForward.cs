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

        public static void Next() => Speed = Speed >= 8 ? 1 : Speed * 2;

        public override void PostUpdateInput() { if (!Main.gameMenu && key.JustPressed) Next(); }

        static void Extra(On_Main.orig_DoUpdateInWorld orig, Main self, Stopwatch sw)
        {
            orig(self, sw);
            if (Speed <= 1 || Main.gameMenu || Main.netMode != Terraria.ID.NetmodeID.SinglePlayer) { Actual = 1f; return; }
            var bot = Main.LocalPlayer.GetModPlayer<BotPlayer>();
            var clock = Stopwatch.StartNew();
            int done = 1;
            // Leave time to draw, and don't race ahead while the bot is still thinking: that would waste game time.
            while (done < Speed && clock.Elapsed.TotalMilliseconds < 11 && bot.Mode == BotMode.Running && !bot.Runner.Waiting)
            {
                orig(self, sw);
                done++;
            }
            Actual += (done - Actual) * 0.05f;
        }
    }
}
