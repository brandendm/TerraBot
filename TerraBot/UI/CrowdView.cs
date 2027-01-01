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
        static bool aiming, over; static int px = 14, py = 130, page; const int PW = 270, PH = 540;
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
            if (Crowd.Chosen is { } ch) { for (int k = 1; k < ch.Path.Count; k++) Line(ch.Path[k - 1] - Main.screenPosition, ch.Path[k] - Main.screenPosition, Color.White * .45f, 3f); Vector2 q = Crowd.World(ch) + new Vector2(10, 21) - Main.screenPosition; Text(ch.S.over == 2 ? "made it" : ch.S.End, q.X - 20, q.Y - 50, ch.S.over == 2 ? Color.LightGreen : Color.OrangeRed, .9f); }
            if (!Crowd.Playing) foreach (var b in Crowd.All) if (b.S.over == 0 && b != Crowd.Seen) { Figure(b, false); foreach (var h in b.S.z) if (h.on && h.kind == Sim.ROLLER) Cactus(h, .3f); }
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

        internal static readonly Color[] TeamInk = { new(235, 80, 80), new(240, 200, 60), new(90, 210, 110), new(90, 160, 255) };
        internal static bool Big(int x, int y, int w, int h, string s, Color c, float size = .95f) { bool hit = new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY); Box(x, y, w, h, Color.Black * .8f); Box(x + 2, y + 2, w - 4, h - 4, hit ? Color.Lerp(c, Color.White, .25f) : c); float wide = FontAssets.MouseText.Value.MeasureString(s).X * size; if (wide > w - 10) { size *= (w - 10) / wide; wide = w - 10; } Text(s, x + (w - wide) / 2f, y + h / 2f - 13 * size, Color.White, size); if (!hit || !Main.mouseLeft || !Main.mouseLeftRelease) return false; Main.mouseLeftRelease = false; return true; }
        internal static readonly Color Good = new(40, 135, 70), Bad = new(165, 50, 50), Go = new(190, 130, 20);
        internal static void Back(int x, int y, int w, int h) { Box(x, y, w, h, new Color(20, 24, 45) * .93f); if (new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY)) { Main.LocalPlayer.mouseInterface = true; over = true; } }
        /// <summary>How a run ended, in words.</summary>
        static string How(Crowd.One b) => b.S.over == 2 ? $"made it in {b.S.t / 60f:0.0} s" : b.S.End == "taken out" ? "taken out by you" : b.S.End == "too slow" ? $"never got there ({100f * b.S.Part:0}% of the way)" : $"died: {b.S.End} ({100f * b.S.Part:0}% of the way)";

        public static void Panel()
        {
            over = false; if (Crowd.Building) { Workshop(); return; } Table(); Coach(); if (Aid.Coach) Aid.Sheet((Main.screenWidth - 700) / 2, 70, 700, Math.Min(470, Main.screenHeight - 270), Aid.CoachText, ref Aid.Coach);
            int x = px, y = py = Math.Max(6, Math.Min(130, Main.screenHeight - PH - 6)), l = x + 10, w = PW - 20, h = (w - 6) / 2; Back(x, y, PW, PH); int n = Math.Max(1, Crowd.All.Count), left = n - Crowd.There - Crowd.Dead - Crowd.Slow;
            Text(School.On ? "Coach the bots" : "Watch the bots", l, y + 8, Color.Gold, .95f); Text($"try {Crowd.Round}", l + 152, y + 11, Color.Silver, .75f); if (Button(l + w - 50, y + 8, 50, "Help", Aid.Coach)) Aid.Coach = !Aid.Coach; Text($"{Crowd.There} made it", l, y + 36, Color.LightGreen, .85f); Text($"{Crowd.Dead} died", l + 92, y + 36, Color.IndianRed, .85f); Text(left > 0 ? $"{left} running" : "", l + 160, y + 36, Color.White, .8f, 92);
            Box(l, y + 58, w, 6, Color.Gray * .4f); Box(l, y + 58, w * Crowd.There / n, 6, Color.LightGreen); Box(l + w * Crowd.There / n, y + 58, w * Crowd.Dead / n, 6, Color.IndianRed);
            Text("What stopped them", l, y + 74, Color.Silver, .74f); int row = 0; foreach (var e in Crowd.Ends.OrderByDescending(q => q.Value).Take(4)) { Text($"{e.Value}x  {e.Key}", l, y + 93 + row * 16, Color.White, .74f, w); row++; }
            int t = y + 168; Text("What they practise", l, t, Color.Silver, .74f); t += 20; if (Button(l, t, w, "Where: " + Crowd.Places[Crowd.Where])) { Crowd.Where = (Crowd.Where + 1) % Crowd.Places.Length; Crowd.Begin(); } if (Button(l, t + 28, w, "Gear: " + Moves.Gears[Moves.Gear].Name)) { Moves.Gear = (Moves.Gear + 1) % Moves.Gears.Length; Crowd.Begin(); }
            if (Button(l, t + 56, h, Moves.Monsters ? "Monsters: yes" : "Monsters: no", Moves.Monsters)) { Moves.Monsters = !Moves.Monsters; Crowd.Line(); } if (Button(l + h + 6, t + 56, h, Crowd.Stay ? "Same spot each try" : "New spot each try", Crowd.Stay)) Crowd.Stay = !Crowd.Stay;
            if (Button(l, t + 84, h, "Other spot now")) Crowd.Begin(); if (Button(l + h + 6, t + 84, h, aiming ? "Click in the world" : "Move the goal", aiming)) aiming = !aiming; if (Button(l, t + 112, w, "BUILD MY OWN COURSE", true)) { aiming = false; Crowd.Build(); }
            if (Button(l, t + 140, h, "SHOW THEM HOW", true)) Crowd.Play(); if (Button(l + h + 6, t + 140, h, Crowd.Wheels ? "Start closer: yes" : "Start closer: no", Crowd.Wheels)) Crowd.Wheels = !Crowd.Wheels; if (Button(l, t + 168, w, "SEND THIS SPOT TO GITHUB")) Crowd.Send();
            t += 202; if (Crowd.Painted) { if (Button(l, t, h, "Save this course")) Crowd.Save(); if (Button(l + h + 6, t, h, $"Open saved ({Crowd.Saved})")) Crowd.Open(); }
            string say = Crowd.Note != "" ? Crowd.Note : Crowd.Stage > 0 ? $"They start closer: {Crowd.Closeness}% of the way left." : Crowd.Painted ? Crowd.Ready ? "Mission done! Save the course." : Crowd.Lesson(out _) : "Click a bot to follow it."; Text(say, l, t + 28, Crowd.Note != "" ? Color.Orange : Color.Silver, .7f, w);
            t += 52; if (Button(l, t, h, $"Bots: {Crowd.Size}")) { Crowd.Size = Crowd.Sizes[(Array.IndexOf(Crowd.Sizes, Crowd.Size) + 1) % Crowd.Sizes.Length]; Crowd.Line(); } if (Button(l + h + 6, t, h, $"Speed: {FastForward.Speed}x", FastForward.Speed > 1)) FastForward.Speed = FastForward.Speed >= 8 ? 1 : FastForward.Speed * 2;
            if (Button(l, t + 28, h, School.On ? "Learning: on" : "Learning: off", School.On)) { Crowd.Learning = !School.On; if (School.On) School.Stop(); else School.Begin(); Crowd.Line(); } if (Button(l + h + 6, t + 28, h, Crowd.Wait ? "Waits for me: yes" : "Waits for me: no", Crowd.Wait)) { Crowd.Wait = !Crowd.Wait; if (!Crowd.Wait) Crowd.Next(); }
            if (Button(l, t + 56, h, "Free camera (V)", Viewer.FreeCam)) Viewer.ToggleCam(); if (Button(l + h + 6, t + 56, h, "Back to menu (F7)")) { aiming = false; Lab.Home(); }
        }

        /// <summary>Everybody, with the two buttons: on the right.</summary>
        static void Table()
        {
            const int W = 372, rows = 15; int h = 92 + rows * 25, x = Main.screenWidth - W - 14, y = Math.Max(6, (Main.screenHeight - h) / 2 - 30); Back(x, y, W, h); Text(Crowd.Reviewing ? "Click a name to see that run again" : "Click a name to follow that bot", x + 10, y + 8, Color.Gold, .8f); Text("points", x + 222, y + 30, Color.Silver, .66f); Text("rate it", x + 290, y + 30, Color.Silver, .66f);
            var all = Crowd.Table; int pages = Math.Max(1, (all.Count + rows - 1) / rows); page = Math.Min(page, pages - 1); int at = y + 47; for (int i = page * rows; i < Math.Min(all.Count, (page + 1) * rows); i++, at += 25)
            {
                var b = all[i]; var s = b.S; bool now = b == Crowd.Seen || b == Crowd.Chosen, hover = new Rectangle(x + 4, at, 262, 24).Contains(Main.mouseX, Main.mouseY); if (hover || now) Box(x + 4, at, W - 8, 24, (now ? Color.Gold : Color.White) * .18f); Color c = s.over == 2 ? Color.LightGreen : s.over == 0 ? Color.White : Color.Gray;
                Box(x + 10, at + 6, 11, 11, School.On ? TeamInk[b.Fam] : b.Tint); Text($"Bot {b.Number}", x + 28, at + 3, c, .76f); Text(s.over == 2 ? $"{s.t / 60f:0.0} s" : s.over == 0 ? $"{100f * s.Part:0}% there" : s.End, x + 92, at + 3, c, .74f, 122); Text($"{s.Score:+0.0;-0.0}", x + 222, at + 3, s.Score >= Crowd.Average ? Color.LightGreen : Color.IndianRed, .74f);
                if (Big(x + 268, at + 1, 46, 22, "Good", b.Vote > 0 ? Good : b.Echo > 0f ? new Color(45, 85, 60) : new Color(50, 56, 92), .7f)) Crowd.Say(b, 1); if (Big(x + 318, at + 1, 46, 22, "Bad", b.Vote < 0 ? Bad : b.Echo < 0f ? new Color(100, 55, 55) : new Color(50, 56, 92), .7f)) Crowd.Say(b, -1);
                if (hover && Main.mouseLeft && Main.mouseLeftRelease) { Main.mouseLeftRelease = false; if (Crowd.Reviewing) Crowd.Show(b); else if (s.over == 0) { Crowd.Picked = b; Viewer.FreeCam = false; } }
            }
            int z = y + h - 34; if (Button(x + 10, z, 64, "Before") && page > 0) page--; Text($"{page + 1} of {pages}", x + 86, z + 3, Color.Silver, .72f); if (Button(x + 150, z, 64, "After") && page < pages - 1) page++; if (!Crowd.Reviewing) Text("Bad takes it out at once.", x + 224, z + 4, Color.Silver, .66f, 142);
        }

        /// <summary>Below: while they run, the four teams; after the try, the card to rate with.</summary>
        static void Coach()
        {
            if (!School.On || School.All[0] == null) return; const int W = 640; int x = (Main.screenWidth - W) / 2;
            if (Crowd.Playing)
            {
                int yy = Main.screenHeight - 118; Back(x, yy, W, 106); Text("YOUR TURN. Show them how to get to the flag.", x + 14, yy + 8, Color.Gold, .95f, W - 200); Text("A D: run     Space: jump     S: down     right mouse or E: hook to the mouse", x + 14, yy + 38, Color.White, .78f, W - 28); Text("left mouse: dig that way     F: block under you     Left Shift: dash", x + 14, yy + 58, Color.White, .78f, W - 28); Text(Crowd.Note != "" ? Crowd.Note : "You have the same gear as they do. If you make it, all four teams copy you.", x + 14, yy + 80, Color.Orange, .76f, W - 170); if (Big(x + W - 150, yy + 8, 136, 28, "Give up", new Color(60, 68, 120), .8f)) Crowd.GiveUp(); return;
            }
            if (Crowd.Reviewing)
            {
                const int H = 176; int y = Main.screenHeight - H - 12; Back(x, y, W, H); Text($"Try {Crowd.Round} is over: {Crowd.There} of {Crowd.All.Count} made it. What do you say?", x + 14, y + 10, Color.Gold, .95f, W - 200); if (Big(x + W - 172, y + 8, 158, 28, "SHOW THEM HOW", new Color(90, 70, 160), .8f)) { Crowd.Play(); return; }
                if (Crowd.Chosen is { } b)
                {
                    Box(x + 14, y + 42, 12, 12, TeamInk[b.Fam]); Text($"Bot {b.Number} {How(b)}", x + 32, y + 38, Color.White, .9f, W - 46); Text(b.S.over == 2 ? $"You are seeing its run again. GOOD counts for {Crowd.Like(b, 1)} more as quick, BAD for {Crowd.Like(b, -1)} as slow." : $"You are seeing its run again. Your word also counts for {Crowd.Like(b, -1)} more that did the same.", x + 14, y + 62, Color.Silver, .74f, W - 28);
                    if (Big(x + 14, y + 86, 150, 44, "GOOD", b.Vote > 0 ? Color.Lerp(Good, Color.White, .2f) : Good)) { Crowd.Say(b, 1); return; } if (Big(x + 172, y + 86, 150, 44, "BAD", b.Vote < 0 ? Color.Lerp(Bad, Color.White, .2f) : Bad)) { Crowd.Say(b, -1); return; } if (Big(x + 330, y + 86, 90, 44, "Skip", new Color(60, 68, 120), .85f)) { Crowd.Skip(); return; }
                }
                else Text(Crowd.Rated > 0 ? "That's plenty. Start the next try, or click anybody on the right." : "Click anybody on the right, or start the next try.", x + 14, y + 50, Color.White, .85f, 400);
                if (new Rectangle(x, y + 86, W, 44).Contains(Main.mouseX, Main.mouseY)) { int q = Main.mouseX - x; bool won = Crowd.Chosen?.S.over == 2; string tell = q < 168 ? won ? "GOOD: copy this one. Best on the quickest. It counts for all that were as quick." : "GOOD: it failed, but what it tried was right. They will do more of it." : q < 326 ? won ? "BAD: it made it, but not well. A small push, and only against those as slow. Quicker ones aren't touched." : "BAD: don't do that. Best for deaths and silly moves. It counts for all that ended the same way." : q < 430 ? "Skip: no word on this one, show me the next. Fine for an okay run: being slow costs points anyway." : "NEXT TRY: done rating. They learn from the try and from your ratings, then all run again."; Box(x, y - 32, W, 28, Color.Black * .88f); Text(tell, x + 12, y - 27, Color.White, .78f, W - 24); }
                if (Big(x + 434, y + 86, 192, 44, "NEXT TRY", Go)) { Crowd.Next(); return; } Text(Crowd.Note != "" ? Crowd.Note : "You don't have to rate all. Point at a button and it says what it does.", x + 14, y + 142, Crowd.Note != "" ? Color.Orange : Color.Silver, .76f, W - 28); return;
            }
            int top = Main.screenHeight - 118; Back(x, top, W, 106); int best = 0; for (int i = 1; i < School.Many; i++) if (School.All[i].Form > School.All[best].Form) best = i;
            for (int i = 0; i < School.Many; i++)
            {
                var f = School.All[i]; int c = x + 10 + i * 156; Box(c, top + 8, 148, 48, new Color(30, 36, 66) * .9f); Box(c, top + 8, 5, 48, TeamInk[i]); Text($"{f.Name}{(i == best && f.Marks.Count > 0 ? " (best)" : "")}", c + 12, top + 11, TeamInk[i], .8f, 132); int from = Math.Max(0, f.Made.Count - 14); for (int k = from; k < f.Made.Count; k++) Box(c + 12 + (k - from) * 5, top + 51 - 18 * f.Made[k], 4, 18 * f.Made[k] + 1, Color.LightGreen * .8f); Text(f.Made.Count == 0 ? "" : $"{100 * f.Made[^1]:0}% made it", c + 84, top + 33, Color.White, .66f, 62);
            }
            Text(School.Busy ? School.Say != "" ? School.Say : "They are learning..." : $"Four teams learn from every try. The weakest is replaced by a copy of the best every {School.Cut} tries.", x + 12, top + 62, Color.White, .74f, W - 170); Text(School.Busy ? "" : (School.News != "" ? School.News + " " : "") + School.Say, x + 12, top + 82, Color.Orange, .7f, W - 170);
            if (!School.Busy && Crowd.There + Crowd.Dead + Crowd.Slow < Crowd.All.Count && Big(x + W - 150, top + 64, 140, 32, "End this try", new Color(60, 68, 120), .8f)) Crowd.Enough();
        }

        /// <summary>The person paints a lesson.</summary>
        static void Workshop()
        {
            int x = px, y = py = Math.Max(6, Math.Min(130, Main.screenHeight - 430)), l = x + 10, w = PW - 20, h = (w - 6) / 2; Box(x, y, PW, 424, new Color(20, 24, 45) * .93f); if (new Rectangle(x, y, PW, 424).Contains(Main.mouseX, Main.mouseY)) { Main.LocalPlayer.mouseInterface = true; over = true; }
            Text("Build a lesson", l, y + 8, Color.Gold, .95f); Text("Paint with the left mouse button. Fly with W A S D.", l, y + 32, Color.Silver, .7f, w); for (int k = 0; k < Crowd.Paints.Length; k++) if (Button(l + k % 2 * (h + 6), y + 52 + k / 2 * 27, h, Crowd.Paints[k].Name, Crowd.Brush == k)) Crowd.Brush = k;
            int t = y + 222; Text("Brush", l, t + 3, Color.White); foreach (int k in new[] { 1, 3, 6, 12 }) { int q = k == 1 ? 0 : k == 3 ? 1 : k == 6 ? 2 : 3; if (Button(l + 50 + q * 50, t, 46, $"{k}", Crowd.Wide == k)) Crowd.Wide = k; }
            if (Button(l, t + 30, h, "Empty hall")) Crowd.Empty(); if (Button(l + h + 6, t + 30, h, "A place from here")) { Crowd.Begin(); if (Crowd.On) Crowd.Build(); } if (Button(l, t + 58, w, "Gear: " + Moves.Gears[Moves.Gear].Name)) Moves.Gear = (Moves.Gear + 1) % Moves.Gears.Length; if (Button(l, t + 86, h, Moves.Monsters ? "Monsters: on" : "Monsters: off", Moves.Monsters)) Moves.Monsters = !Moves.Monsters; if (Button(l + h + 6, t + 86, h, $"Open saved ({Crowd.Saved})")) Crowd.Open();
            Text(Crowd.Note != "" ? Crowd.Note : Crowd.Job, l, t + 116, Crowd.Note != "" ? Color.Orange : Color.Gray, .7f, w); if (Button(l, t + 138, w, $"LET {Crowd.Size} BOTS TRY IT", true)) Crowd.Try(); if (Button(l, t + 168, w, "Back to menu (F7)")) Lab.Home();
        }
    }
}
