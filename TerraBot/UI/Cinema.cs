using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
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
    /// <summary>The list of films, and the screen they are shown on: time line, pause, slow motion, back and forth, one bot or the free camera.</summary>
    public class Cinema : ModSystem
    {
        public static bool Shelf; static List<Film.Card> cards = new(); static int page; static string say = ""; static uint looked;
        public static bool On => reel != null; static Film.Reel reel; static Player[] cast; static string file = ""; static float at, speed = 1f; static bool still, pull; static int who; static Vector2 eye, home, corner; static double clock = -1;
        public static Vector2 Eye => eye; public static Player[] Cast => cast; public static string Key => file;

        static string Hub => Path.Combine(Film.Folder, "github"); static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(60) }; static Task asking; const string Root = "https://raw.githubusercontent.com/brandendm/TerraBot/main/films/";
        /// <summary>The best fights of the test games, as far as they aren't here yet.</summary>
        static void Fetch()
        {
            if (asking is { IsCompleted: false }) return; say = "looking on GitHub..."; asking = Task.Run(async () =>
            {
                try
                {
                    Directory.CreateDirectory(Hub); int got = 0; var want = (await web.GetStringAsync(Root + "index.txt?" + DateTime.UtcNow.Ticks)).Split('\n').Select(l => l.Trim()).Where(l => l.EndsWith(".film") && l.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '.' or '_')).Take(60).ToHashSet();
                    foreach (var f in want) { string to = Path.Combine(Hub, f); if (File.Exists(to)) continue; var b = await web.GetByteArrayAsync(Root + Uri.EscapeDataString(f)); if (b.Length > 20_000_000) continue; await File.WriteAllBytesAsync(to + ".new", b); File.Move(to + ".new", to, true); got++; }
                    foreach (string f in Directory.GetFiles(Hub, "*.film")) if (!want.Contains(Path.GetFileName(f))) File.Delete(f); say = got > 0 ? $"{got} new from GitHub" : want.Count == 0 ? "none on GitHub yet" : "nothing new on GitHub"; looked = 0;
                }
                catch (Exception) { say = "GitHub has none yet, or can't be reached"; }
            });
        }
        static void List() { looked = Main.GameUpdateCount; try { var l = new List<string>(); if (Directory.Exists(Hub)) l.AddRange(Directory.GetFiles(Hub, "*.film")); if (Directory.Exists(Film.Folder)) l.AddRange(Directory.GetFiles(Film.Folder, "*.film")); cards = l.Select(Film.Read).Where(c => c != null).OrderBy(c => c.Tag == "" ? 1 : 0).ThenByDescending(c => c.When).ToList(); } catch (IOException) { } }
        public static void Open() { Lab.Open = false; Shelf = true; page = 0; List(); Fetch(); }

        public static void Page()
        {
            if (looked == 0) List(); const int w = 640, rows = 12; int h = 104 + rows * 28, x = (Main.screenWidth - w) / 2, y = Math.Max(6, (Main.screenHeight - h) / 2); Box(x, y, w, h, new Color(20, 24, 45) * .97f); if (new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY)) Main.LocalPlayer.mouseInterface = true; Text("Films", x + 14, y + 10, Color.Gold, 1f); Text("Records stay until they are beaten. The last twenty fights are kept too.", x + 80, y + 14, Color.Silver, .72f, 440); if (Button(x + w - 110, y + 10, 96, "Back to menu")) { Lab.Home(); return; }
            int pages = Math.Max(1, (cards.Count + rows - 1) / rows); page = Math.Min(page, pages - 1); int t = y + 42; if (cards.Count == 0) Text("No films yet. Every fight and race you watch is filmed from now on.", x + 16, t + 6, Color.Gray, .8f);
            foreach (var c in cards.Skip(page * rows).Take(rows)) { if (Button(x + 12, t, w - 90, "")) { Show(c.File); return; } Text(c.Tag == "" ? c.When[5..] : c.Tag, x + 20, t + 4, c.Tag == "" ? Color.Silver : c.Tag == "GitHub" ? Color.LightSkyBlue : Color.Gold, .74f, 104); Text($"{c.Title}{(c.Bots > 1 ? $", {c.Bots} bots" : "")}", x + 130, t + 4, Color.White, .76f, 240); Text($"{(c.Won ? "won" : "lost")} {Duel.Time(c.Ticks)}", x + 380, t + 4, c.Won ? Color.LightGreen : Color.IndianRed, .74f, 84); Text($"hurt {c.Hurt}", x + 470, t + 4, Color.Silver, .74f, 80); if (c.Tag != "GitHub" && Button(x + w - 74, t, 60, "Delete")) { Film.Delete(c.File); looked = 0; return; } t += 28; }
            int b = y + h - 34; if (Button(x + 12, b, 70, "Before") && page > 0) page--; Text($"{page + 1} of {pages}", x + 94, b + 4, Color.Silver, .74f); if (Button(x + 156, b, 70, "After") && page < pages - 1) page++; if (Button(x + 240, b, 150, "Look on GitHub")) Fetch(); Text(say, x + 402, b + 4, Color.Silver, .72f, 226);
        }

        /// <summary>Lights out.</summary>
        public static void Show(string f)
        {
            var r = Film.Load(f); if (r == null) { say = "this film can't be read"; return; } if (Duel.On) Duel.Quit(); if (Crowd.On) Crowd.Stop(); if (Buddy.On) Buddy.Leave(); Main.LocalPlayer.GetModPlayer<BotPlayer>().Stop();
            if (reel == null) home = Main.LocalPlayer.position; reel = r; file = f; Shelf = false; at = 0f; still = false; speed = 1f; who = 0; clock = -1; Viewer.FreeCam = Viewer.Follow = false; corner = new Vector2(Math.Clamp(Main.maxTilesX / 2 - r.W / 2, 60, Math.Max(60, Main.maxTilesX - r.W - 60)) * 16, Math.Clamp((int)Main.worldSurface / 2, 60, Math.Max(60, Main.maxTilesY - r.H - 60)) * 16);
            cast = r.Cast.Select(a => { var p = new Player { name = a.Name, hairColor = a.Tint, shirtColor = a.Tint, underShirtColor = a.Tint, pantsColor = new Color(55, 65, 130) }; for (int k = 0; k < 8; k++) if (a.Worn[k] > 0) p.armor[k].SetDefaults(a.Worn[k]); return p; }).ToArray(); eye = corner + Spot(0);
        }
        public static void Stop() { if (reel == null) return; reel = null; cast = null; Viewer.FreeCam = false; var p = Main.LocalPlayer; if (p == null) return; p.ghost = false; p.position = home; p.velocity = Vector2.Zero; p.fallStart = (int)(home.Y / 16f); p.SetImmuneTimeForAllTypes(120); }
        public override void OnWorldUnload() { Stop(); Shelf = false; } public override void PreSaveAndQuit() => Stop(); public override void OnWorldLoad() => looked = 0;
        public override void PreUpdatePlayers() { if (!On) return; var p = Main.LocalPlayer; if (p.dead) return; p.ghost = true; p.immune = true; p.immuneTime = Math.Max(p.immuneTime, 10); p.position = home; p.velocity = Vector2.Zero; }
        public override void PostUpdatePlayers() { if (!On) return; var p = Main.LocalPlayer; p.position = home; p.velocity = Vector2.Zero; var k = Terraria.GameInput.PlayerInput.Triggers; if (k != null && !Main.dedServ) { Main.mouseLeft = k.Current.MouseLeft; Main.mouseRight = k.Current.MouseRight; } }

        static int Here => Math.Clamp((int)at, 0, reel.Shots.Length - 1); static float Part => Math.Clamp(at - Here, 0f, 1f); static Film.Shot Next => reel.Shots[Math.Min(Here + 1, reel.Shots.Length - 1)];
        static Vector2 Spot(int i) { ref var a = ref reel.Shots[Here].Bots[i]; ref var b = ref Next.Bots[i]; return Vector2.Lerp(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y), Part) + new Vector2(10, 21); }
        static float Angle(float a, float b) => a + MathHelper.WrapAngle(b - a) * Part;
        static bool Later(Film.Thing[] l, in Film.Thing t, out Film.Thing n) { foreach (var q in l) if (q.Id == t.Id && q.Type == t.Type && Math.Abs(q.X - t.X) < 300f && Math.Abs(q.Y - t.Y) < 300f) { n = q; return true; } n = t; return false; }

        /// <summary>In the world: everything else is covered.</summary>
        public static void World()
        {
            double now = Main.timeForVisualEffects; if (clock >= 0 && !still && !pull) at = Math.Min(reel.Shots.Length - 1, at + (float)Math.Clamp(now - clock, 0, 10) * speed / Film.Every); clock = now; if (reel.Shots[Here].Bots[who].Dead) for (int i = 0; i < cast.Length; i++) if (!reel.Shots[Here].Bots[i].Dead) { who = i; break; }
            eye = Vector2.Lerp(eye, corner + Spot(who), pull ? 1f : .2f); var s = reel.Shots[Here]; var n = Next; Vector2 o = corner - Main.screenPosition; Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(-200, -200, Main.screenWidth + 400, Main.screenHeight + 400), new Rectangle(0, 0, 1, 1), new Color(24, 26, 48));
            if (reel.Look != null) Scenery.Draw(reel.Look, reel.W, reel.H, o); else
            for (int y = Math.Max(0, (int)(-o.Y / 16)); y < Math.Min(reel.H, (Main.screenHeight - o.Y) / 16 + 1); y++) for (int x = Math.Max(0, (int)(-o.X / 16)); x < Math.Min(reel.W, (Main.screenWidth - o.X) / 16 + 1); x++) { int k = reel.Ground[y * reel.W + x]; if (k != Sim.AIR) Tile(k, x, y, o, reel.Ground, reel.W, 1f); }
            foreach (var t in s.Flying) { if (t.Type <= 0 || t.Type >= ProjectileLoader.ProjectileCount) continue; bool more = Later(n.Flying, t, out var q); Main.instance.LoadProjectile(t.Type); var x = TextureAssets.Projectile[t.Type].Value; int hi = x.Height / Math.Max(1, Main.projFrames[t.Type]); Vector2 p = Vector2.Lerp(new Vector2(t.X, t.Y), new Vector2(q.X, q.Y), more ? Part : 0f); Main.spriteBatch.Draw(x, o + p, new Rectangle(0, 0, x.Width, hi), Color.White, Angle(t.Turn, q.Turn), new Vector2(x.Width / 2f, hi / 2f), 1f, SpriteEffects.None, 0f); }
            foreach (var t in s.Foes) { if (t.Type <= 0 || t.Type >= NPCLoader.NPCCount) continue; bool more = Later(n.Foes, t, out var q); Main.instance.LoadNPC(t.Type); var x = TextureAssets.Npc[t.Type].Value; int c = Math.Max(1, Main.npcFrameCount[t.Type]), hi = x.Height / c, f = (t.Look > 0 ? c / 2 : 0) + (c >= 6 ? Here / 2 % 3 : 0); Vector2 p = Vector2.Lerp(new Vector2(t.X, t.Y), new Vector2(q.X, q.Y), more ? Part : 0f); Main.spriteBatch.Draw(x, o + p, new Rectangle(0, hi * Math.Min(f, c - 1), x.Width, hi), Color.White, Angle(t.Turn, q.Turn), new Vector2(x.Width / 2f, hi / 2f), 1f, SpriteEffects.None, 0f); }
            for (int i = 0; i < cast.Length; i++)
            {
                var b = s.Bots[i]; Vector2 p = o + Spot(i) - new Vector2(10, 21); if (b.Dead) continue; if (Looks.Stars) Looks.Star(i, b.Pose, b.Dir, p); else { Box(p.X, p.Y, 20, 42, reel.Cast[i].Tint); } int held = Math.Abs((int)b.Held); if (b.Held > 0 && held < ItemLoader.ItemCount) { Main.instance.LoadItem(held); var x = TextureAssets.Item[held].Value; Main.spriteBatch.Draw(x, p + new Vector2(10, 20), null, Color.White, b.Aim / 1000f, new Vector2(b.Dir > 0 ? 0 : x.Width, x.Height / 2f), .9f, b.Dir > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f); }
                Life(p.X - 8, p.Y - 10, 36, b.Life / (float)Math.Max(1, (int)b.Most)); if (cast.Length > 1) Text(reel.Cast[i].Name, p.X - 12, p.Y - 28, reel.Cast[i].Tint, .74f);
            }
        }
        /// <summary>The bar below.</summary>
        public static void Panel()
        {
            int w = Math.Min(900, Main.screenWidth - 40), x = (Main.screenWidth - w) / 2, y = Main.screenHeight - 112; Box(x, y, w, 100, new Color(20, 24, 45) * .93f); if (new Rectangle(x, y, w, 100).Contains(Main.mouseX, Main.mouseY)) Main.LocalPlayer.mouseInterface = true; var s = reel.Shots[Here];
            Text($"{reel.Title}{(cast.Length > 1 ? $", {cast.Length} bots" : "")}: {(reel.Won ? "won" : "lost")} in {Duel.Time(reel.Ticks)}", x + 12, y + 7, Color.Gold, .84f, w - 300); Text($"{reel.When}, TerraBot {reel.Version}", x + w - 270, y + 9, Color.Silver, .7f, 260);
            int bx = x + 12, by = y + 36, bw = w - 24; float far = reel.Shots.Length - 1; Box(bx, by, bw, 6, new Color(55, 65, 130)); Box(bx, by, bw * at / far, 6, new Color(40, 160, 90)); foreach (var (q, kind, _) in reel.Marks) Box(bx + bw * q / far - 1, by - (kind == 0 ? 3 : 6), kind == 0 ? 2 : 3, kind == 0 ? 12 : 18, kind == 0 ? Color.Red * .8f : kind == 1 ? Color.Gold : Color.White); Box(bx + bw * at / far - 4, by - 6, 8, 18, pull ? Color.Gold : Color.White);
            if (new Rectangle(bx - 6, by - 10, bw + 12, 26).Contains(Main.mouseX, Main.mouseY) && Main.mouseLeft && Main.mouseLeftRelease) pull = true; if (!Main.mouseLeft) pull = false; if (pull) { at = Math.Clamp((Main.mouseX - bx) / (float)bw, 0f, 1f) * far; Main.LocalPlayer.mouseInterface = true; }
            int t = y + 66, l = x + 12; if (Button(l, t, 70, at >= far ? "Again" : still ? "Play" : "Pause", still)) { if (at >= far) { at = 0f; still = false; } else still = !still; } if (Button(l + 76, t, 60, "- 5 s")) at = Math.Max(0f, at - 100f); if (Button(l + 142, t, 60, "+ 5 s")) at = Math.Min(far, at + 100f); if (Button(l + 208, t, 90, $"Speed {speed:0.##}x", speed != 1f)) speed = speed >= 4f ? .25f : speed * 2f;
            if (Button(l + 304, t, 130, "Before a hit")) { int q = reel.Marks.Where(m => m.Kind != 1 && m.Shot < at - 2).Select(m => m.Shot).DefaultIfEmpty(-1).Max(); if (q < 0) q = reel.Marks.Where(m => m.Kind != 1).Select(m => m.Shot).DefaultIfEmpty(0).Max(); at = Math.Max(0, q - 40); } if (cast.Length > 1 && Button(l + 440, t, 110, $"Watch {reel.Cast[(who + 1) % cast.Length].Name}")) { who = (who + 1) % cast.Length; Viewer.FreeCam = false; } if (Button(l + 556, t, 100, "Free cam (V)", Viewer.FreeCam)) Viewer.ToggleCam(); if (Path.GetFileName(file).StartsWith("last ") && Button(l + 662, t, 90, "Keep it")) { Film.Keep(file); file = Path.Combine(Film.Folder, "kept " + Path.GetFileName(file)[5..]); } if (Button(x + w - 102, t, 90, "Stop (F7)")) { Stop(); if (!RealView.Return()) { Shelf = true; looked = 0; } return; }
            RealView.OverFilm(at * Film.Every / 60f);
            // Life of the bosses, and who did what.
            int k = 0; foreach (var f in s.Foes) if (f.Most >= 2000 && k < 4) { int fx = (Main.screenWidth - 700) / 2 + k % 2 * 354, fy = 16 + k / 2 * 26; float v = f.Life / (float)Math.Max(1, f.Most); Box(fx, fy, 346, 22, Color.Black * .7f); Box(fx + 2, fy + 2, 342 * v, 18, f.Type == NPCID.Spazmatism ? new Color(70, 170, 70) : new Color(200, 60, 60)); Text($"{Lang.GetNPCNameValue(f.Type)} {f.Life} of {f.Most}", fx + 8, fy + 2, Color.White, .74f, 330); k++; }
            int r = Main.screenHeight / 2 - cast.Length * 24; for (int i = 0; i < cast.Length; i++, r += 48) { var b = s.Bots[i]; Box(14, r, 230, 44, (i == who ? new Color(60, 70, 130) : new Color(20, 24, 45)) * .9f); Text($"{reel.Cast[i].Name}  {reel.Cast[i].Arm}", 22, r + 4, b.Dead ? Color.Gray : reel.Cast[i].Tint, .76f, 214); Life(22, r + 27, 110, b.Life / (float)Math.Max(1, (int)b.Most)); Text(b.Dead ? "dead" : $"{b.Life}{(reel.Cast[i].Damage > 0 ? $", did {reel.Cast[i].Damage}" : "")}", 138, r + 22, Color.White, .7f, 100); }
        }
    }
}
