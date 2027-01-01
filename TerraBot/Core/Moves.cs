using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>The movement network's versions, curves and results for the page of the networks, like Brain for the fights. The best one comes with the mod, those that are learning right now are fetched.</summary>
    public class Moves : ModSystem
    {
        /// <summary>What it carries when one watches. As in practice, it finds out by itself what each thing is good for.</summary>
        public static readonly (string Name, int[] Worn, int Hook, int Pick)[] Gears =
        {
            ("Nothing", Array.Empty<int>(), 0, 0), ("Hermes Boots", new int[] { ItemID.HermesBoots }, 0, 0), ("Amethyst Hook", Array.Empty<int>(), ItemID.AmethystHook, 0), ("Ivy Whip", Array.Empty<int>(), ItemID.IvyWhip, 0),
            ("Wings", new int[] { ItemID.AngelWings }, 0, 0), ("Tabi", new int[] { ItemID.Tabi }, 0, 0), ("Boots, whip, cloud", new int[] { ItemID.HermesBoots, ItemID.CloudinaBottle }, ItemID.IvyWhip, 0), ("Everything", new int[] { ItemID.HermesBoots, ItemID.AngelWings, ItemID.CloudinaBottle, ItemID.Tabi, ItemID.LuckyHorseshoe }, ItemID.IvyWhip, 0),
            ("Iron Pickaxe", Array.Empty<int>(), 0, ItemID.IronPickaxe), ("Molten Pick, everything", new int[] { ItemID.HermesBoots, ItemID.AngelWings, ItemID.CloudinaBottle, ItemID.Tabi, ItemID.LuckyHorseshoe }, ItemID.IvyWhip, ItemID.MoltenPickaxe),
            ("Pickaxe, boots, hook", new int[] { ItemID.HermesBoots }, ItemID.AmethystHook, ItemID.IronPickaxe), ("Pickaxe and boots", new int[] { ItemID.HermesBoots }, 0, ItemID.IronPickaxe),
        };
        public static int Gear = 3, Which; /// <summary>Monsters come as they do in the world, when one watches.</summary>
        public static bool Monsters; /// <summary>So many race at once, when one watches.</summary>
        public static int Bots = 1;
        static float[] best; static readonly float[][] live = new float[3][]; static readonly long[] when = new long[3]; public static List<Brain.Point> Past = new(); public static readonly List<Brain.Point>[] Now = { null, null, null };
        public static List<(string Set, float There, float Died, float Speed)> Worth = new();
        public static string State = ""; static Task asking; static DateTime asked = DateTime.MinValue; static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(30) }; const string Root = "https://raw.githubusercontent.com/brandendm/TerraBot/";
        /// <summary>A new one has come: read again.</summary>
        public static void Forget() => best = null; public static bool Fits(byte[] raw) => From(raw) != null;
        internal static float[] From(byte[] raw) { if (raw == null || raw.Length % 4 != 0) return null; var o = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, o, 0, raw.Length); o = Mover.Wider(o); return o != null && o.All(float.IsFinite) ? o : null; }
        public static float[] Best => best ??= From(Nets.Disk("move")) ?? From(ModContent.GetInstance<TerraBot>().GetFileBytes("Brain/move.bin"));
        public static float[] Pick => Which == 3 && School.Own is float[] mine ? mine : Which is 1 or 2 && live[Which] is float[] n ? n : Best;
        public static bool Has(int k) => k == 0 || (k == 3 ? School.Own != null : live[k] != null);
        public static int Age(int k) => k > 2 || when[k] == 0 ? -1 : (int)((DateTimeOffset.UtcNow.ToUnixTimeSeconds() - when[k]) / 60);
        public static bool Learning => Enumerable.Range(1, 2).Any(k => Age(k) is >= 0 and < 25);
        /// <summary>The network that leads on GitHub this minute, and how the person's own spots come along there.</summary>
        public static float[] Lead => live[1]; public static long LeadWhen => when[1]; public static List<string> Spots = new();
        public static string Label => $"{(Which == 3 && Has(3) ? "yours" : Which > 0 && Has(Which) ? Which == 1 ? "live from GitHub" : "live, after the Wall" : "best so far")}, {Gears[Gear].Name}{(Monsters ? ", monsters" : "")}";
        public static readonly Dictionary<string, Brain.Tally> Here = new();
        public static void Count(string who, int flags, bool all) { if (!Here.TryGetValue(who, out var t)) Here[who] = t = new Brain.Tally(); t.Fights++; if (all) t.Won++; t.Gone += flags / 5f; }

        /// <summary>minute,trips,there,died,way,speed; the history has round and learner in front.</summary>
        public static List<Brain.Point> Read(string csv, bool rounds)
        {
            var l = new List<Brain.Point>(); int o = rounds ? 2 : 0; foreach (string row in csv.Split('\n').Skip(1))
            {
                var c = row.Trim().Split(','); if (c.Length < o + 6) continue; float F(int i) => float.TryParse(c[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : float.NaN;
                l.Add(new Brain.Point { Round = rounds ? (int)F(0) : 0, Learner = rounds ? (int)F(1) : 0, Minute = F(o), Fights = F(o + 1), Won = F(o + 2), Gone = F(o + 3), Seconds = F(o + 5), Exam = new float[4] });
            }
            return l;
        }
        static void Prices(string csv) { var l = new List<(string, float, float, float)>(); foreach (string row in csv.Split('\n').Skip(1)) { int q = row.LastIndexOf('"'); if (q < 1) continue; var c = row[(q + 1)..].Trim().Split(','); if (c.Length < 5) continue; float F(int i) => float.TryParse(c[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f; l.Add((row[1..q], F(1), F(2), F(4))); } if (l.Count > 0) Worth = l.OrderByDescending(v => v.Item2).ToList(); }
        public static void Refresh(bool now = false)
        {
            if (Main.dedServ || asking is { IsCompleted: false } || DateTime.UtcNow - asked < TimeSpan.FromSeconds(now ? 10 : 120)) return; asked = DateTime.UtcNow; State = "looking for news...";
            asking = Task.Run(async () =>
            {
                string q = "?" + DateTime.UtcNow.Ticks; int got = 0; try { Prices(await web.GetStringAsync(Root + "main/data/moves_worth.csv" + q)); got++; } catch (Exception) { } try { var p = Read(await web.GetStringAsync(Root + "main/brain/moves_history.csv" + q), true); if (p.Count > 0) Past = p; } catch (Exception) { }
                // 1 is whoever leads among those who practise every trip, 2 the one for after the Wall.
                int ahead = 0; float top = -9f; foreach (int k in new[] { 4, 5, 6, 7, 8 }) try { var c = Read(await web.GetStringAsync(Root + $"move-live-{k}/curve.csv" + q), false); if (c.Count < 3) continue; float v = c.TakeLast(3).Average(p => p.Won - .5f * p.Gone); long t = long.Parse((await web.GetStringAsync(Root + $"move-live-{k}/when.txt" + q)).Trim()); if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - t > 6 * 3600) v -= .2f; if (v > top) { top = v; ahead = k; } } catch (Exception) { }
                foreach (var (k, who) in new[] { (1, ahead), (2, 1) }) try { if (who == 0) continue; string at = Root + $"move-live-{who}/"; long t = long.Parse((await web.GetStringAsync(at + "when.txt" + q)).Trim()); if (t == when[k]) continue; var c = Read(await web.GetStringAsync(at + "curve.csv" + q), false); var n = From(await web.GetByteArrayAsync(at + "net.bin" + q)); if (n != null) live[k] = n; if (c.Count > 0) Now[k] = c; when[k] = t; } catch (Exception) { }
                try { var l = new List<string>(); foreach (string row in (await web.GetStringAsync(Root + "main/data/spots.csv" + q)).Split('\n').Skip(1)) { var c = row.Trim().Split(','); if (c.Length >= 4) l.Add($"#{c[0]}: {c[1]}% -> {c[2]}%"); } Spots = l; } catch (Exception) { }
                State = got > 0 || Past.Count > 0 ? "" : "no connection to GitHub: only the best one is here";
            });
        }
        public override void Unload() { best = null; for (int i = 0; i < 3; i++) { live[i] = null; Now[i] = null; } }
    }
}
