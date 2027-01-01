using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>The last minute of the real run, always at hand: what it did, what was round it. Cut out as a film when something happens (Film.cs shows it).</summary>
    public static class Clip
    {
        struct One { public float X, Y; public short Life, Most, Held, Aim; public sbyte Dir; public byte Pose; public Film.Thing[] Foes, Flying; }
        const int Room = 1500; static readonly One[] ring = new One[Room]; static int at, have, wait; static int who = -1;
        public static void Clear() { at = have = 0; who = -1; }
        /// <summary>Every third tick, a few hundred numbers: nothing one could measure.</summary>
        public static void Sample(Player p)
        {
            if (++wait % Film.Every != 0) return; if (who != p.whoAmI) { Clear(); who = p.whoAmI; } short S(float v) => (short)Math.Clamp(v, -32000f, 32000f);
            ref One o = ref ring[at]; o.X = p.position.X; o.Y = p.position.Y; o.Life = (short)(p.dead ? 0 : p.statLife); o.Most = (short)p.statLifeMax2; o.Held = (short)(p.itemAnimation > 0 ? p.HeldItem.type : -p.HeldItem.type); o.Aim = S(p.itemRotation * 1000f); o.Dir = (sbyte)p.direction; o.Pose = (byte)(p.velocity.Y != 0f ? 1 : Math.Abs(p.velocity.X) < .5f ? 0 : 2 + (int)(Math.Abs(p.position.X) / 14f) % 7);
            var l = new List<Film.Thing>(); foreach (NPC q in Main.ActiveNPCs) if (l.Count < 20 && (q.boss || !q.friendly && q.damage > 0) && Vector2.DistanceSquared(q.Center, p.Center) < 1200f * 1200f) l.Add(new Film.Thing { Type = (short)q.type, Id = (short)q.whoAmI, X = q.Center.X, Y = q.Center.Y, Turn = MathHelper.WrapAngle(q.rotation), Life = q.life, Most = q.lifeMax }); o.Foes = l.Count == 0 ? Array.Empty<Film.Thing>() : l.ToArray();
            l.Clear(); foreach (Projectile q in Main.ActiveProjectiles) if (l.Count < 40 && q.alpha < 250 && Vector2.DistanceSquared(q.Center, p.Center) < 1200f * 1200f) l.Add(new Film.Thing { Type = (short)q.type, Id = (short)q.whoAmI, X = q.Center.X, Y = q.Center.Y, Turn = MathHelper.WrapAngle(q.rotation) }); o.Flying = l.Count == 0 ? Array.Empty<Film.Thing>() : l.ToArray();
            at = (at + 1) % Room; have = Math.Min(have + 1, Room);
        }
        /// <summary>Cuts out as much of the last minute as fits into a piece of 300 by 180 tiles. The writing happens beside the game.</summary>
        public static bool Save(string file, string title, Player p, bool won = false, int seconds = 75)
        {
            if (have < 20 || who != p.whoAmI) return false; int n = 0, last = (at - 1 + Room) % Room; float l = 1e9f, r = -1e9f, u = 1e9f, d = -1e9f; for (; n < Math.Min(have, seconds * 20); n++) { ref One o = ref ring[(last - n + Room) % Room]; float a = Math.Min(l, o.X), b = Math.Max(r, o.X), c = Math.Min(u, o.Y), e = Math.Max(d, o.Y); if (b - a > 200 * 16 || e - c > 110 * 16) break; (l, r, u, d) = (a, b, c, e); } if (n < 20) return false;
            int x0 = Math.Max(1, (int)(l / 16) - 50), x1 = Math.Min(Main.maxTilesX - 2, (int)(r / 16) + 51), y0 = Math.Max(1, (int)(u / 16) - 35), y1 = Math.Min(Main.maxTilesY - 2, (int)(d / 16) + 36); var place = new Rectangle(x0, y0, x1 - x0, y1 - y0); var ground = Film.Land(place); var look = Film.Scene.Take(place); var shots = new One[n]; for (int i = 0; i < n; i++) shots[i] = ring[(last - (n - 1 - i) + Room) % Room]; var worn = Enumerable.Range(0, 8).Select(k => p.armor[k].type).ToArray(); uint tint = p.shirtColor.PackedValue; string arm = p.HeldItem.Name, version = ModContent.GetInstance<TerraBot>().Version.ToString();
            void Put()
            {
                try
                {
                    using var m = new MemoryStream(); using (var w = new BinaryWriter(m, System.Text.Encoding.UTF8, true))
                    {
                        w.Write(Film.Sign); w.Write(title); w.Write(DateTime.Now.ToString("yyyy-MM-dd HH:mm")); w.Write(version); w.Write(won); int hurt = 0, low = 100; for (int i = 1; i < n; i++) { if (shots[i].Life < shots[i - 1].Life) hurt += shots[i - 1].Life - shots[i].Life; low = Math.Min(low, 100 * shots[i].Life / Math.Max(1, (int)shots[i].Most)); }
                        foreach (int v in new[] { n * Film.Every, hurt, place.X, place.Y, place.Width, place.Height, low, 1, n }) w.Write(v); w.Write("TerraBot"); w.Write(arm); w.Write(tint); foreach (int k in worn) w.Write(k); w.Write(0L); w.Write(0); w.Write(ground); look.Write(w);
                        using var q = new MemoryStream(); using var pen = new BinaryWriter(q); short S(float v) => (short)Math.Clamp(v, -32000f, 32000f); float ox = place.X * 16f, oy = place.Y * 16f, z = Film.Fine(place.Width, place.Height);
                        foreach (var o in shots) { pen.Write(S((o.X - ox) * z)); pen.Write(S((o.Y - oy) * z)); pen.Write(o.Life); pen.Write(o.Most); pen.Write(o.Held); pen.Write(o.Aim); pen.Write(o.Dir); pen.Write(o.Pose); pen.Write((byte)o.Foes.Length); foreach (var f in o.Foes) { pen.Write(f.Type); pen.Write(f.Id); pen.Write(S((f.X - ox) * z)); pen.Write(S((f.Y - oy) * z)); pen.Write(S(f.Turn * 1000f)); pen.Write(f.Life); pen.Write(f.Most); pen.Write(f.Look); } pen.Write((byte)o.Flying.Length); foreach (var f in o.Flying) { pen.Write(f.Type); pen.Write(f.Id); pen.Write(S((f.X - ox) * z)); pen.Write(S((f.Y - oy) * z)); pen.Write(S(f.Turn * 1000f)); } }
                        pen.Flush(); w.Write((int)q.Length); w.Write(q.GetBuffer(), 0, (int)q.Length);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(file)); using (var f = File.Create(file + ".new")) using (var g = new GZipStream(f, CompressionLevel.Optimal)) g.Write(m.GetBuffer(), 0, (int)m.Length); File.Move(file + ".new", file, true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            if (Main.dedServ) Put(); else Task.Run(Put); return true;
        }
    }

    /// <summary>What the person taught it in the real run. Some of it works at once, in this and every later run on this computer; the rest is a job for whoever works on the bot.</summary>
    public class Habits : ModSystem
    {
        public static readonly (string Say, string Does)[] Words =
        {
            ("Run away from that", "From now on it is more careful with that enemy."), ("Heal first", "From now on it heals earlier."), ("Don't go there", "It keeps away from this place."), ("Stop that, do something else", "It drops what it is doing and looks for something else."),
            ("Fight back", ""), ("Use the hook", ""), ("Go another way", ""), ("Get better gear first", ""), ("Use a potion", ""), ("It wasted time", ""), ("Something else", ""),
        };
        static readonly Dictionary<int, int> fear = new(); public static int Heal { get; private set; } static bool read; public static string Folder => Path.Combine(Main.SavePath, "TerraBot lessons"); static string File_ => Path.Combine(Folder, "habits.txt");
        public static int Fear(int type) { Read(); return fear.GetValueOrDefault(type); }
        static void Read() { if (read || Main.dedServ) return; read = true; try { if (File.Exists(File_)) foreach (string l in File.ReadAllLines(File_)) { var c = l.Split('|'); if (c.Length < 2 || !int.TryParse(c[1], out int v)) continue; if (c[0] == "heal") Heal = Math.Clamp(v, 0, 80); else if (c[0] == "fear" && c.Length > 2 && int.TryParse(c[2], out int n)) fear[v] = Math.Clamp(n, 0, 3); } } catch (IOException) { } }
        static void Write() { try { Directory.CreateDirectory(Folder); File.WriteAllLines(File_, fear.Select(f => $"fear|{f.Key}|{f.Value}|{Lang.GetNPCNameValue(f.Key)}").Append($"heal|{Heal}")); } catch (IOException) { } }
        public static void Forget() { Read(); fear.Clear(); Heal = 0; Write(); } public static string All { get { Read(); var l = fear.Where(f => f.Value > 0).Select(f => $"careful with {Lang.GetNPCNameValue(f.Key)}").ToList(); if (Heal > 0) l.Add($"heals {Heal} earlier"); return string.Join(", ", l); } }

        /// <summary>What is being spoken about: kept the moment the button is pressed.</summary>
        public static bool Asking { get; private set; } static string file = "", state = ""; static int foe; static Spot spot; static BotPlayer bot; public static string Note = ""; static int shown;
        public static void Dumb(BotPlayer bp)
        {
            Read(); var p = bp.Player; bot = bp; spot = Runner.Where(p); foe = 0; float d = 900f; foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0 && Vector2.Distance(n.Center, p.Center) < d) { d = Vector2.Distance(n.Center, p.Center); foe = n.type; } if (foe == 0 && bp.Fighter.Nearest != null) foe = bp.Fighter.Nearest.type;
            file = Path.Combine(Folder, $"{DateTime.Now:yyyy-MM-dd HH-mm-ss}.film"); Clip.Save(file, $"That was dumb: {bp.Doing}", p); var g = Goals.Now(bp); state = $"{bp.Doing}|{g.Title}|{spot.X},{spot.Y} of {Main.maxTilesX}x{Main.maxTilesY}, rock {Main.rockLayer:0}|{p.statLife} of {p.statLifeMax2}, {p.statDefense} defense|{(foe > 0 ? Lang.GetNPCNameValue(foe) + $" at {d:0}" : "nobody near")}|{(p.wet ? "in water, breath " + p.breath : "")}|{string.Join(", ", p.inventory.Take(50).Where(i => !i.IsAir).Select(i => i.Name + (i.stack > 1 ? " x" + i.stack : "")))}"; Asking = true;
        }
        public static void Say(int k)
        {
            Asking = false; var (say, does) = Words[k]; try { Directory.CreateDirectory(Folder); File.WriteAllText(Path.ChangeExtension(file, ".txt"), $"OPEN|{say}|{state}\n{string.Join("\n", BotLog.Tail(150))}\n"); } catch (IOException e) { Note = e.Message; return; }
            switch (k) { case 0: if (foe > 0) { fear[foe] = Math.Min(3, Fear(foe) + 1); Write(); does = $"From now on it is more careful with {Lang.GetNPCNameValue(foe)}."; } else does = ""; break; case 1: Heal = Math.Min(80, Heal + 20); Write(); break; case 2: for (int i = 0; i < 4; i++) Deathbed.Add(spot); bot?.Legs.Forget(); break; case 3: bot?.Drop(); break; } Note = does != "" ? does + " The film is kept too." : "Kept with its film. That one needs a change in the bot: tell Claude there are lessons."; shown = 0; BotLog.Write($"the person says: {say}. {Note}");
        }
        public static void Cancel() => Asking = false;
        public override void PostUpdateEverything() { if (Note != "" && ++shown > 60 * 9) Note = ""; } public override void OnWorldUnload() { Asking = false; Note = ""; Clip.Clear(); }
    }
}
