using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Terraria;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// The crowd learns, here on this computer. Four families, each its own copy of the network. After every try each learns from what its bots did: more of what went better than usual at that distance from the goal, less of what went worse (the same way as on GitHub, PPO, only smaller).
    /// Every few tries the weakest family is pruned and the best one splits. The person can prune and praise runs and families. What comes out is kept only if it does better in an exam on places nobody practised on, so nothing can be spoilt.
    /// </summary>
    public class School : ModSystem
    {
        public const int Many = 4, Cut = 5, Halls = 60; /// <summary>How hard the network it began with holds on, so that it doesn't forget the rest.</summary>
        public static float Hold = .3f; const int OBS = Sim.OBS, OUT = 24, MB = 384; internal static readonly int[] Heads = { 3, 3, 10, 2, 6 };
        public sealed class Family { public float[] Net, M, V; public int Step; public float Rate; public int Vote, Born; public string Name = ""; public readonly List<float> Marks = new(), Made = new(); public float Form => Marks.Count == 0 ? 0f : Marks.Skip(Math.Max(0, Marks.Count - Cut)).Average(); }
        public sealed class Place { public byte[] T; public ushort[] D; public Microsoft.Xna.Framework.Point A, B; public bool Own; }
        // ---- what the person has shown ----
        public sealed class Demo { public uint Seed; public bool Loosen; public int Ticks; public byte[] Keys; public float Score; public Place At; public Sim.Gear Gear; }
        static readonly List<Demo> demos = new(); public static void Example(Crowd.One b, byte[] ground, ushort[] way, Microsoft.Xna.Framework.Point a, Microsoft.Xna.Framework.Point g, Sim.Gear gear) { lock (demos) { demos.Add(new Demo { Seed = b.Seed, Loosen = b.S.Loosen, Ticks = b.S.t, Keys = b.Log.ToArray(), Score = b.S.Score, Gear = gear, At = new Place { T = (byte[])ground.Clone(), D = way, A = a, B = g } }); if (demos.Count > 20) demos.RemoveAt(0); } }
        public static List<Demo> Examples(byte[] ground, Microsoft.Xna.Framework.Point goal) { lock (demos) return demos.Where(d => d.At.B == goal && d.At.T.AsSpan().SequenceEqual(ground)).Reverse().ToList(); }
        sealed class Run { public uint Seed; public bool Loosen; public int Fam, Ticks; public float Push; public byte[] Keys; public int Over; public float Score; }

        public static bool On { get; private set; } public static readonly Family[] All = new Family[Many]; public static int Rounds { get; private set; } public static string Say = ""; public static volatile bool Busy; public static bool Testing;
        /// <summary>The person's own network, as it passed the exam.</summary>
        public static float[] Mine { get; private set; } = null; static bool sought; static float[] first, champ; static readonly List<Place> places = new(); static string examined = ""; static Task work; static int generation; static Random dice = new();
        public static (float There, float Dead) Start, Now; public static bool Examined; static string Saved => Path.Combine(Nets.Folder, "mine.bin"); static int Hands => Testing ? Environment.ProcessorCount : Math.Max(1, Environment.ProcessorCount - 2);
        public static float[] Own { get { if (!sought) { sought = true; try { if (File.Exists(Saved)) Mine = Moves.From(File.ReadAllBytes(Saved)); } catch (IOException) { } } return Mine; } }

        public static readonly string[] Names = { "Red", "Yellow", "Green", "Blue" }; static Family New(float[] net, float rate, string name) => new() { Net = (float[])net.Clone(), M = new float[net.Length], V = new float[net.Length], Rate = rate, Name = name, Born = Rounds };
        public static void Begin() { if (On) return; On = true; generation++; Rounds = 0; first = Moves.Pick; champ = first; for (int i = 0; i < Many; i++) All[i] = New(first, 1e-4f * (i == 0 ? .5f : i == 1 ? 1f : i == 2 ? 2f : 3f), Names[i]); places.Clear(); Examined = false; examined = ""; Say = ""; }
        public static void Stop() { On = false; generation++; Say = ""; }
        static string About => $"{Moves.Gear} {Moves.Monsters} {Crowd.Where} {(Crowd.Painted ? Crowd.Ground.GetHashCode() : 0)}";
        /// <summary>One place for the exam at a time, so that the picture doesn't stop.</summary>
        public static void Tick() { if (!On) return; if (!Testing && Crowd.Clock % 1200 == 600) Moves.Refresh(); if (examined != About) { if (Busy) return; examined = About; places.Clear(); Examined = false; champ = All.MaxBy(f => f.Form).Net; } if (places.Count < Halls && (Testing || Crowd.Clock % 8 == 0) && Crowd.Another() is { } p) places.Add(p); }

        /// <summary>A try is over: everybody thinks about it.</summary>
        public static void Lesson(List<Crowd.One> bots, byte[] ground, ushort[] way, Sim.Gear gear, Microsoft.Xna.Framework.Point a, Microsoft.Xna.Framework.Point b)
        {
            if (!On || Busy) return; Busy = true; Rounds++; int mine = generation; bool cut = Rounds % Cut == 0; Say = "They are learning from that try...";
            var runs = bots.Select(o => new Run { Seed = o.Seed, Loosen = o.S.Loosen, Fam = o.Fam, Push = o.Vote < 0 && o.S.over == 2 ? -.5f : o.Vote != 0 ? o.Vote * 1.5f : o.Echo, Keys = o.Log.ToArray(), Ticks = o.S.t, Over = o.S.over, Score = o.S.Score }).ToList(); var here = new Place { T = (byte[])ground.Clone(), D = way, A = a, B = b }; var test = places.ToList(); if (Crowd.Painted) for (int i = 0; i < 20; i++) test.Add(new Place { T = here.T, D = way, A = a, B = b, Own = true });
            work = Task.Run(() =>
            {
                try
                {
                    for (int i = 0; i < Many; i++) { var r = runs.Where(q => q.Fam == i).ToList(); if (r.Count == 0) continue; All[i].Marks.Add(r.Average(q => q.Score)); All[i].Made.Add(r.Count(q => q.Over == 2) / (float)r.Count); }
                    var looks = Look(runs, here, gear); var shown = Examples(here.T, here.B).Where(d => d.Gear.Equals(gear)).Take(4).SelectMany(d => Look(new List<Run> { new Run { Seed = d.Seed, Loosen = d.Loosen, Keys = d.Keys, Ticks = d.Ticks } }, d.At, gear)).ToList(); foreach (var q in shown) q.Demo = true; for (int i = 0; i < Many && mine == generation; i++) { var own = looks.Where(q => q.Fam == i).ToList(); if (own.Count > 6000) own = own.OrderBy(_ => dice.Next()).Take(6000).ToList(); if (shown.Count > 0) { int times = Math.Clamp(own.Count / 4 / shown.Count, 1, 12); for (int k = 0; k < times; k++) own.AddRange(shown.Select(q => new Seen { X = q.X, K = q.K, Demo = true })); } Learn(All[i], own.ToArray()); }
                    if (cut && mine == generation) { Prune(); if (Moves.Lead is { } lead && Moves.LeadWhen != joined) { joined = Moves.LeadWhen; int w = 0; for (int k = 1; k < Many; k++) if (All[k].Form < All[w].Form) w = k; All[w] = New(lead, 1e-4f, Names[w]); News = $"{Names[w]} is now the newest network from GitHub. Can it beat yours?"; } if (test.Count >= 30) { Say = "Test: can they do it in places they have never seen?"; Exam(test, gear); } } if (mine == generation && !cut) Say = $"Test in {Cut - Rounds % Cut} {(Cut - Rounds % Cut == 1 ? "try" : "tries")}.";
                }
                catch (Exception e) { Say = "Something went wrong: " + e.Message; ModContent.GetInstance<TerraBot>().Logger.Warn("school", e); }
                Busy = false;
            });
        }

        // ---- what they did, gone through once more ----
        sealed class Seen { public int Fam; public float[] X; public byte[] K; public float Adv, Lp; public float[] Ref; public bool Demo; public int Far; public float R; public bool End; public float Back; }
        static List<Seen> Look(List<Run> runs, Place at, Sim.Gear gear)
        {
            var all = new List<Seen>[runs.Count]; Parallel.For(0, runs.Count, new ParallelOptions { MaxDegreeOfParallelism = Hands }, i =>
            {
                var q = runs[i]; var l = all[i] = new List<Seen>(); var s = new Sim(); s.Begin(at.T, at.D, gear, at.A.X, at.A.Y, at.B.X, at.B.Y, q.Seed); s.Loosen = q.Loosen; var keys = new int[5]; int k = 0; float was = 0f;
                while (s.over == 0 && s.t <= q.Ticks + 20) { if (s.Asks) { if (l.Count > 0) { l[^1].R = s.Score - was; was = s.Score; } if (k + 5 > q.Keys.Length) break; var x = new float[OBS]; s.Look(x); var v = new byte[5]; for (int j = 0; j < 5; j++) keys[j] = v[j] = q.Keys[k++]; l.Add(new Seen { Fam = q.Fam, X = x, K = v, Far = Math.Min(199, s.Left / 8) }); s.Step(keys); } s.Tick(); }
                if (l.Count > 0) { l[^1].R = s.Score - was; l[^1].End = true; } float g = 0f; for (int j = l.Count - 1; j >= 0; j--) l[j].Back = g = l[j].R + .99f * g;
            });
            // What is usual at that distance from the goal: the measure for good and bad.
            var sum = new float[200]; var n = new float[200]; foreach (var l in all) foreach (var s in l) for (int d = -2; d <= 2; d++) { int c = s.Far + d; if (c < 0 || c > 199) continue; float w = 1f / (1 + Math.Abs(d)); sum[c] += w * s.Back; n[c] += w; } float Usual(Seen s) => sum[s.Far] / Math.Max(1e-6f, n[s.Far]);
            foreach (var l in all) { float g = 0f; for (int j = l.Count - 1; j >= 0; j--) { float next = j + 1 < l.Count ? Usual(l[j + 1]) : 0f; g = l[j].R + .99f * next - Usual(l[j]) + .99f * .95f * g; l[j].Adv = g; } }
            var flat = all.SelectMany(l => l).ToList(); float mean = flat.Count == 0 ? 0f : flat.Average(s => s.Adv), dev = MathF.Sqrt(flat.Sum(s => (s.Adv - mean) * (s.Adv - mean)) / Math.Max(1, flat.Count)) + 1e-6f;
            for (int i = 0; i < runs.Count; i++) foreach (var s in all[i]) s.Adv = Math.Clamp((s.Adv - mean) / dev, -4f, 4f) + runs[i].Push; return flat;
        }

        // ---- the learning itself ----
        sealed class Desk { public float[] H1 = new float[1024], H2 = new float[512], O = new float[OUT], P = new float[OUT], D1 = new float[1024], D2 = new float[512], D = new float[OUT], G; }
        static void Axpy(float[] to, int at, float[] x, float a, int n) { int w = Vector<float>.Count, k = 0; var v = new Vector<float>(a); for (; k + w <= n; k += w) (new Vector<float>(to, at + k) + v * new Vector<float>(x, k)).CopyTo(to, at + k); for (; k < n; k++) to[at + k] += a * x[k]; }
        static void Axpy(float[] to, float[] x, int at, float a, int n) { int w = Vector<float>.Count, k = 0; var v = new Vector<float>(a); for (; k + w <= n; k += w) (new Vector<float>(to, k) + v * new Vector<float>(x, at + k)).CopyTo(to, k); for (; k < n; k++) to[k] += a * x[at + k]; }
        internal static void Forbid(float[] see, float[] o) { if (see[3] == 0f) for (int i = 7; i < 16; i++) o[i] = -1e9f; if (see[8] == 0f) o[17] = -1e9f; for (int i = 0; i < 5; i++) if (see[OBS - 11 + i] == 0f) o[19 + i] = -1e9f; }
        /// <summary>Chances of every key into P; gives back the logarithm of the chance of what was done.</summary>
        static float Chances(float[] net, int c, Seen s, Desk d)
        {
            int at = Mover.Layer(net, 0, s.X, OBS, d.H1, c, true); at = Mover.Layer(net, at, d.H1, c, d.H2, c / 2, true); Mover.Layer(net, at, d.H2, c / 2, d.O, OUT, false); Forbid(s.X, d.O); float lp = 0f; int f = 0;
            for (int h = 0; h < 5; h++) { float max = float.MinValue, sum = 0f; for (int i = 0; i < Heads[h]; i++) max = Math.Max(max, d.O[f + i]); for (int i = 0; i < Heads[h]; i++) sum += d.P[f + i] = MathF.Exp(d.O[f + i] - max); for (int i = 0; i < Heads[h]; i++) d.P[f + i] /= sum; lp += MathF.Log(Math.Max(1e-20f, d.P[f + s.K[h]])); f += Heads[h]; } return lp;
        }
        static void Learn(Family fam, Seen[] data)
        {
            float hold = data.Any(q => q.Demo) ? Hold * .25f : Hold;   // somebody showed the way: then the old habits may go
            if (data.Length < 64) return;  float[] w = (float[])fam.Net.Clone(); int c = Mover.Cells(w), h = c / 2, n = w.Length, two = (OBS + 1) * c, three = two + (c + 1) * h; var po = new ParallelOptions { MaxDegreeOfParallelism = Hands }; var desks = Enumerable.Range(0, Hands).Select(_ => new Desk { G = new float[n] }).ToArray();
            Parallel.For(0, Hands, po, t => { for (int i = t; i < data.Length; i += Hands) { if (Hold > 0f && !data[i].Demo) { Chances(first, c, data[i], desks[t]); data[i].Ref = (float[])desks[t].P.Clone(); } data[i].Lp = Chances(w, c, data[i], desks[t]); } }); var order = Enumerable.Range(0, data.Length).ToArray(); var r = new Random(Rounds * 31 + fam.Born);
            for (int e = 0; e < 2; e++)
            {
                for (int i = order.Length - 1; i > 0; i--) { int j = r.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
                for (int from = 0; from + 32 <= order.Length; from += MB)
                {
                    int count = Math.Min(MB, order.Length - from); Parallel.For(0, Hands, po, t =>
                    {
                        var d = desks[t]; Array.Clear(d.G); for (int i = t; i < count; i += Hands)
                        {
                            var s = data[order[from + i]]; float ratio = MathF.Exp(Math.Clamp(Chances(w, c, s, d) - s.Lp, -8f, 8f)), pull = s.Demo ? .7f : s.Adv > 0f && ratio > 1.2f || s.Adv < 0f && ratio < .8f ? 0f : ratio * s.Adv; int f = 0;
                            for (int q = 0; q < 5; q++) { float ent = 0f; for (int k = 0; k < Heads[q]; k++) { float p = d.P[f + k]; if (p > 1e-9f) ent -= p * MathF.Log(p); } for (int k = 0; k < Heads[q]; k++) { float p = d.P[f + k]; d.D[f + k] = -(pull * ((k == s.K[q] ? 1f : 0f) - p) + .004f * (p > 1e-9f ? -p * (MathF.Log(p) + ent) : 0f) + (s.Ref != null ? hold * (s.Ref[f + k] - p) : 0f)) / count; } f += Heads[q]; }
                            Array.Clear(d.D2, 0, h); for (int k = 0; k < OUT; k++) { float g = d.D[k]; if (g == 0f) continue; Axpy(d.G, three + k * h, d.H2, g, h); d.G[three + OUT * h + k] += g; Axpy(d.D2, w, three + k * h, g, h); }
                            Array.Clear(d.D1, 0, c); for (int k = 0; k < h; k++) { float g = d.H2[k] > 0f ? d.D2[k] : 0f; if (g == 0f) continue; Axpy(d.G, two + k * c, d.H1, g, c); d.G[two + h * c + k] += g; Axpy(d.D1, w, two + k * c, g, c); }
                            for (int k = 0; k < c; k++) { float g = d.H1[k] > 0f ? d.D1[k] : 0f; if (g == 0f) continue; Axpy(d.G, k * OBS, s.X, g, OBS); d.G[c * OBS + k] += g; }
                        }
                    });
                    fam.Step++; float fix1 = 1f - MathF.Pow(.9f, fam.Step), fix2 = 1f - MathF.Pow(.999f, fam.Step); var norms = new double[Hands]; Parallel.For(0, Hands, po, t => { int a = (int)((long)n * t / Hands), b = (int)((long)n * (t + 1) / Hands); var g = desks[0].G; double v = 0; for (int i = a; i < b; i++) { float q = g[i]; for (int k = 1; k < Hands; k++) q += desks[k].G[i]; g[i] = q; v += q * q; } norms[t] = v; });
                    float norm = (float)Math.Sqrt(norms.Sum()); if (!float.IsFinite(norm)) continue; float clip = norm > .5f ? .5f / norm : 1f; Parallel.For(0, Hands, po, t => { int a = (int)((long)n * t / Hands), b = (int)((long)n * (t + 1) / Hands); var g = desks[0].G; for (int i = a; i < b; i++) { float q = g[i] * clip; fam.M[i] = .9f * fam.M[i] + .1f * q; fam.V[i] = .999f * fam.V[i] + .001f * q * q; w[i] -= fam.Rate * (fam.M[i] / fix1) / (MathF.Sqrt(fam.V[i] / fix2) + 1e-5f); } });
                }
            }
            if (w.All(float.IsFinite)) fam.Net = w;
        }

        // ---- who stays ----
        static void Prune()
        {
            int best = 0, worst = -1; for (int i = 1; i < Many; i++) if (All[i].Form > All[best].Form) best = i; for (int i = 0; i < Many; i++) if (i != best && All[i].Vote <= 0 && (worst < 0 || All[i].Form < All[worst].Form)) worst = i; for (int i = 0; i < Many; i++) if (All[i].Vote > 0) { best = i; break; }
            if (worst >= 0 && worst != best) Split(worst, best); foreach (var f in All) f.Vote = 0;
        }
        static void Split(int gone, int from) { var o = All[from]; All[gone] = New(o.Net, Math.Clamp(o.Rate * (dice.Next(2) == 0 ? .7f : 1.4f), 2e-5f, 6e-4f), Names[gone]); All[gone].M = (float[])o.M.Clone(); All[gone].V = (float[])o.V.Clone(); All[gone].Step = o.Step; All[gone].Marks.AddRange(o.Marks.TakeLast(Cut)); News = $"{Names[gone]} was the weakest. It is now a copy of {Names[from]}."; }
        public static string News = ""; static long joined;
        /// <summary>The person prunes or praises a whole family.</summary>
        public static void Vote(int i, int v)
        {
            if (!On) return; if (v < 0) { if (Busy) { News = "One moment, they are still learning."; return; } int from = -1; for (int k = 0; k < Many; k++) if (k != i && (from < 0 || All[k].Vote > All[from].Vote || All[k].Vote == All[from].Vote && All[k].Form > All[from].Form)) from = k; Split(i, from); return; }
            All[i].Vote = All[i].Vote > 0 ? 0 : 1; if (All[i].Vote > 0) { for (int k = 0; k < Many; k++) if (k != i) All[k].Vote = 0; News = $"{All[i].Name} can't be pruned next time, and is the one that splits."; }
        }
        /// <summary>Same places and same luck for both.</summary>
        public static (float There, float Dead) Try(float[] net, List<Place> at, Sim.Gear gear, int trips, float[] each = null, int luck = 0)
        {
            var gate = new object();
            int there = 0, dead = 0, c = Mover.Cells(net); Parallel.For(0, trips, new ParallelOptions { MaxDegreeOfParallelism = Hands }, () => (new Sim(), new Desk(), new float[OBS], new int[5]), (i, _, l) =>
            {
                var (s, d, see, keys) = l; var p = at[i % at.Count]; var r = new Random(i * 7919 + 13 + luck); s.Begin(p.T, p.D, gear, p.A.X, p.A.Y, p.B.X, p.B.Y, (uint)(i * 104729 + 7 + luck)); s.Loosen = Crowd.Where == 1;
                while (s.over == 0) { if (s.Asks) { s.Look(see); int k = Mover.Layer(net, 0, see, OBS, d.H1, c, true); k = Mover.Layer(net, k, d.H1, c, d.H2, c / 2, true); Mover.Layer(net, k, d.H2, c / 2, d.O, OUT, false); Forbid(see, d.O); int f = 0; for (int h = 0; h < 5; h++) { keys[h] = Crowd.Draw(r, d.O, f, Heads[h]); f += Heads[h]; } s.Step(keys); } s.Tick(); }
                if (s.over == 2) Interlocked.Increment(ref there); if (s.over == 1) Interlocked.Increment(ref dead); if (each != null) lock (gate) each[i % at.Count] += (s.over == 2 ? 1f : s.over == 1 ? -.5f : 0f) * at.Count / trips; return l;
            }, _ => { }); return (there / (float)trips, dead / (float)trips);
        }
        const int Trips = 1600; static float Worth((float There, float Dead) q) => q.There - .5f * q.Dead; static float[] record = Array.Empty<float>();
        /// <summary>Better only if that holds place by place, by more than luck would give (twice the standard error, every place counted once; at most one wrong "better" in forty).</summary>
        static bool Beats(float[] a, float[] b) { int n = a.Length; if (n != b.Length || n < 20) return false; float m = 0f, v = 0f; for (int i = 0; i < n; i++) m += (a[i] - b[i]) / n; for (int i = 0; i < n; i++) v += (a[i] - b[i] - m) * (a[i] - b[i] - m) / (n - 1); return m > .01f && m > 2f * MathF.Sqrt(v / n); }
        static void Exam(List<Place> at, Sim.Gear gear)
        {
            int mine = generation; float[] N() => new float[at.Count]; if (!Examined || record.Length != at.Count)
            {
                record = N(); Start = Now = Try(first, at, gear, Trips, record); var old = champ; champ = first; foreach (var o in new[] { old, Own, Moves.Best }) { if (o == null || ReferenceEquals(o, champ) || ReferenceEquals(o, first) || o.Length != first.Length) continue; var z = N(); var q = Try(o, at, gear, Trips, z); if (Beats(z, record)) { Now = q; champ = o; record = z; } } Examined = true;
            }
            var f = All.MaxBy(q => q.Form); var y = N(); var e = Try(f.Net, at, gear, Trips, y); if (mine != generation) return; bool better = Beats(y, record); if (better) { Say = "Looks better. Testing once more, to be sure it wasn't luck."; var u = N(); var o = N(); int luck = 1000003 + Rounds * 77; Try(f.Net, at, gear, Trips, u, luck); Try(champ, at, gear, Trips, o, luck); better = Beats(u, o); }
            if (better) { champ = f.Net; Now = e; record = y; Mine = champ; sought = true; if (!Main.dedServ) try { Directory.CreateDirectory(Nets.Folder); var raw = new byte[champ.Length * 4]; Buffer.BlockCopy(champ, 0, raw, 0, raw.Length); File.WriteAllBytes(Saved, raw); } catch (IOException) { } }
            else if (Beats(record, y)) { for (int i = 0; i < Many; i++) All[i] = New(champ, All[i].Rate * .7f, Names[i]); News = "They had got worse, so all teams go back to the best one."; }
Say = better ? $"Test passed: {100 * e.There:0}% made it. Saved as your network." : $"Test: {100 * e.There:0}% made it, the best so far is {100 * Now.There:0}%. Not clearly better, so not saved.";
        }
        public override void Unload() { Mine = first = champ = null; sought = false; for (int i = 0; i < Many; i++) All[i] = null; }
    }
}
