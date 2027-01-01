using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Terraria;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// Fetches the best networks by itself. GitHub gives every learner's newest network the same exam every two hours (workflow best) and puts the winners on the branch "best"; here they are taken over as soon as they are there, without a new version of the mod.
    /// Taken only if it is whole (sha256) and has the size this version can use. Else the one that came with the mod stays.
    /// </summary>
    public class Nets : ModSystem
    {
        const int Make = 1; const string Root = "https://raw.githubusercontent.com/brandendm/TerraBot/best/"; static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(60) };
        public static string Folder => Path.Combine(Main.SavePath, "TerraBot networks"); static string Off => Path.Combine(Folder, "off.txt");
        static Task asking; static DateTime asked = DateTime.MinValue; static bool? auto; public static string State = ""; static string loaded = "";
        public static bool Auto { get => auto ??= !File.Exists(Off); set { auto = value; try { Directory.CreateDirectory(Folder); if (value) File.Delete(Off); else File.WriteAllText(Off, "networks are not taken over by themselves"); } catch (IOException) { } Moves.Forget(); Brain.Forget(); if (value) Look(true); } }
        static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
        static string[] Row(string text, string kind) => text.Split('\n').Select(l => l.Trim().Split('|')).FirstOrDefault(c => c.Length >= 6 && c[0] == kind);
        /// <summary>The file on this computer, if it is there, whole and wanted.</summary>
        public static byte[] Disk(string kind)
        {
            if (Main.dedServ || !Auto) return null; try { var r = Row(File.ReadAllText(Path.Combine(Folder, "best.txt")), kind); if (r == null || r[1] != Make.ToString()) return null; var b = File.ReadAllBytes(Path.Combine(Folder, kind + ".bin")); return Hash(b) == r[2] ? b : null; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }
        /// <summary>In words, for the page.</summary>
        public static string About(string kind) { try { var r = Row(File.ReadAllText(Path.Combine(Folder, "best.txt")), kind); return r == null || Disk(kind) == null ? "" : $"{r[3]} in the exam, from {r[5]}, {r[4]} UTC"; } catch (Exception) { return ""; } }

        public static void Look(bool now = false)
        {
            if (Main.dedServ || !Auto || asking is { IsCompleted: false } || DateTime.UtcNow - asked < TimeSpan.FromMinutes(now ? .2 : 30)) return; asked = DateTime.UtcNow; State = "looking...";
            asking = Task.Run(async () =>
            {
                try
                {
                    string q = "?" + DateTime.UtcNow.Ticks, text = await web.GetStringAsync(Root + "best.txt" + q); int got = 0; bool odd = false; Directory.CreateDirectory(Folder); var news = new System.Collections.Generic.List<string>();
                    foreach (string kind in new[] { "move", "twins" })
                    {
                        var r = Row(text, kind); if (r == null) continue; if (r[1] != Make.ToString()) { odd = true; continue; } string f = Path.Combine(Folder, kind + ".bin"); if (File.Exists(f) && Hash(File.ReadAllBytes(f)) == r[2]) continue;
                        var b = await web.GetByteArrayAsync(Root + kind + ".bin" + q); if (b.Length > 20_000_000 || Hash(b) != r[2] || !(kind == "move" ? Moves.Fits(b) : Net.From(b, "") != null)) { odd = true; continue; }
                        File.WriteAllBytes(f + ".new", b); File.Move(f + ".new", f, true); got++; news.Add($"{(kind == "move" ? "movement" : "Twins")} ({r[3]} in the exam)");
                    }
                    File.WriteAllText(Path.Combine(Folder, "best.txt"), text); if (got > 0) Main.QueueMainThreadAction(() => { Moves.Forget(); Brain.Forget(); if (!Main.gameMenu) Main.NewText("TerraBot: a better network came from GitHub: " + string.Join(", ", news), 150, 220, 255); });
                    State = odd ? "there is one that needs a newer TerraBot" : got > 0 ? "a new one came in" : "up to date";
                }
                catch (Exception) { State = "GitHub can't be reached"; }
            });
        }
        public override void PostUpdateEverything() { if (Main.GameUpdateCount % 600 == 300) Look(); }
    }
}
