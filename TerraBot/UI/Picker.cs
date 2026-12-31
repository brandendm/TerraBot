using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>Everything in the game in slots with pictures, by kind, to scroll and search through: put together your own fight. Left click takes something, right click puts it back.</summary>
    public static class Picker
    {
        public static bool Open; static int tab = -1, top, place; static bool alone, typing, dragging, cheap; static string find = "", said = ""; static uint saidAt; static List<int> shown; static int stage = -1; static readonly (string Name, Worth.Step S)[] Stages = { ("before hell", Worth.Step.Evil), ("before the Wall", Worth.Step.Dungeon), ("just in hardmode", Worth.Step.Altars), ("before the mech bosses", Worth.Step.Adamantite), ("before Plantera", Worth.Step.Mechs), ("before Golem", Worth.Step.Plantera), ("before the Cultist", Worth.Step.Late), ("before Moon Lord", Worth.Step.Cultist) }; static string shownFor;
        static readonly string[] Tabs = { "Templates", "Enemies", "Armor", "Weapons", "Ammo", "Accessories", "Potions, hooks" };
        const int Cell = 44, Wide = 14;
        static string tip; static int tipItem, tipFoe;

        public static bool Typing => Open && typing;
        static void Box(int x, int y, int w, int h, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), new Rectangle(0, 0, 1, 1), c);
        static float Measure(string s, float size) => FontAssets.MouseText.Value.MeasureString(s).X * size;
        static void Text(string s, float x, float y, Color c, float size = 0.8f, float room = 9999f) { float w = Measure(s, size); if (w > room) size *= room / w; Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y), c, size); }
        static bool Over(int x, int y, int w, int h) => new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY);
        static bool Click() { if (!Main.mouseLeft || !Main.mouseLeftRelease) return false; Main.mouseLeftRelease = false; return true; }
        static bool RightClick() { if (!Main.mouseRight || !Main.mouseRightRelease) return false; Main.mouseRightRelease = false; return true; }
        static bool Button(int x, int y, int w, string s, bool on = false, int h = 24)
        {
            bool over = Over(x, y, w, h); Box(x, y, w, h, (over ? new Color(90, 110, 200) : on ? new Color(40, 120, 80) : new Color(55, 65, 130)) * 0.95f); Text(s, x + 7, y + (h - 18) / 2, Color.White, 0.75f, w - 12); return over && Click();
        }

        /// <summary>A picture as large as fits into the slot, never blown up.</summary>
        static void Fit(Texture2D t, Rectangle from, int x, int y, Color c, int size = Cell - 10)
        {
            float k = Math.Min(1f, Math.Min(size / (float)from.Width, size / (float)from.Height)); Main.spriteBatch.Draw(t, new Vector2(x + Cell / 2f, y + Cell / 2f), from, c, 0f, new Vector2(from.Width, from.Height) / 2f, k, SpriteEffects.None, 0f);
        }
        public static void Thing(int item, int x, int y) => Picture(1, item, x, y);
        public static void Face(int npc, int x, int y) => Picture(0, npc, x, y);
        static void Picture(int kind, int id, int x, int y)
        {
            try
            {
                if (kind == 0)
                {
                    int head = id < NPCID.Sets.BossHeadTextures.Length ? NPCID.Sets.BossHeadTextures[id] : -1;
                    if (head >= 0 && head < TextureAssets.NpcHeadBoss.Length && Own.Boss(id)) { var h = TextureAssets.NpcHeadBoss[head]; if (h.State == AssetState.NotLoaded) Main.Assets.Request<Texture2D>(h.Name); if (h.IsLoaded) Fit(h.Value, h.Value.Bounds, x, y, Color.White); return; }
                    Main.instance.LoadNPC(id); var a = TextureAssets.Npc[id]; if (!a.IsLoaded) return; int n = Math.Max(1, Main.npcFrameCount[id]); NPC s = ContentSamples.NpcsByNetId[id]; Fit(a.Value, new Rectangle(0, 0, a.Value.Width, a.Value.Height / n), x, y, s.color == default ? Color.White : Color.Lerp(Color.White, new Color(s.color.R, s.color.G, s.color.B), 0.75f)); return;
                }
                Main.instance.LoadItem(id); var t = TextureAssets.Item[id]; if (!t.IsLoaded) return; Rectangle f = Main.itemAnimations[id] != null ? Main.itemAnimations[id].GetFrame(t.Value) : t.Value.Bounds; Item i = ContentSamples.ItemsByType[id]; Fit(t.Value, f, x, y, i.color == default ? Color.White : new Color(i.color.R, i.color.G, i.color.B));
            }
            catch (Exception) { Text("?", x + 16, y + 12, Color.Gray); }
        }
        static bool Slot(int kind, int id, int x, int y, bool on, int many = 0)
        {
            bool over = Over(x, y, Cell - 2, Cell - 2); Box(x, y, Cell - 2, Cell - 2, (on ? new Color(60, 150, 90) : over ? new Color(110, 125, 200) : new Color(63, 73, 140)) * 0.95f); Box(x + 2, y + 2, Cell - 6, Cell - 6, new Color(30, 36, 70) * 0.55f);
            if (id <= 0) return false; Picture(kind, id, x - 1, y - 1); if (many > 0) Text(many.ToString(), x + Cell - 8 - Measure(many.ToString(), 0.8f), y + Cell - 22, Color.White, 0.8f);
            if (over) { if (kind == 0) tipFoe = id; else tipItem = id; } return over;
        }

        static List<int> List()
        {
            string key = tab + "|" + find + "|" + cheap + "|" + stage; if (shown != null && key == shownFor) return shown; shownFor = key; top = 0; string f = find.Trim();
            shown = f == "" ? Own.All(tab) : Own.All(tab).Where(t => Own.Name(tab, t).Contains(f, StringComparison.OrdinalIgnoreCase)).ToList(); if (stage >= 0 && tab > 0) shown = shown.Where(t => Worth.At(t, (Worth.Step)Stages[stage].S) < Worth.Impossible).ToList(); if (cheap && tab > 0) shown = shown.OrderBy(t => Worth.Of(t)?.Minutes ?? 1e6f).ToList(); return shown;
        }

        public static void Draw()
        {
            Own.Remember(); tip = null; tipItem = tipFoe = 0; int rows = Math.Clamp((Main.screenHeight - 400) / Cell, 3, 9), w = Wide * Cell + 44, h = rows * Cell + 306, x = (Main.screenWidth - w) / 2, y = Math.Max(8, (Main.screenHeight - h) / 2); bool inside = Over(x, y, w, h);
            Box(x - 2, y - 2, w + 4, h + 4, new Color(110, 125, 200) * 0.8f); Box(x, y, w, h, new Color(20, 24, 45) * 0.97f); if (inside) Main.LocalPlayer.mouseInterface = true; PlayerInput.LockVanillaMouseScroll("TerraBot/Picker");
            Text(tab > 0 && stage >= 0 ? Stages[stage].Name : "Build your own fight", x + 14, y + 12, Color.Gold, tab > 0 ? 0.8f : 1f, tab > 0 ? 145 : 240); if (Button(x + w - 74, y + 10, 60, "Close")) { Stop(); return; }

            // What to look for.
            int sx = x + 250, sw = 250; bool hit = Over(sx, y + 10, sw, 24); Box(sx, y + 10, sw, 24, typing ? new Color(70, 80, 150) : new Color(40, 47, 90)); if (Main.mouseLeft && Main.mouseLeftRelease) typing = hit;
            if (typing)
            {
                PlayerInput.WritingText = true; Main.instance.HandleIME(); string now = Main.GetInputText(find); if (now != find) find = now.Length > 30 ? now[..30] : now; if (Main.inputTextEscape) { Main.inputTextEscape = false; typing = false; } if (Main.inputTextEnter) typing = false;
            }
            Text(find == "" && !typing ? "Search..." : find + (typing && Main.GameUpdateCount / 20 % 2 == 0 ? "|" : ""), sx + 8, y + 14, find == "" && !typing ? Color.Gray : Color.White, 0.8f, sw - 14); if (find != "" && Button(sx + sw + 4, y + 10, 24, "x")) find = ""; if (tab > 0 && Button(x + w - 74 - 100, y + 10, 94, cheap ? "Sort: cost" : "Sort: kind", cheap)) cheap = !cheap;

            int tx = x + 14, each = (w - 28) / Tabs.Length; for (int i = 0; i < Tabs.Length; i++) if (Button(tx + i * each, y + 42, each - 4, Tabs[i], tab == i - 1)) { tab = i - 1; top = 0; find = ""; typing = false; }

            // The slots, with a bar to scroll.
            bool sets = tab < 0; var fights = sets ? Fights.All(find.Trim()) : null; var list = sets ? none : List(); int gx = x + 14, gy = y + 76, lines = sets ? fights.Count : (list.Count + Wide - 1) / Wide, most = Math.Max(0, lines - rows); if (inside && PlayerInput.ScrollWheelDeltaForUI != 0) { top -= Math.Sign(PlayerInput.ScrollWheelDeltaForUI); PlayerInput.ScrollWheelDeltaForUI = 0; } top = Math.Clamp(top, 0, most);
            if (sets) for (int r = 0; r < rows && top + r < fights.Count; r++)
            {
                var f = fights[top + r]; int ry = gy + r * Cell, rw = Wide * Cell - 2; bool on = Over(gx, ry, rw, Cell - 2); Box(gx, ry, rw, Cell - 2, (on ? new Color(90, 110, 200) : f.Mine ? new Color(45, 95, 75) : new Color(50, 58, 115)) * 0.95f);
                for (int i = 0; i < Math.Min(3, f.Foes.Length); i++) Picture(0, f.Foes[i].Type, gx + i * 40, ry); Text((f.Mine ? "Yours: " : "") + f.Name, gx + 130, ry + 12, Color.White, 0.85f, 226); int ix = gx + 362; foreach (int id in f.Arms.Take(2).Concat(f.Ammo.Take(1)).Concat(f.Armor.Take(3))) { Picture(1, id, ix, ry); ix += 41; }
                if (!on) continue; tip = f.Mine ? "Left click: load it. Right click: delete it." : "Left click: load it. Then change what you like."; if (Click()) { Own.Load(f); Say("loaded: " + f.Name); } else if (f.Mine && RightClick()) { Fights.Drop(f); Say("deleted"); }
            }
            else for (int r = 0; r < rows; r++) for (int c = 0; c < Wide; c++)
            {
                int k = (top + r) * Wide + c, id = k < list.Count ? list[k] : 0; bool on = Slot(tab == 0 ? 0 : 1, id, gx + c * Cell, gy + r * Cell, id > 0 && Own.Has(tab, id), tab == 0 && id > 0 ? Own.Foes.GetValueOrDefault(id) : 0); if (tab > 0 && id > 0) Text(Worth.Short(Worth.Of(id)), gx + c * Cell + 3, gy + r * Cell + 25, Color.Khaki, 0.6f); if (!on) continue;
                if (Click()) Own.Pick(tab, id); else if (RightClick()) Own.Unpick(tab, id);
            }
            int bx = gx + Wide * Cell + 2, bh = rows * Cell - 2; Box(bx, gy, 14, bh, new Color(40, 47, 90)); int knob = most == 0 ? bh : Math.Max(24, bh * rows / lines), at = most == 0 ? 0 : (bh - knob) * top / most; Box(bx + 1, gy + at, 12, knob, dragging ? Color.Gold : new Color(170, 180, 220));
            if (Over(bx, gy, 14, bh) && Main.mouseLeft && Main.mouseLeftRelease) dragging = true; if (!Main.mouseLeft) dragging = false; if (dragging && most > 0) top = Math.Clamp((int)Math.Round((Main.mouseY - gy - knob / 2f) / (bh - knob) * most), 0, most);
            if (lines == 0) Text("Nothing by that name here.", gx + 8, gy + 10, Color.Gray, 0.9f);

            // What is chosen: a click takes it out again.
            int cy = gy + rows * Cell + 8; Text("Against", gx, cy, Color.OrangeRed, 0.75f); int cx = gx; foreach (var foe in Own.Foes.ToArray()) { if (cx > gx + 9 * Cell) break; if (Slot(0, foe.Key, cx, cy + 18, false, foe.Value) && (Click() || RightClick())) Own.Unpick(0, foe.Key); cx += Cell; } if (Own.Foes.Count == 0) Text("pick at least one enemy or boss; more clicks, more of them", gx, cy + 28, Color.Gray, 0.75f);
            int rx = gx + 10 * Cell + 10; Text("Hearts", rx, cy, Color.LightPink, 0.75f); for (int i = 0; i < Own.Lives.Length; i++) if (Button(rx + i * 36, cy + 20, 33, (Own.Lives[i] / 20).ToString(), Own.Life == Own.Lives[i])) Own.Life = Own.Lives[i];
            int ly = cy + 18 + Cell + 6; Text("You carry", gx, ly, Color.LightGreen, 0.75f); { var gear = Own.Armor.Where(q => q > 0).Concat(Own.Arms).Concat(Own.Worn).ToArray(); if (gear.Length > 0) { var (from, work, un) = Worth.Sum(gear); Text($"This gear: about {Worth.Clock(from)} into a run, {Worth.Clock(work)} of it work{(un > 0 ? $", {un} without a known price" : "")}", gx + 90, ly, Color.Khaki, 0.72f, w - 130); } } cx = gx; for (int t = 1; t < 6; t++) foreach (int id in (t == 1 ? Own.Armor.Where(q => q > 0) : t == 2 ? Own.Arms : t == 3 ? Own.Ammo : t == 4 ? Own.Worn : Own.Extra).ToArray()) { if (cx > gx + (Wide - 1) * Cell + 10) break; if (Slot(1, id, cx, ly + 18, false) && (Click() || RightClick())) Own.Unpick(t, id); cx += Cell; }

            int by = ly + 18 + Cell + 8; if (Button(gx, by, 200, "Arena: " + Duel.Arenas[place].Name)) place = (place + 1) % Duel.Arenas.Length; if (Over(gx, by, 200, 24)) tip = Duel.Arenas[place].What;
            if (tab > 0 && Button(x + 14 + 150, y + 10, 80, "Stage", stage >= 0)) stage = (stage + 2) % (Stages.Length + 1) - 1; if (tab > 0 && Over(x + 14 + 150, y + 10, 80, 24)) tip = stage < 0 ? "Everything is shown. Click: only what can be had at a stage of the game." : "Only what can be had " + Stages[stage].Name + ". What is impossible then is left out.";
            if (Button(gx + 206, by, 180, alone ? "Who: just me" : "Who: bot first, then me")) alone = !alone; if (Button(gx + 392, by, 44, "Clear")) Own.Clear(); if (Button(gx + 440, by, 44, "Save") && Own.Foes.Count > 0) Say(Fights.Save()); if (Over(gx + 440, by, 44, 24)) tip = "Keep this fight under Templates";
            bool ready = Own.Foes.Count > 0 && Own.Arms.Count > 0; if (Button(gx + 488, by, w - 28 - 488, ready ? "GO TO THE ARENA" : "enemy and weapon needed", ready) && ready) { int k = Array.FindIndex(Duel.Tests, q => q.Key == "own"); Stop(); Duel.Begin(k, 0, place, alone); return; }
            Text(Main.GameUpdateCount - saidAt < 150 && said != "" ? said : !alone && Own.Arms.Count > 0 && !Own.BotShoots ? "The bot only handles bows and guns: it gets a Hallowed Repeater, you get what you picked." : "Left click takes, right click puts back. Weapons without ammo get some that fits. The boss comes when you call it.", gx, by + 30, Color.Silver, 0.7f, w - 28);

            if (tipItem > 0) { Main.HoverItem = ContentSamples.ItemsByType[tipItem].Clone(); Main.hoverItemName = Main.HoverItem.Name; Main.instance.MouseText("", Main.HoverItem.rare, 0); }
            else if (tipFoe > 0) { NPC n = ContentSamples.NpcsByNetId[tipFoe]; Main.instance.MouseText($"{Lang.GetNPCNameValue(tipFoe)}\n{n.lifeMax} life, {n.damage} damage, {n.defense} defense" + (Own.Boss(tipFoe) ? "\nBoss" : ""), Own.Boss(tipFoe) ? 4 : 0, 0); }
            else if (tip != null) Main.instance.MouseText(tip);
        }
        static readonly List<int> none = new(); static void Say(string s) { said = s; saidAt = Main.GameUpdateCount; }
        public static void Stop() { Open = typing = dragging = false; }
    }
}
