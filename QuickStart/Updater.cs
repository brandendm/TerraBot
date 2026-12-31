using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Terraria;
using Terraria.ModLoader;

namespace QuickStart
{
    /// <summary>
    /// Gets new versions of TerraBot and of itself from the "release" branch of the project on GitHub, and puts them in without closing the game: the way the mod builder does it,
    /// let go of the file, write the new one, load the mods again. Off unless switched on in the panel. Only these two mods, only that address, only files whose checksum fits.
    /// </summary>
    static class Updater
    {
        const string From = "https://raw.githubusercontent.com/brandendm/TerraBot/release/";
        static readonly string[] Known = { "TerraBot", "QuickStart" };
        class New { public string Name, Version, Sum, File; }
        /// <summary>0 off, 1 by itself whenever it is on the title screen, 2 also out of a world, with a warning, and back in.</summary>
        public static int Mode;
        public static string Says = "";
        static List<New> ready = new(); static Task<List<New>> looking; static Stopwatch since; static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(60) };
        static string Folder => Path.Combine(Main.SavePath, "QuickStart updates");
        static string Back => Path.Combine(Folder, "come back.txt");
        static bool atTitle; static void Now_() { if (looking == null && !Ready && since != null && since.Elapsed.TotalSeconds > 5) since = null; }
        /// <summary>For the panel: what the last look found.</summary>
        public static string State => Mode == 0 ? "" : looking != null ? "looking for a new version..." : Ready ? "installing..." : Says != "" ? Says : since == null ? "" : $"up to date, looked {(since.Elapsed.TotalSeconds < 60 ? "just now" : $"{(int)since.Elapsed.TotalMinutes} min ago")}";
        static bool told; static uint leaveAt; static bool swapped;
        public static bool Ready => ready.Count > 0;
        public static string What => string.Join(" and ", ready.Select(n => $"{n.Name} {n.Version}"));

        static string Sum(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

        static async Task<List<New>> Look(Dictionary<string, Version> have)
        {
            var l = new List<New>(); string list = await web.GetStringAsync(From + "versions.txt?" + DateTime.UtcNow.Ticks); Directory.CreateDirectory(Folder);
            foreach (string line in list.Split('\n'))
            {
                var a = line.Trim().Split(' '); if (a.Length < 3 || !Known.Contains(a[0]) || !have.TryGetValue(a[0], out var old) || !Version.TryParse(a[1], out var v) || v <= old) continue;
                byte[] b = await web.GetByteArrayAsync(From + a[0] + ".tmod?" + a[2]); if (Sum(b) != a[2]) continue;   // half a file, or an old one from a cache: next time
                string f = Path.Combine(Folder, a[0] + ".new"); await File.WriteAllBytesAsync(f, b); l.Add(new New { Name = a[0], Version = a[1], Sum = a[2], File = f });
            }
            return l;
        }

        /// <summary>Every frame, in the menu and in a world. Looks once at the start and then every five minutes, in the background.</summary>
        public static void Tick(bool title)
        {
            // Back at the title screen: look at once, not when the five minutes are over.
            if (title != atTitle) { atTitle = title; if (title) Now_(); }
            if (Mode == 0 || swapped) return;
            if (looking is { IsCompleted: true }) { if (looking.IsCompletedSuccessfully) { if (looking.Result.Count > 0) { ready = looking.Result; told = false; } Says = ""; } else Says = "no answer from GitHub"; looking = null; }
            if (looking == null && !Ready && (since == null || since.Elapsed.TotalMinutes >= 5)) { since = Stopwatch.StartNew(); var have = Known.Where(k => ModLoader.TryGetMod(k, out _)).ToDictionary(k => k, k => ModLoader.GetMod(k).Version); looking = Task.Run(() => Look(have)); }
            if (!Ready) return;
            if (title) { Swap(); return; }
            if (Main.gameMenu || Main.netMode != 0) return;
            if (!told) { told = true; leaveAt = Mode == 2 ? Main.GameUpdateCount + 1200 : 0; Main.NewText($"Quick Start: {What} is ready. " + (Mode == 2 ? "Going out and back in for it in 20 seconds, Page Down to do that later." : "Page Down gets it now and brings you back here. Otherwise it goes in at the title screen."), 255, 220, 120); }
            else if (leaveAt != 0 && Main.GameUpdateCount >= leaveAt) Now();
        }

        /// <summary>The key in a world.</summary>
        public static void Key() { if (!Ready) { Main.NewText("Quick Start: nothing new yet, looking again now.", 200, 200, 200); Now_(); return; } if (leaveAt != 0) { leaveAt = 0; Main.NewText("Quick Start: later, then. Page Down when you are ready.", 255, 220, 120); return; } Now(); }

        static void Now()
        {
            leaveAt = 0; Directory.CreateDirectory(Folder); File.WriteAllLines(Back, new[] { Main.ActivePlayerFileData.Path, Main.ActiveWorldFileData.Path }); WorldGen.SaveAndQuit();
        }

        static void Swap()
        {
            var done = new List<New>(); string old = Path.Combine(Folder, "before"); Directory.CreateDirectory(old); if (!File.Exists(Back)) File.WriteAllText(Back, "");
            foreach (var n in ready)
                try
                {
                    string at = Path.Combine(Main.SavePath, "Mods", n.Name + ".tmod"); if (Sum(File.ReadAllBytes(n.File)) != n.Sum || !File.Exists(at)) continue;
                    File.Copy(at, Path.Combine(old, n.Name + ".tmod"), true); if (ModLoader.TryGetMod(n.Name, out var m)) m.Close();
                    File.Copy(n.File, at, true); File.Delete(n.File); done.Add(n);
                }
                catch (Exception e) { Works.Trouble = $"Couldn't put {n.Name} {n.Version} in: {e.Message}"; ModLoader.GetMod("QuickStart").Logger.Error(e); }
            ready.Clear(); swapped = true; ModLoader.GetMod("QuickStart").Logger.Info($"updated {string.Join(", ", done.Select(n => n.Name + " " + n.Version))}, loading the mods again");
            // Also when one failed: its file was let go of.
            typeof(ModLoader).GetMethod("Reload", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes).Invoke(null, null);
        }

        /// <summary>First thing after the mods are loaded: was that an update, and where to go back to? True if so.</summary>
        public static bool Returned()
        {
            try
            {
                if (!File.Exists(Back)) return false; var l = File.ReadAllLines(Back); bool old = DateTime.Now - File.GetLastWriteTime(Back) > TimeSpan.FromMinutes(5); File.Delete(Back); if (old) return false;
                Works.Refresh(); if (l.Length < 2) return true; var p = Main.PlayerList.FirstOrDefault(q => q.Path == l[0]); var w = Main.WorldList.FirstOrDefault(q => q.Path == l[1]); if (p != null && w != null) Works.Play(p, w); return true;
            }
            catch { return false; }
        }
    }
}
