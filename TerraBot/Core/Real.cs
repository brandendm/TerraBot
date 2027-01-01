using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// Real whole games that run on GitHub all day, for everybody to follow: where each is, what it does, and a film of every death and of every place where it got stuck.
    /// On GitHub (Dir is set there) it writes them, a workflow puts them on the branches real-live-N; in the game it fetches them.
    /// </summary>
    public class Real : ModSystem
    {
        public static readonly (string Name, int Npc, int Item)[] Stops = { ("Starter gear", 0, ItemID.CopperShortsword), ("Village", 0, ItemID.WoodenDoor), ("Caves", 0, ItemID.LifeCrystal), ("Dynamite", 0, ItemID.Dynamite), ("Hell bridge", 0, ItemID.StoneBlock), ("Guide doll", 0, ItemID.GuideVoodooDoll), ("Wall of Flesh", NPCID.WallofFlesh, 0), ("Molten Pick", 0, ItemID.MoltenPickaxe), ("Altars", 0, ItemID.Pwnhammer), ("Destroyer", NPCID.TheDestroyer, 0), ("The Twins", NPCID.Retinazer, 0), ("Skel. Prime", NPCID.SkeletronPrime, 0), ("Plantera", NPCID.Plantera, 0), ("Golem", NPCID.GolemHead, 0), ("Moon Lord", NPCID.MoonLordHead, 0) };
        /// <summary>How many of the stops are behind it.</summary>
        static int Done(BotPlayer b) { var p = b.Player; if (NPC.downedMoonlord) return 15; if (NPC.downedGolemBoss) return 14; if (NPC.downedPlantBoss) return 13; if (NPC.downedMechBoss3) return 12; if (NPC.downedMechBoss2) return 11; if (NPC.downedMechBoss1) return 10; if (WorldGen.altarCount > 0) return 9; if (Main.hardMode) return Pack.Count(p, i => i.type == ItemID.MoltenPickaxe) > 0 ? 8 : 7; return Math.Clamp(Goals.Now(b).Step - 1, 0, 6); }

        // ---- on GitHub ----
        public static string Dir = null; static string name = ""; static int ticks, clips, far; static readonly List<string> events = new(); static DateTime wrote;
        static string Clean(string s) => new string((s ?? "").Select(c => c is '|' or '\n' or '\r' ? ' ' : c).ToArray());
        public static void Tick(BotPlayer b, string game, int t) { if (Dir == null) return; if (name != game) { name = game; events.Clear(); clips = 0; far = 0; } ticks = t; int d = Done(b); if (d > far) { far = d; Event(b, "got", $"{Stops[Math.Min(d, 15) - 1].Name} done", d >= 7); } if (t % 300 == 0 && (DateTime.UtcNow - wrote).TotalSeconds > 20) Write(b, "playing"); }
        public static void Event(BotPlayer b, string kind, string say, bool film = true)
        {
            if (Dir == null || name == "") return; string f = ""; if (film) { f = $"{name} {clips++}.film"; if (!Clip.Save(Path.Combine(Dir, f), $"{say}, minute {ticks / 3600}", b.Player, kind == "got", 45)) f = ""; } events.Add($"{ticks / 3600}|{kind}|{Clean(say)}|{f}"); if (events.Count > 60) events.RemoveAt(0);
            // The newest two dozen films are kept.
            int old = clips - 25; if (old >= 0) { string gone = $"{name} {old}.film"; try { File.Delete(Path.Combine(Dir, gone)); } catch (IOException) { } for (int i = 0; i < events.Count; i++) events[i] = events[i].Replace("|" + gone, "|"); } Write(b, "playing");
        }
        public static void Stuck(byte[] lvl) { if (Dir == null || name == "" || events.Count == 0) return; try { string f = $"{name} {clips}.lvl"; File.WriteAllBytes(Path.Combine(Dir, f), lvl); events[^1] += "|" + f; } catch (IOException) { } }
        public static void Write(BotPlayer b, string state)
        {
            wrote = DateTime.UtcNow; var p = b.Player; try { Directory.CreateDirectory(Dir); string f = Path.Combine(Dir, name + ".game"); if (state == "playing") Clip.Save(Path.Combine(Dir, name + " now.film"), $"Just now, minute {ticks / 3600}", p, true, 40); File.WriteAllText(f + ".new", $"GAME|{name}|{Main.ActiveWorldFileData?.Seed}|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}|{state}|{ticks / 3600}|{far}|{b.Runner.Deaths}|{p.statLife}|{p.statLifeMax2}|{p.statDefense}|{Clean(b.Doing)}|{Clean(Goals.Now(b).Title)}\n{string.Join("\n", events)}\n"); File.Move(f + ".new", f, true); } catch (IOException) { }
        }

        // ---- in the game ----
        public sealed class Event_ { public int Minute; public string Kind = "", Say = "", Film = "", Spot = ""; }
        public sealed class Game { public string Name = "", State = "", Doing = "", Goal = ""; public int Seed, Minute, Done, Deaths, Life, Most, Defense, Machine; public long When; public List<Event_> Events = new(); public int Age => (int)((DateTimeOffset.UtcNow.ToUnixTimeSeconds() - When) / 60); public bool Live => State == "playing" && Age < 15; }
        public static List<Game> Games = new(); public static string State = ""; static Task asking; static DateTime asked; static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(40) }; public const int Machines = 3; static string Root(int m) => $"https://raw.githubusercontent.com/brandendm/TerraBot/real-live-{m}/";
        public static List<Game> Read(string text, int machine)
        {
            var l = new List<Game>(); foreach (string row in text.Split('\n')) { var c = row.Trim().Split('|'); int I(int k) => k < c.Length && int.TryParse(c[k], out int v) ? v : 0; if (c[0] == "GAME" && c.Length >= 13) l.Add(new Game { Name = c[1], Seed = I(2), When = long.TryParse(c[3], out long w) ? w : 0, State = c[4], Minute = I(5), Done = Math.Clamp(I(6), 0, 15), Deaths = I(7), Life = I(8), Most = I(9), Defense = I(10), Doing = c[11], Goal = c[12], Machine = machine }); else if (l.Count > 0 && c.Length >= 4) l[^1].Events.Add(new Event_ { Minute = I(0), Kind = c[1], Say = c[2], Film = c[3], Spot = c.Length > 4 ? c[4] : "" }); } return l;
        }
        public static void Fetch(bool now = false)
        {
            if (Main.dedServ || asking is { IsCompleted: false } || DateTime.UtcNow - asked < TimeSpan.FromSeconds(now ? 15 : 90)) return; asked = DateTime.UtcNow; if (Games.Count == 0) State = "looking...";
            asking = Task.Run(async () => { var all = new List<Game>(); for (int m = 1; m <= Machines; m++) try { all.AddRange(Read(await web.GetStringAsync(Root(m) + "games.txt?" + DateTime.UtcNow.Ticks), m)); } catch (Exception) { } if (all.Count > 0) { Games = all.OrderByDescending(g => g.Live).ThenByDescending(g => g.Done).ThenByDescending(g => g.Minute).ToList(); State = ""; } else State = "No games from GitHub yet, or no connection."; });
        }
        static bool Fine(string f) => f != "" && f.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '.' or '_') && !f.Contains("..");
        /// <summary>Fetches one of their files, then does something with it, on the game's own thread.</summary>
        public static void Get(Game g, string f, Action<string> then)
        {
            if (!Fine(f)) return; State = "fetching..."; Task.Run(async () => { try { string to = Path.Combine(Film.Folder, "real", f); Directory.CreateDirectory(Path.GetDirectoryName(to)); var b = await web.GetByteArrayAsync(Root(g.Machine) + Uri.EscapeDataString(f) + "?" + DateTime.UtcNow.Ticks); if (b.Length > 20_000_000) return; await File.WriteAllBytesAsync(to, b); State = ""; foreach (var o in new DirectoryInfo(Path.GetDirectoryName(to)).GetFiles().OrderByDescending(x => x.LastWriteTime).Skip(40)) o.Delete(); Main.QueueMainThreadAction(() => then(to)); } catch (Exception) { State = "That one can't be had any more."; } });
        }
        /// <summary>A word about what it did there, as a page of the repository that the person sends.</summary>
/// <summary>What the last lesson said about itself.</summary>
        public static string Told = ""; public static uint ToldAt;
        /// <summary>A lesson is one line in the clipboard, to paste into the chat with Claude. GitHub forms were too much to ask.</summary>
        public static void Teach(Game g, Event_ e, int word, int second) { string t = $"Lesson: {Habits.Words[word].Say}. Game {g.Name}, minute {e.Minute}, second {second} of \"{e.Film}\" (real-live-{g.Machine}): {e.Say}"; try { ReLogic.OS.Platform.Get<ReLogic.OS.IClipboard>().Value = t; Told = "Copied. Paste it to Claude in your chat (Ctrl+V)."; } catch (Exception) { Told = "Could not copy. Tell Claude: " + t; } ToldAt = Main.GameUpdateCount; }
    }
}
