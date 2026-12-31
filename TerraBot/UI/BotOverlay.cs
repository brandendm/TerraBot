using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>Menu, status panel, planned path and keys.</summary>
    [Autoload(Side = ModSide.Client)]
    public class BotOverlay : ModSystem
    {
        static ModKeybind control, stop, showPath, menuKey;
        bool pathVisible = true, menuOpen = true, picking, overPanel;

        public override void Load()
        {
            control = KeybindLoader.RegisterKeybind(Mod, "TakeControl", "F6");
            stop = KeybindLoader.RegisterKeybind(Mod, "StopBot", "F7");
            showPath = KeybindLoader.RegisterKeybind(Mod, "ShowPath", "P");
            menuKey = KeybindLoader.RegisterKeybind(Mod, "Menu", "O");
        }

        public override void Unload() { control = stop = showPath = menuKey = null; }

        public override void PostUpdateInput()
        {
            if (Main.gameMenu) return;
            var bot = Buddy.Bot;
            if (control.JustPressed) { bot.ToggleControl(); if (Buddy.On) Viewer.Follow = Buddy.Driving; }
            if (stop.JustPressed && bot.Mode != BotMode.Off) bot.Stop();
            if (menuKey.JustPressed) { menuOpen = !menuOpen; picking = false; }
            if (showPath.JustPressed) pathVisible = !pathVisible;
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int at = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (at < 0) return;
            layers.Insert(at, new LegacyGameInterfaceLayer("TerraBot: Path", () => { DrawPath(); return true; }, InterfaceScaleType.Game));
            layers.Insert(at + 1, new LegacyGameInterfaceLayer("TerraBot: Panel", () => { DrawPanel(); return true; }, InterfaceScaleType.UI));
        }

        static void Box(Rectangle r, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, r, new Rectangle(0, 0, 1, 1), c);

        void DrawPath()
        {
            if (picking) PickSpot();
            var bot = Buddy.Bot;
            if (!pathVisible || bot.Mode != BotMode.Running) return;
            Runner run = bot.Legs;
            for (int k = run.Index; k < Math.Min(run.Steps.Count, run.Index + 80); k++)
            {
                PathStep s = run.Steps[k];
                Color c = s.Kind switch
                {
                    Move.Jump => Color.Yellow, Move.Hook => Color.White, Move.Fall or Move.Drop => Color.DeepSkyBlue, Move.DigDown => Color.OrangeRed,
                    Move.Pillar or Move.Bridge => Color.MediumPurple, _ => Color.LimeGreen
                };
                Vector2 at = new Vector2(s.To.X * 16 + 16, s.To.Y * 16 + 10) - Main.screenPosition;
                Box(new Rectangle((int)at.X - 3, (int)at.Y - 3, 6, 6), c * 0.8f);
                foreach (Point d in s.Digs)
                    if (Grid.Blocks(d.X, d.Y)) Box(Cell(d), Color.OrangeRed * 0.3f);
                if (s.Place is Point pl && !Grid.Support(pl.X, pl.Y)) Box(Cell(pl), Color.MediumPurple * 0.4f);
            }
        }

        static Rectangle Cell(Point t) => new((int)(t.X * 16 - Main.screenPosition.X) + 1, (int)(t.Y * 16 - Main.screenPosition.Y) + 1, 14, 14);

        static void Text(string s, float x, float y, Color c, float scale = 0.8f)
            => Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y), c, scale);

        /// <summary>The same, made smaller if it wouldn't fit.</summary>
        static void Fit(string s, float x, float y, float room, Color c, float scale)
        {
            float wide = FontAssets.MouseText.Value.MeasureString(s).X * scale;
            Text(s, x, y, c, wide > room ? scale * room / wide : scale);
        }

        static void Button(int x, int y, int w, string label, bool on, Action click)
        {
            var b = new Rectangle(x, y, w, 20);
            bool over = b.Contains(Main.mouseX, Main.mouseY);
            Box(b, (over ? new Color(90, 110, 200) : on ? new Color(40, 120, 80) : new Color(55, 65, 130)) * 0.9f);
            Text(label, x + 6, y + 2, Color.White, 0.68f);
            if (!over) return;
            Main.LocalPlayer.mouseInterface = true;
            if (Main.mouseLeft && Main.mouseLeftRelease) { Main.mouseLeftRelease = false; click(); }
        }

        /// <summary>The next click in the world is where the bot goes. Works from the free camera too.</summary>
        void PickSpot()
        {
            Point t = Main.MouseWorld.ToTileCoordinates();
            Box(new Rectangle((int)(t.X * 16 - Main.screenPosition.X), (int)((t.Y - 2) * 16 - Main.screenPosition.Y), 32, 48), Color.Gold * 0.45f);
            Main.LocalPlayer.mouseInterface = true;
            if (overPanel || !Main.mouseLeft || !Main.mouseLeftRelease) return;
            Main.mouseLeftRelease = false;
            picking = false; menuOpen = false;
            Buddy.As(() => Trips.To(t.X, t.Y));
        }

        bool jumping; int asked = -1; uint askedAt; bool sliding;

        /// <summary>1x on the left, 64x on the right, each doubling the same distance. What it really gets depends on the computer.</summary>
        void Slider(int x, int y, int w)
        {
            const int label = 150; int bx = x + label, bw = w - label; float steps = (float)Math.Log2(FastForward.Most);
            string got = Main.netMode != 0 ? "  only alone" : FastForward.Speed > 1 ? $"  (gets {FastForward.Actual:0.#}x)" : "";
            Text($"Speed {FastForward.Speed}x (F){got}", x, y + 2, Color.White, 0.68f);
            Box(new Rectangle(bx, y + 8, bw, 4), new Color(55, 65, 130));
            int at = bx + (int)(Math.Log2(FastForward.Speed) / steps * (bw - 8));
            Box(new Rectangle(bx, y + 8, at - bx + 4, 4), new Color(40, 160, 90));
            Box(new Rectangle(at, y + 2, 8, 16), sliding ? Color.Gold : Color.White);
            bool over = new Rectangle(bx - 4, y, bw + 8, 20).Contains(Main.mouseX, Main.mouseY);
            if (over && Main.mouseLeft && Main.mouseLeftRelease) sliding = true;
            if (!Main.mouseLeft) sliding = false;
            if (over || sliding) Main.LocalPlayer.mouseInterface = true;
            if (sliding) FastForward.Speed = Math.Clamp((int)Math.Round(Math.Pow(2, Math.Clamp((Main.mouseX - bx - 4f) / (bw - 8), 0f, 1f) * steps)), 1, FastForward.Most);
        }

        /// <summary>Which way the second character is, in blocks.</summary>
        static string Where()
        {
            Vector2 d = (Buddy.Me.Center - Main.LocalPlayer.Center) / 16f; return Buddy.Me.dead ? "(dead)" : d.Length() < 40f ? "(here)" : $"({Math.Abs(d.X):0} {(d.X < 0f ? "left" : "right")}, {Math.Abs(d.Y):0} {(d.Y < 0f ? "up" : "down")})";
        }

        void Go(Action trip) { picking = false; menuOpen = false; Buddy.As(trip); }

        void DrawPanel()
        {
            overPanel = false;
            if (Main.playerInventory || Main.mapFullscreen) return;
            var bot = Buddy.Bot;
            Runner r = bot.Runner;
            bool off = bot.Mode == BotMode.Off;

            const int w = 370, x = 20;
            int lines = BotLog.Recent.Count;
            // Closed and idle: just a tab to open it again.
            if (off && !menuOpen)
            {
                int ty = Main.screenHeight - 62;
                overPanel = new Rectangle(x, ty, 130, 20).Contains(Main.mouseX, Main.mouseY);
                Button(x, ty, 130, "TerraBot menu (O)", false, () => menuOpen = true);
                return;
            }

            int timed = !off && bot.FullRun ? 20 : 0, goalH = off ? 0 : 66 + timed, menuH = menuOpen ? 286 : 0, h = 102 + goalH + menuH + lines * 17, y = Main.screenHeight - h - 40;
            var panel = new Rectangle(x, y, w, h);
            overPanel = panel.Contains(Main.mouseX, Main.mouseY);
            if (overPanel) Main.LocalPlayer.mouseInterface = true;
            Box(panel, new Color(20, 24, 45) * 0.8f);

            var time = TimeSpan.FromSeconds(bot.RunTicks / 60.0);
            Color head = bot.Mode == BotMode.Running ? Color.LimeGreen : bot.Mode == BotMode.PlayerControl ? Color.Orange : Color.White;
            Text(bot.Mode switch { BotMode.Running => Buddy.On ? "BOT PLAYING " + Where() : "BOT PLAYING", BotMode.PlayerControl => "YOU HAVE CONTROL", _ => "TERRABOT" }, x + 10, y + (Buddy.On ? 11 : 8), head, Buddy.On ? 0.7f : 0.9f);
            if (bot.RunTicks > 0) Text($"{(int)time.TotalMinutes:00}:{time.Seconds:00}", x + (Buddy.On ? 214 : 205), y + (Buddy.On ? 11 : 8), Color.White, Buddy.On ? 0.7f : 0.9f);
            Button(x + w - 110, y + 8, 100, menuOpen ? "Hide menu (O)" : "Menu (O)", menuOpen, () => { menuOpen = !menuOpen; picking = false; });
            Text(picking ? "Click where the bot should go"
                : off ? bot.Outcome ?? "Pick something for the bot to do"
                : $"{bot.Doing}   hp {Buddy.Me.statLife}   blocks {Pack.FillerCount(Buddy.Me)}   deaths {r.Deaths}",
                x + 10, y + 30, picking || off && bot.Outcome != null ? Color.Gold : Color.LightGray);

            if (!off)
            {
                // What all of it is for, big enough to read from the couch.
                Goals.Goal goal = Goals.Now(bot);
                string next = Goals.Next(goal);
                Box(new Rectangle(x + 10, y + 50, w - 20, 60 + timed), new Color(70, 58, 20) * 0.75f);
                Text(goal.Step > 0 ? $"CURRENT GOAL   {goal.Step} of {Goals.Route.Length}" : "CURRENT GOAL", x + 16, y + 53, Color.Silver, 0.62f);
                if (goal.Step > 0)
                    for (int i = 0; i < Goals.Route.Length; i++)
                        Box(new Rectangle(x + w - 16 - (Goals.Route.Length - i) * 20, y + 57, 17, 5), i + 1 < goal.Step ? Color.LimeGreen : i + 1 == goal.Step ? Color.Gold : new Color(80, 80, 100));
                Fit(goal.Title, x + 16, y + 66, w - 32, Color.Gold, 1f);
                Fit(goal.Progress + (next == null ? "" : (goal.Progress == "" ? "" : "   ") + $"(next: {next})"), x + 16, y + 91, w - 32, Color.White, 0.68f);
                if (timed > 0 && goal.Step > 0)
                {
                    // Averages from the test games only. What is played here never changes them.
                    int left = Goals.Left(bot, goal.Step);
                    Fit(left >= 0 ? $"This goal: {Goals.Clock(left)} left" : $"This goal: {Goals.Clock(-left)} over average", x + 16, y + 111, 180, left >= 0 ? Color.LightGreen : Color.Orange, 0.72f);
                    Fit($"Whole run: {Goals.Clock(Goals.LeftInAll(bot, goal.Step))} left", x + 204, y + 111, 150, Color.LightSkyBlue, 0.72f);
                }
                y += goalH;
            }

            if (!off) Button(x + 10, y + 50, 130, bot.Mode == BotMode.Running ? "Take control (F6)" : "Give it back (F6)", false, () => { bot.ToggleControl(); if (Buddy.On) Viewer.Follow = Buddy.Driving; });
            Slider(x + 10, y + 74, w - 20);
            Button(x + 216, y + 50, 74, "Camera (V)", Viewer.FreeCam, Viewer.ToggleCam);
            Button(x + 296, y + 50, 64, "Light (N)", Viewer.NightVision, () => Viewer.NightVision = !Viewer.NightVision);

            y += 24;
            if (menuOpen && jumping)
            {
                int l = x + 10, my = y + 80;
                Text("Practice. Your bag is swapped for what a run has by then.", l + 2, my, Color.Gold, 0.72f);
                Text("Changes this world and character for good: use new ones.", l + 2, my + 18, Color.Orange, 0.72f);
                for (int i = 0; i < Practice.Points.Length; i++)
                {
                    int k = i; bool sure = asked == i && Main.GameUpdateCount - askedAt < 240 * (uint)Math.Max(1, FastForward.Speed);
                    Button(l, my + 40 + i * 24, 350, sure ? "Sure? Click again" : Practice.Points[i].Name, sure, () => { if (sure) { asked = -1; jumping = false; Go(Practice.Points[k].Jump); } else { asked = k; askedAt = Main.GameUpdateCount; } });
                }
                Button(l, my + 212, 350, "Back", false, () => jumping = false);
            }
            else if (menuOpen)
            {
                int l = x + 10, rr = x + 188, my = y + 80;
                Button(l, my, 172, "Loot the caves", false, () => Go(Trips.Loot));
                Button(rr, my, 172, "Just gear up", false, () => Go(Trips.GearUp));
                Button(l, my + 24, 172, "Run to the west coast", false, () => Go(Trips.West));
                Button(rr, my + 24, 172, "Run to the east coast", false, () => Go(Trips.East));
                Button(l, my + 48, 172, "Coast to coast", false, () => Go(Trips.Cross));
                Button(rr, my + 48, 172, "Back to spawn", false, () => Go(Trips.Home));
                Button(l, my + 72, 172, picking ? "Cancel picking" : "Pick a spot...", picking, () => picking = !picking);
                Button(rr, my + 72, 172, pathVisible ? "Path: shown (P)" : "Path: hidden (P)", pathVisible, () => pathVisible = !pathVisible);
                Button(l, my + 96, 172, "Beat the Eye (from scratch)", false, () => Go(Trips.Eye));
                Button(rr, my + 96, 172, "Fight the Eye here, now", false, () => Go(Trips.EyeNow));
                Button(l, my + 120, 172, "Beat the Eye, then toughen up", false, () => Go(Trips.EyeAndOn));
                Button(rr, my + 120, 172, "Toughen up for hell", false, () => Go(Trips.Strong));
                Button(l, my + 144, 172, "Hell: bridge and guide doll", false, () => Go(Trips.Hell));
                Button(rr, my + 144, 172, "Everything up to the Wall", false, () => Go(Trips.UpToTheWall));
                Button(l, my + 168, 350, "New: on past the Wall, to the Destroyer", false, () => Go(Trips.PastTheWall));
                Button(l, my + 192, 350, "Practice: jump ahead in the run...", false, () => { jumping = true; asked = -1; });
                if (!off) Button(l, my + 216, 350, "Stop the bot (F7)", false, bot.Stop);
                if (!Buddy.On) Button(l, my + 240, 350, "Play with the bot: it joins as a second character", false, () => { if (Buddy.Join()) Go(Trips.UpToTheWall); });
                else { Button(l, my + 240, 172, Viewer.Follow ? "Back to me" : "Watch the bot", Viewer.Follow, Viewer.ToggleFollow); Button(rr, my + 240, 172, "Send the bot away", false, Buddy.Leave); }
                Text($"TerraBot version {Mod.Version}", l + 2, my + 264, Color.Silver, 0.7f);
            }
            for (int i = 0; i < lines; i++)
            {
                string line = BotLog.Recent[i];
                Text(line.Length > 52 ? line[..52] + "..." : line, x + 10, y + 74 + menuH + i * 17, Color.Silver, 0.7f);
            }
        }
    }
}
