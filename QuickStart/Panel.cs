using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;

namespace QuickStart
{
    /// <summary>The panel on the title screen, and the two keys inside a world.</summary>
    [Autoload(Side = ModSide.Client)]
    public class Panel : ModSystem
    {
        static ModKeybind fresh, again, update; static uint askedAt; static bool askedSame;
        static bool list, sure, seen; static int page, start; static readonly HashSet<string> picked = new();
        static string Settings => Path.Combine(Main.SavePath, "QuickStart.txt");
        /// <summary>What happens by itself when the game starts: 0 nothing, 1 the last world, 2 a new one.</summary>
        static int auto; static bool booted;

        public override void Load()
        {
            fresh = KeybindLoader.RegisterKeybind(Mod, "NewWorld", "Home"); again = KeybindLoader.RegisterKeybind(Mod, "SameWorldAgain", "End"); update = KeybindLoader.RegisterKeybind(Mod, "UpdateNow", "PageDown");
            On_Main.DrawVersionNumber += Draw; On_Main.DrawMenu += Beat;
            if (File.Exists(Settings)) try { var a = File.ReadAllText(Settings).Split(' ').Select(int.Parse).ToArray(); auto = a[0]; Works.Size = Math.Clamp(a[1], 0, 2); Works.Evil = Math.Clamp(a[2], -1, 1); Works.Copies = Math.Clamp(a[3], 1, 20); if (a.Length > 4) Updater.Mode = Math.Clamp(a[4], 0, 2); } catch { }
        }
        public override void Unload() { fresh = again = update = null; }
        static void Keep() { try { File.WriteAllText(Settings, $"{auto} {Works.Size} {Works.Evil} {Works.Copies} {Updater.Mode}"); } catch { } }

        static KeyboardState before, now;
        /// <summary>Page Down is the game's own key for the map, and a mod doesn't get a key that is taken: then it is read from the keyboard itself.</summary>
        static bool Hit(ModKeybind bind, Keys own) => bind.JustPressed || bind.GetAssignedKeys().Count == 0 && Main.hasFocus && now.IsKeyDown(own) && !before.IsKeyDown(own);

        public override void PostUpdateInput()
        {
            before = now; now = Keyboard.GetState();
            if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || Main.drawingPlayerChat) return;
            if (!Works.Busy) { if (Hit(update, Keys.PageDown)) Updater.Key(); Updater.Tick(false); }
            for (int k = 0; k < 2; k++)
            {
                bool same = k == 1; if (!Hit(same ? again : fresh, same ? Keys.End : Keys.Home) || Works.Busy) continue;
                if (askedAt != 0 && Main.GameUpdateCount - askedAt < 240 && askedSame == same) { askedAt = 0; Works.Leave(same); return; }
                askedAt = Main.GameUpdateCount; askedSame = same;
                Main.NewText(same ? "Quick Start: press it again to start this world and character over." : "Quick Start: press it again to go to a new world. A \"Quick\" world and character are deleted, others are kept.", 255, 220, 120);
            }
        }

        /// <summary>Runs in every kind of menu, also while a world is being made.</summary>
        static void Beat(On_Main.orig_DrawMenu orig, Main self, GameTime time)
        {
            if (!booted && Main.menuMode == MenuID.Title && !Main.showSplash)
            {
                booted = true; if (!Main.SkipAssemblyLoad) { Main.SkipAssemblyLoad = true; Main.SaveSettings(); }   // the game's own quick start, off by default
                if (!Updater.Returned() && !Keyboard.GetState().IsKeyDown(Keys.LeftShift)) { if (auto == 1) Works.PlayLast(); else if (auto == 2) Works.PlayNew(); }
            }
            Works.Tick(); if (Works.Busy && Main.menuMode == 6) Main.menuMode = 10;   // not to the list of worlds in between
            if (booted && !Works.Busy && Main.menuMode == MenuID.Title) Updater.Tick(true); orig(self, time);
        }

        static void Box(int x, int y, int w, int h, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), c);
        static void Text(string s, float x, float y, Color c, float size = 0.8f, float room = 9999f) { float w = FontAssets.MouseText.Value.MeasureString(s).X * size; if (w > room) size *= room / w; Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y), c, size); }
        static bool Button(int x, int y, int w, string s, bool on = false, bool red = false)
        {
            bool over = Main.mouseX >= x && Main.mouseX < x + w && Main.mouseY >= y && Main.mouseY < y + 24;
            Box(x, y, w, 24, (red ? over ? new Color(200, 60, 60) : new Color(130, 40, 40) : over ? new Color(90, 110, 200) : on ? new Color(40, 120, 80) : new Color(55, 65, 130)) * 0.95f);
            Text(s, x + 7, y + 3, Color.White, 0.75f, w - 14);
            if (!over || !Main.mouseLeft || !Main.mouseLeftRelease || Works.Busy) return false; Main.mouseLeftRelease = false; return true;
        }

        static void Draw(On_Main.orig_DrawVersionNumber orig, Color color, float up)
        {
            orig(color, up);
            if (Works.Busy) { if (Works.Doing != "") Text("Quick Start: " + Works.Doing, 20, 20, Color.Gold, 1f); return; }
            if (Main.menuMode != MenuID.Title) { list = seen = false; return; }
            if (!seen) { seen = true; Works.Refresh(); }
            if (list) List(); else Front();
        }

        static void Front()
        {
            const int x = 20, y = 20, w = 330; Box(x, y, w, 340, new Color(20, 24, 45) * 0.85f); int l = x + 10, t = y + 34, full = w - 20;
            Text("QUICK START", l, y + 8, Color.Gold, 0.95f);
            Text(Terraria.ModLoader.ModLoader.TryGetMod("TerraBot", out var bot) ? $"TerraBot {bot.Version}" : "TerraBot is off", l + 170, y + 11, Color.White, 0.8f, 150);
            if (Button(l, t, full, "Play: new world, new character")) Works.PlayNew();
            if (Button(l, t + 28, full, "Play: where I was last")) Works.PlayLast();
            if (Button(l, t + 66, 152, "Size: " + new[] { "small", "medium", "large" }[Works.Size])) { Works.Size = (Works.Size + 1) % 3; Keep(); }
            if (Button(l + 158, t + 66, 152, "Evil: " + (Works.Evil < 0 ? "random" : Works.Evil == 0 ? "corruption" : "crimson"))) { Works.Evil = Works.Evil == 1 ? -1 : Works.Evil + 1; Keep(); }
            Text($"How many: {Works.Copies}", l + 2, t + 97, Color.White, 0.8f);
            if (Button(l + 158, t + 94, 73, "less") && Works.Copies > 1) { Works.Copies--; Keep(); }
            if (Button(l + 237, t + 94, 73, "more") && Works.Copies < 20) { Works.Copies++; Keep(); }
            if (Button(l, t + 122, 100, "Worlds")) Works.Make(true, false);
            if (Button(l + 105, t + 122, 100, "Characters")) Works.Make(false, true);
            if (Button(l + 210, t + 122, 100, "Both")) Works.Make(true, true);
            if (Button(l, t + 160, full, $"Delete, reset, play ({Main.WorldList.Count} worlds, {Main.PlayerList.Count} characters)...")) { list = true; sure = false; page = 0; picked.Clear(); }
            if (Button(l, t + 188, full, "When the game starts: " + new[] { "show this menu", "last world", "new world and character" }[auto], auto > 0)) { auto = (auto + 1) % 3; Keep(); }
            if (Button(l, t + 216, full, "Updates: " + new[] { "off", "by themselves, on this screen", "by themselves, right away" }[Updater.Mode] , Updater.Mode > 0)) { Updater.Mode = (Updater.Mode + 1) % 3; Keep(); }
            Text(Works.Trouble != "" ? Works.Trouble : "In a world: Home twice for a new one, End twice to start it over.", l, t + 250, Works.Trouble != "" ? Color.Orange : Color.Silver, 0.7f, full);
            Text(Updater.State, l, t + (auto > 0 ? 282 : 268), Color.LightGreen, 0.7f, full);
            if (auto > 0) Text("Hold left Shift while it starts to stay in the menu.", l, t + 266, Color.Silver, 0.7f, full);
        }

        static void List()
        {
            int x = 20, y = 20, w = Math.Min(700, Main.screenWidth - 40), rows = Math.Clamp((Main.screenHeight - 220) / 26, 4, 22), half = (w - 30) / 2; Box(x, y, w, rows * 26 + 142, new Color(20, 24, 45) * 0.95f);
            var ps = Main.PlayerList; var ws = Main.WorldList; int pages = Math.Max(1, (Math.Max(ps.Count, ws.Count) + rows - 1) / rows); page = Math.Clamp(page, 0, pages - 1);
            Text($"Characters ({ps.Count})", x + 12, y + 8, Color.Gold, 0.85f); Text($"Worlds ({ws.Count})", x + 20 + half, y + 8, Color.Gold, 0.85f);
            for (int i = 0; i < rows; i++)
            {
                int k = page * rows + i, ry = y + 34 + i * 26;
                if (k < ps.Count) Row(ps[k].Path, ps[k].Name, x + 10, ry, half);
                if (k < ws.Count) Row(ws[k].Path, $"{ws[k].Name}   {(ws[k].WorldSizeX <= 4200 ? "small" : ws[k].WorldSizeX <= 6400 ? "medium" : "large")}{(ws[k].IsHardMode ? ", hardmode" : "")}", x + 20 + half, ry, half);
            }
            var pp = ps.Where(p => picked.Contains(p.Path)).ToList(); var pw = ws.Where(q => picked.Contains(q.Path)).ToList(); int b = y + 40 + rows * 26, third = (w - 30) / 3, n = pp.Count + pw.Count;
            if (Button(x + 10, b, third, "Pick everything called \"Quick\"")) { sure = false; foreach (var p in ps) if (Works.Ours(p.Name)) picked.Add(p.Path); foreach (var q in ws) if (Works.Ours(q.Name)) picked.Add(q.Path); }
            if (Button(x + 15 + third, b, third, "Pick nothing")) { sure = false; picked.Clear(); }
            if (Button(x + 20 + 2 * third, b, third, $"Page {page + 1} of {pages}")) page = (page + 1) % pages;
            if (pp.Count == 1 && pw.Count == 1 && pw[0].IsValid && Button(x + 10, b + 30, third, "Play these two")) { Works.Play(pp[0], pw[0]); list = false; }
            if (n > 0 && Button(x + 15 + third, b + 30, third, sure && start == 1 ? $"Sure? Reset {n}" : $"Reset {n}", false, true)) { if (sure && start == 1) { Works.Reset(pp, pw.Where(q => q.IsValid).ToList()); Done(); } else { sure = true; start = 1; } }
            if (n > 0 && Button(x + 20 + 2 * third, b + 30, third, sure && start == 2 ? $"Sure? Delete {n}" : $"Delete {n}", false, true)) { if (sure && start == 2) { Works.Delete(pp, pw); picked.Clear(); sure = false; } else { sure = true; start = 2; } }
            if (Button(x + 10, b + 60, w - 20, "Back")) list = false;
        }
        static void Done() { picked.Clear(); sure = false; list = false; }
        static void Row(string path, string name, int x, int y, int w) { if (Button(x, y, w, name, picked.Contains(path))) { sure = false; if (!picked.Remove(path)) picked.Add(path); } }
    }
}
