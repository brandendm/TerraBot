using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>The page of the networks: watch one fight, with which gear, and how the learning goes, in charts.</summary>
    public static class Lab
    {
        public static bool Open; static int what, span; static bool legs;
        static List<Brain.Point> Past => legs ? Moves.Past : Brain.Past; static List<Brain.Point> Live(int k) => legs ? k < 3 ? Moves.Now[k] : null : Brain.Now[k]; static int Age(int k) => legs ? Moves.Age(k) : Brain.Age(k); static bool Has(int k) => legs ? Moves.Has(k) : Brain.Has(k);
        static readonly string[] Trips = { "Trips finished", "Died on the way", "Blocks a second" }; static string tip;
        static readonly string[] Show = { "Wins in practice", "Boss life taken", "Seconds alive", "Test: no wings", "Test: wings" };
        static readonly Color[] Ink = { Color.White, new(255, 170, 60), new(90, 200, 255), new(200, 130, 255) };

        static void Box(int x, int y, int w, int h, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), new Rectangle(0, 0, 1, 1), c);
        static void Text(string s, float x, float y, Color c, float size = 0.75f, float room = 9999f) { float w = FontAssets.MouseText.Value.MeasureString(s).X * size; if (w > room) size *= room / w; Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y), c, size); }
        static bool Over(int x, int y, int w, int h) => new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY);
        static bool Button(int x, int y, int w, string s, bool on = false, bool can = true, int h = 24)
        {
            bool over = Over(x, y, w, h); Box(x, y, w, h, (!can ? new Color(45, 48, 70) : over ? new Color(90, 110, 200) : on ? new Color(40, 120, 80) : new Color(55, 65, 130)) * 0.95f); Text(s, x + 7, y + (h - 18) / 2, can ? Color.White : Color.Gray, 0.72f, w - 12); if (!over || !can || !Main.mouseLeft || !Main.mouseLeftRelease) return false; Main.mouseLeftRelease = false; return true;
        }
        static void Line(Vector2 a, Vector2 b, Color c, float thick = 2f) { Vector2 d = b - a; Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1), c, (float)Math.Atan2(d.Y, d.X), new Vector2(0f, 0.5f), new Vector2(d.Length(), thick), SpriteEffects.None, 0f); }

        static float Of(Brain.Point p) => legs ? what switch { 0 => p.Won * 100f, 1 => p.Gone * 100f, _ => p.Seconds } : what switch { 0 => p.Won * 100f, 1 => p.Gone * 100f, 2 => p.Seconds, 3 => p.Exam[1] * 100f, _ => p.Exam[2] * 100f };

        /// <summary>The lines to draw: hours of training on the x axis, one line a learner. All rounds one after the other, or only the one that runs.</summary>
        static List<(int Learner, List<Vector2> At)> Lines(out float wide)
        {
            var l = new List<(int, List<Vector2>)>(); float from = 0f; if (span == 0) foreach (var r in Past.GroupBy(p => p.Round).OrderBy(g => g.Key)) { foreach (var k in r.GroupBy(p => p.Learner)) l.Add((k.Key, k.Where(p => !float.IsNaN(Of(p))).Select(p => new Vector2(from + p.Minute / 60f, Of(p))).ToList())); from += r.Max(p => p.Minute) / 60f; }
            wide = from; for (int k = 1; k < 4; k++) if (Live(k) is { Count: > 0 } n && Age(k) < 90) { l.Add((k, n.Where(p => !float.IsNaN(Of(p))).Select(p => new Vector2(from + p.Minute / 60f, Of(p))).ToList())); wide = Math.Max(wide, from + n.Max(p => p.Minute) / 60f); }
            return l;
        }

        static void Chart(int x, int y, int w, int h)
        {
            Box(x, y, w, h, new Color(12, 15, 30)); var lines = Lines(out float wide); float high = what == 2 && legs ? 16f : what == 2 ? Math.Max(60f, (float)Math.Ceiling(lines.SelectMany(q => q.At).Select(v => v.Y).DefaultIfEmpty(0f).Max() / 60f) * 60f) : 100f; int px = x + 44, py = y + 10, pw = w - 56, ph = h - 34;
            for (int i = 0; i <= 4; i++) { int gy = py + ph - ph * i / 4; Box(px, gy, pw, 1, new Color(60, 66, 100) * 0.7f); Text(what == 2 ? legs ? $"{high * i / 4:0}" : $"{high * i / 4:0} s" : $"{high * i / 4:0}%", x + 4, gy - 8, Color.Silver, 0.65f); }
            if (lines.All(q => q.At.Count == 0)) { Text((legs ? Moves.State : Brain.State) != "" ? (legs ? Moves.State : Brain.State) : span == 1 ? "Nothing yet: a learner reports ten minutes after it began, then every ten." : "No numbers yet.", px + 14, py + ph / 2 - 10, Color.Gray, 0.85f, pw - 20); return; }
            wide = Math.Max(wide, 0.25f); for (int i = 0; i <= 4; i++) Text($"{wide * i / 4:0.#} h", px + pw * i / 4 - (i == 4 ? 26 : 6), py + ph + 4, Color.Silver, 0.65f);
            Vector2 P(Vector2 v) => new(px + v.X / wide * pw, py + ph - Math.Clamp(v.Y / high, 0f, 1f) * ph); float near = 14f; string say = null; Vector2 mouse = new(Main.mouseX, Main.mouseY);
            foreach (var (k, at) in lines)
            {
                for (int i = 1; i < at.Count; i++) Line(P(at[i - 1]), P(at[i]), Ink[Math.Clamp(k, 0, 3)]); if (at.Count < 4) foreach (var v in at) { var q = P(v); Box((int)q.X - 3, (int)q.Y - 3, 6, 6, Ink[Math.Clamp(k, 0, 3)]); }
                foreach (var v in at) { float d = Vector2.Distance(P(v), mouse); if (d < near) { near = d; say = $"Learner {k}, after {v.X:0.0} hours: {v.Y:0}{(what == 2 ? legs ? " blocks a second" : " s" : "%")}"; } }
            }
            if (say != null) tip = say; for (int k = 1; k < 4; k++) { Box(px + 10 + (k - 1) * 90, py + 6, 12, 4, Ink[k]); Text($"learner {k}", px + 26 + (k - 1) * 90, py - 1, Ink[k], 0.65f); }
        }

        /// <summary>Out of whatever it is, and back to this page.</summary>
        public static void Home() { bool was = Journey.On || Crowd.On || Cinema.On || Cinema.Shelf || Duel.On && (Duel.Netted || Duel.Moving); if (Crowd.On || Duel.On && Duel.Moving) legs = true; else if (Duel.On && Duel.Netted) legs = false; if (Journey.On) Journey.Stop(); if (Cinema.On) Cinema.Stop(); Cinema.Shelf = false; if (Crowd.On) Crowd.Stop(); if (Duel.On) Duel.Quit(); if (was) Open = true; }

        public static void Draw()
        {
            if (legs) { Moves.Refresh(); Help.Fetch(); } else Brain.Refresh(); tip = null; int extra = legs ? 112 : 28; const int w = 760; int h = 566 + extra; int x = (Main.screenWidth - w) / 2, y = Math.Max(6, (Main.screenHeight - h) / 2); if (Over(x, y, w, h)) Main.LocalPlayer.mouseInterface = true;
            Box(x - 2, y - 2, w + 4, h + 4, new Color(110, 125, 200) * 0.8f); Box(x, y, w, h, new Color(20, 24, 45) * 0.97f); Text("Neural network", x + 14, y + 10, Color.Gold, 1f); if (Button(x + w - 74, y + 10, 60, "Close")) { Open = false; return; } if (Button(x + w - 140, y + 10, 60, "Films")) { Cinema.Open(); return; }
            bool on = legs ? Moves.Learning : Brain.Learning; string state = legs ? Moves.State : Brain.State; Text(on ? "Learning right now on GitHub. Watching doesn't slow it down." : state != "" ? state : "Between two rounds, or it hasn't reported yet. A new round starts every six hours.", x + 170, y + 14, on ? Color.LightGreen : Color.Silver, 0.75f, 440);

            int l = x + 14, t = y + 44; Text("What to practise", l, t, Color.OrangeRed); if (Button(l, t + 20, 118, "The Twins", !legs)) { legs = false; what = 0; } if (Over(l, t + 20, 118, 24)) tip = "A fight in an arena."; if (Button(l + 122, t + 20, 118, "Movement", legs)) { legs = true; what = 0; } if (Over(l + 122, t + 20, 118, 24)) tip = "From one place to another as fast as it can, with whatever it carries. It finds out by itself what each item is good for.";
            if (Button(l, t + 48, 118, "REAL GAMES", true)) { Open = false; RealView.Open = true; return; } if (Over(l, t + 48, 118, 24)) tip = "Bots playing whole real games on GitHub right now. Watch films of what they do, see where they die or get stuck, and tell them what they did wrong."; if (Button(l + 122, t + 48, 118, "Plan on paper", true)) { Open = false; Journey.Begin(); return; } if (Over(l + 122, t + 48, 118, 24)) tip = "THE WHOLE GAME as a plan: a hundred runs from the start to Moon Lord on a map, not real Terraria. They learn what to go for next. You rate them, give ideas and help where they get stuck.";
            if (!legs) { if (Button(l, t + 76, 240, $"Bots together: {Brain.Bots}", Brain.Bots > 1)) { Brain.Bots = Brain.Bots >= 5 ? 1 : Brain.Bots + 2; if (Brain.Bots > 1) while (Brain.Found != null) Brain.NextFind(); } if (Over(l, t + 76, 240, 24)) tip = "1, 3 or 5 networks against the same Twins, which have that many times their life. A table shows who does how much. Weapons and armor can be changed while you watch."; }
            if (legs) { if (Button(l, t + 76, 118, Moves.Monsters ? "Monsters: on" : "Monsters: off", Moves.Monsters)) Moves.Monsters = !Moves.Monsters; if (Button(l + 122, t + 76, 118, $"Bots: {Moves.Bots}", Moves.Bots > 1)) Moves.Bots = Moves.Bots >= 5 ? 1 : Moves.Bots + 2; if (Over(l + 122, t + 76, 118, 24)) tip = "1, 3 or 5. They start together and race to the same five flags, each on its own. You see where all get stuck and where one finds a better way. Your turn is against the best of them."; if (Over(l, t + 76, 118, 24)) tip = "On: monsters come as usual in this world. It gets molten armor, a bow and potions, dodges and shoots by itself."; }
            int m = x + 268; Text("Which version", m, t, Color.LightSkyBlue); for (int k = 0; k < 4; k++) { int age = Age(k); if (Button(m + k % 2 * 120, t + 20 + k / 2 * 28, 116, k == 0 ? "Best so far" : legs && k == 3 ? "Yours" : $"{(!legs ? $"Learner {k}" : k == 1 ? "Live" : "After Wall")}{(age >= 0 ? $" ({(age < 100 ? age + " min" : age / 60 + " h")})" : "")}", (legs ? Moves.Which : Brain.Which) == k, Has(k))) { if (legs) Moves.Which = k; else Brain.Which = k; } if (k > 0 && Over(m + k % 2 * 120, t + 20 + k / 2 * 28, 116, 24)) tip = legs && k == 3 ? Has(3) ? "The one you trained in a crowd here. It passed the exam." : "Train one: press COACH A CROWD." : Has(k) ? "As it was that long ago, while it is still learning." : "Not here yet."; }
            if (Button(m, t + 76, 236, Nets.Auto ? "Newest best from GitHub: by itself" : "Newest best from GitHub: off", Nets.Auto)) Nets.Auto = !Nets.Auto; if (Over(m, t + 76, 236, 24)) { string now = Nets.About(legs ? "move" : "twins"); tip = "Every two hours all learners take the same exam on GitHub. The winner comes here by itself and becomes \"Best so far\". " + (now != "" ? "Now: " + now + ". " : "Now: the one that came with the mod. ") + Nets.State + (legs && Moves.Spots.Count > 0 ? ". Your spots there: " + string.Join("  ", Moves.Spots.TakeLast(5)) : ""); }
            int g = x + 522; Text("Gear", g, t, Color.LightGreen); if (legs) { for (int k = 0; k < Moves.Gears.Length; k++) if (Button(g + k % 2 * 114, t + 20 + k / 2 * 28, 110, Moves.Gears[k].Name, Moves.Gear == k)) Moves.Gear = k; } else for (int k = 0; k < 4; k++) if (Button(g + k % 2 * 114, t + 20 + k / 2 * 28, 110, Brain.Gears[k], Brain.Gear == k)) Brain.Gear = k; if (!legs) { if (Button(g, t + 76, 224, Brain.Finding, Brain.Found != null)) Brain.NextFind(); if (Over(g, t + 76, 224, 24)) tip = Brain.Found != null ? Brain.Found.Say() : "Evolution tried thousands of kits from everything one can have by then. The five best, each with a Spider Staff or a Sanguine Staff."; }
            int b = t + 84 + extra; if (legs && Button(l + 176, b, 164, "COACH A CROWD", true, true, 30)) { Open = false; Crowd.Begin(); return; } if (legs && Over(l + 176, b, 164, 30)) tip = "25 to 200 networks at once on the same trip in your world, each in its own copy of the place. You watch, rate them good or bad, and they learn from it.";
            if (Button(l, b, legs ? 170 : 340, legs ? "WATCH IT MOVE" : "WATCH IT FIGHT", true, true, 30)) { Open = false; Duel.Begin(Array.FindIndex(Duel.Tests, q => q.Key == (legs ? "move" : "net"))); return; }
            if (Button(l + 350, b, 180, Brain.Again ? "Again and again: yes" : "Again and again: no", Brain.Again, true, 30)) Brain.Again = !Brain.Again; if (Button(l + 540, b, 192, "Look for news", false, true, 30)) { if (legs) Moves.Refresh(true); else Brain.Refresh(true); Nets.Look(true); } if (Over(l, b, legs ? 170 : 340, 30)) tip = legs ? "Five flags in the caves of this world, somewhere else each time, no monsters. Your turn after it, if you like: same gear." : "In an arena here, real Twins. Speed slider at the top. Your turn after it, if you like: same gear.";

            int c = b + 42; var show = legs ? Trips : Show; for (int k = 0; k < show.Length; k++) if (Button(l + k * 112, c, 109, show[k], what == k)) what = k; if (Button(l + 5 * 112 + 8, c, 164, span == 0 ? "All rounds" : "Only this round", span == 1)) span = 1 - span; Chart(l, c + 30, w - 28, 210);

            if (legs)
            {
                int z = c + 248; float trips = Past.GroupBy(p => (p.Round, p.Learner)).Sum(q => q.Max(p => p.Fights)) + Enumerable.Range(1, 2).Where(k => Live(k) is { Count: > 0 } && Age(k) < 90).Sum(k => Live(k).Max(p => p.Fights)); Text($"{(trips >= 1e6f ? $"{trips / 1e6f:0.00} million" : $"{trips:0}")} practice trips", l, z, Color.White, 0.85f, 400);
                Text("What each thing is worth: trips finished on worlds it never saw", l, z + 22, Color.Silver, 0.72f, 420); if (Moves.Worth.Count == 0) Text("not measured yet", l, z + 40, Color.Gray, 0.7f); int row = 0; foreach (var v in Moves.Worth.Take(10)) { Text($"{100f * v.There:0}%  {v.Set}", l + row % 2 * 214, z + 40 + row / 2 * 15, Color.LightGreen, 0.65f, 208); row++; }
                int u = x + 456; Text("In your game, since you started it:", u, z + 22, Color.Silver); int n = 0; foreach (var q in Moves.Here.Reverse().Take(4)) { Text($"{q.Key}: all five {q.Value.Won} of {q.Value.Fights} times, {5f * q.Value.Gone / Math.Max(1, q.Value.Fights):0.0} flags", u, z + 40 + n * 17, Color.Orange, 0.7f, 290); n++; } if (n == 0) Text("nothing yet", u, z + 40, Color.Gray, 0.7f);
                if (tip != null) Main.instance.MouseText(tip); return;
            }
            int s = c + 248; float fights = Brain.Past.GroupBy(p => (p.Round, p.Learner)).Sum(q => q.Max(p => p.Fights)) + Enumerable.Range(1, 3).Where(k => Brain.Now[k] is { Count: > 0 } && Brain.Age(k) < 90).Sum(k => Brain.Now[k].Max(p => p.Fights)); int rounds = Brain.Past.Select(p => p.Round).DefaultIfEmpty(0).Max();
            Text($"{(fights >= 1e6f ? $"{fights / 1e6f:0.00} million" : $"{fights:0}")} practice fights, {rounds} finished round{(rounds == 1 ? "" : "s")}", l, s, Color.White, 0.85f); Text("Best result in the test of 400 fights:", l, s + 24, Color.Silver); var last = Brain.Past.Where(p => !float.IsNaN(p.Exam[2])).ToList();
            string E(int i) { var q = last.Select(p => p.Exam[i]).Where(v => !float.IsNaN(v)).ToList(); return q.Count == 0 ? "?" : $"{100f * q.Max():0}%"; } Text($"no wings {E(1)}     adamantite and wings {E(2)}     hallowed and wings {E(3)}", l, s + 42, Color.LightGreen, 0.8f, 400); Text("The moves written by hand: 0% in all of them.", l, s + 62, Color.Gray, 0.7f);
            int o = x + 440; Text("In your game, since you started it:", o, s + 24, Color.Silver); int at = 0; foreach (var q in Brain.Here.Reverse().Take(3)) { Text($"{q.Key}: won {q.Value.Won} of {q.Value.Fights}, {100f * q.Value.Gone / Math.Max(1, q.Value.Fights):0}% life taken", o, s + 42 + at * 18, Color.Orange, 0.7f, 306); at++; } if (at == 0) Text("nothing yet", o, s + 42, Color.Gray, 0.7f);
            if (tip != null) Main.instance.MouseText(tip);
        }
    }
}
