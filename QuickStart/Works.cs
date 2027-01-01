using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Terraria;
using Terraria.GameContent.UI.States;
using Terraria.ID;
using Terraria.IO;

namespace QuickStart
{
    /// <summary>What the buttons do. Everything goes through the game's own code: making, saving and deleting, deleted files land in the recycle bin as usual.</summary>
    static class Works
    {
        /// <summary>Everything made here is called this and a number. Only those are ever deleted without being picked by hand.</summary>
        public const string Mark = "Quick ";
        public static int Size = 1, Evil = -1, Copies = 1;
        public static string Doing = "", Trouble = "";
        public static bool Busy => jobs.Count > 0 || now != null;

        static readonly Queue<Func<Task>> jobs = new(); static Task now;
        static readonly BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;

        public static bool Ours(string name) => name.StartsWith(Mark) && int.TryParse(name[Mark.Length..], out _);
        static void Then(Action a) => jobs.Enqueue(() => { a(); return Task.CompletedTask; });

        /// <summary>One step at a time, from the menu's own thread.</summary>
        public static void Tick()
        {
            try
            {
                if (now != null) { if (!now.IsCompleted || WorldGen.generatingWorld) return; if (now.IsFaulted) throw now.Exception; now = null; }
                if (jobs.Count > 0) { now = jobs.Dequeue()(); if (now.IsCompleted && !WorldGen.generatingWorld) now = null; if (!Busy) Doing = ""; }
            }
            catch (Exception e) { Fail(e); }
        }
        static void Fail(Exception e) { jobs.Clear(); now = null; Doing = ""; Trouble = "That didn't work: " + (e.GetBaseException().Message); Terraria.ModLoader.ModLoader.GetMod("QuickStart").Logger.Error(e); Main.menuMode = MenuID.Title; }

        public static void Refresh() { Main.LoadPlayers(); Main.LoadWorlds(); }

        static string Free(IEnumerable<string> taken) { var t = taken.ToHashSet(); for (int i = 1; ; i++) if (!t.Contains(Mark + i)) return Mark + i; }

        public static PlayerFileData MakePlayer(string name = null)
        {
            Main.LoadPlayers(); var p = new Player { name = name ?? Free(Main.PlayerList.Select(q => q.Name)), difficulty = PlayerDifficultyID.SoftCore };
            // The same starting bag as from the game's own screen.
            var screen = new UICharacterCreation(p); typeof(UICharacterCreation).GetMethod("SetupPlayerStatsAndInventoryBasedOnDifficulty", Hidden).Invoke(screen, null);
            PlayerFileData.CreateAndSave(p); Main.LoadPlayers(); return Main.PlayerList.First(q => q.Name == p.name);
        }

        static Task MakeWorld(string name, int wide, int high, int mode, int evil, string seed)
        {
            Main.LoadWorlds(); name ??= Free(Main.WorldList.Select(w => w.Name)); Doing = $"Making world {name}";
            Main.maxTilesX = wide; Main.maxTilesY = high; WorldGen.setWorldSize(); Main.GameMode = mode; WorldGen.WorldGenParam_Evil = evil; UIWorldCreation.ProcessSpecialWorldSeeds("");
            Main.ActiveWorldFileData = WorldFile.CreateMetadata(Main.worldName = name, false, mode);
            if (seed == null) Main.ActiveWorldFileData.SetSeedToRandom(); else Main.ActiveWorldFileData.SetSeed(seed);
            // When the world is done the game goes to its list of worlds, and that asks the chosen character. Right after the mods were loaded again there is none, and the whole game crashed (1 January).
            if (Main.ActivePlayerFileData?.Player == null) Main.ActivePlayerFileData = Main.PlayerList.FirstOrDefault(q => q.Player != null) ?? new PlayerFileData { Player = new Player() };
            Main.menuMode = 10; return WorldGen.CreateNewWorld();
        }

        static void Load(PlayerFileData p, string worldPath)
        {
            Main.LoadWorlds(); var w = Main.WorldList.FirstOrDefault(q => q.Path == worldPath) ?? throw new Exception("the world is gone"); Doing = "Loading " + w.Name;
            Main.menuMultiplayer = Main.menuServer = false; Main.myPlayer = 0; Main.ServerSideCharacter = false; p.SetAsActive(); Main.player[Main.myPlayer].position = Microsoft.Xna.Framework.Vector2.Zero;
            w.SetAsActive(); Main.menuMode = 10; WorldGen.playWorld();
        }

        static (int, int) Tiles => Size switch { 0 => (4200, 1200), 1 => (6400, 1800), _ => (8400, 2400) };

        public static void Make(bool worlds, bool players)
        {
            Trouble = "";
            if (players) Then(() => { Doing = "Making characters"; for (int i = 0; i < Copies; i++) MakePlayer(); });
            if (worlds) for (int i = 0; i < Copies; i++) jobs.Enqueue(() => MakeWorld(null, Tiles.Item1, Tiles.Item2, 0, Evil, null));
            Then(() => { Refresh(); Main.menuMode = MenuID.Title; });
        }

        /// <summary>A new world and a new character, and straight in.</summary>
        public static void PlayNew()
        {
            Trouble = ""; PlayerFileData p = null;
            Then(() => p = MakePlayer()); jobs.Enqueue(() => MakeWorld(null, Tiles.Item1, Tiles.Item2, 0, Evil, null)); Then(() => Load(p, Main.ActiveWorldFileData.Path));
        }

        public static void Play(PlayerFileData p, WorldFileData w) { Trouble = ""; string path = w.Path; Then(() => Load(p, path)); }

        /// <summary>The world and the character played last.</summary>
        public static void PlayLast()
        {
            Refresh(); var p = Main.PlayerList.Where(q => File.Exists(q.Path)).OrderByDescending(q => File.GetLastWriteTime(q.Path)).FirstOrDefault(); var w = Main.WorldList.Where(q => q.IsValid && File.Exists(q.Path)).OrderByDescending(q => File.GetLastWriteTime(q.Path)).FirstOrDefault();
            if (p == null || w == null) Trouble = "There is no world or no character yet."; else Play(p, w);
        }

        static void Erase(PlayerFileData p) { int i = Main.PlayerList.FindIndex(q => q.Path == p.Path); if (i >= 0) typeof(Main).GetMethod("ErasePlayer", Hidden).Invoke(null, new object[] { i }); }
        static void Erase(WorldFileData w) { int i = Main.WorldList.FindIndex(q => q.Path == w.Path); if (i >= 0) typeof(Main).GetMethod("EraseWorld", Hidden).Invoke(null, new object[] { i }); }

        public static void Delete(List<PlayerFileData> ps, List<WorldFileData> ws) { Trouble = ""; Then(() => { foreach (var p in ps) Erase(p); foreach (var w in ws) Erase(w); Refresh(); }); }

        /// <summary>Same names; a character starts from nothing again, a world is made again from its seed.</summary>
        public static void Reset(List<PlayerFileData> ps, List<WorldFileData> ws, bool play = false)
        {
            Trouble = ""; PlayerFileData last = null;
            foreach (var p in ps) Then(() => { Doing = "Resetting " + p.Name; string n = p.Name; Erase(p); last = MakePlayer(n); });
            foreach (var w in ws)
            {
                string n = w.Name, seed = w.SeedText; int x = w.WorldSizeX, y = w.WorldSizeY, m = w.GameMode, evil = w.HasCrimson ? 1 : 0;
                jobs.Enqueue(() => { Erase(w); return MakeWorld(n, x, y, m, evil, seed); });
            }
            if (play) Then(() => Load(last, Main.ActiveWorldFileData.Path)); else Then(() => { Refresh(); Main.menuMode = MenuID.Title; });
        }

        /// <summary>From inside a world: out, and into a new one, or the same one from the start. What was made here is deleted, anything else is kept.</summary>
        public static void Leave(bool same)
        {
            string pp = Main.ActivePlayerFileData.Path, wp = Main.ActiveWorldFileData.Path; bool ours = Ours(Main.ActivePlayerFileData.Name) && Ours(Main.ActiveWorldFileData.Name);
            if (same && !ours) { Main.NewText("Quick Start: only worlds and characters called \"Quick\" can be reset from here.", 255, 200, 80); return; }
            var done = new TaskCompletionSource(); jobs.Enqueue(() => done.Task);
            Then(() =>
            {
                Refresh(); var p = Main.PlayerList.Where(q => q.Path == pp).ToList(); var w = Main.WorldList.Where(q => q.Path == wp).ToList();
                if (same && p.Count > 0 && w.Count > 0) { Reset(p, w, true); return; }
                if (ours) { foreach (var q in p) Erase(q); foreach (var q in w) Erase(q); }
                PlayNew();
            });
            WorldGen.SaveAndQuit(() => done.SetResult());
        }
    }
}
