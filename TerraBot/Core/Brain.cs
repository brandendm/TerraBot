using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Terraria;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// The networks that teach themselves fights on GitHub (folder brain/). Here they only play: the best one comes with the mod, the ones that are learning right now are fetched as they are, ten minutes old at most.
    /// Nothing in the game slows the learning down, and nothing of the game goes there.
    /// </summary>
    public sealed class Net
    {
        const int Obs = 92, H1 = 256, H2 = 128, Out = 9; readonly float[] w; public string Name = "";
        readonly float[] a = new float[H1], b = new float[H2], o = new float[Out];
        Net(float[] w) { this.w = w; }
        public static Net From(byte[] raw, string name) { int n = Obs * H1 + H1 + H1 * H2 + H2 + H2 * Out + Out; if (raw == null || raw.Length != n * 4) return null; var w = new float[n]; Buffer.BlockCopy(raw, 0, w, 0, raw.Length); return w.All(float.IsFinite) ? new Net(w) { Name = name } : null; }
        static int Layer(float[] w, int at, float[] x, int n, float[] y, int m, bool cut)
        {
            int bias = at + n * m; for (int j = 0; j < m; j++) { float s = System.Numerics.Vector.Dot(System.Numerics.Vector<float>.Zero, System.Numerics.Vector<float>.Zero); int k = 0, step = System.Numerics.Vector<float>.Count, r = at + j * n; for (; k + step <= n; k += step) s += System.Numerics.Vector.Dot(new System.Numerics.Vector<float>(w, r + k), new System.Numerics.Vector<float>(x, k)); for (; k < n; k++) s += w[r + k] * x[k]; s += w[bias + j]; y[j] = cut && s < 0f ? 0f : s; }
            return bias + m;
        }
        /// <summary>0 to 8: left, nothing, right; plus 3 with the jump key held, plus 6 down through the floor.</summary>
        public int Choose(float[] see) { int at = Layer(w, 0, see, Obs, a, H1, true); at = Layer(w, at, a, H1, b, H2, true); Layer(w, at, b, H2, o, Out, false); int best = 0; for (int i = 1; i < Out; i++) if (o[i] > o[best]) best = i; return best; }
        public float[] Last => o;
    }

    public class Brain : ModSystem
    {
        public sealed class Point { public int Round, Learner; public float Minute, Fights, Won, Gone, Seconds; public float[] Exam; }
        public static readonly string[] Gears = { "Adamantite, wings", "Adamantite, no wings", "Hallowed, wings", "Hallowed, no wings" };
        /// <summary>The exam that belongs to each gear, as numbered in the curves; -1 none.</summary>
        public static readonly int[] ExamOf = { 2, 1, 3, -1 };
        /// <summary>It has only ever practised with the first; the others show how far that carries.</summary>
        public static readonly (string Name, int Item, int Ammo)[] Arms = { ("Hallowed Repeater", Terraria.ID.ItemID.HallowedRepeater, Terraria.ID.ItemID.HolyArrow), ("Daedalus Stormbow", Terraria.ID.ItemID.DaedalusStormbow, Terraria.ID.ItemID.HolyArrow), ("Megashark", Terraria.ID.ItemID.Megashark, Terraria.ID.ItemID.CrystalBullet), ("Adamantite Repeater", Terraria.ID.ItemID.AdamantiteRepeater, Terraria.ID.ItemID.HolyArrow), ("Marrow", Terraria.ID.ItemID.Marrow, Terraria.ID.ItemID.HolyArrow) };
        /// <summary>A plan that the scouts found, instead of the usual gear and the usual way.</summary>
        public static Bosses.Plan Found;
        /// <summary>What the scouts found on GitHub, best first: evolution over everything one could have by then.</summary>
        public static (Bosses.Plan Plan, string Name)[] Finds => finds ??= System.Text.Encoding.UTF8.GetString(ModContent.GetInstance<TerraBot>().GetFileBytes("Brain/found.txt")).Split('\n').Select(l => l.Trim().Split('|')).Where(c => c.Length == 2).Select(c => (Bosses.Plan.Parse(c[0]), c[1])).ToArray(); static (Bosses.Plan, string)[] finds; static int find = -1;
        public static string Finding => find < 0 ? "Kit found by the scouts: none" : "Scouts: " + Finds[find].Name;
        public static void NextFind() { find = find + 1 >= Finds.Length ? -1 : find + 1; Found = find < 0 ? null : Finds[find].Plan; if (find >= 0) Bots = 1; }
        public static int Arm, Bots = 1; public static bool Mixed;
        public static int Gear, Which; public static bool Again = true;
        public static readonly string[] Versions = { "best so far", "learner 1, live", "learner 2, live", "learner 3, live" };
        static Net best; static readonly Net[] live = new Net[4]; static readonly long[] when = new long[4]; public static List<Point> Past = new(); public static readonly List<Point>[] Now = { null, null, null, null };
        public static string State = ""; static Task asking; static DateTime asked = DateTime.MinValue; static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(30) };
        const string Root = "https://raw.githubusercontent.com/brandendm/TerraBot/";

        public static void Forget() => best = null;
        public static Net Best => best ??= Net.From(Nets.Disk("twins"), "best so far") ?? Net.From(ModContent.GetInstance<TerraBot>().GetFileBytes("Brain/twins.bin"), "best so far");
        /// <summary>The one that was picked, or the best if that one can't be had.</summary>
        public static Net Pick => Which > 0 && live[Which] is Net n ? n : Best;
        public static bool Has(int k) => k == 0 || live[k] != null;
        /// <summary>How old a learner's state is, in minutes.</summary>
        public static int Age(int k) => when[k] == 0 ? -1 : (int)((DateTimeOffset.UtcNow.ToUnixTimeSeconds() - when[k]) / 60);
        public static bool Learning => Enumerable.Range(1, 3).Any(k => Age(k) is >= 0 and < 25);

        public static List<Point> Read(string csv, bool rounds)
        {
            var l = new List<Point>(); foreach (string row in csv.Split('\n').Skip(1))
            {
                var c = row.Trim().Split(','); int o = rounds ? 2 : 0; if (c.Length < o + 9) continue; float F(int i) => float.TryParse(c[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : float.NaN;
                l.Add(new Point { Round = rounds ? (int)F(0) : 0, Learner = rounds ? (int)F(1) : 0, Minute = F(o), Fights = F(o + 1), Won = F(o + 2), Gone = F(o + 3), Seconds = F(o + 4), Exam = new[] { F(o + 5), F(o + 6), F(o + 7), F(o + 8) } });
            }
            return l;
        }

        /// <summary>Looks what is new, at most every two minutes, beside the game and never in its way.</summary>
        public static void Refresh(bool now = false)
        {
            if (Main.dedServ || asking is { IsCompleted: false } || DateTime.UtcNow - asked < TimeSpan.FromSeconds(now ? 10 : 120)) return; asked = DateTime.UtcNow; State = "looking for news...";
            asking = Task.Run(async () =>
            {
                string q = "?" + DateTime.UtcNow.Ticks; int got = 0; try { var p = Read(await web.GetStringAsync(Root + "main/brain/history.csv" + q), true); if (p.Count > 0) Past = p; got++; } catch (Exception) { }
                for (int k = 1; k < 4; k++) try
                {
                    string at = Root + $"brain-live-{k}/"; long t = long.Parse((await web.GetStringAsync(at + "when.txt" + q)).Trim()); if (t == when[k]) continue; var c = Read(await web.GetStringAsync(at + "curve.csv" + q), false); var n = Net.From(await web.GetByteArrayAsync(at + "net.bin" + q), Versions[k]); if (n != null) { live[k] = n; Now[k] = c; when[k] = t; got++; }
                }
                catch (Exception) { }
                State = got > 0 || Past.Count > 0 ? "" : "no connection to GitHub: only the best one is here";
            });
        }
        public override void Unload() { best = null; for (int i = 0; i < 4; i++) { live[i] = null; Now[i] = null; } }

        // ---- how the fights in the real game went, for this sitting ----
        public sealed class Tally { public int Fights, Won; public float Gone; }
        public static readonly Dictionary<string, Tally> Here = new();
        public static void Count(string who, bool won, float gone) { if (!Here.TryGetValue(who, out var t)) Here[who] = t = new Tally(); t.Fights++; if (won) t.Won++; t.Gone += won ? 1f : gone; }
        public static string Label => $"{Pick.Name}, {Gears[Gear]}";
    }
}
