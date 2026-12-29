using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Terraria;
using TerraBot.Core;

namespace TerraBot
{
    /// <summary>
    /// Test rig only. Tries all settings at once: every deadly moment is played twice with the same luck, once with a random draw of
    /// settings and once with each of them the other way round. What each one does comes out of all plays together (evolve.py).
    /// Moments that always end the same way teach nothing, so those that can go either way get most of the time.
    /// </summary>
    public static class Evolve
    {
        /// <summary>evolve folder play-seconds run-seconds shard shards list</summary>
        public static void Run(string[] a, Player p, BotPlayer bp, Action tick)
        {
            string here = Environment.GetEnvironmentVariable("HERE") ?? "/root";
            string dir = a[1] == "LIB" ? here + "/library" : a[1] == "EXAM" ? here + "/exam" : a[1];
            int secs = int.Parse(a[2]), total = int.Parse(a[3]), shard = int.Parse(a[4]), shards = int.Parse(a[5]);
            var knobs = File.ReadAllLines(a[6].StartsWith("/") ? a[6] : here + "/" + a[6]).Where(l => l.Trim() != "" && l[0] != '#').Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Select(q => (F: typeof(Tune).GetField(q[0]) ?? throw new Exception("no setting " + q[0]), Lo: float.Parse(q[1], CultureInfo.InvariantCulture), Hi: float.Parse(q[2], CultureInfo.InvariantCulture))).ToArray();
            var files = Directory.GetFiles(dir, "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Where((f, i) => i % shards == shard).ToArray();
            var ms = files.Select(Moment.Load).ToArray(); var ok = Enumerable.Range(0, ms.Length).Where(i => ms[i].MaxX == Main.maxTilesX && ms[i].MaxY == Main.maxTilesY).ToArray();
            var won = new float[ms.Length]; var n = new float[ms.Length];
            Console.WriteLine("EVOLVE " + string.Join(" ", knobs.Select(k => k.F.Name)));
            var clock = System.Diagnostics.Stopwatch.StartNew(); var luck = new Random(shard * 7919 + 17); long ticks = 0; int pairs = 0; Runner.ThinkTicks = 1f / 2600f; BotLog.Quiet = true;
            while (clock.Elapsed.TotalSeconds < total)
            {
                // Everything twice first; then by how open the outcome still is.
                double Open(int i) { double q = (won[i] + 0.7) / (n[i] + 1.4); return q * (1 - q); }
                int m = -1;
                if (pairs < ok.Length) m = ok[pairs];
                else { double sum = ok.Sum(Open), r = luck.NextDouble() * sum; foreach (int i in ok) { m = i; r -= Open(i); if (r <= 0) break; } }
                int seed = luck.Next(1 << 30); var up = knobs.Select(_ => luck.Next(2) == 1).ToArray(); var res = new string[2];
                for (int side = 0; side < 2; side++)
                {
                    for (int k = 0; k < knobs.Length; k++) knobs[k].F.SetValue(null, up[k] ^ side == 1 ? knobs[k].Hi : knobs[k].Lo);
                    Main.rand = new Terraria.Utilities.UnifiedRandom(seed); ms[m].Put(p, bp); BotLog.Recent.Clear(); int t = 0; float far = 0; var from = p.position; int full = p.statLife, lost = 0, was = p.statLife;
                    for (; t < secs * 60 && !p.dead; t++) { if (bp.Mode != BotMode.Running) Moment.OnWards(p, bp); tick(); if (p.statLife < was - 1) lost += was - p.statLife; was = p.statLife; far = Math.Max(far, Microsoft.Xna.Framework.Vector2.Distance(from, p.position)); }
                    ticks += t; n[m]++; if (!p.dead) won[m]++;
                    res[side] = $"{(p.dead ? 0 : 1)} {t} {lost} {far / 16:0}";
                }
                pairs++;
                Console.WriteLine($"EVO {Path.GetFileName(Path.GetDirectoryName(files[m]))}/{Path.GetFileNameWithoutExtension(files[m])} {string.Concat(up.Select(u => u ? '1' : '0'))} {res[0]} {res[1]}");
            }
            Console.WriteLine($"RESULT evolve {pairs} pairs over {ok.Length} moments, {ticks / 216000.0:0.00} game hours in {clock.Elapsed.TotalSeconds:0}s, {clock.Elapsed.TotalMilliseconds * 1000 / Math.Max(1, ticks):0} us a tick");
        }
    }
}
