using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using TerraBot.Core;
using static TerraBot.UI.CrowdView;

namespace TerraBot.UI
{
    /// <summary>The map of the whole game with the swarm on it, and everything the person can do for it.</summary>
    static class JourneyView
    {
        static readonly (string Name, int Npc)[] Stops = { ("Start", 0), ("Evil boss", NPCID.EaterofWorldsHead), ("Skeletron", NPCID.SkeletronHead), ("Wall of Flesh", NPCID.WallofFlesh), ("Altars", -1), ("Destroyer", NPCID.TheDestroyer), ("The Twins", NPCID.Retinazer), ("Skel. Prime", NPCID.SkeletronPrime), ("Plantera", NPCID.Plantera), ("Golem", NPCID.GolemHead), ("Cultist", NPCID.CultistBoss), ("Pillars", NPCID.LunarTowerVortex), ("Moon Lord", NPCID.MoonLordHead) };
        static int page, pick, kind, scroll; static bool choosing;
        /// <summary>The place on the map: how many of the big things are done, in the order of the map.</summary>
        static int Stop(Journey.One b) { int s = 0; for (int i = 1; i < Stops.Length; i++) if (Has(b, i)) s = i; return s; }
        static bool Has(Journey.One b, int i) => i == 4 ? b.Altar : b.Beat[i < 4 ? i - 1 : i - 2];
        static string Clock(float m) => $"{(int)m / 60}:{(int)m % 60:00} h";
        static void Icon(int item, float x, float y, float size) { if (item <= 0 || item >= ItemID.Count) return; Main.instance.LoadItem(item); var t = TextureAssets.Item[item].Value; var r = Main.itemAnimations[item]?.GetFrame(t) ?? t.Frame(); float k = Math.Min(1f, size / Math.Max(r.Width, r.Height)); Main.spriteBatch.Draw(t, new Vector2(x, y), r, Color.White, 0f, r.Size() / 2f, k, SpriteEffects.None, 0f); }
        static void Face(int stop, float x, float y, float a) { int n = Stops[stop].Npc; if (n < 0) { Icon(ItemID.CobaltOre, x, y, 30); return; } if (n == 0) { Icon(ItemID.CopperShortsword, x, y, 30); return; } int h = n < NPCID.Sets.BossHeadTextures.Length ? NPCID.Sets.BossHeadTextures[n] : -1; if (h < 0 && n == NPCID.EaterofWorldsHead) h = 2; if (h >= 0 && h < TextureAssets.NpcHeadBoss.Length) { var t = TextureAssets.NpcHeadBoss[h].Value; Main.spriteBatch.Draw(t, new Vector2(x, y), null, Color.White * a, 0f, t.Size() / 2f, Math.Min(1.3f, 38f / Math.Max(t.Width, t.Height)), SpriteEffects.None, 0f); } }

        public static void Draw()
        {
            int W = Math.Min(1500, Main.screenWidth - 16), H = Math.Min(860, Main.screenHeight - 16), x = (Main.screenWidth - W) / 2, y = (Main.screenHeight - H) / 2; Back(x, y, W, H); Box(x, y, W, H, new Color(14, 17, 34) * .9f); Main.LocalPlayer.mouseInterface = true;
            Text("The whole game", x + 14, y + 9, Color.Gold, 1.05f); Text($"try {Journey.Round}   {Clock(Math.Min(Journey.Clock, Journey.Late))} of play   {Journey.All.Count(b => b.Moon && b.T <= Journey.Clock)} of {Journey.All.Count} reach the end, on paper", x + 200, y + 13, Color.White, .84f); Text("A plan on paper, NOT real Terraria. In real whole games: Wall of Flesh 97%, altars 47%, Destroyer 11%, nothing beyond it yet.", x + 14, y + 36, Color.Gray, .7f, W - 420); if (Button(x + W - 120, y + 10, 106, "Back to menu")) { Lab.Home(); return; } if (Button(x + W - 180, y + 10, 54, "Help", Aid.Swarm)) Aid.Swarm = !Aid.Swarm;
            int side = 372, mw = W - side - 20, mx = x + 10, my = y + 60, mh = H - 60 - 176; Map(mx, my, mw, mh); Table(x + W - side - 6, y + 46, side, H - 52); Foot(mx, y + H - 110, mw); if (Journey.Reviewing) Story(mx, my, mw, mh); if (choosing) Ideas(mx, my, mw, mh); if (Aid.Swarm) Aid.Sheet(mx, my, mw, mh, Aid.SwarmText, ref Aid.Swarm);
        }

        static void Map(int x, int y, int w, int h)
        {
            Box(x, y, w, h, new Color(24, 30, 58)); int n = Stops.Length; float gap = (w - 70) / (float)(n - 1); var all = Journey.All;
            for (int i = 0; i < n; i++)
            {
                float cx = x + 30 + gap * i; int there = all.Count(b => i == 0 || Has(b, i) && !(b.Now is { } d && d.T1 > Journey.Clock && Stop(b) == i)); Box(cx - 1, y + 74, 2, h - 84, new Color(70, 80, 130) * .5f); Face(i, cx, y + 30, there > 0 ? 1f : .35f); float tw = FontAssets.MouseText.Value.MeasureString(Stops[i].Name).X * .62f; Text(Stops[i].Name, cx - tw / 2f, y + 50, there > 0 ? Color.White : Color.Gray, .62f); if (i > 0) Text($"{there}", cx - 6, y + 64, Color.LightGreen, .68f);
            }
            int lanes = Math.Max(1, (h - 110) / 15); Vector2 m = new(Main.mouseX, Main.mouseY); Journey.One near = null; float dist = 16f; foreach (var b in all)
            {
                if (b.Out) continue; int s = Stop(b); var d = b.Now; float part = 0f; if (d != null && d.T1 > Journey.Clock) { bool boss = d.Pick >= Journey.K && d.Pick <= Journey.K + Journey.NB && d.Won; if (boss && s > 0) { s = 0; for (int i = 1; i < n; i++) if (Has(b, i) && !(i == 4 ? d.Pick == Journey.K + Journey.NB : d.Pick == Journey.K + (i < 4 ? i - 1 : i - 2))) s = i; } part = Math.Clamp((Journey.Clock - d.T0) / Math.Max(1f, d.T1 - d.T0), 0f, 1f); part = boss ? .55f + .45f * part : .08f + .35f * part; }
                float px = x + 30 + gap * Math.Min(n - 1, s + (s < n - 1 ? part : 0f)) - 10, py = y + 88 + (b.Number - 1) % lanes * 15f + (b.Number * 7 % 5); bool mine = b == Journey.Chosen; if (Vector2.Distance(m, new Vector2(px + 8, py + 12)) < dist) { dist = Vector2.Distance(m, new Vector2(px + 8, py + 12)); near = b; }
                Box(px + 3, py + 2, 10, 8, new Color(235, 190, 150)); Box(px + 3, py, 10, 3, TeamInk[b.Fam] * .7f); Box(px + 2, py + 9, 12, 9, TeamInk[b.Fam]); int leg = b.Over ? 0 : (int)(Main.GlobalTimeWrappedHourly * 8 + b.Number) % 2 * 2; Box(px + 3 - leg, py + 18, 4, 6, new Color(60, 70, 140)); Box(px + 9 + leg, py + 18, 4, 6, new Color(60, 70, 140)); if (mine) { Box(px - 2, py - 3, 20, 2, Color.Gold); Box(px - 2, py + 26, 20, 2, Color.Gold); } if (d != null && !d.Won && d.T1 + 12f > Journey.Clock) Text("x", px + 4, py - 14, Color.Red, .9f); if (b.Moon && b.T <= Journey.Clock) Text("!", px + 5, py - 15, Color.Gold, .9f);
                if (Journey.Chosen == b || all.Count <= 50) if (d != null && d.Pick < Journey.K) Icon(Journey.Items[d.Pick].Id, px + 24, py + 12, 16);
            }
            if (near != null && !choosing && !Journey.Reviewing) { var d = near.Now; string what = d == null ? "starting" : near.Over ? near.Moon ? "done, on paper" : "ran out of time" : d.Pick < Journey.K ? $"getting {Journey.Say(d.Pick)}" : d.Pick < Journey.K + Journey.NB ? $"fighting {Journey.Say(d.Pick)} ({100 * d.Odds:0}% to win)" : d.Pick == Journey.K + Journey.NB ? "breaking altars" : Journey.Say(d.Pick); int tx = Math.Min((int)m.X + 14, x + w - 300), ty = (int)m.Y + 16; Box(tx, ty, 290, 46, Color.Black * .88f); Text($"Run {near.Number}: {what}", tx + 8, ty + 4, TeamInk[near.Fam], .78f, 276); Text($"{near.Defense:0} defense, {near.Power:0} damage a second, {near.Hearts:0} hearts, {near.Deaths:0} deaths", tx + 8, ty + 24, Color.White, .68f, 276); if (Main.mouseLeft && Main.mouseLeftRelease) { Main.mouseLeftRelease = false; Journey.Chosen = near; } }
        }

        static void Table(int x, int y, int w, int h)
        {
            Text("Runs, the furthest first", x + 8, y, Color.Gold, .8f); Text("rate it", x + 288, y + 2, Color.Silver, .66f); var all = Journey.All.OrderBy(b => b.Out ? 1 : 0).ThenByDescending(b => b.Done).ThenBy(b => b.T).ToList(); int rows = Math.Max(4, (h - 62) / 25), pages = Math.Max(1, (all.Count + rows - 1) / rows); page = Math.Min(page, pages - 1); int at = y + 22;
            foreach (var b in all.Skip(page * rows).Take(rows))
            {
                bool hover = new Rectangle(x + 4, at, 262, 24).Contains(Main.mouseX, Main.mouseY), now = b == Journey.Chosen; if (hover || now) Box(x + 4, at, w - 8, 24, (now ? Color.Gold : Color.White) * .18f); Color c = b.Out ? Color.Gray : b.Moon && b.T <= Journey.Clock ? Color.LightGreen : Color.White; Box(x + 8, at + 6, 11, 11, TeamInk[b.Fam]); Text($"Run {b.Number}", x + 26, at + 3, c, .74f); Text(b.Out ? "taken out" : b.Moon && b.T <= Journey.Clock ? $"done in {Clock(b.T)}" : Stops[Stop(b)].Name + (b.Now is { } d && !b.Over ? ", " + Journey.Say(d.Pick) : ""), x + 88, at + 3, c, .7f, 172);
                if (Big(x + 268, at + 1, 46, 22, "Good", b.Vote > 0 ? Good : new Color(50, 56, 92), .7f)) Journey.Rate(b, 1); if (Big(x + 318, at + 1, 46, 22, "Bad", b.Vote < 0 ? Bad : new Color(50, 56, 92), .7f)) Journey.Rate(b, -1); if (hover && Main.mouseLeft && Main.mouseLeftRelease) { Main.mouseLeftRelease = false; Journey.Chosen = b; } at += 25;
            }
            int z = y + h - 30; if (Button(x + 8, z, 64, "Before") && page > 0) page--; Text($"{page + 1} of {pages}", x + 84, z + 3, Color.Silver, .72f); if (Button(x + 148, z, 64, "After") && page < pages - 1) page++;
        }

        /// <summary>One run, decision by decision: each can be rated alone.</summary>
        static void Story(int x, int y, int w, int h)
        {
            Box(x, y, w, h, new Color(20, 24, 45) * .97f); int won = Journey.All.Count(b => b.Moon); Text($"Try {Journey.Round} is over: {won} of {Journey.All.Count} reached the end, on paper. What do you say?", x + 12, y + 8, Color.Gold, .95f, w - 220); if (Big(x + w - 200, y + 8, 188, 34, "NEXT TRY", Go)) { Journey.Learn(); return; }
            if (Journey.Chosen is not { } b) { Text("Click a run on the right to see what it did, or start the next try.", x + 12, y + 52, Color.White, .85f); return; }
            Box(x + 12, y + 46, 12, 12, TeamInk[b.Fam]); Text($"Run {b.Number}: {(b.Moon ? $"done on paper in {Clock(b.T)}" : $"stopped at {Stops[Stop(b)].Name}")}, {b.Deaths:0} deaths", x + 30, y + 42, Color.White, .9f, w - 240); if (Big(x + w - 200, y + 48, 60, 28, "GOOD", Good, .75f)) { Journey.Rate(b, 1); return; } if (Big(x + w - 136, y + 48, 60, 28, "BAD", Bad, .75f)) { Journey.Rate(b, -1); return; } if (Big(x + w - 72, y + 48, 60, 28, "Skip", new Color(60, 68, 120), .75f)) { Journey.Skip(); return; }
            Text("Its decisions. Click one: green for clever, red for a mistake. That teaches them most.", x + 12, y + 68, Color.Silver, .74f, w - 230); var l = b.Story.Where(d => d.Pick != Journey.K + Journey.NB + 2).ToList(); const int cw = 232; int cols = Math.Max(1, (w - 20) / cw), rows = Math.Max(1, (h - 130) / 27), per = cols * rows, parts = Math.Max(1, (l.Count + per - 1) / per); pick = Math.Min(pick, parts - 1);
            for (int i = 0; i < per && pick * per + i < l.Count; i++)
            {
                var d = l[pick * per + i]; int cx = x + 10 + i / rows * cw, cy = y + 92 + i % rows * 27; bool hover = new Rectangle(cx, cy, cw - 6, 25).Contains(Main.mouseX, Main.mouseY), boss = d.Pick >= Journey.K && d.Pick < Journey.K + Journey.NB; Box(cx, cy, cw - 6, 25, d.Vote > 0 ? Good * .9f : d.Vote < 0 ? Bad * .9f : hover ? new Color(80, 95, 170) : boss ? new Color(62, 48, 84) : new Color(38, 44, 78)); if (d.Pick < Journey.K) Icon(Journey.Items[d.Pick].Id, cx + 13, cy + 12, 20); else if (boss) { int s = d.Pick - Journey.K; Face(s < 3 ? s + 1 : s + 2, cx + 13, cy + 12, 1f); } else Icon(d.Pick == Journey.K + Journey.NB ? ItemID.Pwnhammer : ItemID.LifeCrystal, cx + 13, cy + 12, 20);
                Text($"{Clock(d.T0)}  {Journey.Say(d.Pick)}{(boss ? d.Won ? " won" : " lost" : "")}", cx + 28, cy + 4, boss && !d.Won ? Color.Salmon : Color.White, .7f, 132); Text($"{d.T1 - d.T0:0} min{(d.Dead > 0 ? $" {d.Dead}x" : "")}", cx + 164, cy + 5, d.Dead > 2 ? Color.Salmon : Color.Silver, .64f, 58); if (hover && Main.mouseLeft && Main.mouseLeftRelease) { Main.mouseLeftRelease = false; d.Vote = d.Vote == 0 ? -1 : d.Vote < 0 ? 1 : 0; }
            }
            if (parts > 1) { if (Button(x + w - 210, y + h - 32, 64, "Before") && pick > 0) pick--; Text($"{pick + 1} of {parts}", x + w - 138, y + h - 28, Color.Silver, .72f); if (Button(x + w - 76, y + h - 32, 64, "After") && pick < parts - 1) pick++; } Text(Journey.Note != "" ? Journey.Note : "The number behind x: how often it died doing that.", x + 12, y + h - 28, Color.Orange, .76f, w - 240);
        }

        /// <summary>The person's own idea: one thing to get or beat as early as possible. Two teams follow it, two don't.</summary>
        static void Ideas(int x, int y, int w, int h)
        {
            Box(x, y, w, h, new Color(20, 24, 45) * .98f); Text("Your idea: what should they go for as early as they can? Red and Yellow try it, Green and Blue don't.", x + 12, y + 8, Color.Gold, .88f, w - 100); if (Button(x + w - 76, y + 8, 64, "Close")) { choosing = false; return; } string[] kinds = { "Weapons", "Armor", "Getting about", "Pickaxes", "Other", "Bosses" }; for (int k = 0; k < 6; k++) if (Button(x + 12 + k * 124, y + 36, 118, kinds[k], kind == k)) { kind = k; scroll = 0; }
            var l = kind == 5 ? Enumerable.Range(Journey.K, Journey.NB + 1).ToList() : Enumerable.Range(0, Journey.K).Where(i => Journey.Items[i].Kind == kind).OrderBy(i => Journey.Items[i].Step).ToList(); int cols = Math.Max(1, (w - 20) / 210), rows = Math.Max(1, (h - 110) / 32), per = cols * rows, parts = Math.Max(1, (l.Count + per - 1) / per); scroll = Math.Min(scroll, parts - 1);
            for (int i = 0; i < per && scroll * per + i < l.Count; i++) { int a = l[scroll * per + i], cx = x + 12 + i % cols * 210, cy = y + 72 + i / cols * 32; bool hover = new Rectangle(cx, cy, 204, 29).Contains(Main.mouseX, Main.mouseY); Box(cx, cy, 204, 29, a == Journey.Idea ? Good : hover ? new Color(80, 95, 170) : new Color(38, 44, 78)); if (a < Journey.K) Icon(Journey.Items[a].Id, cx + 15, cy + 14, 24); Text(Journey.Say(a), cx + 32, cy + 6, Color.White, .74f, 166); if (hover && Main.mouseLeft && Main.mouseLeftRelease) { Main.mouseLeftRelease = false; Journey.Idea = a; Journey.Trial.Clear(); choosing = false; if (!Journey.Busy) Journey.Line(); } }
            if (parts > 1) { if (Button(x + 12, y + h - 30, 64, "Before") && scroll > 0) scroll--; Text($"{scroll + 1} of {parts}", x + 88, y + h - 26, Color.Silver, .72f); if (Button(x + 150, y + h - 30, 64, "After") && scroll < parts - 1) scroll++; }
        }

        static void Foot(int x, int y, int w)
        {
            int c = Math.Min(190, (w - 10) / 4), best = 0; for (int i = 1; i < 4; i++) if (Journey.Teams[i].Form > Journey.Teams[best].Form) best = i; for (int i = 0; i < 4; i++)
            {
                var f = Journey.Teams[i]; int q = x + i * c; Box(q, y - 52, c - 6, 50, new Color(30, 36, 66) * .9f); Box(q, y - 52, 5, 50, TeamInk[i]); Text($"{f.Name}{(i == best && f.Marks.Count > 0 ? " (best)" : "")}", q + 12, y - 50, TeamInk[i], .78f, 90); if (f.Times.Count > 0) { Text($"{100 * f.Won[^1]:0}% win, {Clock(f.Times[^1])}", q + 12, y - 32, Color.White, .68f, c - 24); var l = f.Times.TakeLast(20).ToList(); for (int k = 0; k < l.Count; k++) { float v = 16f * Math.Clamp(1f - (l[k] - 400f) / 1400f, .05f, 1f); Box(q + 12 + k * 5, y - 4 - v * .6f, 4, v * .6f, Color.LightGreen * .8f); } } if (Button(q + c - 72, y - 50, 62, "Replace")) Journey.Replace(i);
            }
            int t = y + 6; if (Button(x, t, 96, $"Runs: {Journey.Size0}")) { Journey.Size0 = Journey.Size0 == 50 ? 100 : Journey.Size0 == 100 ? 200 : 50; if (!Journey.Busy) Journey.Line(); } if (Button(x + 102, t, 96, $"Speed: {Journey.Speed:0.#}x", Journey.Speed > 1f)) Journey.Speed = Journey.Speed >= 8f ? .5f : Journey.Speed * 2f; if (Button(x + 204, t, 70, Journey.Still ? "Go on" : "Pause", Journey.Still)) Journey.Still = !Journey.Still; if (Button(x + 280, t, 96, "To the end") && !Journey.Busy && !Journey.Reviewing) Journey.Hurry(); if (Button(x + 382, t, 140, Journey.Wait ? "Waits for me: yes" : "Waits for me: no", Journey.Wait)) { Journey.Wait = !Journey.Wait; if (!Journey.Wait && Journey.Reviewing) Journey.Learn(); }
            int[] at = { 0, 3, 4, 7, 8 }; string[] from = { "the very start", "after the Wall", "after the altars", "after the three mechs", "after Plantera" }; int now = Array.IndexOf(at, Journey.From0); if (Button(x, t + 30, 240, "Start from: " + from[Math.Max(0, now)], now > 0) && !Journey.Busy) { for (int k = 1; k <= at.Length; k++) { int j = (Math.Max(0, now) + k) % at.Length; if (j == 0 || Journey.Saves[at[j]] != null) { Journey.From0 = at[j]; break; } } Journey.Line(); }
            if (Big(x + 246, t + 29, 128, 26, "MY IDEA...", new Color(90, 70, 160), .78f)) choosing = !choosing; if (Journey.Idea >= 0) { if (Button(x + 380, t + 30, 210, "Stop trying " + Journey.Say(Journey.Idea))) { Journey.Idea = -1; if (!Journey.Busy) Journey.Line(); } else if (Journey.Trial.Count > 0) { float a = Journey.Trial.Average(q => q.With), b = Journey.Trial.Average(q => q.Without); int n = Journey.Trial.Count; Text($"With your idea {Clock(a)}, without {Clock(b)}{(n < 5 ? $". Only {n} {(n == 1 ? "try" : "tries")} yet" : a < b - 40 ? ". It works!" : a > b + 40 ? ". Slower." : ". About the same.")}", x + 598, t + 33, n < 5 ? Color.Silver : a < b - 40 ? Color.LightGreen : a > b + 40 ? Color.Salmon : Color.White, .74f, w - 600); } }
            Text(Journey.Busy ? Journey.Exam.EndsWith("...") ? Journey.Exam : "They are learning from that try..." : (Journey.News + " " + Journey.Exam).Trim() is { Length: > 0 } s ? s : Journey.Live != "" ? $"Best on GitHub right now: {Journey.Live}." : "Every five tries the weakest team becomes a copy of the best.", x, t + 62, Color.Orange, .76f, w); if (Journey.Live != "") Text($"GitHub: {Journey.Live}", x, t + 82, Color.LightSkyBlue, .7f, w);
        }
    }
}
