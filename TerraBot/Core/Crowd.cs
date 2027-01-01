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
        public sealed class One { public Sim S = new(); public int[] Keys = new int[5]; public Color Tint; public Random Dice; public int Delay; public Vector2 Last; public float Turn; }
        public static bool On { get; private set; } public static int Size = 50, Where; public static readonly int[] Sizes = { 25, 50, 100, 200 }; public static readonly string[] Places = { "anywhere", "rolling cactuses", "lava" };
        public static bool Stay; public static readonly List<One> All = new(); public static Point Corner, Goal, From; public static byte[] Ground { get; private set; } static ushort[] way;
        public static int Round { get; private set; } public static int Clock { get; private set; } public static int There, Dead, Slow; public static float Best; public static double Cost { get; private set; }
        public static readonly Dictionary<string, int> Ends = new(); public static readonly List<(Vector2 At, string Why)> Marks = new(); public static int Runs, Made; public static string Note = "";
        /// <summary>The one on the screen: whoever was clicked, else the one in front.</summary>
        public static One Seen { get; private set; } public static One Picked; public static Vector2 Eye { get; private set; }
        static float[] net; static int cells, rest; static Vector2 home; static Random dice = new(); public static int Dice { set => dice = new Random(value); } static readonly ThreadLocal<(float[] See, float[] A, float[] B, float[] O)> desk = new(() => (new float[Sim.OBS], new float[1024], new float[512], new float[24]));
        public static Vector2 World(One b) => new(Corner.X * 16 + b.S.x, Corner.Y * 16 + b.S.y);

        static Sim.Gear Wear()
        {
            var w = Moves.Gears[Moves.Gear]; var g = new Sim.Gear { run = 3, acc = .08f, js = 5.01f, jh = 15, hp = 11, life = 0 }; foreach (int k in w.Worn) switch (k) { case ItemID.HermesBoots: g.run = 6; break; case ItemID.AngelWings: g.wings = 100; g.wup = 7.5f; break; case ItemID.CloudinaBottle: g.cloud = 1; break; case ItemID.Tabi: g.ds = 16.9f; g.dd = 20; break; case ItemID.LuckyHorseshoe: g.nofall = true; break; }
            if (w.Hook == ItemID.AmethystHook) { g.hr = 300; g.hs = 10; g.hn = 1; } else if (w.Hook > 0) { g.hr = 400; g.hs = 14; g.hn = 3; } if (w.Pick > 0) { bool good = w.Pick == ItemID.MoltenPickaxe; g.pick = good ? 100 : 40; g.swing = good ? 18 : 13; g.blocks = 100; }
            if (Moves.Monsters) { g.life = 400; g.def = 25; g.dps = 45; g.foes = Main.hardMode ? 13 : 3; } return g;
        }
        static byte[] Copy(int x0, int y0, int pick) { var t = new byte[Sim.CW * Sim.CH]; for (int y = 0; y < Sim.CH; y++) for (int x = 0; x < Sim.CW; x++) t[y * Sim.CW + x] = Mover.Kind(x0 + x, y0 + y, pick > 0 ? pick : 40); return t; }

        public static bool Begin()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || Duel.On) return false; if (!On) { if (Buddy.On) Buddy.Leave(); Main.LocalPlayer.GetModPlayer<BotPlayer>().Stop(); home = Main.LocalPlayer.position; }
            if (!Elsewhere()) { Note = $"No good place found: {Places[Where]}."; if (!On) Main.NewText(Note, 255, 160, 80); return false; }
            if (!On) { On = true; UI.Viewer.FreeCam = UI.Viewer.Follow = false; Runs = Made = Round = 0; Ends.Clear(); } Line(); return true;
        }
        /// <summary>Another piece of this world, a goal in it and a start from which it can be reached.</summary>
        static bool Elsewhere()
        {
            var g = Wear(); var spots = new List<Point>(); if (Where > 0) for (int k = 0; k < 400000 && spots.Count < 200; k++) { int x = dice.Next(60, Main.maxTilesX - 60), y = dice.Next((int)Main.worldSurface, Main.maxTilesY - 60); Tile t = Main.tile[x, y]; if (Where == 1 ? t.HasTile && t.TileType == TileID.RollingCactus : t.LiquidAmount > 100 && t.LiquidType == LiquidID.Lava) spots.Add(new Point(x, y)); } if (Where > 0 && spots.Count == 0) return false;
            for (int k = 0; k < 60; k++)
            {
                Point c = Where > 0 ? spots[dice.Next(spots.Count)] : new Point(dice.Next(200, Main.maxTilesX - 200), dice.Next((int)Main.worldSurface + 20, Main.maxTilesY - 100)); int x0 = Math.Clamp(c.X - dice.Next(70, 150), 45, Main.maxTilesX - Sim.CW - 45), y0 = Math.Clamp(c.Y - dice.Next(50, 100), 45, Main.maxTilesY - Sim.CH - 5); var t = Copy(x0, y0, g.pick);
                for (int q = 0; q < 6; q++)
                {
                    Point to = default; for (int i = 0; i < 200 && to == default; i++) { int x = Where > 0 ? c.X - x0 + dice.Next(-45, 46) : dice.Next(5, Sim.CW - 7), y = Where > 0 ? c.Y - y0 + dice.Next(-30, 31) : dice.Next(5, Sim.CH - 9); if (x > 4 && y > 4 && x < Sim.CW - 6 && y < Sim.CH - 8 && Sim.Stand(t, x, y)) to = new Point(x, y); } if (to == default) break;
                    var d = Sim.Flood(t, to.X, to.Y, g); if (Pick(t, d, to, c, x0, y0, out Point a)) { Corner = new Point(x0, y0); Ground = t; way = d; Goal = to; From = a; Round = 0; Marks.Clear(); return true; }
                }
            }
            return false;
        }
        static bool Pick(byte[] t, ushort[] d, Point to, Point c, int x0, int y0, out Point a)
        {
            for (int i = 0; i < 500; i++) { int x = dice.Next(5, Sim.CW - 7), y = dice.Next(5, Sim.CH - 9), far = d[y * Sim.CW + x]; a = new Point(x, y); if (far < (i < 400 ? 140 : 60) || far > 450 || !Sim.Stand(t, x, y)) continue; if (Where == 0) return true; /* past the danger, not away from it */ int ux = c.X - x0, uy = c.Y - y0; if (Math.Min(x, to.X) - 8 <= ux && ux <= Math.Max(x, to.X) + 8 && Math.Min(y, to.Y) - 20 <= uy && uy <= Math.Max(y, to.Y) + 20) return true; }
            a = default; return false;
        }
        /// <summary>The goal where the person wants it, and the same start, if there is a way.</summary>
        public static void Aim(Point world)
        {
            int x = world.X - Corner.X, y = world.Y - Corner.Y; for (int k = 0; k < 40; k++) foreach (int s in new[] { k, -k }) { int v = y - 2 + s; if (x < 5 || v < 5 || x >= Sim.CW - 6 || v >= Sim.CH - 8 || !Sim.Stand(Ground, x, v)) continue; var d = Sim.Flood(Ground, x, v, Wear()); int far = d[From.Y * Sim.CW + From.X]; if (far >= Sim.FAR || far < 15) { Note = far < 15 ? "Too close to the start." : "There is no way to there."; return; } way = d; Goal = new Point(x, v); Stay = true; Round = 0; Marks.Clear(); Note = ""; Line(); return; }
            Note = "Nobody can stand there, or it is outside of their piece of the world.";
        }
        /// <summary>Everybody to the start.</summary>
        public static void Line()
        {
            net = Moves.Pick; cells = Mover.Cells(net); var g = Wear(); if (Round > 0 && Marks.Count > 300) Marks.RemoveRange(0, Marks.Count - 300); Round++; Clock = There = Dead = Slow = rest = 0; Best = 0f; Picked = Seen = null; while (All.Count < Size) All.Add(new One()); if (All.Count > Size) All.RemoveRange(Size, All.Count - Size);
            for (int i = 0; i < Size; i++) { var b = All[i]; uint seed = (uint)dice.Next(1, int.MaxValue); b.S.Begin(Ground, way, g, From.X, From.Y, Goal.X, Goal.Y, seed); b.S.Loosen = Where == 1; b.Dice = new Random((int)seed); b.Delay = i % 4; b.Tint = Main.hslToRgb(i * .618f % 1f, .75f, .62f); b.Last = World(b); } Eye = Eye == default ? World(All[0]) : Eye;
        }
        static int Draw(Random r, float[] o, int from, int count) { float max = float.MinValue, sum = 0f; for (int i = 0; i < count; i++) max = Math.Max(max, o[from + i]); for (int i = 0; i < count; i++) sum += MathF.Exp(o[from + i] - max); float v = (float)r.NextDouble() * sum; for (int i = 0; i < count; i++) { v -= MathF.Exp(o[from + i] - max); if (v <= 0f) return i; } return 0; }
        static void Play(One b, int ticks)
        {
            var (see, h1, h2, o) = desk.Value; for (int k = 0; k < ticks && b.S.over == 0; k++)
            {
                if (b.Delay > 0) { b.Delay--; continue; }
                if (b.S.Asks)
                {
                    b.S.Look(see); int at = Mover.Layer(net, 0, see, Sim.OBS, h1, cells, true); at = Mover.Layer(net, at, h1, cells, h2, cells / 2, true); Mover.Layer(net, at, h2, cells / 2, o, 24, false);
                    if (see[3] == 0f) for (int i = 7; i < 16; i++) o[i] = -1e9f; if (see[8] == 0f) o[17] = -1e9f; for (int i = 0; i < 5; i++) if (see[Sim.OBS - 11 + i] == 0f) o[19 + i] = -1e9f;
                    b.Keys[0] = Draw(b.Dice, o, 0, 3); b.Keys[1] = Draw(b.Dice, o, 3, 3); b.Keys[2] = Draw(b.Dice, o, 6, 10); b.Keys[3] = Draw(b.Dice, o, 16, 2); b.Keys[4] = Draw(b.Dice, o, 18, 6); b.S.Step(b.Keys);
                }
                b.S.Tick();
            }
        }
        static readonly Stopwatch watch = new();
        public override void PostUpdateEverything() { if (On) Forward(); }
        internal static void Forward()
        {
            if (Main.gameMenu) { Stop(); return; } if (There + Dead + Slow >= All.Count) { if (++rest > 100) { rest = 0; if (Stay || !Elsewhere()) Line(); else Line(); } return; }
            watch.Restart(); int speed = Math.Clamp(UI.FastForward.Speed, 1, 16), done = 0; while (done < speed && (done == 0 || watch.Elapsed.TotalMilliseconds < 9)) { int n = Math.Min(4, speed - done); Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, All.Count, Math.Max(1, All.Count / 16)), r => { for (int i = r.Item1; i < r.Item2; i++) if (All[i].S.over == 0) Play(All[i], n); }); done += n; } Clock += done; Cost += (watch.Elapsed.TotalMilliseconds - Cost) * .05;
            int there = 0, dead = 0, slow = 0; foreach (var b in All)
            {
                if (b.S.over == 2) there++; else if (b.S.over == 1) dead++; else if (b.S.over == 3) slow++; if (b.S.over == 0 || b.Turn < 0f) continue; b.Turn = -1f;
                if (b.S.over == 2) { if (Best == 0f || b.S.t < Best * 60f) Best = b.S.t / 60f; } else { Ends[b.S.End] = Ends.GetValueOrDefault(b.S.End) + 1; Marks.Add((World(b) + new Vector2(10, 30), b.S.End)); }
            }
            (There, Dead, Slow) = (there, dead, slow); if (there + dead + slow >= All.Count) { Runs += All.Count; Made += there; foreach (var b in All) b.Turn = 0f; Hard(); }
            if (Picked != null && Picked.S.over != 0) Picked = null; if (Picked != null) Seen = Picked; else { One front = All.Where(b => b.S.over == 0).MinBy(b => b.S.Left); if (front != null && (Seen == null || Seen.S.over != 0 || front.S.Left < Seen.S.Left - 12)) Seen = front; }
            if (Seen != null) Eye = Vector2.Lerp(Eye, World(Seen) + new Vector2(10, 21), Vector2.Distance(Eye, World(Seen)) > 3000f ? 1f : .08f);
        }
        /// <summary>Most of them failed here: written down on this computer, for Claude to make a lesson of it.</summary>
        static void Hard()
        {
            if (Main.dedServ && !Testing || Round > 1 || There * 2 > All.Count) return; string why = Marks.GroupBy(m => m.Why).OrderByDescending(m => m.Count()).FirstOrDefault()?.Key ?? "";
            try { File.AppendAllText(Path.Combine(Main.SavePath, "TerraBot-spots.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm}|{ModContent.GetInstance<TerraBot>().Version}|{Main.worldName}|{Main.ActiveWorldFileData?.SeedText}|{Main.maxTilesX}|{Corner.X + From.X},{Corner.Y + From.Y}|{Corner.X + Goal.X},{Corner.Y + Goal.Y}|{Moves.Gears[Moves.Gear].Name}{(Moves.Monsters ? ", monsters" : "")}|{There} of {All.Count}|{why}\n"); } catch (IOException) { }
        }
        public static bool Testing;
        /// <summary>The person's own character waits where it was, out of the game.</summary>
        public override void PreUpdatePlayers() { if (!On) return; var p = Main.LocalPlayer; if (p.dead) return; p.ghost = true; p.immune = true; p.immuneTime = Math.Max(p.immuneTime, 10); p.position = home; p.velocity = Vector2.Zero; p.fallStart = (int)(home.Y / 16f); }
        public override void PostUpdatePlayers() { if (!On) return; var p = Main.LocalPlayer; p.position = home; p.velocity = Vector2.Zero; var k = Terraria.GameInput.PlayerInput.Triggers; if (k != null && !Main.dedServ) { Main.mouseLeft = k.Current.MouseLeft; Main.mouseRight = k.Current.MouseRight; } }
        public static void Stop()
        {
            if (!On) return; On = false; All.Clear(); Marks.Clear(); Seen = Picked = null; Ground = null; way = null; Eye = default; Note = ""; UI.Viewer.FreeCam = false; var p = Main.LocalPlayer; if (p == null) return; p.ghost = false; p.position = home; p.velocity = Vector2.Zero; p.fallStart = (int)(home.Y / 16f); p.SetImmuneTimeForAllTypes(120);
        }
        public override void PreSaveAndQuit() => Stop(); public override void OnWorldUnload() => Stop(); public override void Unload() { On = false; All.Clear(); net = null; }
    }
}
