using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>What kills the bot. Two books: the test games (written by tools/killers.py, comes with the mod) and what happened on this computer. Only the bot's deaths in its own runs, no challenges and never the person's.</summary>
    public static class Deaths
    {
        public sealed class Cause { public string Name = "", Doing = ""; public int Count; public float Minute; public int Foe; }
        public sealed class Book { public int Games, Won, Clean, All; public List<Cause> Causes = new(); }
        static Book tests, here; static Dictionary<string, int> foes;

        /// <summary>The enemy of that name, 0 if it is something else, such as lava.</summary>
        static int Foe(string name)
        {
            if (foes == null) { foes = new(); for (int t = 1; t < NPCID.Count; t++) { NPC n = ContentSamples.NpcsByNetId[t]; if (n.friendly || n.townNPC) continue; string s = Lang.GetNPCNameValue(t); if (s != "") foes.TryAdd(s, t); } }
            if (foes.TryGetValue(name, out int f)) return f; return name switch { "Burning Sphere" => NPCID.FireImp, "Demon Sickle" => NPCID.Demon, "Eye Laser" => NPCID.WallofFleshEye, "Poison Spit" => NPCID.Hornet, _ => 0 };
        }
        public static Book Tests
        {
            get
            {
                if (tests != null) return tests; tests = new Book(); try
                {
                    foreach (string row in Encoding.UTF8.GetString(ModContent.GetInstance<TerraBot>().GetFileBytes("Stats/deaths.csv")).Split('\n'))
                    {
                        var c = row.Trim().Split('|'); if (c.Length >= 5 && c[0] == "#") { tests.Games = int.Parse(c[1]); tests.Won = int.Parse(c[2]); tests.Clean = int.Parse(c[3]); tests.All = int.Parse(c[4]); }
                        else if (c.Length >= 4) tests.Causes.Add(new Cause { Name = c[0], Count = int.Parse(c[1]), Doing = c[2], Minute = float.Parse(c[3], CultureInfo.InvariantCulture), Foe = Foe(c[0]) });
                    }
                }
                catch (Exception e) { ModContent.GetInstance<TerraBot>().Logger.Warn("no death statistics", e); }
                return tests;
            }
        }
        static string File_ => Path.Combine(Main.SavePath, "TerraBot-deaths.txt");
        static string Plain(string why) => why switch { "other 7" => "buried in sand", "other 255" => "unknown", _ => why };
        static string Sort(string doing) => doing.StartsWith("dodging") || doing.StartsWith("fighting") || doing.StartsWith("swinging") ? "fighting or dodging" : new string(doing.TakeWhile(c => c is not ',' and not '(').ToArray()).Trim();

        public static void Mine(string cause, string doing, int ticks) { if (Main.dedServ) return; here = null; try { File.AppendAllText(File_, $"{DateTime.Now:yyyy-MM-dd HH:mm}|{Plain(cause).Replace('|', ' ')}|{Sort(doing ?? "").Replace('|', ' ')}|{(ticks / 3600f).ToString("0.0", CultureInfo.InvariantCulture)}\n"); } catch (IOException) { } }
        public static Book Here
        {
            get
            {
                if (here != null) return here; here = new Book(); try
                {
                    if (File.Exists(File_)) foreach (var g in File.ReadAllLines(File_).Select(l => l.Split('|')).Where(c => c.Length >= 4).GroupBy(c => c[1]).OrderByDescending(g => g.Count()))
                    {
                        var m = g.Select(c => float.TryParse(c[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f).OrderBy(v => v).ToArray(); here.Causes.Add(new Cause { Name = g.Key, Count = g.Count(), Doing = g.GroupBy(c => c[2]).OrderByDescending(q => q.Count()).First().Key, Minute = m[m.Length / 2], Foe = Foe(g.Key) });
                    }
                    here.All = here.Causes.Sum(c => c.Count);
                }
                catch (IOException) { }
                return here;
            }
        }
        public static void Forget() { tests = here = null; foes = null; }
    }
}
