using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// Up to two hundred movement networks at once in this world's own ground, to watch. Each has a copy of the place to itself (Sim.cs, the practice world), so they don't get in each other's way and nothing here is changed.
    /// The learning is done on GitHub; this shows what that looks like, with the best network or the one that learns right now. Places where most of them fail are written down, as lessons for practice.
    /// </summary>
    public class Crowd : ModSystem
    {
        public sealed class One { public Sim S = new(); public int[] Keys = new int[5]; public Color Tint; public Random Dice; public int Delay; public int Number, Vote, Fam; public float Echo; public uint Seed; public readonly List<byte> Log = new(); public float Was; public float Turn; public readonly List<Vector2> Path = new(); }
        public static bool On { get; private set; } public static int Size = 100, Where; public static readonly int[] Sizes = { 25, 50, 100, 200 }; public static readonly string[] Places = { "anywhere", "rolling cactuses", "lava", "stuck in real games" };
        public static bool Stay; public static readonly List<One> All = new(); public static Point Corner, Goal, From; public static byte[] Ground { get; private set; } static ushort[] way;
        public static int Round { get; private set; } public static int Clock { get; private set; } public static int There, Dead, Slow; public static float Best; public static double Cost { get; private set; }
        public static readonly Dictionary<string, int> Ends = new(); public static readonly List<(Vector2 At, string Why)> Marks = new(); public static int Runs, Made; public static string Note = "";
        /// <summary>The one on the screen: whoever was clicked, else the one in front.</summary>
        public static One Seen { get; private set; } public static One Picked; public static Vector2 Eye { get; private set; }
        static float[] net; static int cells, rest; static Vector2 home; static Random dice = new(); public static int Dice { set => dice = new Random(value); } static readonly ThreadLocal<(float[] See, float[] A, float[] B, float[] O)> desk = new(() => (new float[Sim.OBS], new float[1024], new float[512], new float[24]));
        /// <summary>Marks as they are given, floating up from whoever got them.</summary>
        public static readonly List<(Vector2 At, string Say, Color Ink, int Born)> Pops = new(); static int beat; public static float Average { get; private set; }
        public static int Age(int born) => beat - born;
        static void Pop(One b, string say, Color c) { if (Pops.Count < 120) Pops.Add((World(b) + new Vector2(dice.Next(-10, 11), -14), say, c, beat)); }
        static void Mark(int ticks)
        {
            beat += 1; Pops.RemoveAll(q => beat - q.Born > 55); float sum = 0f; foreach (var b in All)
            {
                sum += b.S.Score; if (b.Turn < 0f) continue; if (b.S.over == 0 && b.S.Ouch > .01f) { Pop(b, $"-{b.S.Ouch:0.00} hurt", Color.Red); b.S.Ouch = 0f; }
                if (b == Seen && b.S.over == 0 && beat % 30 == 0) { float d = b.S.Near - b.Was; b.Was = b.S.Near; if (d > .05f) Pop(b, $"+{d:0.0} closer", Color.LightGreen); else if (d < -.05f) Pop(b, $"{d:0.0} further away", Color.Orange); else if (b.S.Lazy < 0f) Pop(b, "- standing about", Color.Gray); }
            }
            Average = sum / Math.Max(1, All.Count);
        }
        /// <summary>The person's own opinion of a run. It never changes the marks: a good run is kept as an example, a bad one as a place to practise again.</summary>
        public static void Say(One b, int vote) { if (b == null || b.Vote == vote || School.Busy) return; b.Vote = vote; if (School.On)
            {
                if (vote < 0 && b.S.over == 0) { b.S.over = 3; b.S.End = "taken out"; } Pop(b, vote > 0 ? "GOOD!" : "BAD!", vote > 0 ? Color.Gold : Color.OrangeRed); if (Reviewing) { int n = 0; foreach (var o in All) if (Alike(o, b, vote)) { o.Echo = vote * (b.S.over == 2 && vote < 0 ? .2f : .5f); n++; } if (b.S.End != "taken out") Keep(b); Note = $"Bot {b.Number}: {(vote > 0 ? "good. They will do more of that" : b.S.over == 2 ? "made it, but not well. They will do a little less of that" : "bad. They will do less of that")}{(n > 0 ? $". Counts for {n} like it too" : "")}."; if (b == Chosen) Skip(); } else Note = $"Bot {b.Number}: {(vote > 0 ? "good" : "bad, taken out")}."; return;
            } Pop(b, vote > 0 ? "WELL DONE!" : "NOT LIKE THAT!", vote > 0 ? Color.Gold : Color.OrangeRed); if (b.S.over != 0) Keep(b); Note = vote > 0 ? "Kept as an example if it arrives. The marks stay as they are." : "Noted: this place gets practised more. The marks stay as they are."; }
        public static int Votes { get; private set; }
        static void Keep(One b)
        {
            if (b.Vote == 0 || b.Log.Count == 0 || School.On && (!Blank || outside)) return; try
            {
                Directory.CreateDirectory(Shelf); if (Directory.GetFiles(Shelf, "*.run").Length > 300) { Note = "There are 300 votes waiting already. Claude should collect them first."; return; } Votes++;
                using var f = new System.IO.Compression.GZipStream(File.Create(Path.Combine(Shelf, $"{DateTime.Now:yyyy-MM-dd HH-mm-ss} {b.Number}.run")), System.IO.Compression.CompressionLevel.Optimal); using var w = new BinaryWriter(f); var g = b.S.g;
                w.Write("run 1"); foreach (int v in new[] { From.X, From.Y, Goal.X, Goal.Y, b.Vote, b.S.over, (int)b.Seed, b.S.Loosen ? 1 : 0, Blank && !outside ? 1 : 0, b.S.t }) w.Write(v); foreach (float v in new[] { g.run, g.js, g.jh, g.hr, g.hs, g.hn, g.wings, g.cloud, g.ds, g.dd, g.nofall ? 1f : 0f, g.pick, g.swing, g.blocks, g.life, g.def, g.dps, g.foes, b.S.Score, Average }) w.Write(v); w.Write(Ground); w.Write(b.Log.Count); w.Write(b.Log.ToArray());
            }
            catch (IOException e) { Note = "Could not save: " + e.Message; }
        }
        /// <summary>The fastest way anybody has found here so far.</summary>
        public static readonly List<Vector2> Trail = new(); static int trail;
        static readonly List<One> rank = new(); static int ranked;
        /// <summary>The table: who is there, by time; who is on the way, by what is left; then those that failed, by how far they came.</summary>
        public static List<One> Table { get { if (Math.Abs(Clock - ranked) >= 12) { ranked = Clock; rank.Sort((a, b) => { int A = a.S.over == 2 ? 0 : a.S.over == 0 ? 1 : 2, B = b.S.over == 2 ? 0 : b.S.over == 0 ? 1 : 2; return A != B ? A.CompareTo(B) : A == 0 ? a.S.t.CompareTo(b.S.t) : A == 1 ? a.S.Left.CompareTo(b.S.Left) : b.S.Part.CompareTo(a.S.Part); }); } return rank; } }

        // ---- the person builds a lesson ----
        /// <summary>The ground as the world has it. What differs in Ground was painted.</summary>
        public static byte[] Real { get; private set; } public static bool Building, Blank, Painted; public static int Brush = 1, Wide = 3; static Point? last;
        public static readonly (string Name, int Kind)[] Paints = { ("Erase", Sim.AIR), ("Stone", Sim.SOLID), ("Hard wall", Sim.IRON), ("Lava", Sim.LAVA), ("Water", Sim.WATER), ("Cactus", Sim.CACT), ("Sand", Sim.SAND), ("Spikes", Sim.SPIKE), ("Cobweb", Sim.WEB), ("Platform", Sim.PLAT), ("Start", -1), ("Goal", -2) };
        public static void Build() { then = -1f; if (part < 1f) { From = origin; part = 1f; } Playing = false; Building = true; Note = ""; UI.Viewer.FreeCam = true; UI.Viewer.Look(Eye); last = null; }
        /// <summary>An empty hall to fill, with nothing of the world in it.</summary>
        public static void Empty()
        {
            var t = new byte[Sim.CW * Sim.CH]; for (int y = 0; y < Sim.CH; y++) for (int x = 0; x < Sim.CW; x++) t[y * Sim.CW + x] = (byte)(x < 4 || y < 4 || x >= Sim.CW - 4 || y >= Sim.CH - 4 ? Sim.IRON : y >= 110 ? Sim.SOLID : Sim.AIR);
            Ground = t; Real = (byte[])t.Clone(); Blank = true; outside = false; Painted = true; From = new Point(60, 107); Goal = new Point(150, 107); Marks.Clear(); Trail.Clear(); UI.Viewer.Look(new Vector2((Corner.X + 105) * 16, (Corner.Y + 95) * 16)); Note = "";
        }
        static void Dot(int cx, int cy)
        {
            int kind = Paints[Brush].Kind; if (kind == Sim.CACT) { if (cx < 3 || cy < 3 || cx > Sim.CW - 5 || cy > Sim.CH - 5) return; for (int k = 0; k < 4; k++) if (Ground[(cy + k / 2) * Sim.CW + cx + k % 2] == Sim.CACT) return; for (int k = 0; k < 4; k++) Ground[(cy + k / 2) * Sim.CW + cx + k % 2] = Sim.CACT; return; }
            int a = (Wide - 1) / 2; for (int y = cy - a; y < cy - a + Wide; y++) for (int x = cx - a; x < cx - a + Wide; x++) if (x > 2 && y > 2 && x < Sim.CW - 3 && y < Sim.CH - 3) Ground[y * Sim.CW + x] = (byte)kind;
        }
        /// <summary>The brush at this block; down: the button is held.</summary>
        public static void Paint(Point world, bool down)
        {
            if (!down) { last = null; return; } int x = world.X - Corner.X, y = world.Y - Corner.Y; if (x < 1 || y < 1 || x >= Sim.CW - 1 || y >= Sim.CH - 1) return; int kind = Paints[Brush].Kind;
            if (kind < 0) { for (int k = 0; k < 30; k++) if (Sim.Stand(Ground, x, y - 2 + k)) { if (kind == -1) From = new Point(x, y - 2 + k); else Goal = new Point(x, y - 2 + k); Painted = true; return; } return; }
            Point f = last ?? new Point(x, y); int n = Math.Max(1, Math.Max(Math.Abs(x - f.X), Math.Abs(y - f.Y))); for (int k = 0; k <= n; k++) Dot(f.X + (x - f.X) * k / n, f.Y + (y - f.Y) * k / n); last = new Point(x, y); Painted = true;
        }
        /// <summary>Off they go, if there is a way at all.</summary>
        public static bool Try()
        {
            if (!Sim.Stand(Ground, From.X, From.Y)) { Note = "Nobody can stand at the start. Put it somewhere else."; return false; } if (!Sim.Stand(Ground, Goal.X, Goal.Y)) { Note = "Nobody can stand at the goal. Put it somewhere else."; return false; }
            var d = Sim.Flood(Ground, Goal.X, Goal.Y, Wear()); int far = d[From.Y * Sim.CW + From.X]; if (far >= Sim.FAR) { Note = "There is no way from the start to the goal."; return false; } if (far < 15) { Note = "Start and goal are too close together."; return false; }
            way = d; origin = From; stuck = 0; part = 1f; leap = .3f; rose = false; Building = false; Stay = true; Round = 0; Runs = Made = 0; Ends.Clear(); Marks.Clear(); Trail.Clear(); Note = ""; UI.Viewer.FreeCam = false; Line(); return true;
        }
        /// <summary>What a lesson is worth: one learns most from what sometimes works.</summary>
        public static string Lesson(out float good)
        {
            good = 0f; if (Runs < 1) return "Let them try it first."; float s = Made / (float)Runs; good = s <= 0f ? .05f : s < .1f ? .5f : s < .75f ? 1f : s < .9f ? .5f : .15f;
            if (then >= 0f) return $"{100 * s:0}% make it now. When you built it: {then:0}%."; return s <= 0f ? "Nobody made it: too hard, or impossible." : s < .1f ? $"{100 * s:0}% made it: very hard, still useful." : s < .75f ? $"{100 * s:0}% made it: a great lesson!" : s < .9f ? $"{100 * s:0}% made it: a bit easy." : $"{100 * s:0}% made it: too easy to teach much.";
        }
        // ---- missions: what the networks are worst at, as little building jobs ----
        /// <summary>A lesson out of a place of the person's own world stays on this computer.</summary>
        static bool outside; static int done = -1; static int Count(int kind) => Ground == null ? 0 : Ground.Count(k => k == kind);
        static readonly (string Say, Func<bool> Has)[] Jobs = { ("rolling cactuses on the way (4 or more)", () => Count(Sim.CACT) >= 16), ("a lava pit, 40 or more blocks of lava", () => Count(Sim.LAVA) >= 40), ("lava and cactuses together", () => Count(Sim.LAVA) >= 20 && Count(Sim.CACT) >= 8), ("sand overhead, 60 or more blocks", () => Count(Sim.SAND) >= 60), ("spikes, 20 or more", () => Count(Sim.SPIKE) >= 20), ("lava with monsters on", () => Count(Sim.LAVA) >= 20 && Moves.Monsters) };
        public static int Done { get { if (done < 0) try { string f = Path.Combine(Shelf, "missions.txt"); done = File.Exists(f) && int.TryParse(File.ReadAllText(f), out int n) ? Math.Clamp(n, 0, 9999) : 0; } catch (IOException) { done = 0; } return done; } }
        static int Top => Done < Jobs.Length ? 75 : Done < 2 * Jobs.Length ? 50 : 30;
        public static string Job => $"Mission {Done + 1}: {Jobs[Done % Jobs.Length].Say}. 10 to {Top}% of the bots should make it. Then save it.";
        static bool Mission(bool save)
        {
            if (!Blank || outside || Runs < 50 || Made * 100 < Runs * 10 || Made * 100 > Runs * Top || !Jobs[Done % Jobs.Length].Has()) return false; if (!save) return true; done = Done + 1; try { File.WriteAllText(Path.Combine(Shelf, "missions.txt"), done.ToString()); } catch (IOException) { } return true;
        }
        public static bool Ready => Mission(false);
        static string Shelf => Path.Combine(Main.SavePath, "TerraBot levels"); static int shown = -1; static float then = -1f;
        public static int Saved { get { try { return Directory.Exists(Shelf) ? Directory.GetFiles(Shelf, "*.lvl").Length : 0; } catch (IOException) { return 0; } } }
        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Shelf); using var f = new System.IO.Compression.GZipStream(File.Create(Path.Combine(Shelf, $"{DateTime.Now:yyyy-MM-dd HH-mm-ss}.lvl")), System.IO.Compression.CompressionLevel.Optimal); using var w = new BinaryWriter(f);
                w.Write("lesson 1"); Body(w, Blank && !outside ? 1 : 0); Note = Mission(true) ? $"MISSION DONE! That makes {Done}." : $"Saved. {Saved + 1} lessons so far.";
            }
            catch (IOException e) { Note = "Could not save: " + e.Message; }
        }
        public static void Open()
        {
            try
            {
                var all = Directory.Exists(Shelf) ? Directory.GetFiles(Shelf, "*.lvl").OrderBy(q => q).ToArray() : Array.Empty<string>(); if (all.Length == 0) { Note = "No saved lessons yet."; return; } shown = (shown + 1) % all.Length;
                using var f = new System.IO.Compression.GZipStream(File.OpenRead(all[shown]), System.IO.Compression.CompressionMode.Decompress); using var r = new BinaryReader(f); if (r.ReadString() != "lesson 1") return; var v = new int[9]; for (int i = 0; i < 9; i++) v[i] = r.ReadInt32(); var t = r.ReadBytes(Sim.CW * Sim.CH); if (t.Length != Sim.CW * Sim.CH) return;
                From = new Point(v[0], v[1]); Goal = new Point(v[2], v[3]); Moves.Gear = Math.Clamp(v[4], 0, Moves.Gears.Length - 1); Moves.Monsters = v[5] == 1; Ground = t; Real = new byte[t.Length]; Array.Fill(Real, (byte)255); Blank = true; outside = v[6] == 0; Painted = true; string name = $"Lesson {shown + 1} of {all.Length}."; then = v[7] > 0 ? 100f * v[8] / v[7] : -1f; if (Try()) Note = name;
            }
            catch (Exception e) when (e is IOException or InvalidDataException) { Note = "Could not open it: " + e.Message; }
        }
        public static Vector2 World(One b) => new(Corner.X * 16 + b.S.x, Corner.Y * 16 + b.S.y);

        public static Sim.Gear Gear => Wear(); public static School.Place Here => new() { T = (byte[])Ground.Clone(), D = way, A = From, B = Goal, Own = Painted };
        static Sim.Gear Wear() => Wear(Moves.Gear, Moves.Monsters);
        internal static Sim.Gear Wear(int gear, bool foes)
        {
            var w = Moves.Gears[gear]; var g = new Sim.Gear { run = 3, acc = .08f, js = 5.01f, jh = 15, hp = 11, life = 0 }; foreach (int k in w.Worn) switch (k) { case ItemID.HermesBoots: g.run = 6; break; case ItemID.AngelWings: g.wings = 100; g.wup = 7.5f; break; case ItemID.CloudinaBottle: g.cloud = 1; break; case ItemID.Tabi: g.ds = 16.9f; g.dd = 20; break; case ItemID.LuckyHorseshoe: g.nofall = true; break; }
            if (w.Hook == ItemID.AmethystHook) { g.hr = 300; g.hs = 10; g.hn = 1; } else if (w.Hook > 0) { g.hr = 400; g.hs = 14; g.hn = 3; } if (w.Pick > 0) { bool good = w.Pick == ItemID.MoltenPickaxe; g.pick = good ? 100 : 40; g.swing = good ? 18 : 13; g.blocks = 100; }
            if (foes) { g.life = 400; g.def = 25; g.dps = 45; g.foes = Main.hardMode ? 13 : 3; } return g;
        }
        static byte[] Copy(int x0, int y0, int pick) { var t = new byte[Sim.CW * Sim.CH]; for (int y = 0; y < Sim.CH; y++) for (int x = 0; x < Sim.CW; x++) t[y * Sim.CW + x] = Mover.Kind(x0 + x, y0 + y, pick > 0 ? pick : 40); return t; }

        public static bool Begin()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || Duel.On) return false; if (!On) { if (Buddy.On) Buddy.Leave(); Main.LocalPlayer.GetModPlayer<BotPlayer>().Stop(); home = Main.LocalPlayer.position; }
            Building = Playing = false; if (!Elsewhere()) { Note = $"No good place found: {Places[Where]}."; if (!On) Main.NewText(Note, 255, 160, 80); return false; }
            if (!On) { if (Learning && !Main.dedServ) School.Begin(); On = true; UI.Viewer.FreeCam = UI.Viewer.Follow = false; Runs = Made = Round = 0; Ends.Clear(); } Line(); return true;
        }
        /// <summary>Another piece of this world, a goal in it and a start from which it can be reached.</summary>
        static bool Elsewhere()
        {
            if (Search() is not { } f) return false; Corner = f.Corner; Ground = f.T; Real = (byte[])f.T.Clone(); Blank = Painted = false; outside = false; if (Where == 3) { Corner = new Point(Math.Clamp(Main.maxTilesX / 2 - Sim.CW / 2, 45, Main.maxTilesX - Sim.CW - 45), Math.Clamp((int)Main.worldSurface / 2, 45, Main.maxTilesY - Sim.CH - 45)); Blank = outside = true; Array.Fill(Real, (byte)255); } Trail.Clear(); way = f.D; Goal = f.Goal; From = origin = f.From; stuck = 0; part = 1f; leap = .3f; rose = false; Round = 0; Marks.Clear(); return true;
        }
        /// <summary>A place for the exam, one try at a time.</summary>
        internal static School.Place Another() => Search(1) is { } f ? new School.Place { T = f.T, D = f.D, A = f.From, B = f.Goal } : null;
        sealed record Spot(Point Corner, byte[] T, ushort[] D, Point Goal, Point From);
        static readonly List<Point> spots = new(); static (int, int) spotted;
        static Spot Search(int tries = 60)
        {
            if (Where == 3) { for (int k = 0; k < 8; k++) { if (Help.Next(tries == 1 ? dice : null) is not { } q) return null; var e = Sim.Flood(q.T, q.Goal.X, q.Goal.Y, Wear()); int far = e[q.From.Y * Sim.CW + q.From.X]; if (far is >= 10 and < Sim.FAR) return new Spot(default, q.T, e, q.Goal, q.From); } return null; }
            var g = Wear(); if (Where > 0 && (spotted != (Where, Main.worldID) || spots.Count == 0)) { spotted = (Where, Main.worldID); spots.Clear(); } if (spots.Count == 0) if (Where > 0) for (int k = 0; k < 400000 && spots.Count < 200; k++) { int x = dice.Next(60, Main.maxTilesX - 60), y = dice.Next((int)Main.worldSurface, Main.maxTilesY - 60); Tile t = Main.tile[x, y]; if (Where == 1 ? t.HasTile && t.TileType == TileID.RollingCactus : t.LiquidAmount > 100 && t.LiquidType == LiquidID.Lava) spots.Add(new Point(x, y)); } if (Where > 0 && spots.Count == 0) return null;
            for (int k = 0; k < tries; k++)
            {
                Point c = Where > 0 ? spots[dice.Next(spots.Count)] : new Point(dice.Next(200, Main.maxTilesX - 200), dice.Next((int)Main.worldSurface + 20, Main.maxTilesY - 100)); int x0 = Math.Clamp(c.X - dice.Next(70, 150), 45, Main.maxTilesX - Sim.CW - 45), y0 = Math.Clamp(c.Y - dice.Next(50, 100), 45, Main.maxTilesY - Sim.CH - 5); var t = Copy(x0, y0, g.pick);
                for (int q = 0; q < 6; q++)
                {
                    Point to = default; for (int i = 0; i < 200 && to == default; i++) { int x = Where > 0 ? c.X - x0 + dice.Next(-45, 46) : dice.Next(5, Sim.CW - 7), y = Where > 0 ? c.Y - y0 + dice.Next(-30, 31) : dice.Next(5, Sim.CH - 9); if (x > 4 && y > 4 && x < Sim.CW - 6 && y < Sim.CH - 8 && Sim.Stand(t, x, y)) to = new Point(x, y); } if (to == default) break;
                    var d = Sim.Flood(t, to.X, to.Y, g); if (Pick(t, d, to, c, x0, y0, out Point a)) return new Spot(new Point(x0, y0), t, d, to, a);
                }
            }
            return null;
        }
        static bool Pick(byte[] t, ushort[] d, Point to, Point c, int x0, int y0, out Point a)
        {
            for (int i = 0; i < 500; i++) { int x = dice.Next(5, Sim.CW - 7), y = dice.Next(5, Sim.CH - 9), far = d[y * Sim.CW + x]; a = new Point(x, y); if (far < (i < 400 ? 140 : 60) || far > 450 || !Sim.Stand(t, x, y)) continue; if (Where == 0) return true; /* past the danger, not away from it */ int ux = c.X - x0, uy = c.Y - y0; if (Math.Min(x, to.X) - 8 <= ux && ux <= Math.Max(x, to.X) + 8 && Math.Min(y, to.Y) - 20 <= uy && uy <= Math.Max(y, to.Y) + 20) return true; }
            a = default; return false;
        }
        /// <summary>The goal where the person wants it, and the same start, if there is a way.</summary>
        public static void Aim(Point world)
        {
            int x = world.X - Corner.X, y = world.Y - Corner.Y; for (int k = 0; k < 40; k++) foreach (int s in new[] { k, -k }) { int v = y - 2 + s; if (x < 5 || v < 5 || x >= Sim.CW - 6 || v >= Sim.CH - 8 || !Sim.Stand(Ground, x, v)) continue; var d = Sim.Flood(Ground, x, v, Wear()); int far = d[From.Y * Sim.CW + From.X]; if (far >= Sim.FAR || far < 15) { Note = far < 15 ? "Too close to the start." : "There is no way to there."; return; } way = d; Goal = new Point(x, v); From = origin; stuck = 0; part = 1f; leap = .3f; rose = false; Stay = true; Trail.Clear(); Round = 0; Marks.Clear(); Note = ""; Line(); return; }
            Note = "Nobody can stand there, or it is outside of their piece of the world.";
        }
        /// <summary>Everybody to the start.</summary>
        public static void Line()
        {
            Reviewing = Playing = false; show = Chosen = null; if (On) From = Closer(); 
            net = Moves.Pick; cells = Mover.Cells(net); var g = Wear(); if (Round > 0 && Marks.Count > 300) Marks.RemoveRange(0, Marks.Count - 300); Round++; Clock = There = Dead = Slow = rest = 0; Best = 0f; Picked = Seen = null; while (All.Count < Size) All.Add(new One()); if (All.Count > Size) All.RemoveRange(Size, All.Count - Size);
            for (int i = 0; i < Size; i++) { var b = All[i]; uint seed = (uint)dice.Next(1, int.MaxValue); b.S.Begin(Ground, way, g, From.X, From.Y, Goal.X, Goal.Y, seed); b.S.Loosen = Where == 1; b.Dice = new Random((int)seed); b.Delay = i % 4; b.Fam = i % School.Many; b.Tint = School.On ? Main.hslToRgb((new[] { 0f, .14f, .36f, .58f }[b.Fam] + .04f * (i / School.Many % 3)) % 1f, .85f, .5f + .06f * (i / School.Many % 4)) : Main.hslToRgb(i * .618f % 1f, .75f, .62f); b.Number = i + 1; b.Vote = 0; b.Echo = 0f; b.Seed = seed; b.Log.Clear(); b.Was = 0f; b.Turn = 0f; b.Path.Clear(); } rank.Clear(); rank.AddRange(All); Eye = Eye == default ? World(All[0]) : Eye;
        }
        internal static int Draw(Random r, float[] o, int from, int count) { float max = float.MinValue, sum = 0f; for (int i = 0; i < count; i++) max = Math.Max(max, o[from + i]); for (int i = 0; i < count; i++) sum += MathF.Exp(o[from + i] - max); float v = (float)r.NextDouble() * sum; for (int i = 0; i < count; i++) { v -= MathF.Exp(o[from + i] - max); if (v <= 0f) return i; } return 0; }
        static void Play(One b, int ticks)
        {
            var (see, h1, h2, o) = desk.Value; for (int k = 0; k < ticks && b.S.over == 0; k++)
            {
                if (b.Delay > 0) { b.Delay--; continue; }
                if (b.S.Asks)
                {
                    b.S.Look(see); var net = School.On ? School.All[b.Fam].Net : Crowd.net; int at = Mover.Layer(net, 0, see, Sim.OBS, h1, cells, true); at = Mover.Layer(net, at, h1, cells, h2, cells / 2, true); Mover.Layer(net, at, h2, cells / 2, o, 24, false);
                    if (see[3] == 0f) for (int i = 7; i < 16; i++) o[i] = -1e9f; if (see[8] == 0f) o[17] = -1e9f; for (int i = 0; i < 5; i++) if (see[Sim.OBS - 11 + i] == 0f) o[19 + i] = -1e9f;
                    b.Keys[0] = Draw(b.Dice, o, 0, 3); b.Keys[1] = Draw(b.Dice, o, 3, 3); b.Keys[2] = Draw(b.Dice, o, 6, 10); b.Keys[3] = Draw(b.Dice, o, 16, 2); b.Keys[4] = Draw(b.Dice, o, 18, 6); b.S.Step(b.Keys); if (b.Log.Count < 20000) foreach (int key in b.Keys) b.Log.Add((byte)key);
                }
                b.S.Tick(); if (b.S.t % 6 == 0) b.Path.Add(World(b) + new Vector2(10, 30));
            }
        }
        // ---- after a try: the person looks at it in peace and rates ----
        public static bool Learning = true, Wait = true, TestWait; static bool Waits => Wait && !Main.dedServ || TestWait; public static bool Reviewing { get; private set; }
        /// <summary>The one that is shown again and rated now.</summary>
        public static One Chosen { get; private set; } static One show; static int key, pause; public static int Rated => All.Count(b => b.Vote != 0); static readonly HashSet<One> passed = new();
        static void Review() { Reviewing = true; passed.Clear(); Picked = null; Suggest(); }
        /// <summary>The next one worth a word: the two quickest, then one for each way to fail, the commonest first.</summary>
        public static bool Suggest()
        {
            var l = All.Where(b => b.S.over == 2).OrderBy(b => b.S.t).Take(2).ToList(); l.InsertRange(Math.Min(1, l.Count), All.Where(b => b.S.over != 2 && b.S.End != "taken out").GroupBy(b => b.S.End).OrderByDescending(g => g.Count()).Take(4).Select(g => g.OrderBy(b => b.S.Part).ElementAt(g.Count() / 2)));
            var n = l.FirstOrDefault(b => b.Vote == 0 && b.Echo == 0f && !passed.Contains(b)); if (n == null) return false; Show(n); return true;
        }
        public static void Skip() { if (Chosen != null) passed.Add(Chosen); if (!Suggest()) { Chosen = null; show = null; Seen = null; } }
        /// <summary>The same run once more: same luck, same keys.</summary>
        public static void Show(One b)
        {
            if (!Reviewing || b == null) return; Chosen = b; show = new One { Tint = b.Tint, Number = b.Number, Fam = b.Fam, Seed = b.Seed }; show.Log.AddRange(b.Log); show.S.Begin(Ground, way, Wear(), From.X, From.Y, Goal.X, Goal.Y, b.Seed); show.S.Loosen = b.S.Loosen; key = pause = 0; Seen = show; Picked = null; UI.Viewer.FreeCam = false;
        }
        static void Again()
        {
            beat++; Pops.RemoveAll(q => beat - q.Born > 55); if (show == null) return; int speed = Math.Clamp(UI.FastForward.Speed, 1, 16); for (int i = 0; i < speed && show.S.over == 0 && show.S.t < Chosen.S.t; i++) { if (show.S.Asks) { if (key + 5 > show.Log.Count) break; for (int j = 0; j < 5; j++) show.Keys[j] = show.Log[key++]; show.S.Step(show.Keys); } show.S.Tick(); if (show.S.t % 6 == 0) show.Path.Add(World(show) + new Vector2(10, 30)); }
            if (show.S.over != 0 || show.S.t >= Chosen.S.t || key + 5 > show.Log.Count && show.S.Asks) { if (++pause > 75) Show(Chosen); } Eye = Vector2.Lerp(Eye, World(show) + new Vector2(10, 21), Vector2.Distance(Eye, World(show)) > 1500f ? 1f : .15f);
        }
        /// <summary>The word counts for that bot, and half for all that ended the same way at the same spot (or were at least as quick).</summary>
        /// A good word for one that arrived counts for all that were as quick, a bad one only for those that were as slow.
        public static int Like(One b, int vote) => All.Count(o => Alike(o, b, vote)); static bool Alike(One o, One b, int vote) => o != b && o.Vote == 0 && o.S.over == b.S.over && (b.S.over == 2 ? vote > 0 ? o.S.t <= b.S.t * 1.03f : o.S.t >= b.S.t * .97f : o.S.End == b.S.End && Vector2.Distance(World(o), World(b)) < 112f);
        /// <summary>On with it: they learn from the try and the ratings, then the next one begins.</summary>
        public static void Next() { if (!Reviewing) return; Reviewing = false; show = Chosen = null; Seen = null; Note = ""; School.Lesson(All, Ground, way, Wear(), From, Goal); }
        public static void Enough() { foreach (var b in All) if (b.S.over == 0) { b.S.over = 3; b.S.End = "too slow"; } }
        // ---- spots they can't beat: begin closer, or be shown ----
        /// <summary>Begin closer to the goal when nobody makes it, and step by step further away as they learn.</summary>
        public static bool Wheels = true; static Point origin; static int stuck; static float part = 1f, leap = .3f; static bool rose; static int shownThen; public static int Stage => part < 1f ? 1 : 0; public static int Closeness => (int)(100 * part); public static int Solved;
        static void Wheel(float made)
        {
            if (!School.On || !Wheels) { part = 1f; stuck = 0; return; }
            if (made < .1f) { if (rose) leap = Math.Max(.03f, leap * .5f); rose = false; part = Math.Max(.08f, part - leap); stuck++; Note = "Too hard from there. Next time they start closer."; }
            else if (made > .5f && part < 1f) { if (!rose) leap = Math.Max(.03f, leap * .6f); rose = true; part = Math.Min(1f, part + leap); stuck++; Note = part >= 1f ? "Well done! Now from the very start." : "They can do that now. Next time from further back."; }
            else if (part >= 1f && stuck > 0 && made >= .4f) { stuck = 0; Solved++; leap = .3f; rose = false; Note = $"SOLVED! {100 * made:0}% make it from the very start."; foreach (var b in All.Where(b => b.S.over == 2).Take(30)) Pop(b, "SOLVED!", Color.Gold); }
            else if (stuck > 0 || part < 1f) stuck++;
            if (stuck > 5 && Shown == shownThen) Note = "They are stuck and need you: press SHOW THEM HOW."; if (stuck == 0) shownThen = Shown;
            if (stuck > 25 && !Stay) { stuck = 0; part = 1f; leap = .3f; Note = "That one is too hard for now. On to another."; }
        }
        /// <summary>A place to stand on the way, with that part of it still to go.</summary>
        static Point Closer()
        {
            if (part >= 1f || way == null || Ground == null) return origin; int want = (int)(way[origin.Y * Sim.CW + origin.X] * part), x = origin.X, y = origin.Y; for (int i = 0; i < 4000 && way[y * Sim.CW + x] > want; i++) { int bx = x, by = y; for (int u = -1; u <= 1; u++) for (int v = -1; v <= 1; v++) { int q = x + u, z = y + v; if (q > 1 && z > 1 && q < Sim.CW - 3 && z < Sim.CH - 5 && way[z * Sim.CW + q] < way[by * Sim.CW + bx]) { bx = q; by = z; } } if (bx == x && by == y) break; x = bx; y = by; }
            Point best = origin; float near = 1e9f; for (int v = Math.Max(3, y - 20); v < Math.Min(Sim.CH - 8, y + 24); v++) for (int u = Math.Max(5, x - 24); u < Math.Min(Sim.CW - 6, x + 25); u++) { int far = way[v * Sim.CW + u]; if (far >= Sim.FAR || far < 6 || far > want * 1.35f + 6 || !Sim.Stand(Ground, u, v)) continue; float d = Math.Abs(far - want) + .5f * (Math.Abs(u - x) + Math.Abs(v - y)); if (d < near) { near = d; best = new Point(u, v); } } return best;
        }
        /// <summary>The person plays one of them: same body, same rules, same gear. What arrives is an example for all.</summary>
        public static bool Playing { get; private set; } static int toss, jumped, over; static bool grip; public static int Shown;
        public static void Play()
        {
            if (!On || Building || Ground == null || School.Busy) return; Playing = true; Reviewing = false; Chosen = show = null; Picked = null; over = toss = jumped = 0; grip = true; var b = new One { Tint = Color.White, Number = 1, Seed = (uint)dice.Next(1, int.MaxValue) }; b.S.Begin(Ground, way, Wear(), origin.X, origin.Y, Goal.X, Goal.Y, b.Seed); b.S.Loosen = Where == 1; Seen = b; UI.Viewer.FreeCam = false; Eye = World(b); Note = "";
        }
        public static void GiveUp() { Playing = false; Seen = null; Line(); }
        /// <summary>For tests: what is pressed.</summary>
        public static Func<Sim, int[]> Pad;
        static void Drive()
        {
            var b = Seen; if (b == null) { GiveUp(); return; } beat++; Pops.RemoveAll(q => beat - q.Born > 55); var s = b.S; if (s.over != 0) { if (++over < 90) return; if (s.over == 2) { Playing = false; Seen = null; Line(); } else Play(); return; }
            if (!Main.dedServ) { var k = Terraria.GameInput.PlayerInput.Triggers.Current; bool hook = k.Grapple || k.MouseRight; if (hook && !grip) toss = Aimed(b); grip = hook; if (k.Jump || k.Up) jumped = 4; else jumped--; }
            if (s.Asks)
            {
                var a = Pad != null ? Pad(s) : new int[5]; if (Pad == null) { var k = Terraria.GameInput.PlayerInput.Triggers.Current; var z = Microsoft.Xna.Framework.Input.Keyboard.GetState(); a[0] = 1 + (k.Right ? 1 : 0) - (k.Left ? 1 : 0); a[1] = jumped > 0 ? 1 : k.Down ? 2 : 0; a[2] = toss; toss = 0; a[3] = z.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift) ? 1 : 0; a[4] = z.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.F) ? 5 : k.MouseLeft ? Dug(b) : 0; }
                var see = new float[Sim.OBS]; var o = new float[24]; s.Look(see); School.Forbid(see, o); int f = 0; for (int h = 0; h < 5; h++) { if (o[f + a[h]] < -1f) a[h] = 0; f += School.Heads[h]; } a.CopyTo(b.Keys, 0); s.Step(b.Keys); foreach (int q in a) b.Log.Add((byte)q);
            }
            s.Tick(); if (s.t % 6 == 0) b.Path.Add(World(b) + new Vector2(10, 30)); Eye = Vector2.Lerp(Eye, World(b) + new Vector2(10, 21), .2f); if (s.over == 0) return; over = 0;
            if (s.over == 2) { b.Vote = 1; School.Example(b, Ground, way, origin, Goal, Wear()); Keep(b); Shown++; Note = $"You did it in {s.t / 60f:0.0} s! All four teams will copy it."; Pop(b, "YOU DID IT!", Color.Gold); if (part < 1f) part = Math.Min(1f, part + leap); } else Note = s.over == 1 ? $"You died: {s.End}. Once more..." : "Too slow. Once more...";
        }
        static int Aimed(One b) { Vector2 d = Main.MouseWorld - World(b) - new Vector2(10, 21); float a = MathHelper.ToDegrees((float)Math.Atan2(d.X, -d.Y)); int best = 0; for (int i = 1; i < Sim.Angles.Length; i++) if (Math.Abs(Sim.Angles[i] - a) < Math.Abs(Sim.Angles[best] - a)) best = i; return best + 1; }
        static int Dug(One b) { Vector2 d = Main.MouseWorld - World(b) - new Vector2(10, 21); return Math.Abs(d.X) > Math.Abs(d.Y) ? d.X < 0 ? 1 : 2 : d.Y < 0 ? 3 : 4; }

        static void Body(BinaryWriter w, int kind) { foreach (int v in new[] { origin == default ? From.X : origin.X, origin == default ? From.Y : origin.Y, Goal.X, Goal.Y, Moves.Gear, Moves.Monsters ? 1 : 0, kind, Runs, Made }) w.Write(v); w.Write(Ground); foreach (float v in Floats(Wear())) w.Write(v); }
        internal static float[] Floats(Sim.Gear g) => new[] { g.run, g.js, g.jh, g.hr, g.hs, g.hn, g.wings, g.cloud, g.ds, g.dd, g.nofall ? 1f : 0f, g.pick, g.swing, g.blocks, g.life, g.def, g.dps, g.foes };
        static string Packed(Action<BinaryWriter> what) { using var m = new MemoryStream(); using (var z = new System.IO.Compression.GZipStream(m, System.IO.Compression.CompressionLevel.SmallestSize, true)) using (var w = new BinaryWriter(z)) what(w); return Convert.ToBase64String(m.ToArray()); }
        /// <summary>This spot and the person's own run on it, as text for a page of the repository. Nothing leaves this computer before the person presses Submit there.</summary>
        public static string Letter()
        {
            string t = $"A spot the bots can't beat yet, from TerraBot {ModContent.GetInstance<TerraBot>().Version}. {(Runs > 0 ? $"{Made} of {Runs} made it here." : "")}\n\n```\nTBLESSON:{Packed(w => { w.Write("lesson 1"); Body(w, Blank && !outside ? 1 : 2); })}\n"; var g = Wear();
            foreach (var d in School.Examples(Ground, Goal).Take(2)) t += $"TBRUN:{Packed(w => { w.Write("run 1"); foreach (int v in new[] { origin.X, origin.Y, Goal.X, Goal.Y, 1, 2, (int)d.Seed, d.Loosen ? 1 : 0, Blank && !outside ? 1 : 2, d.Ticks }) w.Write(v); foreach (float v in Floats(d.Gear)) w.Write(v); w.Write(d.Score); w.Write(d.Score - 1f); w.Write(Ground); w.Write(d.Keys.Length); w.Write(d.Keys); })}\n"; return t + "```\n";
        }
        public static void Send()
        {
            if (Ground == null) return; string t = Letter(), url = "https://github.com/brandendm/TerraBot/issues/new?title=" + Uri.EscapeDataString("Hard spot: " + Moves.Gears[Moves.Gear].Name) + "&body="; string full = url + Uri.EscapeDataString(t);
            if (full.Length < 7000) { Utils.OpenToURL(full); Note = "Your browser opened. Press the green button there to send it."; } else { ReLogic.OS.Platform.Get<ReLogic.OS.IClipboard>().Value = t; Utils.OpenToURL(url + Uri.EscapeDataString("Click here, select all (Ctrl+A) and paste (Ctrl+V)")); Note = "Your browser opened. Paste with Ctrl+V, then press the green button."; }
        }
        static readonly Stopwatch watch = new();
        public override void PostUpdateEverything() { if (On) Forward(); }
        internal static void Forward()
        {
            if (Main.gameMenu) { Stop(); return; } if (Building) return; School.Tick(); if (Playing) { Drive(); return; } if (Reviewing) { Again(); return; } if (There + Dead + Slow >= All.Count) { if (School.Busy) return; if (++rest > (School.On ? 30 : 100)) { rest = 0; if (!Stay && stuck == 0) Elsewhere(); Line(); } return; }
            watch.Restart(); int speed = Math.Clamp(UI.FastForward.Speed, 1, 16), done = 0; while (done < speed && (done == 0 || watch.Elapsed.TotalMilliseconds < 9)) { int n = Math.Min(4, speed - done); Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, All.Count, Math.Max(1, All.Count / 16)), r => { for (int i = r.Item1; i < r.Item2; i++) if (All[i].S.over == 0) Play(All[i], n); }); done += n; } Clock += done; Cost += (watch.Elapsed.TotalMilliseconds - Cost) * .05;
            int there = 0, dead = 0, slow = 0; foreach (var b in All)
            {
                if (b.S.over == 2) there++; else if (b.S.over == 1) dead++; else if (b.S.over == 3) slow++; if (b.S.over == 0 || b.Turn < 0f) continue; b.Turn = -1f; Pop(b, b.S.over == 2 ? "+1 THERE" : b.S.over == 1 ? $"-3 {b.S.End}" : "-0.5 too slow", b.S.over == 2 ? Color.LightGreen : b.S.over == 1 ? Color.Red : Color.Gray); Keep(b);
                if (b.S.over == 2) { if (Best == 0f || b.S.t < Best * 60f) Best = b.S.t / 60f; } else { Ends[b.S.End] = Ends.GetValueOrDefault(b.S.End) + 1; Marks.Add((World(b) + new Vector2(10, 30), b.S.End)); }
            }
            (There, Dead, Slow) = (there, dead, slow); Mark(done); if (there + dead + slow >= All.Count) { if (part >= 1f) { Runs += All.Count; Made += there; } Wheel(there / (float)All.Count); foreach (var b in All) b.Turn = 0f; if (School.On) { if (Waits) Review(); else School.Lesson(All, Ground, way, Wear(), From, Goal); } if (All.Where(b => b.S.over == 2).MinBy(b => b.S.t) is { } won && (Trail.Count == 0 || won.S.t < trail)) { trail = won.S.t; Trail.Clear(); Trail.AddRange(won.Path); } Hard(); }
            if (Picked != null && Picked.S.over != 0) Picked = null; if (Picked != null) Seen = Picked; else { One front = All.Where(b => b.S.over == 0).MinBy(b => b.S.Left); if (front != null && (Seen == null || Seen.S.over != 0 || front.S.Left < Seen.S.Left - 12)) Seen = front; }
            if (Seen != null) Eye = Vector2.Lerp(Eye, World(Seen) + new Vector2(10, 21), Vector2.Distance(Eye, World(Seen)) > 3000f ? 1f : .08f);
        }
        /// <summary>Most of them failed here: written down on this computer, for Claude to make a lesson of it.</summary>
        static void Hard()
        {
            if (Main.dedServ && !Testing || Painted || Round > 1 || There * 2 > All.Count) return; string why = Marks.GroupBy(m => m.Why).OrderByDescending(m => m.Count()).FirstOrDefault()?.Key ?? "";
            try { File.AppendAllText(Path.Combine(Main.SavePath, "TerraBot-spots.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm}|{ModContent.GetInstance<TerraBot>().Version}|{Main.worldName}|{Main.ActiveWorldFileData?.SeedText}|{Main.maxTilesX}|{Corner.X + From.X},{Corner.Y + From.Y}|{Corner.X + Goal.X},{Corner.Y + Goal.Y}|{Moves.Gears[Moves.Gear].Name}{(Moves.Monsters ? ", monsters" : "")}|{There} of {All.Count}|{why}\n"); } catch (IOException) { }
        }
        public static bool Testing;
        /// <summary>The person's own character waits where it was, out of the game.</summary>
        public override void PreUpdatePlayers() { if (!On) return; var p = Main.LocalPlayer; if (p.dead) return; p.ghost = true; p.immune = true; p.immuneTime = Math.Max(p.immuneTime, 10); p.position = home; p.velocity = Vector2.Zero; p.fallStart = (int)(home.Y / 16f); }
        public override void PostUpdatePlayers() { if (!On) return; var p = Main.LocalPlayer; p.position = home; p.velocity = Vector2.Zero; var k = Terraria.GameInput.PlayerInput.Triggers; if (k != null && !Main.dedServ) { Main.mouseLeft = k.Current.MouseLeft; Main.mouseRight = k.Current.MouseRight; } }
        public static void Stop()
        {
            if (!On) return; School.Stop(); Reviewing = Playing = false; show = Chosen = null; On = false; All.Clear(); Marks.Clear(); Pops.Clear(); Seen = Picked = null; Ground = Real = null; way = null; Building = Blank = Painted = false; Trail.Clear(); Eye = default; Note = ""; UI.Viewer.FreeCam = false; var p = Main.LocalPlayer; if (p == null) return; p.ghost = false; p.position = home; p.velocity = Vector2.Zero; p.fallStart = (int)(home.Y / 16f); p.SetImmuneTimeForAllTypes(120);
        }
        public override void PreSaveAndQuit() => Stop(); public override void OnWorldUnload() => Stop(); public override void Unload() { On = false; All.Clear(); net = null; }
    }
}
