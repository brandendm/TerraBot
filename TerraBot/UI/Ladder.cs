using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>The stages of the game: what the bot has there, what guides recommend, and everything possible with its real cost, the best bargain first.</summary>
    public static class Ladder
    {
        public static bool Open; public static int At = 1; static int kind = -1, top; static bool all; const int Cell = 44, Wide = 14;
        static void Box(int x, int y, int w, int h, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), new Rectangle(0, 0, 1, 1), c);
        static void Text(string s, float x, float y, Color c, float size = 0.75f, float room = 9999f) { float w = FontAssets.MouseText.Value.MeasureString(s).X * size; if (w > room) size *= room / w; Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y), c, size); }
        static bool Over(int x, int y, int w, int h) => new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY);
        static bool Button(int x, int y, int w, string s, bool on = false, int h = 24) { bool over = Over(x, y, w, h); Box(x, y, w, h, (over ? new Color(90, 110, 200) : on ? new Color(40, 120, 80) : new Color(55, 65, 130)) * 0.95f); Text(s, x + 7, y + (h - 18) / 2, Color.White, 0.75f, w - 12); if (!over || !Main.mouseLeft || !Main.mouseLeftRelease) return false; Main.mouseLeftRelease = false; return true; }
        static int hover;
        static void Slot(int item, int x, int y, string below, Color c, int many = 0) { bool over = Over(x, y, Cell - 2, Cell - 2); Box(x, y, Cell - 2, Cell - 2, (over ? new Color(110, 125, 200) : new Color(63, 73, 140)) * 0.95f); Box(x + 2, y + 2, Cell - 6, Cell - 6, new Color(30, 36, 70) * 0.55f); Picker.Thing(item, x - 1, y - 1); if (below != "") Text(below, x + 3, y + 25, c, 0.62f, Cell - 6); if (many > 1) Text(many.ToString(), x + 3, y + 25, Color.White, 0.62f); if (over) hover = item; }
        static string Short(float m) => Math.Abs(m) >= 100f ? $"{m / 60f:0.0}h" : Math.Abs(m) >= 10f ? $"{m:0}m" : $"{m:0.0}m";

        public static void Draw()
        {
            hover = 0; int rows = Math.Clamp((Main.screenHeight - 400) / Cell, 3, 8), w = 196 + Wide * Cell + 40, h = 306 + rows * Cell, x = (Main.screenWidth - w) / 2, y = Math.Max(6, (Main.screenHeight - h) / 2); bool inside = Over(x, y, w, h); if (inside) Main.LocalPlayer.mouseInterface = true; PlayerInput.LockVanillaMouseScroll("TerraBot/Ladder");
            Box(x - 2, y - 2, w + 4, h + 4, new Color(110, 125, 200) * 0.8f); Box(x, y, w, h, new Color(20, 24, 45) * 0.97f); Text("Stages of the game", x + 14, y + 10, Color.Gold, 1f); if (Button(x + w - 74, y + 10, 60, "Close")) { Open = false; return; }
            for (int i = 0; i < Stages.All.Length; i++) if (Button(x + 14, y + 46 + i * 32, 172, $"{i + 1}. {Stages.All[i].Name}", At == i, 28)) { At = i; top = 0; }
            var s = Stages.All[At]; int gx = x + 200, cy = y + 46; Text($"{s.Name}: {s.Until}", gx, y + 14, Color.White, 0.8f, w - 300);
            for (int i = 0; i < s.Foes.Length; i++) Picker.Face(s.Foes[i], x + 20 + i % 4 * 40, y + 46 + Stages.All.Length * 32 + 18 + i / 4 * 40); if (s.Foes.Length > 0) Text("Ahead", x + 16, y + 46 + Stages.All.Length * 32 + 4, Color.OrangeRed, 0.7f);

            var bot = Stages.Bot(At); Text(bot == null ? "What the bot has here: it hasn't been here often enough to say" : $"What the bot has here ({bot.Games} test games): {bot.Life / 20} hearts, {bot.Defense} defense", gx, cy, Color.LightGreen, 0.75f); if (bot != null) for (int i = 0; i < Math.Min(Wide, bot.Items.Count); i++) Slot(bot.Items[i].Item, gx + i * Cell, cy + 18, "", Color.White, bot.Items[i].Many);
            cy += 70; Text("What guides recommend for a ranger here", gx, cy, Color.LightSkyBlue, 0.75f); for (int i = 0; i < Math.Min(Wide, s.Guide.Length); i++) Slot(s.Guide[i], gx + i * Cell, cy + 18, "", Color.White);
            cy += 72; if (Button(gx, cy, 58, "All", kind < 0)) { kind = -1; top = 0; } for (int i = 0; i < Stages.Kinds.Length; i++) if (Button(gx + 62 + i * 67, cy, 64, Stages.Kinds[i], kind == i)) { kind = i; top = 0; } if (Button(gx + 62 + 7 * 67, cy, 100, all ? "Every class" : "Bot can use", !all)) { all = !all; top = 0; }

            var l = Stages.Offers(At).Where(o => (kind < 0 || (int)o.Kind == kind) && (all || o.Shoots)).ToList(); int gy = cy + 48, lines = (l.Count + Wide - 1) / Wide, most = Math.Max(0, lines - rows); Text("Minutes it costs after what it saves. Green pays for itself. What is impossible or useless here is left out.", gx, cy + 28, Color.Silver, 0.7f, Wide * Cell);
            if (inside && PlayerInput.ScrollWheelDeltaForUI != 0) { top -= Math.Sign(PlayerInput.ScrollWheelDeltaForUI); PlayerInput.ScrollWheelDeltaForUI = 0; } top = Math.Clamp(top, 0, most);
            for (int r = 0; r < rows; r++) for (int c = 0; c < Wide; c++) { int k = (top + r) * Wide + c; if (k >= l.Count) continue; Slot(l[k].Item, gx + c * Cell, gy + r * Cell, Short(l[k].Net), l[k].Net < 0f ? Color.LightGreen : Color.Khaki); }
            if (most > 0) { int bh = rows * Cell - 2, knob = Math.Max(20, bh * rows / lines); Box(gx + Wide * Cell + 4, gy, 10, bh, new Color(40, 47, 90)); Box(gx + Wide * Cell + 5, gy + (bh - knob) * top / most, 8, knob, new Color(170, 180, 220)); } if (l.Count == 0) Text("Nothing of that kind here.", gx + 8, gy + 8, Color.Gray, 0.85f);
            Text("Savings are estimates, except the hook and the wings, which are measured. Guides: terraria.wiki.gg and itemlevel.net.", gx, y + h - 24, Color.Gray, 0.66f, Wide * Cell);
            if (hover > 0) { Main.HoverItem = ContentSamples.ItemsByType[hover].Clone(); Main.hoverItemName = Main.HoverItem.Name; Main.instance.MouseText("", Main.HoverItem.rare, 0); }
        }
    }
}
