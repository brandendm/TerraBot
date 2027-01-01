using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// The real run is stuck. First the movement network may try (Tune.Rescue). Then it asks: the person takes over, gets past it and gives it back. What was there becomes a spot for practice.
    /// The test games on GitHub write their spots into the log, tools/spots.py collects the commonest, and every game can practise them.
    /// </summary>
    public class Help : ModSystem
    {
        sealed class Spot { public byte[] T; public Point Corner, From, Goal; }
        public static bool Asking { get; private set; } public static bool Showing { get; private set; } public static string Why = "", Note = ""; public static int Asked, Told; static Spot seen; static Core.Spot at; static int since, logged; static Mover rescue; static int trying;

        static int Pick(Player p) { int b = Pack.BestPick(p); return b < 0 ? 0 : p.inventory[b].pick; }
        static Point Stand(byte[] t, int x, int y, int r) { Point best = default; int near = 999; for (int v = y - r; v <= y + r; v++) for (int u = x - r; u <= x + r; u++) { if (u < 3 || v < 3 || u > Sim.CW - 5 || v > Sim.CH - 7 || !Sim.Stand(t, u, v)) continue; int d = Math.Abs(u - x) + Math.Abs(v - y); if (d < near) { near = d; best = new Point(u, v); } } return best; }
        /// <summary>The piece of world round a trip, as the practice world keeps it. The body's upper left tile counts.</summary>
        static Spot Cut(Point from, Point to, int pick)
        {
            int x0 = Math.Clamp((from.X + to.X) / 2 - Sim.CW / 2, 42, Main.maxTilesX - Sim.CW - 42), y0 = Math.Clamp((from.Y + to.Y) / 2 - Sim.CH / 2, 42, Main.maxTilesY - Sim.CH - 42); var t = new byte[Sim.CW * Sim.CH]; for (int y = 0; y < Sim.CH; y++) for (int x = 0; x < Sim.CW; x++) t[y * Sim.CW + x] = Mover.Kind(x0 + x, y0 + y, pick > 0 ? pick : 40);
            Point a = Stand(t, from.X - x0, from.Y - y0, 4), b = Stand(t, to.X - x0, to.Y - y0, 5); return a == default || b == default || Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < 8 ? null : new Spot { T = t, Corner = new Point(x0, y0), From = a, Goal = b };
        }
        static Point Feet(Core.Spot s) => new(s.X, s.Y - 2);
        static bool Rests(string s) => s.StartsWith("getting well") || s.StartsWith("healing") || s.StartsWith("sleeping") || s.StartsWith("waiting") || s.StartsWith("resting") || s.Contains("at the camp");
        static readonly List<(Point At, uint When)> graves = new();
        /// <summary>Four deaths at one place within ten minutes: it will not get past that by itself.</summary>
        public static void Died(BotPlayer bp) { if (Duel.On || bp.Player.whoAmI != Main.myPlayer) return; var p = (bp.Player.Center / 16f).ToPoint(); graves.RemoveAll(g => Main.GameUpdateCount - g.When > 36000); graves.Add((p, Main.GameUpdateCount)); int n = graves.Count(g => Math.Abs(g.At.X - p.X) < 35 && Math.Abs(g.At.Y - p.Y) < 30); if (n >= 4) { graves.Clear(); Ask(bp, $"dying at the same place, {n} times by now"); } }
        /// <summary>Something else than the way: what to do next, or a place where it keeps dying.</summary>
        public static void Ask(BotPlayer bp, string why) { BotLog.Write("asks for help: " + why); Real.Event(bp, "stuck", "Needs help: " + why); if (Main.dedServ || Showing || Duel.On || Crowd.On || bp.Mode != BotMode.Running) return; at = Runner.Where(bp.Player); seen = null; Why = why; Asking = true; since = 0; Asked++; Main.NewText($"TerraBot needs help: {why}.", 255, 200, 80); }
        static long bag; static long Bag(Player p) { long v = 0; for (int i = 0; i < 58; i++) v += p.inventory[i].type * 31L * p.inventory[i].stack; return v; } public static void Mark(Player p) => bag = Bag(p);
        /// <summary>It has stood round here for two thirds of a minute, with nothing it is waiting for.</summary>
        public static void Stuck(BotPlayer bp, Core.Spot now)
        {
            if (Rests(bp.Doing) || Duel.On || Crowd.On || bp.Player.dead || Bag(bp.Player) != bag) return; /* something goes into the bag or out of it: it is at work */ Runner l = bp.Legs; at = now; Why = bp.Doing; Point to = default; for (int k = l.Steps.Count - 1; k > l.Index; k--) { var q = l.Steps[k].To; if (Math.Abs(q.X - now.X) < 95 && Math.Abs(q.Y - now.Y) < 65) { to = Feet(q); break; } }
            seen = to == default ? null : Cut(Feet(now), to, Pick(bp.Player)); BotLog.Write($"stuck at {now} for 40 seconds while {bp.Doing}, {l.Steps.Count - l.Index} steps left, towards {to}");
            if (seen != null && Main.dedServ && logged < 5) { logged++; BotLog.Write("SPOT " + Convert.ToBase64String(Pack9(seen, 2, Gear(bp.Player)))); }
            Real.Event(bp, "stuck", $"Stuck while {bp.Doing}"); if (seen != null) Real.Stuck(Pack9(seen, 2, Gear(bp.Player)));
            if (Tune.Rescue > 0f && to != default && rescue == null) { rescue = new Mover(to.X, to.Y, (int)Main.GameUpdateCount); trying = 0; BotLog.Write($"the network tries to get from {now} to {to}"); }
            if (!Main.dedServ && !Showing) { Asking = true; since = 0; Asked++; Note = ""; Main.NewText($"TerraBot is stuck while {bp.Doing}. You can show it how.", 255, 200, 80); }
        }
        /// <summary>The network has the keys for up to twenty seconds.</summary>
        public static bool Rescue(BotPlayer bp, ref Inputs io)
        {
            if (rescue == null) return false; var p = bp.Player; if (p.dead || ++trying > 60 * 20) { BotLog.Write("the network did not get there either"); rescue = null; bp.Legs.Forget(); return false; }
            var k = rescue.Tick(p, default, false); if (rescue.Finished) { BotLog.Write($"the network {(rescue.There ? "got there" : "gave up")} after {trying} ticks"); rescue = null; bp.Legs.Forget(); return false; } io = k; Wheel.Held = Main.GameUpdateCount; bp.Doing = "letting the movement network try"; return true;
        }
        static int Gear(Player p) { bool hook = Zip.Reach(p.miscEquips[4]) > 0f; return hook ? 10 : 11; }
        static byte[] Pack9(Spot s, int kind, int gear) { using var m = new MemoryStream(); using (var z = new GZipStream(m, CompressionLevel.SmallestSize, true)) using (var w = new BinaryWriter(z)) { w.Write("lesson 1"); foreach (int v in new[] { s.From.X, s.From.Y, s.Goal.X, s.Goal.Y, gear, 0, kind, 0, 0 }) w.Write(v); w.Write(s.T); foreach (float v in Crowd.Floats(Crowd.Wear(gear, false))) w.Write(v); } return m.ToArray(); }

        // ---- the person shows it ----
        public static void Show(BotPlayer bp) { if (bp.Mode != BotMode.Running) return; Asking = false; Showing = true; rescue = null; bp.ToggleControl(); Note = "Get past it. Then press GIVE IT BACK."; }
        public static void No() { Asking = false; }
        /// <summary>Called whenever the bot gets the keys again.</summary>
        public static void Back(BotPlayer bp)
        {
            if (!Showing) return; Showing = false; Told++; var now = Runner.Where(bp.Player); int far = Math.Abs(now.X - at.X) + Math.Abs(now.Y - at.Y); BotLog.Write($"shown a way from {at} to {now} while {Why}"); if (far < 8) { Note = "Thanks. It goes on."; since = 0; return; }
            // From here it plans anew. And the place, as it was before, is kept for the crowd.
            Spot s = seen; if (s != null && Math.Abs(now.X - s.Corner.X - Sim.CW / 2) < Sim.CW / 2 - 6 && Math.Abs(now.Y - s.Corner.Y - Sim.CH / 2) < Sim.CH / 2 - 8) { Point b = Stand(s.T, now.X - s.Corner.X, now.Y - 2 - s.Corner.Y, 5); if (b != default) s = new Spot { T = s.T, Corner = s.Corner, From = s.From, Goal = b }; } else s = Cut(Feet(at), Feet(now), Pick(bp.Player)) ?? seen;
            if (s == null) { Note = "Thanks. It goes on."; return; } try { Directory.CreateDirectory(Folder); File.WriteAllBytes(Path.Combine(Folder, $"mine {DateTime.Now:yyyy-MM-dd HH-mm-ss}.lvl"), Pack9(s, 0, Gear(bp.Player))); all = null; Note = "Thanks! It goes on, and the crowd can practise that spot now."; } catch (IOException e) { Note = e.Message; }
        }
        public override void PostUpdateEverything() { since++; if (Asking && since > 60 * 120) Asking = false; if (Main.LocalPlayer != null && !Main.dedServ && Asking && at.X > 0) { var n = Runner.Where(Main.LocalPlayer); if (Math.Abs(n.X - at.X) + Math.Abs(n.Y - at.Y) > 25) Asking = false; } if (!Showing && since > 60 * 15 && !Asking) Note = ""; }
        public override void OnWorldUnload() { Asking = Showing = false; rescue = null; seen = null; logged = 0; Note = ""; graves.Clear(); }

        // ---- the spots of real games, for the crowd: the person's own and those of the test games ----
        static string Folder => Path.Combine(Main.SavePath, "TerraBot levels", "real"); static List<byte[]> all; static int next; static Task asking; static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(40) }; const string Root = "https://raw.githubusercontent.com/brandendm/TerraBot/main/data/stuck/"; public static int Count => All.Count;
        static List<byte[]> All { get { if (all == null) { all = new(); try { if (Directory.Exists(Folder)) foreach (string f in Directory.GetFiles(Folder, "*.lvl").OrderByDescending(f => Path.GetFileName(f).StartsWith("mine")).ThenByDescending(f => f).Take(200)) all.Add(File.ReadAllBytes(f)); } catch (IOException) { } } return all; } }
        public static void Fetch()
        {
            if (Main.dedServ || asking != null) return; asking = Task.Run(async () => { try { Directory.CreateDirectory(Folder); var want = (await web.GetStringAsync(Root + "index.txt?" + DateTime.UtcNow.Ticks)).Split('\n').Select(l => l.Trim()).Where(l => l.EndsWith(".lvl") && l.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '.')).Take(120).ToHashSet(); foreach (var f in want) { string to = Path.Combine(Folder, f); if (File.Exists(to)) continue; var b = await web.GetByteArrayAsync(Root + Uri.EscapeDataString(f)); if (b.Length < 60000) File.WriteAllBytes(to, b); } foreach (string f in Directory.GetFiles(Folder, "*.lvl")) if (!Path.GetFileName(f).StartsWith("mine") && !want.Contains(Path.GetFileName(f))) File.Delete(f); Main.QueueMainThreadAction(() => all = null); } catch (Exception) { } });
        }
        /// <summary>The next one: ground, start, goal.</summary>
        public static (byte[] T, Point From, Point Goal)? Next(Random r = null)
        {
            var l = All; for (int k = 0; k < Math.Min(8, l.Count); k++) try { var raw = l[r != null ? r.Next(l.Count) : next++ % l.Count]; using var z = new GZipStream(new MemoryStream(raw), CompressionMode.Decompress); using var b = new BinaryReader(z); if (b.ReadString() != "lesson 1") continue; var v = new int[9]; for (int i = 0; i < 9; i++) v[i] = b.ReadInt32(); var t = b.ReadBytes(Sim.CW * Sim.CH); if (t.Length != Sim.CW * Sim.CH || v[0] < 3 || v[1] < 3 || v[2] < 3 || v[3] < 3 || v[0] > Sim.CW - 5 || v[2] > Sim.CW - 5 || v[1] > Sim.CH - 7 || v[3] > Sim.CH - 7 || t.Any(q => q > 13)) continue; return (t, new Point(v[0], v[1]), new Point(v[2], v[3])); } catch (Exception) { }
            return null;
        }
        /// <summary>This one next.</summary>
        public static void First(string file) { try { All.Insert(0, File.ReadAllBytes(file)); next = 0; } catch (IOException) { } }
        /// <summary>Tests without the files.</summary>
        public static void Add(byte[] raw) => All.Add(raw); public static byte[] Last => seen == null ? null : Pack9(seen, 2, 10);
    }
}
