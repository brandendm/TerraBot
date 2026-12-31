using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>What kills the bot, the worst first: in the test games and on this computer.</summary>
    public static class Morgue
    {
        public static bool Open; static bool here; static int top, kind;
        static void Box(int x, int y, int w, int h, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), new Rectangle(0, 0, 1, 1), c);
        static void Text(string s, float x, float y, Color c, float size = 0.75f, float room = 9999f) { float w = FontAssets.MouseText.Value.MeasureString(s).X * size; if (w > room) size *= room / w; Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y), c, size); }
        static bool Button(int x, int y, int w, string s, bool on = false) { bool over = new Rectangle(x, y, w, 24).Contains(Main.mouseX, Main.mouseY); Box(x, y, w, 24, (over ? new Color(90, 110, 200) : on ? new Color(40, 120, 80) : new Color(55, 65, 130)) * 0.95f); Text(s, x + 7, y + 3, Color.White, 0.75f, w - 12); if (!over || !Main.mouseLeft || !Main.mouseLeftRelease) return false; Main.mouseLeftRelease = false; return true; }

        public static void Draw()
        {
            const int w = 760, row = 38; int rows = Math.Clamp((Main.screenHeight - 260) / row, 5, 11), h = 150 + rows * row, x = (Main.screenWidth - w) / 2, y = Math.Max(6, (Main.screenHeight - h) / 2); bool inside = new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY); if (inside) Main.LocalPlayer.mouseInterface = true; PlayerInput.LockVanillaMouseScroll("TerraBot/Morgue");
            Box(x - 2, y - 2, w + 4, h + 4, new Color(110, 125, 200) * 0.8f); Box(x, y, w, h, new Color(20, 24, 45) * 0.97f); Text("What kills the bot", x + 14, y + 10, Color.Gold, 1f); if (Button(x + w - 74, y + 10, 60, "Close")) { Open = false; return; }
            var b = here ? Deaths.Here : Deaths.Tests; if (Button(x + 14, y + 44, 180, $"Test games ({Deaths.Tests.Games})", !here)) { here = false; top = 0; } if (Button(x + 200, y + 44, 180, "On this computer", here)) { here = true; top = 0; }
            for (int i = 0; i < 3; i++) if (Button(x + 440 + i * 104, y + 44, 100, new[] { "Everything", "Enemies", "Surroundings" }[i], kind == i)) { kind = i; top = 0; }
            string head = here ? b.All == 0 ? "Nothing yet. The bot's deaths in its own runs are counted from this version on, yours never." : $"{b.All} deaths of the bot in its own runs here" : $"{b.All} deaths in {b.Games} games up to the Wall: {b.All / (float)Math.Max(1, b.Games):0.0} a game. {100 * b.Won / Math.Max(1, b.Games)}% won, {100 * b.Clean / Math.Max(1, b.Games)}% without dying at all.";
            Text(head, x + 14, y + 76, Color.White, 0.8f, w - 28); int foes = b.Causes.Where(c => c.Foe > 0).Sum(c => c.Count); if (b.All > 0) Text($"Enemies {100 * foes / b.All}%, surroundings {100 - 100 * foes / b.All}%", x + 14, y + 96, Color.Silver, 0.75f); Text("typical minute", x + w - 246, y + 98, Color.Gray, 0.68f); Text("mostly while", x + w - 156, y + 98, Color.Gray, 0.68f);
            var l = b.Causes.Where(c => kind == 0 || kind == 1 == c.Foe > 0).ToList(); int most = Math.Max(0, l.Count - rows); if (inside && PlayerInput.ScrollWheelDeltaForUI != 0) { top -= Math.Sign(PlayerInput.ScrollWheelDeltaForUI); PlayerInput.ScrollWheelDeltaForUI = 0; } top = Math.Clamp(top, 0, most); int max = Math.Max(1, l.Select(c => c.Count).DefaultIfEmpty(1).Max());
            for (int i = 0; i < rows && top + i < l.Count; i++)
            {
                var c = l[top + i]; int ry = y + 118 + i * row; Box(x + 14, ry, w - 28, row - 3, new Color(40, 47, 90) * 0.7f); if (c.Foe > 0) Picker.Face(c.Foe, x + 14, ry - 4); else Text(c.Name == "lava" ? "~" : "!", x + 30, ry + 8, c.Name == "lava" ? Color.OrangeRed : Color.Gold, 0.9f); Text(c.Name, x + 64, ry + 8, Color.White, 0.85f, 150);
                int bw = (int)(200f * c.Count / max); Box(x + 222, ry + 9, 200, 16, new Color(20, 24, 45)); Box(x + 222, ry + 9, Math.Max(2, bw), 16, c.Foe > 0 ? new Color(200, 80, 80) : new Color(220, 150, 50)); Text($"{c.Count}  ({100f * c.Count / Math.Max(1, b.All):0}%)", x + 430, ry + 8, Color.White, 0.8f); Text($"{c.Minute:0}", x + w - 226, ry + 8, Color.Silver, 0.8f); Text(c.Doing, x + w - 156, ry + 8, Color.LightSkyBlue, 0.72f, 134);
            }
            Text(most > 0 ? $"{top + 1} to {Math.Min(l.Count, top + rows)} of {l.Count}, scroll for more" : l.Count == 0 && b.All > 0 ? "none" : "", x + 14, y + h - 26, Color.Gray, 0.7f);
        }
    }
}
