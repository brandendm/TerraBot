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
    /// <summary>
    /// Every fight and race of the bots as a film: who stood where, what flew where, life and weapons, twenty pictures a second, and the ground it happened on. It can be watched again in any world, back and forth.
    /// The last twenty are kept, and the records for as long as nobody beats them. Only the bots are filmed, never the person's own turns. The films stay on this computer; those on GitHub come from test games.
    /// </summary>
    public class Film : ModSystem
    {
        public const int Every = 3; internal const string Sign = "film 2", Before = "film 1";
        public struct Body { public float X, Y; public short Life, Most, Held, Aim; public sbyte Dir; public byte Pose; public bool Dead => Life <= 0; }
        public struct Thing { public short Type, Id; public float X, Y, Turn; public int Life, Most; public byte Look; }
        public sealed class Shot { public Body[] Bots; public Thing[] Foes, Flying; }
        public sealed class Actor { public string Name = "", Arm = ""; public Color Tint; public int[] Worn = new int[8]; public long Damage; public int Chased; }
        /// <summary>A whole one, read from the disk.</summary>
        public sealed class Reel { public string Title = "", When = "", Version = ""; public bool Won; public int Ticks, Hurt, X, Y, W, H, Low; public byte[] Ground; public Scene Look; public Actor[] Cast; public Shot[] Shots; public List<(int Shot, int Kind, int Who)> Marks = new(); }
        /// <summary>The ground as it really looked: blocks, walls, liquids, the time of day. Frames are -1 where the game works them out itself.</summary>
        public sealed class Scene
        {
            public ushort[] Type, Wall; public short[] FX, FY; public byte[] Form, Wet; public bool Day; public int Time, Surface, Rock;
            public static Scene Take(Rectangle a)
            {
                int n = a.Width * a.Height, k = 0; var s = new Scene { Type = new ushort[n], Wall = new ushort[n], FX = new short[n], FY = new short[n], Form = new byte[n], Wet = new byte[n], Day = Main.dayTime, Time = (int)Main.time, Surface = (int)Main.worldSurface - a.Y, Rock = (int)Main.rockLayer - a.Y };
                for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++, k++)
                {
                    Tile t = Main.tile[a.X + x, a.Y + y]; s.Wall[k] = t.WallType; if (t.LiquidAmount > 0) s.Wet[k] = (byte)(t.LiquidType << 6 | Math.Max(1, t.LiquidAmount >> 2)); s.FX[k] = s.FY[k] = -1; if (!t.HasTile || t.IsActuated) continue;
                    s.Type[k] = (ushort)(t.TileType + 1); s.Form[k] = (byte)(t.IsHalfBlock ? 1 : t.Slope == SlopeType.Solid ? 0 : 1 + (int)t.Slope); if (!Main.dedServ || Main.tileFrameImportant[t.TileType]) { s.FX[k] = t.TileFrameX; s.FY[k] = t.TileFrameY; }
                }
                return s;
            }
            static void Put<T>(BinaryWriter w, T[] a) where T : unmanaged => w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes<T>(a)); static T[] Get<T>(BinaryReader r, int n) where T : unmanaged { var a = new T[n]; var b = r.ReadBytes(n * System.Runtime.CompilerServices.Unsafe.SizeOf<T>()); if (b.Length != n * System.Runtime.CompilerServices.Unsafe.SizeOf<T>()) throw new IOException("cut short"); Span<T> into = a; b.AsSpan().CopyTo(System.Runtime.InteropServices.MemoryMarshal.AsBytes(into)); return a; }
            public void Write(BinaryWriter w) { w.Write(Day); w.Write(Time); w.Write(Surface); w.Write(Rock); Put(w, Type); Put(w, FX); Put(w, FY); Put(w, Form); Put(w, Wall); Put(w, Wet); }
            public static Scene Read(BinaryReader r, int n) => new() { Day = r.ReadBoolean(), Time = r.ReadInt32(), Surface = r.ReadInt32(), Rock = r.ReadInt32(), Type = Get<ushort>(r, n), FX = Get<short>(r, n), FY = Get<short>(r, n), Form = Get<byte>(r, n), Wall = Get<ushort>(r, n), Wet = Get<byte>(r, n) };
        }
        public sealed class Card { public string File = "", Title = "", Tag = "", When = ""; public bool Won; public int Ticks, Hurt, Bots, Low; }

        public static string Folder => Path.Combine(Main.SavePath, "TerraBot films"); static MemoryStream reel; static BinaryWriter pen; static int frames, clock, hurt, low; static int[] slots, life; static Duel.Phase before; static byte[] ground; static Scene scene; static Rectangle place; static Actor[] cast; static string title = "";
        public static string Last { get; private set; } = ""; public static string News = ""; public static bool Off;
        /// <summary>Parts of a pixel: two, or fewer where the place is too wide for that.</summary>
        internal static float Fine(int w, int h) => Math.Max(w, h) < 900 ? 2f : Math.Max(w, h) < 1900 ? 1f : .2f;

        internal static byte[] Land(Rectangle a) { var t = new byte[a.Width * a.Height]; for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) t[y * a.Width + x] = a.X + x < 1 || a.Y + y < 1 || a.X + x >= Main.maxTilesX - 1 || a.Y + y >= Main.maxTilesY - 1 ? (byte)0 : Mover.Kind(a.X + x, a.Y + y); return t; }
        static void Start()
        {
            slots = Duel.Race.Count > 1 ? Duel.Race.Select(r => r.Slot).ToArray() : new[] { Buddy.Slot }; life = slots.Select(s => Main.player[s].statLife).ToArray(); place = Rectangle.Intersect(Duel.Space, new Rectangle(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2)); ground = Land(place); scene = Scene.Take(place); reel = new MemoryStream(); pen = new BinaryWriter(reel); frames = clock = hurt = 0; low = 100;
            cast = slots.Select((s, i) => { var p = Main.player[s]; var a = new Actor { Name = slots.Length > 1 ? $"Bot {i + 1}" : "TerraBot", Tint = p.shirtColor, Arm = Duel.Race.Count > 1 ? Duel.Race[i].Arm : p.HeldItem.Name }; for (int k = 0; k < 8; k++) a.Worn[k] = p.armor[k].type; return a; }).ToArray(); title = Duel.Mine ? Own.Title : Duel.Netted ? "The Twins" : Duel.Moving ? "Five flags: " + Moves.Gears[Moves.Gear].Name : Duel.What.Name;
        }
        static void Take()
        {
            if (frames > 12000) return; frames++; short S(float v) => (short)Math.Clamp(v, -32000f, 32000f); float z = Fine(place.Width, place.Height); float ox = place.X * 16f, oy = place.Y * 16f;
            foreach (int s in slots) { var p = Main.player[s]; pen.Write(S((p.position.X - ox) * z)); pen.Write(S((p.position.Y - oy) * z)); pen.Write((short)(p.dead ? 0 : p.statLife)); pen.Write((short)p.statLifeMax2); pen.Write((short)(p.itemAnimation > 0 ? p.HeldItem.type : -p.HeldItem.type)); pen.Write(S(p.itemRotation * 1000f)); pen.Write((sbyte)p.direction); pen.Write((byte)(p.velocity.Y != 0f ? 1 : Math.Abs(p.velocity.X) < .5f ? 0 : 2 + (int)(Math.Abs(p.position.X) / 14f) % 7)); }
            var foes = Main.npc.Where(q => q.active && !q.townNPC && (q.boss || !q.friendly && q.damage > 0)).Take(40).ToArray(); pen.Write((byte)foes.Length); foreach (var q in foes) { pen.Write((short)q.type); pen.Write((short)q.whoAmI); pen.Write(S((q.Center.X - ox) * z)); pen.Write(S((q.Center.Y - oy) * z)); pen.Write(S(MathHelper.WrapAngle(q.rotation) * 1000f)); pen.Write(q.life); pen.Write(q.lifeMax); pen.Write((byte)(q.type is NPCID.Retinazer or NPCID.Spazmatism ? q.ai[0] >= 3f ? 4 : 0 : 0)); }
            var fly = Main.projectile.Where(q => q.active && q.type != 0 && q.alpha < 250).OrderBy(q => q.hostile ? 0 : q.minion ? 1 : 2).Take(90).ToArray(); pen.Write((byte)fly.Length); foreach (var q in fly) { pen.Write((short)q.type); pen.Write((short)q.whoAmI); pen.Write(S((q.Center.X - ox) * z)); pen.Write(S((q.Center.Y - oy) * z)); pen.Write(S(MathHelper.WrapAngle(q.rotation) * 1000f)); }
        }
        public override void PostUpdateEverything()
        {
            var now = Duel.Now; if (now == Duel.Phase.BotPlays && !Off)
            {
                if (before != now || pen == null) Start(); for (int i = 0; i < slots.Length; i++) { var p = Main.player[slots[i]]; if (p.statLife < life[i]) hurt += life[i] - p.statLife; life[i] = p.statLife; if (!p.dead) low = Math.Min(low, 100 * p.statLife / Math.Max(1, p.statLifeMax2)); } if (clock++ % Every == 0) Take();
            }
            else if (before == Duel.Phase.BotPlays) { if (now == Duel.Phase.Between && pen != null && clock > 240) Done(); pen = null; reel = null; }
            before = now;
        }
        static void Done()
        {
            var score = Duel.Bots; Last = ""; for (int i = 0; i < cast.Length; i++) if (Duel.Race.Count > i && Duel.Race.Count > 1) { cast[i].Damage = Duel.Race[i].Damage; cast[i].Chased = Duel.Race[i].Chased; } string key = $"{Duel.What.Key} {(Duel.Mine ? Clean(Own.Title) + " " : Duel.Moving ? Clean(Moves.Gears[Moves.Gear].Name) + " " : "")}x{cast.Length}";
            byte[] film; try
            {
                using var all = new MemoryStream(); using (var w = new BinaryWriter(all, System.Text.Encoding.UTF8, true))
                {
                    w.Write(Sign); w.Write(title); w.Write(DateTime.Now.ToString("yyyy-MM-dd HH:mm")); w.Write(ModContent.GetInstance<TerraBot>().Version.ToString()); w.Write(score.Won); foreach (int v in new[] { score.Ticks, hurt, place.X, place.Y, place.Width, place.Height, low, cast.Length, frames }) w.Write(v);
                    foreach (var a in cast) { w.Write(a.Name); w.Write(a.Arm); w.Write(a.Tint.PackedValue); foreach (int k in a.Worn) w.Write(k); w.Write(a.Damage); w.Write(a.Chased); } w.Write(ground); scene.Write(w); pen.Flush(); w.Write((int)reel.Length); w.Write(reel.GetBuffer(), 0, (int)reel.Length);
                }
                film = all.ToArray();
            }
            catch (Exception e) { ModContent.GetInstance<TerraBot>().Logger.Warn("a fight could not be filmed", e); return; }
            // Records: the fastest win, the one with the least damage, and the closest call.
            var files = new List<string>(); string now = Path.Combine(Folder, $"last {DateTime.Now:yyyy-MM-dd HH-mm-ss} {key}.film"); files.Add(now); Last = now; News = "";
            if (score.Won) foreach (var (name, mark, better) in new (string, int, Func<Card, bool>)[] { ("fastest", score.Ticks, c => score.Ticks < c.Ticks), ("unhurt", hurt, c => hurt < c.Hurt), ("closest", low, c => low < c.Low) }) { if (name == "closest" && low > 25) continue; string f = Path.Combine(Folder, $"record {name} {key}.film"); if (Read(f) is { } c && !better(c)) continue; files.Add(f); News += (News == "" ? "NEW RECORD: " : ", ") + (name == "fastest" ? "fastest win" : name == "unhurt" ? "least damage taken" : "closest call"); }
            if (News != "") BotLog.Write($"film of {title} x{cast.Length}: {News}", true);
            void Put() { try { Directory.CreateDirectory(Folder); byte[] z; using (var m = new MemoryStream()) { using (var g = new GZipStream(m, CompressionLevel.Optimal, true)) g.Write(film); z = m.ToArray(); } foreach (string f in files) File.WriteAllBytes(f, z); foreach (var old in new DirectoryInfo(Folder).GetFiles("last *.film").OrderByDescending(f => f.Name).Skip(20)) old.Delete(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
            if (Main.dedServ) Put(); else Task.Run(Put);
        }
        static string Clean(string s) { foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-'); return s.Length > 40 ? s[..40] : s; }
        /// <summary>This one stays, whatever comes.</summary>
        public static bool Keep(string file) { try { if (file == "" || !File.Exists(file)) return false; string name = Path.GetFileName(file); if (!name.StartsWith("last ")) return false; File.Copy(file, Path.Combine(Folder, "kept " + name[5..]), true); return true; } catch (IOException) { return false; } }
        public static void Delete(string file) { try { File.Delete(file); } catch (IOException) { } }

        /// <summary>Only what stands on the cover.</summary>
        public static Card Read(string file)
        {
            try { if (!File.Exists(file)) return null; using var r = new BinaryReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress)); if (r.ReadString() is not (Sign or Before)) return null; var c = new Card { File = file, Title = r.ReadString(), When = r.ReadString() }; r.ReadString(); c.Won = r.ReadBoolean(); c.Ticks = r.ReadInt32(); c.Hurt = r.ReadInt32(); for (int i = 0; i < 4; i++) r.ReadInt32(); c.Low = r.ReadInt32(); c.Bots = r.ReadInt32(); string n = Path.GetFileName(file); c.Tag = n.StartsWith("record fastest") ? "Fastest win" : n.StartsWith("record unhurt") ? "Least damage" : n.StartsWith("record closest") ? "Closest call" : n.StartsWith("kept") ? "Kept" : n.StartsWith("last") ? "" : "GitHub"; return c; }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { return null; }
        }
        public static Reel Load(string file)
        {
            try
            {
                using var zip = new GZipStream(File.OpenRead(file), CompressionMode.Decompress); using var m = new MemoryStream(); zip.CopyTo(m); if (m.Length > 200_000_000) return null; m.Position = 0; using var r = new BinaryReader(m); string sign = r.ReadString(); if (sign is not (Sign or Before)) return null; var f = new Reel { Title = r.ReadString(), When = r.ReadString(), Version = r.ReadString(), Won = r.ReadBoolean(), Ticks = r.ReadInt32(), Hurt = r.ReadInt32(), X = r.ReadInt32(), Y = r.ReadInt32(), W = r.ReadInt32(), H = r.ReadInt32(), Low = r.ReadInt32() };
                int n = r.ReadInt32(), many = r.ReadInt32(); if (n is < 1 or > 16 || many is < 1 or > 20000 || f.W is < 1 or > 9000 || f.H is < 1 or > 2500) return null; float z = Fine(f.W, f.H); f.Cast = new Actor[n]; for (int i = 0; i < n; i++) { var a = f.Cast[i] = new Actor { Name = r.ReadString(), Arm = r.ReadString(), Tint = new Color { PackedValue = r.ReadUInt32() } }; for (int k = 0; k < 8; k++) a.Worn[k] = r.ReadInt32(); a.Damage = r.ReadInt64(); a.Chased = r.ReadInt32(); }
                f.Ground = r.ReadBytes(f.W * f.H); if (sign == Sign) f.Look = Scene.Read(r, f.W * f.H); r.ReadInt32(); f.Shots = new Shot[many]; for (int q = 0; q < many; q++)
                {
                    var s = f.Shots[q] = new Shot { Bots = new Body[n] }; for (int i = 0; i < n; i++) s.Bots[i] = new Body { X = r.ReadInt16() / z, Y = r.ReadInt16() / z, Life = r.ReadInt16(), Most = r.ReadInt16(), Held = r.ReadInt16(), Aim = r.ReadInt16(), Dir = r.ReadSByte(), Pose = r.ReadByte() };
                    s.Foes = new Thing[r.ReadByte()]; for (int i = 0; i < s.Foes.Length; i++) s.Foes[i] = new Thing { Type = r.ReadInt16(), Id = r.ReadInt16(), X = r.ReadInt16() / z, Y = r.ReadInt16() / z, Turn = r.ReadInt16() / 1000f, Life = r.ReadInt32(), Most = r.ReadInt32(), Look = r.ReadByte() };
                    s.Flying = new Thing[r.ReadByte()]; for (int i = 0; i < s.Flying.Length; i++) s.Flying[i] = new Thing { Type = r.ReadInt16(), Id = r.ReadInt16(), X = r.ReadInt16() / z, Y = r.ReadInt16() / z, Turn = r.ReadInt16() / 1000f };
                    if (q == 0) continue; var w = f.Shots[q - 1]; for (int i = 0; i < n; i++) { if (w.Bots[i].Life > 0 && s.Bots[i].Life <= 0) f.Marks.Add((q, 2, i)); else if (w.Bots[i].Life - s.Bots[i].Life >= 15) f.Marks.Add((q, 0, i)); } foreach (var e in s.Foes) foreach (var o in w.Foes) if (o.Id == e.Id && o.Type == e.Type && o.Look < e.Look) f.Marks.Add((q, 1, e.Type));
                }
                return f;
            }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or OverflowException) { return null; }
        }
        public override void OnWorldUnload() { pen = null; reel = null; before = Duel.Phase.Off; }
    }
}
