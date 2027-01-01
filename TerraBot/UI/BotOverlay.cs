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
            if (Main.gameMenu || Picker.Typing) return;   // letters belong to the search
            var bot = Buddy.Bot;
            if (control.JustPressed && !Duel.On) bot.ToggleControl();
            if (stop.JustPressed) { if (RealView.Open) { RealView.Open = false; Lab.Open = true; } else if (Cinema.On) { Cinema.Stop(); if (!RealView.Return()) Cinema.Shelf = true; } else if (Journey.On || Crowd.On || Duel.On) Lab.Home(); else if (bot.Mode != BotMode.Off) bot.Stop(); }
            if (menuKey.JustPressed && Picker.Open) Picker.Stop(); else if (menuKey.JustPressed && (Lab.Open || Morgue.Open || Ladder.Open)) Lab.Open = Morgue.Open = Ladder.Open = false; else if (menuKey.JustPressed) { menuOpen = !menuOpen; picking = false; }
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
            if (Cinema.On) { Cinema.World(); return; } if (Crowd.On) { CrowdView.World(); return; } if (picking) PickSpot(); if (Duel.On) DrawFlags();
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

        static void Line(Vector2 from, float length, float thick, float turn, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, from, new Rectangle(0, 0, 1, 1), c, turn, new Vector2(0f, 0.5f), new Vector2(length, thick), SpriteEffects.None, 0f);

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
            Fit(label, x + 6, y + 2, w - 10, Color.White, 0.68f);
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
            Vector2 d = (Buddy.Me.Center - Buddy.You.Center) / 16f; return Buddy.Me.dead ? "(dead)" : d.Length() < 40f ? "(here)" : $"({Math.Abs(d.X):0} {(d.X < 0f ? "left" : "right")}, {Math.Abs(d.Y):0} {(d.Y < 0f ? "up" : "down")})";
        }

        void Go(Action trip) { picking = false; menuOpen = false; Buddy.As(trip); }

        bool daring; int arming = -1, armed = -1; bool alone;
        /// <summary>The next flag, and the bot as it was at this moment of its own turn.</summary>
        static void DrawFlags()
        {
if (Duel.Next is Point f)
            {
                // A pole with a cloth that waves, taller than a player, and a pillar of light over it.
                int fx = (int)(f.X * 16 + 14 - Main.screenPosition.X), fy = (int)(f.Y * 16 + 16 - Main.screenPosition.Y); float glow = 0.55f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 4f);
                Box(new Rectangle(fx - 14, fy - 900, 32, 900), Color.Gold * (0.18f * glow)); Box(new Rectangle(fx, fy - 84, 4, 84), Color.White); for (int i = 0; i < 10; i++) Box(new Rectangle(fx + 4 + i * 5, fy - 84 + (int)(3f * Math.Sin(Main.GlobalTimeWrappedHourly * 6f + i * 0.6f)), 5, 30), Color.Lerp(Color.Gold, Color.OrangeRed, i / 14f));
                Text($"{Duel.Got + 1} of {Duel.Flag.Length}", fx + 8, fy - 78, Color.Black, 0.8f);
            }
            if (Duel.Goal is Vector2 to && (Duel.Hands || Duel.Now is Duel.Phase.BotPlays or Duel.Phase.BotCount or Duel.Phase.Between))
            {
                Vector2 c = Buddy.Shown.Center, d = to - c; float far = d.Length(); if (far > 96f)
                {
                    d /= far; Vector2 tip = c + d * 130f - Main.screenPosition; float turn = (float)Math.Atan2(d.Y, d.X); Line(c + d * 60f - Main.screenPosition, 62f, 10f, turn, Color.Black * 0.6f); Line(c + d * 62f - Main.screenPosition, 58f, 6f, turn, Color.Gold);
                    foreach (int s in new[] { -1, 1 }) { Line(tip, 34f, 10f, turn + s * 2.5f, Color.Black * 0.6f); Line(tip, 32f, 6f, turn + s * 2.5f, Color.Gold); }
                    string many = $"{far / 16f:0} blocks"; Text(many, tip.X + d.X * 34f - 34f, tip.Y + d.Y * 26f - 10f, Color.Gold, 0.95f);
                }
            }
            Ring.Heads(); foreach (var r in Duel.Race) { Vector2 g = r.Body.Top - Main.screenPosition; if (!r.Dead && g.X > -60 && g.X < Main.screenWidth + 60 && g.Y > -20 && g.Y < Main.screenHeight + 60) Text(r.Name, g.X - 18, g.Y - 22, r.Tint, 0.8f); }
            if (Duel.Now == Duel.Phase.YouPlay && Duel.Clock < Duel.Trail.Count) { Vector2 g = Duel.Trail[Duel.Clock] - Main.screenPosition; Box(new Rectangle((int)g.X, (int)g.Y, 20, 42), Color.LimeGreen * 0.45f); }
        }

        /// <summary>Up in the middle: whose turn, the clock, the time to beat.</summary>
        void DrawDuel()
        {
            const int w = 520; int x = (Main.screenWidth - w) / 2, y = 70; bool wait = Duel.Now is Duel.Phase.Between or Duel.Phase.Done; bool fast = Duel.Now is Duel.Phase.BotCount or Duel.Phase.BotPlays; int h = wait ? 150 : 118; Box(new Rectangle(x, y, w, h), new Color(20, 24, 45) * 0.85f);
            if (new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY)) Main.LocalPlayer.mouseInterface = true;
            Ring.Row(y + h + 4); Ring.Bosses(y + h + 40); Ring.After(y + h + 40); Ring.Team(y + h + 70);
            if (Duel.Race.Count > 1 && !Duel.Netted)
            {
                // The order they are in, on the left.
                int bx = 20, by = Math.Max(y + h + 10, Main.screenHeight / 2 - 120), row = 0, bh = 58 + 22 * Duel.Race.Count; Box(new Rectangle(bx, by, 250, bh), new Color(20, 24, 45) * 0.85f); if (new Rectangle(bx, by, 250, bh).Contains(Main.mouseX, Main.mouseY)) Main.LocalPlayer.mouseInterface = true; Text("The race", bx + 10, by + 6, Color.Gold, 0.9f);
                foreach (var r in Duel.Standing) { Text($"{row + 1}. {r.Name}: {(r.Won ? "all five, " + Duel.Time(r.End) : r.Dead ? $"{r.Got} flags, died" : r.End > 0 ? $"{r.Got} flags, stuck" : $"{r.Got} flags")}{(r == Duel.Watched && !wait ? "  <" : "")}", bx + 10, by + 28 + row * 22, r.Dead ? r.Tint * 0.6f : r.Tint, 0.8f); row++; }
                if (!wait) Button(bx + 10, by + bh - 28, 230, "Watch the next one", false, Duel.WatchNext);
            }
            string head = Duel.Now switch { Duel.Phase.BotCount => $"THE BOT STARTS IN {Duel.Count / 60 + 1}", Duel.Phase.BotPlays => Duel.Race.Count > 1 ? $"{Duel.Race.Count} NETWORKS {(Duel.Netted ? "TOGETHER" : "RACE")}" : Duel.Netted || Duel.Moving ? "THE NETWORK PLAYS" : "THE BOT'S TURN", Duel.Phase.Between => "NOW YOU", Duel.Phase.YouCount => $"YOU START IN {Duel.Count / 60 + 1}", Duel.Phase.YouPlay => Duel.Calm ? "READY WHEN YOU ARE" : "YOUR TURN", _ => Duel.Result };
            Text(head, x + 14, y + 10, Duel.Now == Duel.Phase.Done ? Color.Gold : Duel.Hands ? Color.Orange : Color.LimeGreen, 1.1f); Fit((Duel.Mine ? Own.Title : Duel.Moving ? Moves.Label : Duel.Netted ? "The Twins: " + Brain.Label + (Brain.Here.TryGetValue(Brain.Label, out var ty) ? $". Won {ty.Won} of {ty.Fights} here" : "") : Duel.What.Name) + (Duel.What.Key is "twins" or "prime" ? ": " + Duel.Weapons[Duel.Hands || Duel.Now == Duel.Phase.Done || Duel.Weapons[Duel.Weapon].Same ? Duel.Weapon : 0].Name + ", " + Duel.Arenas[Duel.Place].Name : ""), x + 14, y + 38, Duel.Next is null && Duel.Ahead == "" ? w - 28 : 250, Color.White, 0.85f);
            if (!wait) Text(Duel.Time(Duel.Clock), x + w - 110, y + 10, Color.White, 1.1f);
            if (!Duel.Hands) Button(x + w - 216, wait ? y + 10 : y + 62, 106, "Free cam (V)", Viewer.FreeCam, Viewer.ToggleCam);
            if (Duel.Calm) Fit("Look around. The boss comes when you summon it, and only then the clock starts.", x + 14, y + 62, w - 130, Color.LightGray, 0.75f); else if (Duel.Hands && Duel.Solo) Text("Practice", x + 14, y + 62, Color.LightGray, 0.75f); else if (Duel.Hands) Text("Bot: " + Duel.Say(Duel.Bots), x + 14, y + 62, Color.LightGray, 0.75f); else if (!wait) Fit(Viewer.FreeCam ? "W A S D or arrows to fly, Shift for faster, middle mouse to drag." : Duel.What.Rule, x + 14, y + 62, w - 236, Color.LightGray, 0.75f);
            if (Duel.Next is Point f) { Vector2 d = new Vector2(f.X * 16 + 16, f.Y * 16) - (Duel.Race.Count > 1 ? Buddy.Shown : Main.LocalPlayer).Center; Text($"Flag {Duel.Got + 1}: {Math.Abs(d.X) / 16:0} {(d.X < 0 ? "left" : "right")}, {Math.Abs(d.Y) / 16:0} {(d.Y < 0 ? "up" : "down")}", x + 270, y + 40, Color.Gold, 0.75f); }
            else if (!wait && Duel.Ahead != "") Text(Duel.Ahead, x + 270, y + 40, Color.Gold, 0.75f);
            if (fast) Slider(x + 14, y + 90, w - 28); else if (!wait) { Button(x + 14, y + 90, 160, "Restart my turn", false, Duel.YourTurn); if (Duel.Calm) Button(x + 184, y + 90, 200, "SUMMON THE BOSS", true, Duel.Summon); else if (Duel.Try > 1) Text($"Try {Duel.Try}", x + 184, y + 92, Color.Silver, 0.75f); }
            if (!wait) { Button(x + w - 104, y + 62, 94, (Duel.Netted || Duel.Moving) && fast ? "Stop (F7)" : "Give up (F7)", false, Lab.Home); return; }
            if (Duel.Netted || Duel.Moving) Button(x + 434, y + 116, 78, Brain.Again ? "Again: yes" : "Again: no", Brain.Again, () => Brain.Again = !Brain.Again);
            if (!Duel.Solo) Text("Bot: " + Duel.Say(Duel.Bots), x + 14, y + 62, Color.LimeGreen, 0.8f); if (Duel.Now == Duel.Phase.Done) Text("You: " + Duel.Say(Duel.Yours), x + 14, y + 84, Color.Orange, 0.8f); else Fit(Duel.What.Rule, x + 14, y + 84, w - 28, Color.LightGray, 0.75f);
            Button(x + 14, y + 116, 200, Duel.Now == Duel.Phase.Done ? "Let me try again" : "Start my turn", true, Duel.YourTurn); Button(x + 226, y + 116, 200, Duel.Netted || Duel.Moving ? "Back to the menu (F7)" : "Back to my world (F7)", false, Lab.Home);
        }

        void DrawPanel()
        {
            Aid.Draw(); if (RealView.Open) { if (Main.playerInventory || Main.mapFullscreen) RealView.Open = false; else { Haven.Hold(); RealView.Draw(); return; } } { var run = Buddy.Bot; if (!Duel.On && !Crowd.On && !Journey.On && !Cinema.On && !Lab.Open) RealView.InRun(run); } overPanel = false; if (Journey.On) { if (Main.playerInventory || Main.mapFullscreen) Journey.Stop(); else { Haven.Hold(); JourneyView.Draw(); return; } } if (Cinema.On) { Cinema.Panel(); return; } if (Cinema.Shelf && !Crowd.On && !Duel.On) { if (Main.playerInventory || Main.mapFullscreen) Cinema.Shelf = false; else { Haven.Hold(); Cinema.Page(); return; } } if (Crowd.On) { Picker.Stop(); Lab.Open = Morgue.Open = Ladder.Open = false; CrowdView.Panel(); return; } if (Duel.On) { Picker.Stop(); Lab.Open = Morgue.Open = Ladder.Open = false; DrawDuel(); return; }
            if (Morgue.Open) { if (Main.playerInventory || Main.mapFullscreen) Morgue.Open = false; else { Haven.Hold(); try { Morgue.Draw(); } catch (Exception e) { Morgue.Open = false; ModContent.GetInstance<TerraBot>().Logger.Warn("the page of deaths could not be drawn", e); } return; } }
            if (Ladder.Open) { if (Main.playerInventory || Main.mapFullscreen) Ladder.Open = false; else { Haven.Hold(); try { Ladder.Draw(); } catch (Exception e) { Ladder.Open = false; ModContent.GetInstance<TerraBot>().Logger.Warn("the page of stages could not be drawn", e); } return; } }
            if (Lab.Open) { if (Main.playerInventory || Main.mapFullscreen) Lab.Open = false; else { Haven.Hold(); try { Lab.Draw(); } catch (Exception e) { Lab.Open = false; ModContent.GetInstance<TerraBot>().Logger.Warn("the page of the network could not be drawn", e); } return; } }
            if (Picker.Open) { if (Main.playerInventory || Main.mapFullscreen) Picker.Stop(); else { Haven.Hold(); try { Picker.Draw(); } catch (Exception e) { Picker.Stop(); ModContent.GetInstance<TerraBot>().Logger.Warn("the picker could not be drawn", e); } return; } }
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

            int timed = !off && bot.FullRun ? 20 : 0, goalH = off ? 0 : 66 + timed, menuH = menuOpen ? 310 : 0, h = 102 + goalH + menuH + lines * 17, y = Main.screenHeight - h - 40;
            var panel = new Rectangle(x, y, w, h);
            overPanel = panel.Contains(Main.mouseX, Main.mouseY);
            if (overPanel) Main.LocalPlayer.mouseInterface = true;
            Box(panel, new Color(20, 24, 45) * 0.8f);

            var time = TimeSpan.FromSeconds(bot.RunTicks / 60.0);
            Color head = bot.Mode == BotMode.Running ? Color.LimeGreen : bot.Mode == BotMode.PlayerControl ? Color.Orange : Color.White;
            Text(bot.Mode switch { BotMode.Running => Buddy.On ? "BOT PLAYING " + Where() : "BOT PLAYING", BotMode.PlayerControl => Buddy.On ? "YOU ARE THE BOT" : "YOU HAVE CONTROL", _ => "TERRABOT" }, x + 10, y + (Buddy.On ? 11 : 8), head, Buddy.On ? 0.7f : 0.9f);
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

            if (!off) Button(x + 10, y + 50, 130, bot.Mode == BotMode.Running ? "Take control (F6)" : "Give it back (F6)", false, bot.ToggleControl);
            Slider(x + 10, y + 74, w - 20);
            if (bot.Mode == BotMode.Running && !Duel.On) Button(x + w - 118, y - 30, 118, "THAT WAS DUMB", true, () => Habits.Dumb(bot));
            Button(x + 216, y + 50, 74, "Camera (V)", Viewer.FreeCam, Viewer.ToggleCam);
            Button(x + 296, y + 50, 64, "Light (N)", Viewer.NightVision, () => Viewer.NightVision = !Viewer.NightVision);

            y += 24;
            if (menuOpen && (daring || jumping)) Haven.Hold();
            if (menuOpen && daring && arming >= 0 && armed >= 0)
            {
                int l = x + 10, my = y + 80; Text("Pick the arena", l + 2, my, Color.Gold, 0.78f); Text("All are 600 blocks long with seven floors.", l + 2, my + 18, Color.Silver, 0.72f);
                for (int i = 0; i < Duel.Arenas.Length; i++) { int k = i; Button(l, my + 40 + i * 24, 350, $"{Duel.Arenas[i].Name}: {Duel.Arenas[i].What}", false, () => { int t = arming, g = armed; arming = armed = -1; daring = menuOpen = false; Duel.Begin(t, g, k, alone); }); }
                Button(l, my + 184, 350, alone ? "Who: just me, for practice (click to change)" : "Who: the bot first, then me (click to change)", alone, () => alone = !alone);
                Button(l, my + 212, 350, "Back", false, () => armed = -1);
            }
            else if (menuOpen && daring && arming >= 0)
            {
                int l = x + 10, my = y + 80; Text($"{Duel.Tests[arming].Name}: pick your weapon", l + 2, my, Color.Gold, 0.78f); Text("What one can have by then. Armor fits the weapon.", l + 2, my + 18, Color.Silver, 0.72f);
                for (int i = 0; i < Duel.Weapons.Length; i++) { int k = i; Button(l, my + 40 + i * 24, 350, $"{Duel.Weapons[i].Name}: {Duel.Weapons[i].What}", false, () => armed = k); }
                Button(l, my + 212, 350, "Back", false, () => arming = -1);
            }
            else if (menuOpen && daring)
            {
                int l = x + 10, my = y + 80; Text("The bot goes first, then you: same start, same bag.", l + 2, my, Color.Gold, 0.72f); Text("Your character and world are put back afterwards.", l + 2, my + 18, Color.Silver, 0.72f); int at = 0;
                foreach (int i in System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Range(0, Duel.Tests.Length - 3), i => Duel.Wins(Duel.Tests[i].Key).Master))
                { int k = i; var v = Duel.Wins(Duel.Tests[i].Key); Button(l, my + 40 + at++ * 24, 350, $"{Duel.Tests[i].Name}   you {v.You}, bot {v.Bot}{(v.Master ? "   (mastered)" : "")}", false, () => { if (Duel.Armed(k)) { arming = k; return; } daring = false; menuOpen = false; Duel.Begin(k); }); }
                Button(l, my + 40 + at * 24, 350, "BUILD YOUR OWN FIGHT: any boss, any gear...", true, () => { daring = menuOpen = false; Picker.Open = true; });
                Button(l, my + 212, 350, "Back", false, () => daring = false);
            }
            else if (menuOpen && jumping)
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
                Button(rr, my + 192, 172, "Challenge the bot...", false, () => daring = true); Button(l, my + 192, 172, "Practice: jump ahead...", false, () => { jumping = true; asked = -1; });
                Button(l + 118, my + 264, 112, "What kills it", true, () => { menuOpen = false; Morgue.Open = true; }); Button(l + 236, my + 264, 114, "Stages, costs", true, () => { menuOpen = false; Ladder.Open = true; }); Button(l, my + 264, 112, "Neural network", true, () => { menuOpen = false; Lab.Open = true; });
                if (!off) Button(l, my + 216, 350, "Stop the bot (F7)", false, bot.Stop);
                if (!Buddy.On) Button(l, my + 240, 350, "Play with the bot: it joins as a second character", false, () => { if (Buddy.Join()) Go(Trips.UpToTheWall); });
                else { Button(l, my + 240, 112, Viewer.Follow ? "Back to me" : "Watch the bot", Viewer.Follow, Viewer.ToggleFollow); Button(l + 118, my + 240, 112, "Go to the bot", false, Buddy.GoTo); Button(l + 236, my + 240, 114, "Send it away", false, Buddy.Leave); }
                Text($"TerraBot version {Mod.Version}", l + 2, my + 288, Color.Silver, 0.7f);
            }
            for (int i = 0; i < Math.Min(lines, BotLog.Recent.Count); i++)   // a click further up may have emptied it
            {
                string line = BotLog.Recent[i];
                Text(line.Length > 52 ? line[..52] + "..." : line, x + 10, y + 74 + menuH + i * 17, Color.Silver, 0.7f);
            }
        }
    }
}
