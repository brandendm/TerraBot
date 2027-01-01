using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Graphics.Light;
using Terraria.ModLoader;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>
    /// For the person watching: everything fully lit, and a camera that can leave the player.
    /// Only changes what is drawn. The bot never sees any of this.
    /// </summary>
    [Autoload(Side = ModSide.Client)]
    public class Viewer : ModSystem
    {
        public static bool NightVision = true, FreeCam, Follow;
        /// <summary>The view stays on the bot when it plays as a second character.</summary>
        public static void ToggleFollow() { Follow = !Follow; FreeCam = false; }
        static ModKeybind lightKey, camKey;
        static Vector2 eye;          // centre of the view, world pixels
        static Vector2? dragFrom;
        static uint lastMove;

        public override void Load()
        {
            lightKey = KeybindLoader.RegisterKeybind(Mod, "NightVision", "N");
            camKey = KeybindLoader.RegisterKeybind(Mod, "FreeCam", "V");
            On_TileLightScanner.GetTileLight += FullLight;
        }

        public override void Unload() { lightKey = camKey = null; FreeCam = false; }
        public override void OnWorldLoad() => FreeCam = Follow = false;

        static void FullLight(On_TileLightScanner.orig_GetTileLight orig, TileLightScanner self, int x, int y, out Vector3 light)
        {
            orig(self, x, y, out light);
            if (NightVision && !Main.gameMenu) light = Vector3.Max(light, Vector3.One);
        }

        /// <summary>The sky and far background are lit separately from the tiles.</summary>
        public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
        {
            if (!NightVision || Main.gameMenu) return;
            tileColor = Color.White;
            backgroundColor = new Color(Math.Max((int)backgroundColor.R, 150), Math.Max((int)backgroundColor.G, 150), Math.Max((int)backgroundColor.B, 165));
        }

        public static void ToggleCam() { FreeCam = !FreeCam; eye = Cinema.On ? Cinema.Eye : Crowd.On ? Crowd.Eye : Follow ? Buddy.Shown.Center : Main.LocalPlayer.Center; dragFrom = null; }

        /// <summary>The free camera to another place: the next race begins somewhere else.</summary>
        public static void Look(Vector2 at) => eye = at;

        public override void PostUpdateInput()
        {
            if (Main.gameMenu) return;
            if (lightKey.JustPressed) NightVision = !NightVision;
            if (camKey.JustPressed) ToggleCam();
        }

        public override void ModifyScreenPosition()
        {
            if (Cinema.On && !FreeCam && !Main.gameMenu) { Main.screenPosition = Cinema.Eye - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f; return; }
            if (Crowd.On && !FreeCam && !Main.gameMenu && Crowd.Eye != default) { Main.screenPosition = Crowd.Eye - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f; return; }
            if (Follow && !Buddy.Driving && !FreeCam && Buddy.On && !Main.gameMenu) { Main.screenPosition = Buddy.Shown.Center - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f; return; }
            if (!FreeCam || Main.gameMenu) return;
            // Drawing can run more often than the game ticks; move once per tick so the speed stays the same.
            if (lastMove != Main.GameUpdateCount) { lastMove = Main.GameUpdateCount; Move(); }
            float w = Main.screenWidth * 0.5f, h = Main.screenHeight * 0.5f;
            eye.X = MathHelper.Clamp(eye.X, 660f + w, Main.maxTilesX * 16f - 660f - w);
            eye.Y = MathHelper.Clamp(eye.Y, 660f + h, Main.maxTilesY * 16f - 660f - h);
            Main.screenPosition = eye - new Vector2(w, h);
        }

        static void Move()
        {
            if (!Main.hasFocus) return;
            var mouse = Mouse.GetState();
            if (mouse.MiddleButton == ButtonState.Pressed)
            {
                var now = new Vector2(mouse.X, mouse.Y);
                if (dragFrom is Vector2 was) eye -= (now - was) / Main.GameViewMatrix.Zoom.X;
                dragFrom = now;
            }
            else dragFrom = null;

            if (Main.drawingPlayerChat || Main.editSign || Main.editChest || Main.blockInput) return;
            KeyboardState k = Keyboard.GetState();
            // WASD still belongs to the character while the player has control. With the bot as a second character the own one waits while the camera flies.
            bool wasd = Buddy.On || Crowd.On || Cinema.On || Main.LocalPlayer.GetModPlayer<BotPlayer>().Mode == BotMode.Running;
            var d = Vector2.Zero;
            if (k.IsKeyDown(Keys.Left) || wasd && k.IsKeyDown(Keys.A)) d.X--;
            if (k.IsKeyDown(Keys.Right) || wasd && k.IsKeyDown(Keys.D)) d.X++;
            if (k.IsKeyDown(Keys.Up) || wasd && k.IsKeyDown(Keys.W)) d.Y--;
            if (k.IsKeyDown(Keys.Down) || wasd && k.IsKeyDown(Keys.S)) d.Y++;
            if (d == Vector2.Zero) return;
            d.Normalize();
            eye += d * (k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift) ? 60f : 18f);
        }
    }
}
