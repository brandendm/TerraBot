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
        static bool aiming; static int px = 14, py = 130; const int PW = 270, PH = 432;
        static void Box(float x, float y, float w, float h, Color c) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)x, (int)y, (int)w, (int)h), new Rectangle(0, 0, 1, 1), c);
        static void Text(string s, float x, float y, Color c, float size = 0.75f, float room = 9999f) { float w = FontAssets.MouseText.Value.MeasureString(s).X * size; if (w > room) size *= room / w; Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y), c, size); }
        static bool Button(int x, int y, int w, string s, bool on = false) { bool over = new Rectangle(x, y, w, 24).Contains(Main.mouseX, Main.mouseY); Box(x, y, w, 24, (over ? new Color(90, 110, 200) : on ? new Color(40, 120, 80) : new Color(55, 65, 130)) * 0.95f); Text(s, x + 7, y + 3, Color.White, 0.72f, w - 12); if (!over || !Main.mouseLeft || !Main.mouseLeftRelease) return false; Main.mouseLeftRelease = false; return true; }
        static void Line(Vector2 a, Vector2 b, Color c, float thick) { Vector2 d = b - a; Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1), c, (float)Math.Atan2(d.Y, d.X), new Vector2(0f, 0.5f), new Vector2(d.Length(), thick), SpriteEffects.None, 0f); }

        static void Figure(Crowd.One b, bool seen)
        {
            Vector2 at = Crowd.World(b) - Main.screenPosition; if (at.X < -60 || at.Y < -60 || at.X > Main.screenWidth + 60 || at.Y > Main.screenHeight + 60) return; Sim s = b.S; float a = seen ? 1f : 0.8f; Color c = b.Tint * a; int f = s.Face < 0 ? 0 : 1;
            Vector2 mid = at + new Vector2(10, 21), corner = new Vector2(Crowd.Corner.X * 16, Crowd.Corner.Y * 16) - Main.screenPosition; for (int i = 0; i < 3; i++) if (s.hs[i] != 0) Line(mid, corner + new Vector2(s.hx[i], s.hy[i]), c, 2f); if (s.Flying) Line(mid, corner + new Vector2(s.sx, s.sy), c * .8f, 2f);
            if (seen) { Box(at.X - 3, at.Y - 3, 26, 48, Color.White * .9f); Box(at.X - 1, at.Y - 1, 22, 44, Color.Black); } bool air = Math.Abs(s.vy) > .5f; int step = Math.Abs(s.vx) > .5f && !air ? s.t / 6 % 2 * 2 : 0;
            Box(at.X + 4, at.Y, 12, 12, new Color(235, 190, 150) * a); Box(at.X + 4, at.Y, 12, 4, c); Box(at.X + (f == 1 ? 12 : 6), at.Y + 6, 2, 3, Color.Black * a); Box(at.X + 3, at.Y + 12, 14, 16, c); Box(at.X + (f == 1 ? 14 : -1), at.Y + 15, 7, 4, new Color(235, 190, 150) * a); Box(at.X + 4 - step, at.Y + 28, 6, 14, new Color(50, 60, 120) * a); Box(at.X + 11 + step, at.Y + 28, 6, 14, new Color(50, 60, 120) * a);
            if (s.vx * s.Face > 7f) Box(at.X + (f == 1 ? -14 : 20), at.Y + 18, 14, 4, Color.White * .4f);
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
            // What the watched one has dug, built or set off, in its own copy of the place.
            if (Crowd.Seen is { } s) for (int y = Math.Max(1, (int)(-corner.Y / 16)); y < Math.Min(Sim.CH - 1, (Main.screenHeight - corner.Y) / 16 + 1); y++) for (int x = Math.Max(1, (int)(-corner.X / 16)); x < Math.Min(Sim.CW - 1, (Main.screenWidth - corner.X) / 16 + 1); x++)
            {
                int was = Crowd.Ground[y * Sim.CW + x], now = s.S.t0[y * Sim.CW + x]; if (was == now) continue; Box(corner.X + x * 16, corner.Y + y * 16, 16, 16, now == Sim.SOLID ? new Color(130, 130, 140) : now == Sim.SAND ? new Color(210, 180, 100) : now == Sim.LAVA ? Color.OrangeRed * .8f : now == Sim.WATER ? Color.Blue * .5f : new Color(20, 20, 35) * .85f);
            }
            foreach (var (at, why) in Crowd.Marks) { Vector2 q = at - Main.screenPosition; if (q.X > -20 && q.Y > -20 && q.X < Main.screenWidth + 20 && q.Y < Main.screenHeight + 20) { Color c = why == "too slow" ? Color.Gray : why == "lava" ? Color.Orange : why.Contains("cactus") ? Color.LimeGreen : Color.Red; Line(q + new Vector2(-6, -6), q + new Vector2(6, 6), c * .8f, 3f); Line(q + new Vector2(-6, 6), q + new Vector2(6, -6), c * .8f, 3f); } }
            Vector2 f = corner + new Vector2(Crowd.Goal.X * 16 + 14, Crowd.Goal.Y * 16 + 48); Box(f.X - 14, f.Y - 900, 32, 900, Color.Gold * .12f); Box(f.X, f.Y - 84, 4, 84, Color.White); for (int i = 0; i < 10; i++) Box(f.X + 4 + i * 5, f.Y - 84 + (int)(3 * Math.Sin(Main.GlobalTimeWrappedHourly * 6 + i * .6)), 5, 30, Color.Lerp(Color.Gold, Color.OrangeRed, i / 14f));
            foreach (var b in Crowd.All) if (b.S.over == 0 && b != Crowd.Seen) { Figure(b, false); foreach (var h in b.S.z) if (h.on && h.kind == Sim.ROLLER) Cactus(h, .3f); }
            if (Crowd.Seen is { } me && me.S.over == 0)
            {
                foreach (var e in me.S.f) if (e.on) { ref readonly var k = ref Sim.KIN[e.kin]; Main.instance.LoadNPC(k.Npc); var t = TextureAssets.Npc[k.Npc].Value; int high = t.Height / Math.Max(1, Main.npcFrameCount[k.Npc]); Main.spriteBatch.Draw(t, corner + new Vector2(e.x + k.W / 2f, e.y + k.H), new Rectangle(0, 0, t.Width, high), Color.White, 0f, new Vector2(t.Width / 2f, high), 1f, e.vx > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f); }
                foreach (var d in me.S.q) if (d.on) Box(corner.X + d.x - 4, corner.Y + d.y - 4, 8, 8, Color.Violet); foreach (var h in me.S.z) if (h.on) Cactus(h, 1f); Figure(me, true);
            }
            if (Main.LocalPlayer.mouseInterface || new Rectangle(px, py, PW, PH).Contains((int)(Main.MouseScreen.X * Main.GameZoomTarget), (int)(Main.MouseScreen.Y * Main.GameZoomTarget))) return; if (!Main.mouseLeft || !Main.mouseLeftRelease) return;
            Vector2 w = Main.MouseWorld; if (aiming) { aiming = false; Main.mouseLeftRelease = false; Crowd.Aim(w.ToTileCoordinates()); return; }
            var hit = Crowd.All.Where(b => b.S.over == 0).MinBy(b => Vector2.DistanceSquared(Crowd.World(b) + new Vector2(10, 21), w)); if (hit != null && Vector2.Distance(Crowd.World(hit) + new Vector2(10, 21), w) < 60f) { Crowd.Picked = hit; Viewer.FreeCam = false; Main.mouseLeftRelease = false; }
        }

        public static void Panel()
        {
            int x = px, y = py = Math.Max(6, Math.Min(130, Main.screenHeight - PH - 6)); Box(x, y, PW, PH, new Color(20, 24, 45) * .9f); if (new Rectangle(x, y, PW, PH).Contains(Main.mouseX, Main.mouseY)) Main.LocalPlayer.mouseInterface = true; int l = x + 10, w = PW - 20, h = (w - 6) / 2;
            Text($"{Crowd.All.Count} networks, try {Crowd.Round} here", l, y + 8, Color.Gold, .95f, w); int left = Crowd.All.Count - Crowd.There - Crowd.Dead - Crowd.Slow; Text($"{Crowd.There} there", l, y + 34, Color.LightGreen, .85f); Text($"{Crowd.Dead} dead", l + 84, y + 34, Color.IndianRed, .85f); Text($"{left} on the way", l + 158, y + 34, Color.White, .8f, 92);
            int n = Math.Max(1, Crowd.All.Count); Box(l, y + 56, w, 6, Color.Gray * .4f); Box(l, y + 56, w * Crowd.There / n, 6, Color.LightGreen); Box(l + w * Crowd.There / n, y + 56, w * Crowd.Dead / n, 6, Color.IndianRed); Box(l + w * (Crowd.There + Crowd.Dead) / n, y + 56, w * Crowd.Slow / n, 6, Color.Gray);
            Text(Crowd.Best > 0 ? $"Fastest: {Crowd.Best:0.0} s" : $"{Crowd.Clock / 60f:0.0} s", l, y + 66, Color.Silver); if (Crowd.Runs > 0) Text($"So far {100f * Crowd.Made / Crowd.Runs:0}% of {Crowd.Runs}", l + 118, y + 66, Color.Silver, .75f, 130);
            Text("What stopped them", l, y + 88, Color.OrangeRed, .8f); int row = 0; foreach (var e in Crowd.Ends.OrderByDescending(q => q.Value).Take(5)) { Text($"{e.Value}  {e.Key}", l, y + 108 + row * 16, Color.White, .72f, w); row++; }
            int t = y + 194; if (Button(l, t, h, $"Bots: {Crowd.Size}")) { Crowd.Size = Crowd.Sizes[(Array.IndexOf(Crowd.Sizes, Crowd.Size) + 1) % Crowd.Sizes.Length]; Crowd.Line(); } if (Button(l + h + 6, t, h, $"Speed: {FastForward.Speed}x", FastForward.Speed > 1)) FastForward.Speed = FastForward.Speed >= 8 ? 1 : FastForward.Speed * 2;
            if (Button(l, t + 28, w, "Where: " + Crowd.Places[Crowd.Where], Crowd.Where > 0)) { Crowd.Where = (Crowd.Where + 1) % Crowd.Places.Length; Crowd.Begin(); } if (Button(l, t + 56, w, "Gear: " + Moves.Gears[Moves.Gear].Name)) { Moves.Gear = (Moves.Gear + 1) % Moves.Gears.Length; Crowd.Begin(); }
            if (Button(l, t + 84, h, Moves.Monsters ? "Monsters: on" : "Monsters: off", Moves.Monsters)) { Moves.Monsters = !Moves.Monsters; Crowd.Line(); } if (Button(l + h + 6, t + 84, h, Crowd.Stay ? "Same place again" : "New place each", Crowd.Stay)) Crowd.Stay = !Crowd.Stay;
            if (Button(l, t + 112, h, "New place now")) Crowd.Begin(); if (Button(l + h + 6, t + 112, h, aiming ? "Click in the world" : "I set the goal", aiming)) aiming = !aiming;
            if (Button(l, t + 140, h, "Free cam (V)", Viewer.FreeCam)) Viewer.ToggleCam(); if (Button(l + h + 6, t + 140, h, "Follow the first", Crowd.Picked == null && !Viewer.FreeCam)) { Crowd.Picked = null; Viewer.FreeCam = false; }
            Text(Crowd.Note != "" ? Crowd.Note : "Click a bot to follow it. Each has its own copy of this place. Hard places are noted for Claude.", l, t + 170, Crowd.Note != "" ? Color.Orange : Color.Gray, .7f, w * 1f); if (Button(l, t + 204, w, "Stop (F7)")) { aiming = false; Crowd.Stop(); }
        }
    }
}
