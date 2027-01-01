using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using TerraBot.Core;
using static TerraBot.UI.CrowdView;

namespace TerraBot.UI
{
    /// <summary>The page with the real games on GitHub, and the cards with which one tells the bot what it did wrong.</summary>
    static class RealView
    {
        public static bool Open; static Real.Game picked; static int page, scroll, wasX; static string name = ""; public static Real.Game Of; public static Real.Event_ What; static bool words;
        static readonly Color[] Ink = { new(235, 80, 80), new(240, 200, 60), new(90, 210, 110), new(90, 160, 255), new(220, 120, 230), new(250, 150, 70), new(110, 230, 220), new(200, 200, 210) };
        static Color Tint(Real.Game g) => Ink[Math.Abs(g.Seed * 7 + g.Name.Length) % Ink.Length];
        static void Icon(int k, float x, float y, float a) { var (_, npc, item) = Real.Stops[k]; if (npc > 0) { int h = npc < NPCID.Sets.BossHeadTextures.Length ? NPCID.Sets.BossHeadTextures[npc] : -1; if (h < 0) return; var t = TextureAssets.NpcHeadBoss[h].Value; Main.spriteBatch.Draw(t, new Vector2(x, y), null, Color.White * a, 0f, t.Size() / 2f, Math.Min(1.2f, 34f / Math.Max(t.Width, t.Height)), SpriteEffects.None, 0f); } else { Main.instance.LoadItem(item); var t = TextureAssets.Item[item].Value; Main.spriteBatch.Draw(t, new Vector2(x, y), null, Color.White * a, 0f, t.Size() / 2f, Math.Min(1f, 28f / Math.Max(t.Width, t.Height)), SpriteEffects.None, 0f); } }
        static void Watch(Real.Game g, Real.Event_ e) => Real.Get(g, e.Film, f => { Open = false; Of = g; What = e; words = false; Cinema.Show(f); if (!Cinema.On) Open = true; });
        /// <summary>The film is over: back to the page.</summary>
        public static bool Return() { if (Of == null) return false; Of = null; What = null; words = false; Open = true; return true; }

        public static void Draw()
        {
            Real.Fetch(); int W = Math.Min(1400, Main.screenWidth - 16), H = Math.Min(820, Main.screenHeight - 16), x = (Main.screenWidth - W) / 2, y = (Main.screenHeight - H) / 2; Back(x, y, W, H); Box(x, y, W, H, new Color(14, 17, 34) * .9f); Main.LocalPlayer.mouseInterface = true; var all = Real.Games; int live = all.Count(g => g.Live);
            Text("Real games", x + 14, y + 9, Color.Gold, 1.05f); Text(Real.State != "" ? Real.State : $"{live} bots are playing real Terraria on GitHub right now, each in a world of its own. New every few minutes.", x + 150, y + 12, Color.White, .8f, W - 570); if (Button(x + W - 120, y + 10, 106, "Back to menu")) { Open = false; Lab.Open = true; return; } if (Button(x + W - 210, y + 10, 84, "Look again")) Real.Fetch(true); if (PhonePack.Note != "") Text(PhonePack.Note, x + 150, y + 30, Color.LightGreen, .68f, W - 380); if (Button(x + W - 400, y + 10, 184, "Pictures for my phone", PhonePack.Busy)) PhonePack.Begin();
            // The way, and who is where.
            int mh = 196, n = Real.Stops.Length; Box(x + 10, y + 44, W - 20, mh, new Color(24, 30, 58)); float gap = (W - 90) / (float)(n - 1); for (int k = 0; k < n; k++) { float cx = x + 45 + gap * k; int done = all.Count(g => g.Done > k); Box(cx - 1, y + 104, 2, mh - 66, new Color(70, 80, 130) * .5f); Icon(k, cx, y + 68, done > 0 ? 1f : .35f); float tw = FontAssets.MouseText.Value.MeasureString(Real.Stops[k].Name).X * .58f; Text(Real.Stops[k].Name, cx - tw / 2, y + 86, done > 0 ? Color.White : Color.Gray, .58f); Text($"{done}", cx - 5, y + 100, Color.LightGreen, .66f); }
            int lane = 0; foreach (var g in all.Take(40)) { float cx = x + 45 + gap * Math.Max(0, g.Done - (g.Live ? .45f : .05f)), cy = y + 120 + lane++ % 8 * 14; var c = Tint(g) * (g.Live ? 1f : .45f); bool on = new Rectangle((int)cx - 6, (int)cy - 2, 16, 26).Contains(Main.mouseX, Main.mouseY); if (g == picked || g.Name == name) Box(cx - 3, cy - 3, 18, 2, Color.Gold); Box(cx + 2, cy, 9, 7, new Color(235, 190, 150) * (g.Live ? 1f : .5f)); Box(cx, cy + 7, 13, 9, c); Box(cx + 1, cy + 16, 4, 5, new Color(60, 70, 140)); Box(cx + 8, cy + 16, 4, 5, new Color(60, 70, 140)); if (on && Main.mouseLeft && Main.mouseLeftRelease) { Main.mouseLeftRelease = false; name = g.Name; scroll = 0; } }
            // The games.
            int top = y + 52 + mh, lw = 520, rows = Math.Max(3, (y + H - top - 44) / 40), pages = Math.Max(1, (all.Count + rows - 1) / rows); page = Math.Min(page, pages - 1); int at = top; foreach (var g in all.Skip(page * rows).Take(rows))
            {
                bool now = g.Name == name, hover = new Rectangle(x + 10, at, lw, 37).Contains(Main.mouseX, Main.mouseY); Box(x + 10, at, lw, 37, now ? new Color(70, 80, 40) : hover ? new Color(60, 70, 130) : new Color(30, 36, 66)); Box(x + 16, at + 8, 11, 11, Tint(g)); Text($"{(g.Done == 0 ? "just started" : Real.Stops[g.Done - 1].Name + " done")}, minute {g.Minute}, {g.Deaths} deaths", x + 34, at + 3, g.Live ? Color.White : Color.Gray, .76f, lw - 130); Text(g.Live ? g.Doing : g.State == "over" ? "this game is over" : "no news for a while", x + 34, at + 20, Color.Silver, .66f, lw - 130); Life(x + lw - 88, at + 8, 90, g.Life / (float)Math.Max(1, g.Most)); Text($"{g.Life}, {g.Defense} def", x + lw - 88, at + 17, Color.Silver, .62f, 90);
                if (hover && Main.mouseLeft && Main.mouseLeftRelease) { Main.mouseLeftRelease = false; name = g.Name; scroll = 0; } at += 40;
            }
            if (Button(x + 10, y + H - 34, 64, "Before") && page > 0) page--; Text($"{page + 1} of {pages}", x + 86, y + H - 30, Color.Silver, .72f); if (Button(x + 150, y + H - 34, 64, "After") && page < pages - 1) page++;
            // One of them: what happened, with films.
            picked = all.FirstOrDefault(g => g.Name == name) ?? all.FirstOrDefault(); int ex = x + lw + 24, ew = W - lw - 36; if (picked is not { } p) return; Text($"{picked.Goal}", ex, top - 2, Color.Gold, .9f, ew - 170); if (Big(ex + ew - 160, top - 4, 160, 28, "WATCH IT NOW", Good, .8f)) { Watch(p, new Real.Event_ { Minute = p.Minute, Kind = "now", Say = "Just now: " + p.Doing, Film = p.Name + " now.film" }); return; }
            Text("What happened, newest first. Watch it, then tell it what it did wrong.", ex, top + 22, Color.Silver, .72f, ew - 170); var l = p.Events.AsEnumerable().Reverse().ToList(); int er = Math.Max(3, (y + H - top - 86) / 32), parts = Math.Max(1, (l.Count + er - 1) / er); scroll = Math.Min(scroll, parts - 1); int et = top + 44; if (l.Count == 0) Text("Nothing worth a film yet.", ex, et, Color.Gray, .8f);
            foreach (var e in l.Skip(scroll * er).Take(er)) { Box(ex, et, ew, 29, new Color(30, 36, 66)); Color c = e.Kind == "died" ? Color.Salmon : e.Kind == "stuck" ? Color.Orange : Color.LightGreen; Text($"{e.Minute}'", ex + 8, et + 6, Color.Silver, .7f); Text(e.Say, ex + 46, et + 5, c, .74f, ew - 46 - (e.Spot != "" ? 236 : 104)); if (e.Film != "" && Button(ex + ew - 90, et + 2, 84, "Watch")) { Watch(p, e); return; } if (e.Spot != "" && Button(ex + ew - 222, et + 2, 126, "Show them how")) { var s = e.Spot; Real.Get(p, s, f => { Help.First(f); Open = false; Crowd.Where = 3; Moves.Gear = 10; if (Crowd.Begin()) Crowd.Play(); else Open = true; }); return; } et += 32; }
            if (parts > 1) { if (Button(ex, y + H - 34, 64, "Before") && scroll > 0) scroll--; Text($"{scroll + 1} of {parts}", ex + 76, y + H - 30, Color.Silver, .72f); if (Button(ex + 140, y + H - 34, 64, "After") && scroll < parts - 1) scroll++; }
        }

        /// <summary>The words to choose from. -1: none yet, -2: never mind.</summary>
        static int Choose(int x, int y, int w) { int n = Habits.Words.Length, cols = 4, bw = (w - 20 - (cols - 1) * 6) / cols; for (int i = 0; i < n; i++) if (Big(x + 10 + i % cols * (bw + 6), y + i / cols * 34, bw, 30, Habits.Words[i].Say, i < 4 ? new Color(40, 110, 80) : new Color(60, 68, 120), .72f)) return i; return Big(x + 10 + n % cols * (bw + 6), y + n / cols * 34, bw, 30, "Never mind", new Color(90, 50, 50), .72f) ? -2 : -1; }
        /// <summary>Over a film of a real game.</summary>
        public static void OverFilm(float second)
        {
            if (Of == null || What == null) return; int w = 700, x = (Main.screenWidth - w) / 2; if (Real.Told != "" && Main.GameUpdateCount - Real.ToldAt < 480) { Back(x, 56, w, 30); Text(Real.Told, x + 12, 62, Color.LightGreen, .8f, w - 24); } if (!words) { if (Big(x + w / 2 - 190, 14, 380, 36, "THAT WAS DUMB: TELL IT WHAT TO DO", new Color(165, 50, 50), .84f)) words = true; return; }
            Back(x, 12, w, 166); Text("What should it have done? Pick one, then paste it to Claude in your chat.", x + 12, 20, Color.Gold, .78f, w - 24); int k = Choose(x, 46, w); if (k == -2) words = false; if (k >= 0) { Real.Teach(Of, What, k, (int)second); words = false; }
        }
        /// <summary>In one's own real run: a button, and the same words.</summary>
        public static void InRun(BotPlayer bp)
        {
            int w = 700, x = (Main.screenWidth - w) / 2; if (Habits.Asking) { int y = Main.screenHeight - 260; Back(x, y, w, 172); Text("THAT WAS DUMB. What should it have done? The last minute is saved, the bot plays on meanwhile.", x + 12, y + 8, Color.Gold, .8f, w - 24); int k = Choose(x, y + 34, w); Text("Green ones work at once. The others are for Claude to build in.", x + 12, y + 146, Color.Silver, .72f, w - 24); if (k == -2) Habits.Cancel(); if (k >= 0) Habits.Say(k); return; }
            if (Habits.Note != "") { Back(x, Main.screenHeight - 150, w, 30); Text(Habits.Note, x + 12, Main.screenHeight - 144, Color.LightGreen, .78f, w - 24); }
        }
    }
}
