using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>The crowd on the screen: everybody as a small figure, the one that is watched with its own monsters, cacti and holes, and the panel on the left.</summary>
    public static class CrowdView
    {
        static bool aiming, over; static int px = 14, py = 130, page; const int PW = 270, PH = 490;
        internal static void Box(float x, float y, float w, float h, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)x, (int)y, (int)w, (int)h), new Rectangle(0, 0, 1, 1), c);
        internal static void Text(string s, float x, float y, Color c, float size = 0.75f, float room = 9999f) { float w = FontAssets.MouseText.Value.MeasureString(s).X * size; if (w > room) size *= room / w; Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y), c, size); }
        internal static bool Button(int x, int y, int w, string s, bool on = false) { bool over = new Rectangle(x, y, w, 24).Contains(Main.mouseX, Main.mouseY); Box(x, y, w, 24, (over ? new Color(90, 110, 200) : on ? new Color(40, 120, 80) : new Color(55, 65, 130)) * 0.95f); Text(s, x + 7, y + 3, Color.White, 0.72f, w - 12); if (!over || !Main.mouseLeft || !Main.mouseLeftRelease) return false; Main.mouseLeftRelease = false; return true; }
        static void Line(Vector2 a, Vector2 b, Color c, float thick) { Vector2 d = b - a; Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1), c, (float)Math.Atan2(d.Y, d.X), new Vector2(0f, 0.5f), new Vector2(d.Length(), thick), SpriteEffects.None, 0f); }

        static void Figure(Crowd.One b, bool seen)
        {
            Vector2 at = Crowd.World(b) - Main.screenPosition; if (at.X < -60 || at.Y < -60 || at.X > Main.screenWidth + 60 || at.Y > Main.screenHeight + 60) return; Sim s = b.S; float a = seen ? 1f : 0.8f; Color c = b.Tint * a; int f = s.Face < 0 ? 0 : 1;
            Vector2 mid = at + new Vector2(10, 21), corner = new Vector2(Crowd.Corner.X * 16, Crowd.Corner.Y * 16) - Main.screenPosition; for (int i = 0; i < 3; i++) if (s.hs[i] != 0) Line(mid, corner + new Vector2(s.hx[i], s.hy[i]), c, 2f); if (s.Flying) Line(mid, corner + new Vector2(s.sx, s.sy), c * .8f, 2f);
            if (Looks.Ready) { if (seen) for (int k = 0; k < 4; k++) Looks.Draw((b.Number - 1) % Looks.Kinds, s, at + new Vector2(k == 0 ? -2 : k == 1 ? 2 : 0, k == 2 ? -2 : k == 3 ? 2 : 0), Color.Gold * .5f); Looks.Draw((b.Number - 1) % Looks.Kinds, s, at, Color.White * (seen ? 1f : .9f)); if (seen) Bar(at.X - 5, at.Y - 12, 30, s); return; }
            if (seen) { Box(at.X - 3, at.Y - 3, 26, 48, Color.White * .9f); Box(at.X - 1, at.Y - 1, 22, 44, Color.Black); } bool air = Math.Abs(s.vy) > .5f; int step = Math.Abs(s.vx) > .5f && !air ? s.t / 6 % 2 * 2 : 0;
            Box(at.X + 4, at.Y, 12, 12, new Color(235, 190, 150) * a); Box(at.X + 4, at.Y, 12, 4, c); Box(at.X + (f == 1 ? 12 : 6), at.Y + 6, 2, 3, Color.Black * a); Box(at.X + 3, at.Y + 12, 14, 16, c); Box(at.X + (f == 1 ? 14 : -1), at.Y + 15, 7, 4, new Color(235, 190, 150) * a); Box(at.X + 4 - step, at.Y + 28, 6, 14, new Color(50, 60, 120) * a); Box(at.X + 11 + step, at.Y + 28, 6, 14, new Color(50, 60, 120) * a);
            if (s.vx * s.Face > 7f) Box(at.X + (f == 1 ? -14 : 20), at.Y + 18, 14, 4, Color.White * .4f);
        }
        internal static void Life(float x, float y, int w, float v) { v = Math.Clamp(v, 0f, 1f); Box(x, y, w, 5, Color.Black * .7f); Box(x + 1, y + 1, (w - 2) * v, 3, v > .5f ? Color.LimeGreen : v > .25f ? Color.Orange : Color.Red); }
        static void Bar(float x, float y, int w, Sim s) { float v = Math.Clamp(s.life / (float)Math.Max(1, s.g.life > 0 ? s.g.life : 200), 0f, 1f); Box(x, y, w, 5, Color.Black * .7f); Box(x + 1, y + 1, (w - 2) * v, 3, v > .5f ? Color.LimeGreen : v > .25f ? Color.Orange : Color.Red); }
        /// <summary>One block that isn't in the real world, as the game would draw it.</summary>
        internal static void Tile(int kind, int i, int j, Vector2 corner, byte[] map, int wide, float a)
        {
            Vector2 at = corner + new Vector2(i * 16, j * 16); if (kind == Sim.AIR) { Box(at.X, at.Y, 16, 16, new Color(22, 24, 40) * .9f); return; } if (kind == Sim.LAVA) { Box(at.X, at.Y, 16, 16, new Color(255, 90, 20) * .9f); return; } if (kind == Sim.WATER) { Box(at.X, at.Y, 16, 16, new Color(40, 90, 220) * .6f); return; }
            int type = kind switch { Sim.SAND => TileID.Sand, Sim.SPIKE => TileID.Spikes, Sim.THORN => TileID.CorruptThorns, Sim.WEB => TileID.Cobweb, Sim.PLAT => TileID.Platforms, Sim.SOFT => TileID.Dirt, Sim.IRON => TileID.LihzahrdBrick, Sim.CACT => TileID.RollingCactus, _ => TileID.Stone }; var f = new Rectangle(18, 18, 16, 16); if (kind == Sim.PLAT) f = new Rectangle(0, 0, 16, 16);
            if (kind == Sim.CACT) { bool l = i > 0 && map[j * wide + i - 1] == Sim.CACT, u = j > 0 && map[(j - 1) * wide + i] == Sim.CACT; f = new Rectangle(l ? 18 : 0, u ? 18 : 0, 16, 16); } Main.instance.LoadTiles(type); if (kind is Sim.PLAT or Sim.WEB or Sim.THORN or Sim.CACT or Sim.HALF) Box(at.X, at.Y, 16, 16, new Color(22, 24, 40) * .9f); if (kind == Sim.HALF) { at.Y += 8; f.Height = 8; } Main.spriteBatch.Draw(TextureAssets.Tile[type].Value, at, f, Color.White * a);
        }
        static void Cactus(Sim.Haz h, float a)
        {
            Vector2 at = new Vector2(Crowd.Corner.X * 16 + h.x, Crowd.Corner.Y * 16 + h.y) - Main.screenPosition; if (at.X < -60 || at.Y < -60 || at.X > Main.screenWidth + 60 || at.Y > Main.screenHeight + 60) return;
            if (h.kind == Sim.ROLLER) { Main.instance.LoadProjectile(ProjectileID.RollingCactus); var t = TextureAssets.Projectile[ProjectileID.RollingCactus].Value; Main.spriteBatch.Draw(t, at, null, Color.White * a, h.x / 15.5f, t.Size() / 2f, 1f, SpriteEffects.None, 0f); } else if (h.kind == Sim.PRICK) Box(at.X - 3, at.Y - 3, 6, 6, new Color(150, 220, 90) * a); else for (int k = 0; k < Math.Min(h.n, 30); k++) Box(at.X - 7, at.Y - 8 - k * 16, 14, 14, new Color(220, 190, 110) * a);
        }

        /// <summary>In the world, under the panels.</summary>
        public static void World()
        {
            if (!Crowd.On || Crowd.Ground == null) return; Vector2 corner = new Vector2(Crowd.Corner.X * 16, Crowd.Corner.Y * 16) - Main.screenPosition;
            // What was painted, and what the watched one has dug, built or set off in its own copy.
            var mine = !Crowd.Building && Crowd.Seen is { } s ? s.S.t0 : Crowd.Ground; if (Crowd.Blank) Box(corner.X, corner.Y, Sim.CW * 16, Sim.CH * 16, new Color(22, 24, 40));
            for (int y = Math.Max(0, (int)(-corner.Y / 16)); y < Math.Min(Sim.CH, (Main.screenHeight - corner.Y) / 16 + 1); y++) for (int x = Math.Max(0, (int)(-corner.X / 16)); x < Math.Min(Sim.CW, (Main.screenWidth - corner.X) / 16 + 1); x++)
            { int now = mine[y * Sim.CW + x]; if (Crowd.Blank ? now == Sim.AIR : now == Crowd.Real[y * Sim.CW + x]) continue; Tile(now, x, y, corner, mine, Sim.CW, 1f); }
            for (int k = 1; k < Crowd.Trail.Count; k++) { Vector2 a = Crowd.Trail[k - 1] - Main.screenPosition, b = Crowd.Trail[k] - Main.screenPosition; if (a.X > -200 && a.Y > -200 && a.X < Main.screenWidth + 200 && a.Y < Main.screenHeight + 200) Line(a, b, Color.Gold * .55f, 3f); }
            foreach (var (at, why) in Crowd.Marks) { Vector2 q = at - Main.screenPosition; if (q.X > -20 && q.Y > -20 && q.X < Main.screenWidth + 20 && q.Y < Main.screenHeight + 20) { Color c = why == "too slow" ? Color.Gray : why == "lava" ? Color.Orange : why.Contains("cactus") ? Color.LimeGreen : Color.Red; Line(q + new Vector2(-6, -6), q + new Vector2(6, 6), c * .8f, 3f); Line(q + new Vector2(-6, 6), q + new Vector2(6, -6), c * .8f, 3f); } }
            Vector2 f = corner + new Vector2(Crowd.Goal.X * 16 + 14, Crowd.Goal.Y * 16 + 48); Box(f.X - 14, f.Y - 900, 32, 900, Color.Gold * .12f); Box(f.X, f.Y - 84, 4, 84, Color.White); for (int i = 0; i < 10; i++) Box(f.X + 4 + i * 5, f.Y - 84 + (int)(3 * Math.Sin(Main.GlobalTimeWrappedHourly * 6 + i * .6)), 5, 30, Color.Lerp(Color.Gold, Color.OrangeRed, i / 14f));
            if (Crowd.Building)
            {
                Box(corner.X + Crowd.From.X * 16 + 6, corner.Y + Crowd.From.Y * 16 + 6, 20, 42, Color.LimeGreen * .7f); Text("START", corner.X + Crowd.From.X * 16 - 8, corner.Y + Crowd.From.Y * 16 - 16, Color.LimeGreen, .8f); Line(corner, corner + new Vector2(Sim.CW * 16, 0), Color.White * .5f, 3f); Line(corner + new Vector2(0, Sim.CH * 16), corner + new Vector2(Sim.CW * 16, Sim.CH * 16), Color.White * .5f, 3f); Line(corner, corner + new Vector2(0, Sim.CH * 16), Color.White * .5f, 3f); Line(corner + new Vector2(Sim.CW * 16, 0), corner + new Vector2(Sim.CW * 16, Sim.CH * 16), Color.White * .5f, 3f);
                if (over) { Crowd.Paint(default, false); return; } Point m = Main.MouseWorld.ToTileCoordinates(); int kind = Crowd.Paints[Crowd.Brush].Kind, wide = kind < 0 ? 2 : kind == Sim.CACT ? 2 : Crowd.Wide, off = kind < 0 || kind == Sim.CACT ? 0 : (wide - 1) / 2; Box((m.X - off) * 16 - Main.screenPosition.X, (m.Y - off) * 16 - Main.screenPosition.Y, wide * 16, wide * 16, Color.White * .35f); Main.LocalPlayer.mouseInterface = true; Crowd.Paint(m, Main.mouseLeft); return;
            }
            foreach (var b in Crowd.All) if (b.S.over == 0 && b != Crowd.Seen) { Figure(b, false); foreach (var h in b.S.z) if (h.on && h.kind == Sim.ROLLER) Cactus(h, .3f); }
            if (Crowd.Seen is { } me && me.S.over == 0)
            {
                foreach (var e in me.S.f) if (e.on) { ref readonly var k = ref Sim.KIN[e.kin]; Main.instance.LoadNPC(k.Npc); var t = TextureAssets.Npc[k.Npc].Value; int high = t.Height / Math.Max(1, Main.npcFrameCount[k.Npc]); Main.spriteBatch.Draw(t, corner + new Vector2(e.x + k.W / 2f, e.y + k.H), new Rectangle(0, 0, t.Width, high), Color.White, 0f, new Vector2(t.Width / 2f, high), 1f, e.vx > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f); }
                foreach (var d in me.S.q) if (d.on) Box(corner.X + d.x - 4, corner.Y + d.y - 4, 8, 8, Color.Violet); foreach (var h in me.S.z) if (h.on) Cactus(h, 1f); Figure(me, true);
            }
            foreach (var (at, say, ink, born) in Crowd.Pops) { Vector2 q = at - Main.screenPosition; if (q.X > -80 && q.Y > -20 && q.X < Main.screenWidth + 20 && q.Y < Main.screenHeight + 60) Text(say, q.X, q.Y - Crowd.Age(born) * .7f, ink * Math.Clamp(1.6f - Crowd.Age(born) / 40f, 0f, 1f), .8f); }
            foreach (var b in Crowd.All) if (b.Vote != 0 && b.S.over == 0) { Vector2 q = Crowd.World(b) - Main.screenPosition; Text(b.Vote > 0 ? "+" : "-", q.X + 5, q.Y - 32, b.Vote > 0 ? Color.Gold : Color.OrangeRed, 1.1f); }
            if (over) return; if (!Main.mouseLeft || !Main.mouseLeftRelease) return;
            Vector2 w = Main.MouseWorld; if (aiming) { aiming = false; Main.mouseLeftRelease = false; Crowd.Aim(w.ToTileCoordinates()); return; }
            var hit = Crowd.All.Where(b => b.S.over == 0).MinBy(b => Vector2.DistanceSquared(Crowd.World(b) + new Vector2(10, 21), w)); if (hit != null && Vector2.Distance(Crowd.World(hit) + new Vector2(10, 21), w) < 60f) { Crowd.Picked = hit; Viewer.FreeCam = false; Main.mouseLeftRelease = false; }
        }

        public static void Panel()
        {
            over = false; if (Crowd.Building) { Workshop(); return; } Table(); Families();
            int x = px, y = py = Math.Max(6, Math.Min(130, Main.screenHeight - PH - 6)); Box(x, y, PW, PH, new Color(20, 24, 45) * .9f); if (new Rectangle(x, y, PW, PH).Contains(Main.mouseX, Main.mouseY)) { Main.LocalPlayer.mouseInterface = true; over = true; } int l = x + 10, w = PW - 20, h = (w - 6) / 2;
            Text($"{Crowd.All.Count} networks, try {Crowd.Round} here", l, y + 8, Color.Gold, .95f, w); int left = Crowd.All.Count - Crowd.There - Crowd.Dead - Crowd.Slow; Text($"{Crowd.There} there", l, y + 34, Color.LightGreen, .85f); Text($"{Crowd.Dead} dead", l + 84, y + 34, Color.IndianRed, .85f); Text($"{left} on the way", l + 158, y + 34, Color.White, .8f, 92);
            int n = Math.Max(1, Crowd.All.Count); Box(l, y + 56, w, 6, Color.Gray * .4f); Box(l, y + 56, w * Crowd.There / n, 6, Color.LightGreen); Box(l + w * Crowd.There / n, y + 56, w * Crowd.Dead / n, 6, Color.IndianRed); Box(l + w * (Crowd.There + Crowd.Dead) / n, y + 56, w * Crowd.Slow / n, 6, Color.Gray);
            Text(Crowd.Best > 0 ? $"Fastest: {Crowd.Best:0.0} s" : $"{Crowd.Clock / 60f:0.0} s", l, y + 66, Color.Silver); if (Crowd.Runs > 0) Text($"So far {100f * Crowd.Made / Crowd.Runs:0}% of {Crowd.Runs}", l + 118, y + 66, Color.Silver, .75f, 130);
            Text("What stopped them", l, y + 88, Color.OrangeRed, .8f); int row = 0; foreach (var e in Crowd.Ends.OrderByDescending(q => q.Value).Take(5)) { Text($"{e.Value}  {e.Key}", l, y + 108 + row * 16, Color.White, .72f, w); row++; }
            int t = y + 194; if (Button(l, t, h, $"Bots: {Crowd.Size}")) { Crowd.Size = Crowd.Sizes[(Array.IndexOf(Crowd.Sizes, Crowd.Size) + 1) % Crowd.Sizes.Length]; Crowd.Line(); } if (Button(l + h + 6, t, h, $"Speed: {FastForward.Speed}x", FastForward.Speed > 1)) FastForward.Speed = FastForward.Speed >= 8 ? 1 : FastForward.Speed * 2;
            if (Button(l, t + 28, w, "Where: " + Crowd.Places[Crowd.Where], Crowd.Where > 0)) { Crowd.Where = (Crowd.Where + 1) % Crowd.Places.Length; Crowd.Begin(); } if (Button(l, t + 56, w, "Gear: " + Moves.Gears[Moves.Gear].Name)) { Moves.Gear = (Moves.Gear + 1) % Moves.Gears.Length; Crowd.Begin(); }
            if (Button(l, t + 84, h, Moves.Monsters ? "Monsters: on" : "Monsters: off", Moves.Monsters)) { Moves.Monsters = !Moves.Monsters; Crowd.Line(); } if (Button(l + h + 6, t + 84, h, Crowd.Stay ? "Same place again" : "New place each", Crowd.Stay)) Crowd.Stay = !Crowd.Stay;
            if (Button(l, t + 112, h, "New place now")) Crowd.Begin(); if (Button(l + h + 6, t + 112, h, aiming ? "Click in the world" : "I set the goal", aiming)) aiming = !aiming;
            if (Button(l, t + 140, h, "Free cam (V)", Viewer.FreeCam)) Viewer.ToggleCam(); if (Button(l + h + 6, t + 140, h, "Follow the first", Crowd.Picked == null && !Viewer.FreeCam)) { Crowd.Picked = null; Viewer.FreeCam = false; }
            if (Button(l, t + 168, h, "BUILD A LESSON", true)) { aiming = false; Crowd.Build(); } if (Button(l + h + 6, t + 168, h, School.On ? "TRAINING: on" : "TRAIN THEM", School.On)) { if (School.On) School.Stop(); else { if (Crowd.Size < 100) Crowd.Size = 100; School.Begin(); } Crowd.Line(); } if (Crowd.Painted) { string say = Crowd.Lesson(out float good); Box(l, t + 198, w, 6, Color.Gray * .4f); Box(l, t + 198, w * good, 6, good > .9f ? Color.Gold : good > .4f ? Color.LightGreen : Color.IndianRed); if (Crowd.Ready && Crowd.Note == "") say = "Mission fulfilled! Save the lesson."; Text(Crowd.Note != "" ? Crowd.Note : say, l, t + 206, Crowd.Note != "" ? Color.Orange : good > .9f ? Color.Gold : Color.White, .72f, w); if (Button(l, t + 226, h, "Save the lesson")) Crowd.Save(); if (Button(l + h + 6, t + 226, h, $"Open ({Crowd.Saved})")) Crowd.Open(); }
            else Text(Crowd.Note != "" ? Crowd.Note : "Click a bot to follow it. Each has its own copy of this place.", l, t + 202, Crowd.Note != "" ? Color.Orange : Color.Gray, .7f, w * 1f); if (Button(l, t + 260, w, "Stop (F7)")) { aiming = false; Crowd.Stop(); }
        }

        /// <summary>The four that learn here, below.</summary>
        static void Families()
        {
            if (!School.On || School.All[0] == null) return; const int W = 660, H = 150; int x = (Main.screenWidth - W) / 2, y = Main.screenHeight - H - 12; Box(x, y, W, H, new Color(20, 24, 45) * .93f); if (new Rectangle(x, y, W, H).Contains(Main.mouseX, Main.mouseY)) { Main.LocalPlayer.mouseInterface = true; over = true; } int best = 0; for (int i = 1; i < School.Many; i++) if (School.All[i].Form > School.All[best].Form) best = i;
            for (int i = 0; i < School.Many; i++)
            {
                var f = School.All[i]; int c = x + 10 + i * 162; Box(c, y + 8, 154, 84, (f.Vote > 0 ? new Color(90, 75, 20) : new Color(30, 36, 66)) * .9f); Box(c + 6, y + 15, 12, 12, Main.hslToRgb(new[] { 0f, .14f, .36f, .58f }[i], .85f, .55f)); Text($"Family {f.Name}{(i == best && f.Marks.Count > 0 ? ", best" : "")}", c + 24, y + 12, i == best && f.Marks.Count > 0 ? Color.Gold : Color.White, .78f, 126);
                int from = Math.Max(0, f.Made.Count - 30); for (int k = from; k < f.Made.Count; k++) Box(c + 6 + (k - from) * 4.7f, y + 56 - 22 * f.Made[k], 3.5f, 22 * f.Made[k] + 1, Color.LightGreen * .8f); Text(f.Made.Count == 0 ? "no try yet" : $"{100 * f.Made[^1]:0}% there, marks {f.Form:0.0}", c + 6, y + 58, Color.Silver, .68f, 144); if (Button(c + 4, y + 74, 71, f.Vote > 0 ? "Praised" : "Praise", f.Vote > 0)) School.Vote(i, 1); if (Button(c + 79, y + 74, 71, "Prune")) School.Vote(i, -1);
            }
            Text($"Try {School.Rounds}. {School.Say}", x + 12, y + 104, Color.White, .74f, W - 24); Text(School.News != "" ? School.News : "Praise or prune single bots on the right. The weakest family goes after every fifth try.", x + 12, y + 124, School.News != "" ? Color.Orange : Color.Gray, .7f, 400); if (School.Examined) Text($"Began at {100 * School.Start.There:0}%, best now {100 * School.Now.There:0}%", x + 430, y + 124, Color.Gold, .74f, 220);
        }

        /// <summary>Who is where: on the right.</summary>
        static void Table()
        {
            const int W = 316, rows = 12; int h = 200 + rows * 21, x = Main.screenWidth - W - 14, y = Math.Max(6, (Main.screenHeight - h) / 2); Box(x, y, W, h, new Color(20, 24, 45) * .9f); if (new Rectangle(x, y, W, h).Contains(Main.mouseX, Main.mouseY)) { Main.LocalPlayer.mouseInterface = true; over = true; }
            Text("Leaderboard", x + 10, y + 7, Color.Gold, .9f); var all = Crowd.Table; int pages = Math.Max(1, (all.Count + rows - 1) / rows); page = Math.Min(page, pages - 1); int at = y + 32; for (int i = page * rows; i < Math.Min(all.Count, (page + 1) * rows); i++, at += 21)
            {
                var b = all[i]; var s = b.S; bool hover = new Rectangle(x + 4, at, W - 8, 20).Contains(Main.mouseX, Main.mouseY); if (hover || b == Crowd.Seen) Box(x + 4, at, W - 8, 20, (b == Crowd.Seen ? Color.Gold : Color.White) * .18f); Color c = s.over == 2 ? Color.LightGreen : s.over == 0 ? Color.White : Color.Gray;
                Text($"{i + 1}", x + 9, at + 2, Color.Silver, .7f); Box(x + 36, at + 5, 10, 10, b.Tint); Text($"Bot {b.Number}", x + 52, at + 2, c, .74f); if (s.over != 1) Bar(x + 108, at + 7, 54, s); Text(s.over == 2 ? $"{s.t / 60f:0.0} s" : s.over == 0 ? $"{100f * s.Part:0}%" : s.End == "too slow" ? "too slow" : s.End, x + (s.over == 1 ? 108 : 172), at + 2, c, .72f, s.over == 1 ? 132 : 70); bool up = s.Score >= Crowd.Average; Text($"{s.Score:+0.0;-0.0}", x + 244, at + 2, up ? Color.LightGreen : Color.IndianRed, .74f); if (b.Vote != 0) Text(b.Vote > 0 ? "good" : "bad", x + 280, at + 2, b.Vote > 0 ? Color.Gold : Color.OrangeRed, .68f);
                if (hover && Main.mouseLeft && Main.mouseLeftRelease && s.over == 0) { Main.mouseLeftRelease = false; Crowd.Picked = b; Viewer.FreeCam = false; }
            }
            int z = y + 34 + rows * 21; if (Button(x + 10, z, 64, "Before") && page > 0) page--; Text($"{page + 1} of {pages}", x + 86, z + 3, Color.Silver, .72f); if (Button(x + 150, z, 64, "After") && page < pages - 1) page++; Text("marks", x + 244, y + 12, Color.Silver, .7f);
            Text($"Average {Crowd.Average:+0.0;-0.0}. Green: more of that from now on. Red: less.", x + 10, z + 28, Color.Silver, .7f, W - 20);
            // Why the one that is watched has its marks, and the person's say.
            if (Crowd.Seen is { } me) { var s = me.S; Text($"Bot {me.Number}: why {s.Score:+0.0;-0.0}?", x + 10, z + 48, me.Tint, .8f); Text($"closer {s.Near:+0.0;-0.0}    time {s.Time:+0.0;-0.0}    wounds {s.Pain:+0.0;-0.0;0}", x + 10, z + 68, Color.White, .72f, W - 20); Text($"standing about {s.Lazy:+0.0;-0.0;0}    the end {s.Last:+0.0;-0.0;0}", x + 10, z + 85, Color.White, .72f, W - 20); if (Button(x + 10, z + 106, 142, School.On ? "Praise it" : "Well done!", me.Vote > 0)) Crowd.Say(me, 1); if (Button(x + 162, z + 106, 142, School.On ? "Prune it" : "Not like that", me.Vote < 0)) Crowd.Say(me, -1); }
        }

        /// <summary>The person paints a lesson.</summary>
        static void Workshop()
        {
            int x = px, y = py = Math.Max(6, Math.Min(130, Main.screenHeight - 430)), l = x + 10, w = PW - 20, h = (w - 6) / 2; Box(x, y, PW, 424, new Color(20, 24, 45) * .93f); if (new Rectangle(x, y, PW, 424).Contains(Main.mouseX, Main.mouseY)) { Main.LocalPlayer.mouseInterface = true; over = true; }
            Text("Build a lesson", l, y + 8, Color.Gold, .95f); Text("Paint with the left mouse button. Fly with W A S D.", l, y + 32, Color.Silver, .7f, w); for (int k = 0; k < Crowd.Paints.Length; k++) if (Button(l + k % 2 * (h + 6), y + 52 + k / 2 * 27, h, Crowd.Paints[k].Name, Crowd.Brush == k)) Crowd.Brush = k;
            int t = y + 222; Text("Brush", l, t + 3, Color.White); foreach (int k in new[] { 1, 3, 6, 12 }) { int q = k == 1 ? 0 : k == 3 ? 1 : k == 6 ? 2 : 3; if (Button(l + 50 + q * 50, t, 46, $"{k}", Crowd.Wide == k)) Crowd.Wide = k; }
            if (Button(l, t + 30, h, "Empty hall")) Crowd.Empty(); if (Button(l + h + 6, t + 30, h, "A place from here")) { Crowd.Begin(); if (Crowd.On) Crowd.Build(); } if (Button(l, t + 58, w, "Gear: " + Moves.Gears[Moves.Gear].Name)) Moves.Gear = (Moves.Gear + 1) % Moves.Gears.Length; if (Button(l, t + 86, h, Moves.Monsters ? "Monsters: on" : "Monsters: off", Moves.Monsters)) Moves.Monsters = !Moves.Monsters; if (Button(l + h + 6, t + 86, h, $"Open saved ({Crowd.Saved})")) Crowd.Open();
            Text(Crowd.Note != "" ? Crowd.Note : Crowd.Job, l, t + 116, Crowd.Note != "" ? Color.Orange : Color.Gray, .7f, w); if (Button(l, t + 138, w, $"LET {Crowd.Size} BOTS TRY IT", true)) Crowd.Try(); if (Button(l, t + 168, w, "Stop (F7)")) Crowd.Stop();
        }
    }
}
