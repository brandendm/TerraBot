using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Terraria;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// The whole game as a board game, the same one as on GitHub (brain/run.py): a swarm of runs, each deciding what to go for next. What a step costs comes from measured test games, item costs are computed, bosses after the Twins are guesses.
    /// Four teams learn from every try; the person rates runs and single decisions, gives ideas, and can let them begin later in the game.
    /// </summary>
    public class Journey : ModSystem
    {
        public const int NB = 11, F = 20, ST = 14 + NB, Late = 3000, Many = 4, Cut = 5; const int H = 128;
        public sealed class Thing { public int Id, Kind, Step, Slot; public string Name; public float Cost, Hit, Rate, Def, Pick, Speed, Slow; public bool Wing, Hook, Boot, Mirror; }
        public sealed class Boss { public string Name; public float Life, Dps, Hit, Prep; public bool Night; }
        public static Thing[] Items { get; private set; } = Array.Empty<Thing>(); public static Boss[] Bosses { get; private set; } = Array.Empty<Boss>(); static float ra, rb, rw, slowb, noise; public static int K => Items.Length; public static int A => K + NB + 3;
        static bool Ready() { if (K > 0) return true; try { Rules(System.Text.Encoding.UTF8.GetString(ModContent.GetInstance<TerraBot>().GetFileBytes("Brain/journey.txt"))); } catch (Exception e) { Note = e.Message; } return K > 0; }
        static void Rules(string text)
        {
            var it = new List<Thing>(); var bo = new List<Boss>(); float N(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture); foreach (string row in text.Split('\n'))
            {
                var c = row.Trim().Split('|'); if (c[0] == "item") it.Add(new Thing { Id = int.Parse(c[1]), Name = c[2], Kind = int.Parse(c[3]), Step = int.Parse(c[4]), Slot = int.Parse(c[5]), Cost = N(c[6]), Hit = N(c[7]), Rate = N(c[8]), Def = N(c[9]), Wing = c[10] != "0", Hook = c[11] != "0", Boot = c[12] != "0", Pick = N(c[13]), Speed = N(c[14]), Mirror = c[15] != "0", Slow = N(c[16]) });
                if (c[0] == "boss") bo.Add(new Boss { Name = c[1], Life = N(c[2]), Dps = N(c[3]), Hit = N(c[4]), Prep = N(c[5]), Night = c[6] != "0" }); if (c[0] == "rest") (ra, rb, rw, slowb, noise) = (N(c[1]), N(c[2]), N(c[3]), N(c[4]), N(c[5]));
            }
            Bosses = bo.ToArray(); Items = it.ToArray();
        }

        /// <summary>One decision: what it looked like, what was chosen, what came of it.</summary>
        public sealed class Deed { public float[] See; public int[] Legal; public float[] What; public int Pick, Vote; public float T0, T1, Gain, Odds; public bool Won, Ordered; public int Dead; internal float Back, Adv, Lp; internal float[] Lps; }
        /// <summary>One run.</summary>
        public sealed class One
        {
            public int Number, Fam, Vote; public float Echo; public float T, Hearts, Deaths; public bool Altar, Over, Moon, Out; public bool[] Own = Array.Empty<bool>(), Beat = new bool[NB]; public float[] Tries = new float[NB], Odds = new float[NB], Kill = new float[NB]; public readonly List<Deed> Story = new(); public Random R = new(); public float Score => Story.Sum(d => d.Gain); public Deed Now => Story.Count > 0 ? Story[^1] : null;
            float df, pk, quick, p15; bool fly, hook, boots; public float Defense => df; public float Power => p15; public int Done => Beat.Count(b => b) + (Altar ? 1 : 0); public bool[] Mask;
            public void Fresh(int seed) { R = new Random(seed); T = 4f; Hearts = 5f; Deaths = 0f; Altar = Over = Moon = Out = false; Own = new bool[K]; Beat = new bool[NB]; Tries = new float[NB]; Story.Clear(); Vote = 0; Echo = 0f; }
            public void From(One o, int seed) { Fresh(seed); T = o.T; Hearts = o.Hearts; Deaths = o.Deaths; Altar = o.Altar; Own = (bool[])o.Own.Clone(); Beat = (bool[])o.Beat.Clone(); }
            float Strong(float d) { float m = 11f; for (int i = 0; i < K; i++) if (Own[i] && Items[i].Kind == 0) m = Math.Max(m, Math.Max(Items[i].Hit - d / 2f, 1f) * Items[i].Rate); return m; }
            float Worn(int slot) { float m = 0f; for (int i = 0; i < K; i++) if (Own[i] && Items[i].Slot == slot) m = Math.Max(m, Items[i].Def); return m; }
            public void Body() { df = Worn(0) + Worn(1) + Worn(2) + 1f; fly = hook = boots = false; bool mirror = false; pk = 0f; for (int i = 0; i < K; i++) if (Own[i]) { var q = Items[i]; fly |= q.Wing; hook |= q.Hook; boots |= q.Boot; mirror |= q.Mirror; pk = Math.Max(pk, q.Pick); } quick = 1f - (hook ? .06f : 0f) - (boots ? .08f : 0f) - (fly ? .10f : 0f) - (mirror ? .10f : 0f) - (pk >= 100f ? .06f : 0f); p15 = Strong(15f); }
            bool Open(int s) => s switch { 0 or 1 or 3 => true, 2 => Beat[0] || Beat[2], 4 => Beat[1], 5 => Beat[2], 6 => Beat[2] && Altar && pk >= 100f, 7 => Beat[2] && Altar && pk >= 110f, 8 => Beat[2] && Altar && pk >= 150f, 9 => Beat[3] || Beat[4] || Beat[5], 10 => Beat[3] && Beat[4] && Beat[5], 11 => Beat[6], 12 or 13 => Beat[7], 14 => Beat[8], _ => Beat[10] };
            (bool Dark, float Wait) Night() { float c = T % 24f; return (c > 11f && c < 18f, c <= 11f ? 11f - c : c >= 18f ? 35f - c : 0f); }
            void Chances()
            {
                float lives = Hearts * 20f + 150f + (Hearts >= 20f ? 50f : 0f); for (int i = 0; i < NB; i++) { var b = Bosses[i]; float guard = i >= 3 ? 24f : 10f, k = b.Life / Strong(guard) * 1.15f, take = b.Dps * Math.Max(b.Hit - df / 2f, b.Hit * .08f) / b.Hit * (fly ? i == 4 ? rw : Math.Max(.3f, rw) : 1f) * (boots ? .85f : 1f) * (hook ? .95f : 1f); double o = 1.0 / (1.0 + Math.Exp(-Math.Clamp(ra + rb * Math.Log(lives / take / k), -30.0, 30.0))); Odds[i] = b.Night && k > 440f ? 0f : (float)o * .985f; Kill[i] = k / 60f; }
            }
            public Deed Look()
            {
                Body(); Chances(); var (dark, wait) = Night(); bool hard = Beat[2]; var s = new float[ST]; s[0] = T / 100f; s[1] = dark ? 1f : 0f; s[2] = wait / 24f; s[3] = Hearts / 20f; s[4] = df / 60f; s[5] = MathF.Log(p15) / 6f; s[6] = fly ? 1f : 0f; s[7] = hook ? 1f : 0f; s[8] = boots ? 1f : 0f; s[9] = pk / 200f; s[10] = Altar ? 1f : 0f; s[11] = hard ? 1f : 0f; s[12] = quick; s[13] = Deaths / 20f; for (int i = 0; i < NB; i++) s[14 + i] = Beat[i] ? 1f : 0f;
                var m = Mask = new bool[A]; float w0 = Worn(0), w1 = Worn(1), w2 = Worn(2); for (int i = 0; i < K; i++)
                {
                    var q = Items[i]; if (Own[i] || !Open(q.Step)) continue; if (q.Kind == 0 && Math.Max(q.Hit - 7.5f, 1f) * q.Rate <= p15 * 1.02f) continue; if (q.Slot >= 0 && q.Def <= (q.Slot == 0 ? w0 : q.Slot == 1 ? w1 : w2)) continue; if (q.Pick > 0f && q.Pick <= pk || q.Wing && fly || q.Hook && hook || q.Boot && boots) continue; m[i] = true;
                }
                for (int i = 0; i < NB; i++) m[K + i] = !Beat[i] && (i < 3 || i < 6 && hard && Altar || i == 6 && Open(10) || i == 7 && Beat[6] || i == 8 && Beat[7] || i == 9 && Beat[8] || i == 10 && Beat[9]); m[K + NB] = hard && !Altar; m[K + NB + 1] = Hearts < 20f; m[K + NB + 2] = !dark;
                var l = new List<int>(); for (int i = 0; i < A; i++) if (m[i]) l.Add(i); var f = new float[l.Count * F]; for (int k = 0; k < l.Count; k++)
                {
                    int i = l[k], z = k * F; if (i < K) { var q = Items[i]; f[z] = MathF.Log(1f + q.Cost * (hard ? q.Slow : 1f)) / 4f; if (q.Kind == 0) f[z + 1] = MathF.Log(Math.Max(Math.Max(q.Hit - 7.5f, 1f) * q.Rate / p15, .1f)); if (q.Slot >= 0) f[z + 2] = (q.Def - (q.Slot == 0 ? w0 : q.Slot == 1 ? w1 : w2)) / 15f; f[z + 3] = q.Wing ? 1f : 0f; f[z + 4] = q.Hook ? 1f : 0f; f[z + 5] = q.Boot ? 1f : 0f; f[z + 6] = q.Pick / 200f; f[z + 7] = q.Mirror ? 1f : 0f; f[z + 8] = q.Speed / 20f; f[z + 9] = 1f; }
                    else if (i < K + NB) { int b = i - K; f[z + 10] = Odds[b]; f[z + 11] = MathF.Log(1f + Kill[b]) / 3f; f[z + 12] = b / (float)NB; f[z + 13] = 1f; f[z + 14] = Tries[b] / 3f; if (b is >= 3 and < 6) f[z + 15] = 1f; if (b >= 6) f[z + 16] = 1f; } else f[z + 17 + i - K - NB] = 1f;
                }
                return new Deed { See = s, Legal = l.ToArray(), What = f, T0 = T };
            }
            double Norm() => Math.Sqrt(-2.0 * Math.Log(1.0 - R.NextDouble())) * Math.Cos(2.0 * Math.PI * R.NextDouble()); int Poisson(double v) { double l = Math.Exp(-v), p = 1.0; int k = 0; do { k++; p *= R.NextDouble(); } while (p > l && k < 400); return k - 1; }
            void Work(float minutes, bool hard, Deed d) { float t = minutes * quick * (float)Math.Exp(noise * Norm()), rate = hard ? .38f * MathF.Exp(-(df - 6f) / 14f) * (p15 > 45f ? .5f : 1f) : .035f * MathF.Exp(-(df - 5f) / 12f); int dead = Poisson(Math.Min(rate * t, 60f)); Deaths += dead; d.Dead += dead; T += t + dead * (hard ? 1.6f : 1.2f); }
            public void Do(Deed d, int a)
            {
                d.Pick = a; bool hard = Beat[2]; float gain = 0f; if (a < K) { Work(Items[a].Cost * (hard ? Items[a].Slow : 1f), hard, d); Own[a] = true; d.Won = true; }
                else if (a < K + NB) { int j = a - K; d.Odds = Odds[j]; Work(Tries[j] == 0f ? Bosses[j].Prep : Bosses[j].Prep * .4f, hard, d); if (Bosses[j].Night) T += Night().Wait; bool win = R.NextDouble() < Odds[j]; T += win ? Kill[j] : Math.Min(Kill[j], 6f) * (float)R.NextDouble() + 1.5f; if (win) { Beat[j] = true; if (j >= 2) gain += .3f; } else { Deaths++; d.Dead++; } Tries[j]++; d.Won = win; }
                else if (a == K + NB) { Work(5f * slowb, hard, d); Altar = true; d.Won = true; } else if (a == K + NB + 1) { Work(1.5f + .25f * Hearts, hard, d); Hearts++; d.Won = true; } else { T += Night().Wait / 5f + .3f; d.Won = true; }
                Moon = Beat[10]; Over = Moon || T > Late; d.T1 = T; d.Gain = gain - (T - d.T0) / (Late / 10f) - (Over && !Moon ? 3f : 0f); Story.Add(d);
            }
        }
        public static string Say(int a) => a < 0 ? "" : a < K ? Nice(Items[a].Name) : a < K + NB ? Bosses[a - K].Name : a == K + NB ? "altars" : a == K + NB + 1 ? "a heart" : "sleep till night"; static string Nice(string s) { var b = new System.Text.StringBuilder(); foreach (char c in s) { if (char.IsUpper(c) && b.Length > 0 && !char.IsUpper(b[^1])) b.Append(' '); b.Append(c); } return b.ToString(); }

        // ---- the network: the situation, and for every choice what it would bring ----
        static readonly int[] At = Offsets(); static int[] Offsets() { int a = 0; var o = new int[9]; (int, int)[] l = { (ST, H), (H, H), (F, 64), (H + 64, 64), (64, 1), (ST, H), (H, H), (H, 1) }; for (int i = 0; i < 8; i++) { o[i] = a; a += (l[i].Item1 + 1) * l[i].Item2; } o[8] = a; return o; }
        public static int Size => At[8]; static float[] From(byte[] raw) { if (raw == null || raw.Length != Size * 4) return null; var w = new float[Size]; Buffer.BlockCopy(raw, 0, w, 0, raw.Length); return w.All(float.IsFinite) ? w : null; }
        sealed class Desk { public float[] H1 = new float[H], H2 = new float[H], X = new float[F], B = new float[64], C = new float[H + 64], D = new float[64], O = new float[1], G, DH = new float[H], D1 = new float[H], DC = new float[H + 64]; public float[][] Bs = new float[256][], Ds = new float[256][]; }
        static void Trunk(float[] w, float[] see, Desk d) { Mover.Layer(w, At[0], see, ST, d.H1, H, true); Mover.Layer(w, At[1], d.H1, H, d.H2, H, true); }
        /// <summary>How much it likes each of the choices that are there.</summary>
        static float[] Likes(float[] w, Deed s, Desk d, bool keep = false)
        {
            Trunk(w, s.See, d); Array.Copy(d.H2, d.C, H); var z = new float[s.Legal.Length]; for (int k = 0; k < z.Length; k++) { Array.Copy(s.What, k * F, d.X, 0, F); Mover.Layer(w, At[2], d.X, F, d.B, 64, true); Array.Copy(d.B, 0, d.C, H, 64); Mover.Layer(w, At[3], d.C, H + 64, d.D, 64, true); Mover.Layer(w, At[4], d.D, 64, d.O, 1, false); z[k] = d.O[0]; if (keep) { (d.Bs[k] ??= new float[64]).AsSpan().Clear(); d.B.CopyTo(d.Bs[k], 0); (d.Ds[k] ??= new float[64]).AsSpan().Clear(); d.D.CopyTo(d.Ds[k], 0); } } return z;
        }
        static float Hope(float[] w, float[] see, Desk d) { Mover.Layer(w, At[5], see, ST, d.H1, H, true); Mover.Layer(w, At[6], d.H1, H, d.H2, H, true); Mover.Layer(w, At[7], d.H2, H, d.O, 1, false); return d.O[0]; }
        static void Soft(float[] z) { float m = z.Max(), s = 0f; for (int i = 0; i < z.Length; i++) s += z[i] = MathF.Exp(z[i] - m); for (int i = 0; i < z.Length; i++) z[i] /= s; }
        static readonly System.Threading.ThreadLocal<Desk> desk = new(() => new Desk());

        // ---- the swarm ----
        public sealed class Family { public float[] Net, M, V; public int Steps; public float Rate; public string Name; public readonly List<float> Marks = new(), Times = new(), Won = new(); public float Form => Marks.Count == 0 ? 0f : Marks.Skip(Math.Max(0, Marks.Count - Cut)).Average(); }
        public static bool On { get; private set; } public static readonly List<One> All = new(); public static readonly Family[] Teams = new Family[Many]; public static int Size0 = 100, Round; public static float Clock, Speed = 1f; public static bool Still, Reviewing, Wait = true; public static volatile bool Busy; public static string Note = "", News = "", Exam = ""; public static One Chosen; public static readonly Random Dice = new();
        /// <summary>Where they begin: 0 the very start, else the best state anybody had after that many milestones.</summary>
        public static int From0; public static readonly One[] Saves = new One[14]; public static int Idea = -1; public static readonly List<(float With, float Without)> Trial = new(); static readonly HashSet<One> passed = new(); static float[] github, mine; static bool sought; static int generation;
        public static float[] GitHub => github ??= From(Nets.Disk("journey")) ?? From(ModContent.GetInstance<TerraBot>().GetFileBytes("Brain/journey.bin")); static string Saved => Path.Combine(Nets.Folder, "journey-mine.bin");
        static float[] Mine { get { if (!sought) { sought = true; try { if (File.Exists(Saved)) mine = From(File.ReadAllBytes(Saved)); } catch (IOException) { } } return mine; } }
        static Family New(float[] n, float rate, string name) => new() { Net = (float[])n.Clone(), M = new float[n.Length], V = new float[n.Length], Rate = rate, Name = name };
        public static void Begin() { if (On || !Ready() || GitHub == null) return; if (Duel.On) Duel.Quit(); if (Crowd.On) Crowd.Stop(); On = true; generation++; Round = 0; Note = News = Exam = ""; var n = Mine ?? GitHub; for (int i = 0; i < Many; i++) Teams[i] = New(i == 3 ? GitHub : n, 1e-4f * (i + 1), School.Names[i]); Trial.Clear(); Line(); Fetch(); }
        public static void Stop() { On = Reviewing = false; generation++; All.Clear(); Chosen = null; }
        public override void OnWorldUnload() => Stop(); public override void Unload() { github = mine = null; sought = false; Items = Array.Empty<Thing>(); }
        public static void Line()
        {
            Round++; Reviewing = Still = false; Chosen = null; passed.Clear(); var s = From0 > 0 ? Saves[From0] : null; Clock = s?.T ?? 4f; while (All.Count < Size0) All.Add(new One()); if (All.Count > Size0) All.RemoveRange(Size0, All.Count - Size0); for (int i = 0; i < All.Count; i++) { var b = All[i]; b.Number = i + 1; b.Fam = i % Many; if (s != null) b.From(s, Dice.Next()); else b.Fresh(Dice.Next()); }
        }
        static int Sample(float[] p, Random r) { double v = r.NextDouble(); for (int i = 0; i < p.Length; i++) { v -= p[i]; if (v <= 0) return i; } return p.Length - 1; }
        static void Choose(One b)
        {
            var d = b.Look(); var z = Likes(Teams[b.Fam].Net, d, desk.Value); Soft(z); int k = Sample(z, b.R); if (Idea >= 0 && b.Fam < 2 && !b.Story.Any(q => q.Pick == Idea)) { int i = Array.IndexOf(d.Legal, Idea); if (i >= 0) { k = i; d.Ordered = true; } } b.Do(d, d.Legal[k]); if (b.Story.Count > 900) b.Over = true; int n = b.Done; if (n is > 0 and < 14 && !b.Over && From0 == 0 && d.Won && (d.Pick >= K && d.Pick <= K + NB) && (Saves[n] == null || b.T < Saves[n].T)) { var s = new One(); s.From(b, 1); Saves[n] = s; }
        }
        /// <summary>Minutes of the game go by; whoever is done with something decides what is next.</summary>
        public static void Tick(float minutes) { if (!On || Busy || Reviewing || Still) return; Clock += minutes; foreach (var b in All) for (int k = 0; k < 40 && !b.Over && b.T <= Clock; k++) Choose(b); if (All.All(b => b.Over && b.T <= Clock || b.Out)) Finish(); }
        public static void Hurry() { foreach (var b in All) while (!b.Over && !b.Out) Choose(b); Clock = Late + 50f; Finish(); }
        static void Finish() { if (Wait && !Main.dedServ) { Reviewing = true; Suggest(); } else Learn(); }
        static bool Suggest() { var l = All.Where(b => !b.Out).OrderByDescending(b => b.Score).ToList(); if (l.Count == 0) return false; var q = new[] { l[0], l[^1], l[l.Count / 4], l[l.Count * 3 / 4] }.Concat(l.Where(b => b.Moon).OrderByDescending(b => b.Deaths).Take(1)); Chosen = q.FirstOrDefault(b => b.Vote == 0 && !passed.Contains(b)); return Chosen != null; }
        public static void Skip() { if (Chosen != null) passed.Add(Chosen); Suggest(); }
        public static void Rate(One b, int v) { if (b == null || Busy) return; b.Vote = v; Note = $"Run {b.Number}: {(v > 0 ? "good, more of that" : "bad, less of that")}."; if (!Reviewing && v < 0) { b.Out = true; Note = $"Run {b.Number} taken out."; } else if (b == Chosen) Skip(); }
        /// <summary>Team i goes, and becomes a copy of the best other one.</summary>
        public static void Replace(int i) { if (Busy) return; int f = Enumerable.Range(0, Many).Where(k => k != i).MaxBy(k => Teams[k].Form); Split(i, f); } static void Split(int i, int f) { var o = Teams[f]; var t = New(o.Net, Math.Clamp(o.Rate * (Dice.Next(2) == 0 ? .7f : 1.4f), 2e-5f, 5e-4f), School.Names[i]); t.Marks.AddRange(o.Marks.TakeLast(Cut)); Teams[i] = t; News = $"{t.Name} was the weakest. It is now a copy of {o.Name}."; }

        // ---- learning ----
        public static bool Testing; static int Hands => Testing ? Environment.ProcessorCount : Math.Max(1, Environment.ProcessorCount - 2);
        public static void Learn()
        {
            if (Busy) return; Busy = true; Reviewing = false; int g = generation; var runs = All.Where(b => b.Story.Count > 0).Select(b => (b.Fam, b.Out, Push: b.Vote != 0 ? b.Vote * 1f : b.Echo, Story: b.Story.ToList(), b.Moon, b.T, b.Score)).ToList(); bool cut = Round % Cut == 0;
            Task.Run(() =>
            {
                try
                {
                    for (int i = 0; i < Many; i++) { var l = runs.Where(r => r.Fam == i && !r.Out).ToList(); if (l.Count == 0) continue; Teams[i].Marks.Add(l.Average(r => r.Score)); Teams[i].Won.Add(l.Count(r => r.Moon) / (float)l.Count); var t = l.Select(r => r.Moon ? r.T : Late).OrderBy(t => t).ToList(); Teams[i].Times.Add(t[t.Count / 2]); }
                    if (Idea >= 0) { float M(Func<int, bool> who) { var t = runs.Where(r => who(r.Fam) && !r.Out).Select(r => r.Moon ? r.T : Late).ToList(); return t.Count == 0 ? Late : t.Average(); } Trial.Add((M(f => f < 2), M(f => f >= 2))); }
                    Parallel.ForEach(runs, new ParallelOptions { MaxDegreeOfParallelism = Hands }, r => { var d = desk.Value; float back = 0f; var hope = r.Story.Select(s => Hope(GitHub, s.See, d)).ToArray(); float a = 0f; for (int k = r.Story.Count - 1; k >= 0; k--) { float next = k + 1 < hope.Length ? hope[k + 1] : 0f; a = r.Story[k].Gain + next - hope[k] + .95f * a; r.Story[k].Adv = a; r.Story[k].Back = back; } });
                    var flat = runs.SelectMany(r => r.Story).ToList(); float m = flat.Average(s => s.Adv), dev = MathF.Sqrt(flat.Average(s => (s.Adv - m) * (s.Adv - m))) + 1e-6f; foreach (var r in runs) foreach (var s in r.Story) s.Adv = Math.Clamp((s.Adv - m) / dev, -4f, 4f) + r.Push + 2.5f * s.Vote; for (int i = 0; i < Many && g == generation; i++) Teach(Teams[i], runs.Where(r => r.Fam == i).SelectMany(r => r.Story).ToList());
                    if (cut && g == generation) { int best = 0, worst = 0; for (int i = 1; i < Many; i++) { if (Teams[i].Form > Teams[best].Form) best = i; if (Teams[i].Form < Teams[worst].Form) worst = i; } if (best != worst) Split(worst, best); Test(Teams[best].Net, g); }
                }
                catch (Exception e) { Note = e.Message; ModContent.GetInstance<TerraBot>().Logger.Warn("journey", e); }
                Busy = false; if (g == generation && On) Main.QueueMainThreadAction(Line);
            });
        }
        static void Axpy(float[] to, int at, float[] x, int from, float a, int n) { int w = System.Numerics.Vector<float>.Count, k = 0; var v = new System.Numerics.Vector<float>(a); for (; k + w <= n; k += w) (new System.Numerics.Vector<float>(to, at + k) + v * new System.Numerics.Vector<float>(x, from + k)).CopyTo(to, at + k); for (; k < n; k++) to[at + k] += a * x[from + k]; }
        static void Teach(Family t, List<Deed> data)
        {
            if (data.Count < 32) return; var w = (float[])t.Net.Clone(); int n = At[5]; /* the hope isn't trained here */ var po = new ParallelOptions { MaxDegreeOfParallelism = Hands }; var desks = Enumerable.Range(0, Hands).Select(_ => new Desk { G = new float[n] }).ToArray(); var l = data.OrderBy(s => s.Vote != 0 ? 0 : 1).ThenBy(_ => Dice.Next()).Take(2500).OrderBy(_ => Dice.Next()).ToArray();
            Parallel.For(0, Hands, po, h => { for (int i = h; i < l.Length; i += Hands) { var z = Likes(w, l[i], desks[h]); Soft(z); l[i].Lps = z; l[i].Lp = MathF.Log(Math.Max(1e-20f, z[Array.IndexOf(l[i].Legal, l[i].Pick)])); } });
            for (int e = 0; e < 2; e++) for (int from = 0; from + 32 <= l.Length; from += 256)
            {
                int count = Math.Min(256, l.Length - from); Parallel.For(0, Hands, po, h =>
                {
                    var d = desks[h]; Array.Clear(d.G); for (int i = h; i < count; i += Hands)
                    {
                        var s = l[from + i]; var p = Likes(w, s, d, true); Soft(p); int c = Array.IndexOf(s.Legal, s.Pick); float ratio = MathF.Exp(Math.Clamp(MathF.Log(Math.Max(1e-20f, p[c])) - s.Lp, -8f, 8f)), pull = s.Ordered ? s.Adv > 0f ? .5f : 0f : s.Adv > 0f && ratio > 1.2f || s.Adv < 0f && ratio < .8f ? 0f : ratio * s.Adv; Array.Clear(d.DH);
                        for (int k = 0; k < p.Length; k++)
                        {
                            float g = -(pull * ((k == c ? 1f : 0f) - p[k]) + .1f * (s.Lps[k] - p[k])) / count; if (Math.Abs(g) < 1e-9f) continue; var D = d.Ds[k]; var B = d.Bs[k]; Axpy(d.G, At[4], D, 0, g, 64); d.G[At[4] + 64] += g; Array.Clear(d.DC); Array.Copy(d.H2, d.C, H); Array.Copy(B, 0, d.C, H, 64);
                            for (int j = 0; j < 64; j++) { if (D[j] <= 0f) continue; float q = g * w[At[4] + j]; Axpy(d.G, At[3] + j * (H + 64), d.C, 0, q, H + 64); d.G[At[3] + 64 * (H + 64) + j] += q; Axpy(d.DC, 0, w, At[3] + j * (H + 64), q, H + 64); } Axpy(d.DH, 0, d.DC, 0, 1f, H);
                            for (int j = 0; j < 64; j++) { if (B[j] <= 0f) continue; float q = d.DC[H + j]; Axpy(d.G, At[2] + j * F, s.What, k * F, q, F); d.G[At[2] + 64 * F + j] += q; }
                        }
                        Array.Clear(d.D1); for (int j = 0; j < H; j++) { if (d.H2[j] <= 0f) continue; float q = d.DH[j]; Axpy(d.G, At[1] + j * H, d.H1, 0, q, H); d.G[At[1] + H * H + j] += q; Axpy(d.D1, 0, w, At[1] + j * H, q, H); } for (int j = 0; j < H; j++) { if (d.H1[j] <= 0f) continue; float q = d.D1[j]; Axpy(d.G, At[0] + j * ST, s.See, 0, q, ST); d.G[At[0] + H * ST + j] += q; }
                    }
                });
                var G = desks[0].G; for (int k = 1; k < Hands; k++) Axpy(G, 0, desks[k].G, 0, 1f, n); double norm = 0; for (int i = 0; i < n; i++) norm += G[i] * G[i]; norm = Math.Sqrt(norm); if (!double.IsFinite(norm)) continue; float cl = norm > .5 ? (float)(.5 / norm) : 1f; t.Steps++; float f1 = 1f - MathF.Pow(.9f, t.Steps), f2 = 1f - MathF.Pow(.999f, t.Steps);
                for (int i = 0; i < n; i++) { float q = G[i] * cl; t.M[i] = .9f * t.M[i] + .1f * q; t.V[i] = .999f * t.V[i] + .001f * q * q; w[i] -= t.Rate * (t.M[i] / f1) / (MathF.Sqrt(t.V[i] / f2) + 1e-5f); }
            }
            if (w.All(float.IsFinite)) t.Net = w;
        }
        /// <summary>Whole runs from the very start, each network always with its favourite choice and the same luck. Minutes to Moon Lord, those that don't make it counted as all the time there is.</summary>
        public static float[] Play(float[] net, int runs, int luck = 0) { var o = new float[runs]; Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Hands }, i => { var b = new One(); b.Fresh(i * 7919 + 13 + luck); var d = desk.Value; while (!b.Over && b.Story.Count < 900) { var q = b.Look(); var z = Likes(net, q, d); int k = 0; for (int j = 1; j < z.Length; j++) if (z[j] > z[k]) k = j; b.Do(q, q.Legal[k]); } o[i] = b.Moon ? b.T : Late; }); return o; }
        static void Test(float[] net, int g)
        {
            const int N = 1200; Exam = "Test: 1200 whole runs each, the new best against the old one..."; var a = Play(net, N, Round); var old = Mine ?? GitHub; var b = Play(old, N, Round); var c = Mine != null ? Play(GitHub, N, Round) : b; if (c.Average() < b.Average() - 30f) { old = GitHub; b = c; } float m = 0f, v = 0f; for (int i = 0; i < N; i++) m += (b[i] - a[i]) / N; for (int i = 0; i < N; i++) v += (b[i] - a[i] - m) * (b[i] - a[i] - m) / (N - 1); float se = MathF.Sqrt(v / N); float Mid(float[] x) { var y = x.OrderBy(q => q).ToArray(); return y[N / 2]; } bool better = m > 2f * se && m > 5f; if (g != generation) return;
            Exam = $"Test: Moon Lord after {Mid(a):0} minutes, before {Mid(b):0}. {(better ? "Better, saved as yours." : "Not clearly better, not saved.")}"; if (!better) return; mine = net; sought = true; if (Main.dedServ) return; try { Directory.CreateDirectory(Nets.Folder); var raw = new byte[net.Length * 4]; Buffer.BlockCopy(net, 0, raw, 0, raw.Length); File.WriteAllBytes(Saved, raw); } catch (IOException) { }
        }
        // ---- the live best from GitHub ----
        static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(40) }; static Task asking; static DateTime asked; static string seen = ""; public static string Live = "";
        static void Fetch()
        {
            if (Main.dedServ || !Nets.Auto || asking is { IsCompleted: false } || DateTime.UtcNow - asked < TimeSpan.FromMinutes(5)) return; asked = DateTime.UtcNow; asking = Task.Run(async () =>
            {
                string best = null; float top = -1e9f; string what = ""; string q = "?" + DateTime.UtcNow.Ticks; foreach (int k in new[] { 1, 2, 3 }) try { using var j = System.Text.Json.JsonDocument.Parse(await web.GetStringAsync($"https://raw.githubusercontent.com/brandendm/TerraBot/journey-live-{k}/exam.json{q}")); float won = j.RootElement.GetProperty("won").GetSingle(), med = j.RootElement.GetProperty("median").GetSingle(); if (won * 3000f - won * med > top) { top = won * 3000f - won * med; best = k.ToString(); what = $"{100 * won:0}% reach Moon Lord's end, typically after {med:0} minutes"; } } catch (Exception) { }
                if (best == null) return; string key = best + what; Live = what; if (key == seen) return; try { var n = From(await web.GetByteArrayAsync($"https://raw.githubusercontent.com/brandendm/TerraBot/journey-live-{best}/net.bin{q}")); if (n == null) return; seen = key; Main.QueueMainThreadAction(() => { var a = github; github = n; if (On && !Busy) { int w = 0; for (int i = 1; i < Many; i++) if (Teams[i].Form < Teams[w].Form) w = i; Teams[w] = New(n, 1e-4f, School.Names[w]); News = $"{Teams[w].Name} is now the newest network from GitHub ({what})."; } }); } catch (Exception) { }
            });
        }
        int beat; public override void PostUpdateEverything() { if (!On) return; if (++beat % 600 == 0) Fetch(); if (!Main.dedServ) Tick(Speed * .35f); }

        /// <summary>For the test: states written by run.py, and how far the copy is off.</summary>
        public static (int States, float See, float What, int Mask, float Like, float Hope) Compare(string file)
        {
            Ready(); var net = From(File.ReadAllBytes(file.Replace("sample", "net"))) ?? GitHub; int one = 4 + NB * 2 + K + ST + A * F + A + A + 1; var raw = File.ReadAllBytes(file); var v = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, v, 0, raw.Length); int n = v.Length / one, mask = 0; float se = 0f, wh = 0f, li = 0f, ho = 0f; var d = new Desk();
            for (int q = 0; q < n; q++)
            {
                int o = q * one; var b = new One(); b.Fresh(1); b.T = v[o]; b.Altar = v[o + 1] > 0; b.Hearts = v[o + 2]; b.Deaths = v[o + 3]; o += 4; for (int i = 0; i < NB; i++) { b.Beat[i] = v[o + i] > 0; b.Tries[i] = v[o + NB + i]; } o += NB * 2; for (int i = 0; i < K; i++) b.Own[i] = v[o + i] > 0; o += K; var s = b.Look(); for (int i = 0; i < ST; i++) se = Math.Max(se, Math.Abs(s.See[i] - v[o + i])); o += ST; int f = o; o += A * F; for (int i = 0; i < A; i++) if (b.Mask[i] != v[o + i] > 0) mask++; o += A; var z = Likes(net, s, d);
                for (int k = 0; k < s.Legal.Length; k++) { int i = s.Legal[k]; for (int j = 0; j < F; j++) wh = Math.Max(wh, Math.Abs(s.What[k * F + j] - v[f + i * F + j])); li = Math.Max(li, Math.Abs(z[k] - v[o + i])); } ho = Math.Max(ho, Math.Abs(Hope(net, s.See, d) - v[o + A]));
            }
            return (n, se, wh, mask, li, ho);
        }
    }
}
