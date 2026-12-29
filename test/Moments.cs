using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot
{
    /// <summary>
    /// Test rig only, never part of the mod people play with: remembers the last half minute, and keeps what led to a death.
    /// Such a moment can be put back into any world of the same size and played again.
    /// </summary>
    public class Moment
    {
        public const int HH = 90, H = HH * 2;
        public readonly int HW, W;
        /// <summary>A boss that chases across the map needs a lot more room than a fight in a cave.</summary>
        public Moment(int half = 120) { HW = half; W = HW * 2; type = new ushort[W * H]; wall = new ushort[W * H]; bits = new byte[W * H]; liquid = new byte[W * H]; fx = new short[W * H]; fy = new short[W * H]; }
        public int Tick, X0, Y0, MaxX, MaxY; public string World = "", Cause = "", Doing = "", Goal = "", Bridge = "";
        public double Surface, Rock, Time; public bool Day, Blood, Hard;
        ushort[] type, wall; byte[] bits, liquid; short[] fx, fy;
        byte[] rest = Array.Empty<byte>();
        static readonly BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

        public void Take(Player p, BotPlayer bp, int tick)
        {
            Tick = tick; MaxX = Main.maxTilesX; MaxY = Main.maxTilesY; Surface = Main.worldSurface; Rock = Main.rockLayer; Time = Main.time; Day = Main.dayTime; Blood = Main.bloodMoon; Hard = Main.hardMode;
            World = Main.worldName; Doing = (bp.Doing ?? "") + "|" + (bp.Gear != null ? "Gear" : bp.Job?.GetType().Name ?? "") + (bp.Job is Caver { Strong: true } ? "+" : "");
            X0 = Math.Clamp((int)(p.Center.X / 16) - HW, 5, MaxX - W - 5); Y0 = Math.Clamp((int)(p.Center.Y / 16) - HH, 5, MaxY - H - 5);
            for (int y = 0, i = 0; y < H; y++)
                for (int x = 0; x < W; x++, i++)
                {
                    Tile t = Main.tile[X0 + x, Y0 + y];
                    type[i] = t.TileType; wall[i] = t.WallType; liquid[i] = t.LiquidAmount; fx[i] = t.TileFrameX; fy[i] = t.TileFrameY;
                    bits[i] = (byte)((t.HasTile ? 1 : 0) | (t.IsActuated ? 2 : 0) | (t.IsHalfBlock ? 4 : 0) | (int)t.Slope << 3 | t.LiquidType << 6);
                }
            var legs = bp.Legs; Goal g = legs.Want;
            Spot here = Runner.Where(p); Goal = g switch
            {
                SpotGoal s => $"{s.Target.X} {s.Target.Y}", ColumnGoal c => $"{c.X} -1",
                _ => legs.Steps.Count > 0 ? $"{legs.Steps[^1].To.X} {legs.Steps[^1].To.Y}" : $"{here.X} {here.Y}"
            };
            Bridge = "";
            if (bp.Job is HellRun h && (h.Bridge ?? h.Building) is { Length: > 60 } b)
                Bridge = $"{b.From} {b.To} {b.GetType().GetField("dir", Any).GetValue(b)} {string.Join(",", ((int[])b.GetType().GetField("floors", Any).GetValue(b)).Take(b.Length + 1))}";
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            void Items(Item[] a) { w.Write(a.Length); foreach (Item i in a) { w.Write(i?.type ?? 0); w.Write(i?.stack ?? 0); w.Write((byte)(i?.prefix ?? 0)); w.Write(i?.favorited ?? false); } }
            w.Write(p.position.X); w.Write(p.position.Y); w.Write(p.velocity.X); w.Write(p.velocity.Y); w.Write(p.statLife); w.Write(p.statLifeMax); w.Write(p.ConsumedLifeCrystals); w.Write(p.breath); w.Write(p.potionDelay); w.Write(p.fallStart); w.Write(p.selectedItem); w.Write(p.immuneTime); w.Write(p.direction);
            Items(p.inventory); Items(p.armor);
            for (int i = 0; i < 44; i++) { w.Write(i < p.buffType.Length ? p.buffType[i] : 0); w.Write(i < p.buffTime.Length ? p.buffTime[i] : 0); }
            w.Write(Main.npc.Count(n => n.active));
            foreach (NPC n in Main.npc) if (n.active)
                { w.Write(n.whoAmI); w.Write(n.netID); w.Write(n.position.X); w.Write(n.position.Y); w.Write(n.velocity.X); w.Write(n.velocity.Y); w.Write(n.life); w.Write(n.lifeMax); w.Write(n.damage); w.Write(n.defense); w.Write(n.direction); w.Write(n.realLife); w.Write(n.alpha); w.Write(n.rotation); for (int k = 0; k < 4; k++) { w.Write(n.ai[k]); w.Write(n.localAI[k]); } }
            w.Write(Main.projectile.Count(q => q.active));
            foreach (Projectile q in Main.projectile) if (q.active)
                { w.Write(q.whoAmI); w.Write(q.type); w.Write(q.position.X); w.Write(q.position.Y); w.Write(q.velocity.X); w.Write(q.velocity.Y); w.Write(q.damage); w.Write(q.owner); w.Write(q.timeLeft); w.Write(q.hostile); w.Write(q.friendly); for (int k = 0; k < 3; k++) w.Write(q.ai[k]); }
            w.Flush(); rest = ms.ToArray();
        }

        public void Save(string file)
        {
            using var f = new BinaryWriter(new GZipStream(File.Create(file), CompressionLevel.SmallestSize));
            f.Write(2); f.Write(HW); f.Write(Tick); f.Write(X0); f.Write(Y0); f.Write(MaxX); f.Write(MaxY); f.Write(World); f.Write(Cause); f.Write(Doing); f.Write(Goal); f.Write(Bridge); f.Write(Surface); f.Write(Rock); f.Write(Time); f.Write(Day); f.Write(Blood); f.Write(Hard);
            foreach (var a in new[] { type, wall }) foreach (ushort v in a) f.Write(v);
            f.Write(bits); f.Write(liquid); foreach (short v in fx) f.Write(v); foreach (short v in fy) f.Write(v);
            f.Write(rest.Length); f.Write(rest);
        }

        public static Moment Load(string file)
        {
            using var f = new BinaryReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress)); int version = f.ReadInt32(); var m = new Moment(version > 1 ? f.ReadInt32() : 120);
            m.Tick = f.ReadInt32(); m.X0 = f.ReadInt32(); m.Y0 = f.ReadInt32(); m.MaxX = f.ReadInt32(); m.MaxY = f.ReadInt32(); m.World = f.ReadString(); m.Cause = f.ReadString(); m.Doing = f.ReadString(); m.Goal = f.ReadString(); m.Bridge = f.ReadString(); m.Surface = f.ReadDouble(); m.Rock = f.ReadDouble(); m.Time = f.ReadDouble(); m.Day = f.ReadBoolean(); m.Blood = f.ReadBoolean(); m.Hard = f.ReadBoolean();
            foreach (var a in new[] { m.type, m.wall }) for (int i = 0; i < a.Length; i++) a[i] = f.ReadUInt16();
            m.bits = f.ReadBytes(m.W * H); m.liquid = f.ReadBytes(m.W * H); for (int i = 0; i < m.fx.Length; i++) m.fx[i] = f.ReadInt16(); for (int i = 0; i < m.fy.Length; i++) m.fy[i] = f.ReadInt16();
            m.rest = f.ReadBytes(f.ReadInt32()); return m;
        }

        /// <summary>Close to where it was going already: then on past it, or it would stop and just stand there.</summary>
        public static void OnWards(Player p, BotPlayer bp)
        {
            Spot s = Runner.Where(p);
            if (bp.Mode == BotMode.Running && !(bp.Job == null && bp.Runner.Goal is SpotGoal g && Math.Abs(g.Target.X - s.X) + Math.Abs(g.Target.Y - s.Y) < 12)) return;
            bp.Start(new ColumnGoal(Math.Clamp(s.X + (s.X < Main.maxTilesX / 2 ? 90 : -90), 300, Main.maxTilesX - 300), 2)); bp.Gear = null; bp.Job = null;
        }

        /// <summary>Puts everything back the way it was.</summary>
        public void Put(Player p, BotPlayer bp)
        {
            Main.worldSurface = Surface; Main.rockLayer = Rock; Main.time = Time; Main.dayTime = Day; Main.bloodMoon = Blood; Main.hardMode = Hard; Main.wofNPCIndex = -1;
            for (int y = 0, i = 0; y < H; y++)
                for (int x = 0; x < W; x++, i++)
                {
                    Tile t = Main.tile[X0 + x, Y0 + y]; t.ClearEverything(); byte b = bits[i];
                    t.TileType = type[i]; t.WallType = wall[i]; t.LiquidAmount = liquid[i]; t.LiquidType = b >> 6; t.TileFrameX = fx[i]; t.TileFrameY = fy[i]; t.HasTile = (b & 1) != 0; t.IsActuated = (b & 2) != 0;
                    if ((b & 4) != 0) t.IsHalfBlock = true; else t.Slope = (SlopeType)(b >> 3 & 7);
                }
            foreach (Chest c in Main.chest) if (c != null && c.x >= X0 && c.x < X0 + W && c.y >= Y0 && c.y < Y0 + H) Main.chest[Array.IndexOf(Main.chest, c)] = null;
            foreach (var n in Main.npc) n.active = false; foreach (var q in Main.projectile) q.active = false; foreach (var i in Main.item) i.active = false;
            using var r = new BinaryReader(new MemoryStream(rest));
            void Items(Item[] a) { int n = r.ReadInt32(); for (int i = 0; i < n; i++) { int ty = r.ReadInt32(), st = r.ReadInt32(); byte pre = r.ReadByte(); bool fav = r.ReadBoolean(); if (i >= a.Length) continue; if (ty <= 0 || st <= 0) a[i].TurnToAir(); else { a[i] = new Item(ty, st, pre); a[i].favorited = fav; } } }
            p.dead = false; p.respawnTimer = 0; p.active = true;
            p.position = new Vector2(r.ReadSingle(), r.ReadSingle()); p.velocity = new Vector2(r.ReadSingle(), r.ReadSingle()); p.oldPosition = p.position; int life = r.ReadInt32(); p.statLifeMax = r.ReadInt32(); p.ConsumedLifeCrystals = r.ReadInt32(); p.breath = r.ReadInt32(); p.potionDelay = r.ReadInt32(); p.fallStart = p.fallStart2 = r.ReadInt32(); p.selectedItem = r.ReadInt32(); p.immuneTime = r.ReadInt32(); p.immune = p.immuneTime > 0; p.direction = r.ReadInt32();
            p.itemAnimation = p.itemTime = p.reuseDelay = 0; p.lavaTime = p.lavaMax; p.breathCD = 0; p.statLifeMax2 = p.statLifeMax; p.statLife = life; p.chest = -1; p.jump = 0;
            Items(p.inventory); Items(p.armor);
            for (int i = 0; i < 44; i++) { int ty = r.ReadInt32(), ti = r.ReadInt32(); if (i < p.buffType.Length) { p.buffType[i] = ty; p.buffTime[i] = ti; } }
            for (int c = r.ReadInt32(); c > 0; c--)
            {
                int i = r.ReadInt32(); NPC n = Main.npc[i] = new NPC(); n.SetDefaults(r.ReadInt32()); n.whoAmI = i; n.active = true; n.position = new Vector2(r.ReadSingle(), r.ReadSingle()); n.velocity = new Vector2(r.ReadSingle(), r.ReadSingle()); n.oldPosition = n.position;
                n.life = r.ReadInt32(); n.lifeMax = r.ReadInt32(); n.damage = r.ReadInt32(); n.defense = r.ReadInt32(); n.direction = r.ReadInt32(); n.realLife = r.ReadInt32(); n.alpha = r.ReadInt32(); n.rotation = r.ReadSingle(); n.target = 0; for (int k = 0; k < 4; k++) { n.ai[k] = r.ReadSingle(); n.localAI[k] = r.ReadSingle(); }
            }
            for (int c = r.ReadInt32(); c > 0; c--)
            {
                int i = r.ReadInt32(); Projectile q = Main.projectile[i] = new Projectile(); q.SetDefaults(r.ReadInt32()); q.whoAmI = i; q.active = true; q.position = new Vector2(r.ReadSingle(), r.ReadSingle()); q.velocity = new Vector2(r.ReadSingle(), r.ReadSingle()); q.damage = r.ReadInt32(); q.owner = r.ReadInt32(); q.timeLeft = r.ReadInt32(); q.hostile = r.ReadBoolean(); q.friendly = r.ReadBoolean(); q.identity = i; for (int k = 0; k < 3; k++) q.ai[k] = r.ReadSingle();
            }
            Deathbed.Clear(); bp.Later.Clear();
            var go = Goal.Split(' ').Select(int.Parse).ToArray();
            bp.Start(go[1] < 0 ? new ColumnGoal(go[0]) : new SpotGoal(go[0], go[1], 2)); bp.Gear = null; bp.Job = null; OnWards(p, bp);
            string job = Doing.Contains('|') ? Doing.Split('|')[1] : Doing.Contains("air") || Doing.Contains("ore") || Doing.Contains("caves") ? "Caver+" : Doing.Contains("hell") ? "HellRun" : "";
            if (Bridge == "" && job.StartsWith("Caver")) { bp.Start(new ColumnGoal(Runner.Where(p).X, 100000)); bp.Gear = null; bp.Job = new Caver { Strong = job.EndsWith("+") }; }
            if (Bridge == "" && job == "HellRun") { Trips.Hell(); bp.Gear = null; }
            if (Bridge != "")
            {
                var q = Bridge.Split(' '); var b = new Core.Bosses.WallBridge(); void Set(string k, object v) => b.GetType().GetField(k, Any).SetValue(b, v);
                Set("origin", int.Parse(q[0])); Set("edge", int.Parse(q[1])); Set("dir", int.Parse(q[2])); var fl = (int[])b.GetType().GetField("floors", Any).GetValue(b); var have = q[3].Split(',').Select(int.Parse).ToArray(); if (have.Length > fl.Length) Set("floors", have); else Array.Copy(have, fl, have.Length);
                Trips.Hell(); var h = (HellRun)bp.Job; h.GetType().GetField("done", Any).SetValue(h, b); h.GetType().GetField("column", Any).SetValue(h, b.From);
                if (Cause == "wall fight") typeof(HellRun).GetProperty("Fight", Any).SetValue(h, Core.Bosses.WallFight.Create(p, b));
            }
        }
    }

    public static class Moments
    {
        const int Every = 120, Keep = 14, Before = 9 * 60;
        static readonly Moment[] ring = Enumerable.Range(0, Keep).Select(_ => new Moment()).ToArray();
        static int n, saved, deaths, born, walls; static Core.Bosses.WallFight fight; static Moment arena; static string dir;
        public static void Reset() { n = saved = deaths = born = walls = 0; fight = null; arena = null; foreach (var m in ring) m.Tick = -99999; }

        /// <summary>Called every tick of a full run.</summary>
        public static void Watch(Player p, BotPlayer bp, int t, string home)
        {
            if (t == 0) { Reset(); dir = home + "/b/" + Path.GetFileName(Main.SavePath.TrimEnd('/')); deaths = bp.Runner.Deaths; }
            // Every Wall fight from just before the doll drops: the whole bridge, and whatever it brought along.
            if (bp.Wall is { } w && !p.dead)
            {
                if (w != fight && !w.Dropped) { fight = w; arena = new Moment(330); arena.Take(p, bp, t); arena.Cause = "wall fight"; }
                else if (w == fight && w.Dropped && arena != null) { Directory.CreateDirectory(dir); arena.Save($"{dir}/{walls++:00}.wal"); arena = null; }
            }
            if (bp.Runner.Deaths > deaths)
            {
                deaths = bp.Runner.Deaths; Moment best = null;
                foreach (Moment m in ring) if (m.Tick >= born && m.Tick <= t - 240 && (best == null || Math.Abs(t - m.Tick - Before) < Math.Abs(t - best.Tick - Before))) best = m;
                if (best != null && saved < 25)
                {
                    Directory.CreateDirectory(dir); best.Cause = $"{t - best.Tick} {BotLog.Recent.LastOrDefault(l => l.Contains("died at")) ?? ""}";
                    best.Save($"{dir}/{saved++:00}.mom"); best.Tick = -99999;
                }
            }
            if (p.dead) { born = t + 1; return; }
            if (t % Every == 0) ring[n++ % Keep].Take(p, bp, t);
        }

        // ---- lessons for the judge: what it looked like, and how much it hurt afterwards ----
        static BinaryWriter lessons; static readonly List<(int T, float[] X)> looks = new(); static readonly List<(int T, float Loss)> hurts = new(); static int lifeWas;
        static void Watch(Player p, BotPlayer bp, int t)
        {
            if (t == 0) { looks.Clear(); hurts.Clear(); lifeWas = p.statLife; }
            if (p.dead) { if (lifeWas > 0) hurts.Add((t, lifeWas)); lifeWas = 0; return; }
            if (p.statLife < lifeWas - 1) hurts.Add((t, lifeWas - p.statLife));
            lifeWas = p.statLife;
            if (t % 8 == 0 && bp.Fighter.Seen.Count > 0) { var x = new float[Judge.Inputs]; Judge.See(p, Ghost.From(p, MoveStats.Default), bp.Fighter.Seen, 0f, x); looks.Add((t, x)); }
        }
        static void Learn(Player p, string file, int rep)
        {
            int id = 0; foreach (char ch in Path.GetFileName(Path.GetDirectoryName(file)) + Path.GetFileName(file)) id = id * 31 + ch;
            int end = lifeWas == 0 ? int.MaxValue : hurts.Count > 0 ? Math.Max(hurts[^1].T, looks.Count > 0 ? looks[^1].T : 0) : looks.Count > 0 ? looks[^1].T : 0;
            foreach (var (t, x) in looks)
            {
                if (end - t < 300) continue;   // too close to the end to know
                float life = Math.Max(1f, x[0] * 200f), y = 0f;
                foreach (var h in hurts) if (h.T > t && h.T <= t + 420) y += h.Loss / life * MathF.Pow(0.5f, (h.T - t) / 150f);
                if (p.dead && hurts.Count > 0 && hurts[^1].T <= t + 420) y += 0.5f * MathF.Pow(0.5f, (hurts[^1].T - t) / 150f);
                lessons.Write(id); lessons.Write((Half)Math.Min(y, 3f)); foreach (float v in x) lessons.Write((Half)v);
            }
        }

        /// <summary>Follows the Wall's life. The world is marked as changed just before the end, or it would really be turned over.</summary>
        static bool cut; static readonly Dictionary<int, int> flying = new();
        static void Arrows()
        {
            var p = Main.LocalPlayer; NPC w = Main.npc.FirstOrDefault(n => n.active && n.type == NPCID.WallofFlesh); if (w == null || !cut) return;
            foreach (Projectile q in Main.projectile) if (q.active && q.arrow && q.friendly && q.owner == 255 | q.owner == Main.myPlayer && q.timeLeft > 1190 && !flying.ContainsKey(q.whoAmI))
            { flying[q.whoAmI] = 1; Console.WriteLine($"ARROW {q.Name} v {q.velocity.X:0.0},{q.velocity.Y:0.0} extra {q.extraUpdates} gap {Math.Abs(w.Center.X - p.Center.X):0} mouth dy {w.Center.Y - p.Center.Y:0} wallv {w.velocity.X:0.0} eyes {string.Join(" ", Main.npc.Where(n => n.active && n.type == NPCID.WallofFleshEye).Select(n => $"{(n.Center.Y - p.Center.Y):0}"))} life {w.life} by {p.HeldItem.Name} {p.HeldItem.useTime} doing {p.GetModPlayer<BotPlayer>().Doing} hungry {Main.npc.Count(n => n.active && n.type is NPCID.TheHungry or NPCID.TheHungryII)}"); }
            foreach (int i in flying.Keys.ToList()) { Projectile q = Main.projectile[i]; if (!q.active) { Console.WriteLine($"  GONE dx to wall {Math.Abs(q.Center.X - w.Center.X):0} dy {q.Center.Y - w.Center.Y:0} life {w.life}"); flying.Remove(i); } }
        }
        static void Boss(ref int life, ref bool won)
        {
            NPC w = Main.npc.FirstOrDefault(n => n.active && n.type == NPCID.WallofFlesh);
            // TB_BOSS=life,sticks: straight to the end of the fight, once the Wall is close.
            if (life <= 0) cut = false;
            if (w != null && !cut && Environment.GetEnvironmentVariable("TB_BOSS") is string end && Math.Abs(w.Center.X - Main.LocalPlayer.Center.X) < 900)
            {
                cut = true; var q = end.Split(','); w.life = int.Parse(q[0]); foreach (NPC e in Main.npc) if (e.active && e.type == NPCID.WallofFleshEye) e.life = w.life;
                int left = int.Parse(q[1]); foreach (Item i in Main.LocalPlayer.inventory) if (i.type == ItemID.Dynamite) { i.stack = Math.Min(i.stack, left); left -= i.stack; if (i.stack <= 0) i.TurnToAir(); }
            }
            if (w != null) { life = w.life; if (w.life < w.lifeMax * 0.06f) Main.hardMode = true; }
            else if (life > 0 && Main.hardMode) { won = true; life = 0; }
        }

        static readonly bool guess = Environment.GetEnvironmentVariable("TB_GUESS") != null;
        static readonly List<(bool Shot, int Who, int Type, string Name, int Born, Fighter.Threat T, Vector2 From)> open = new();
        static readonly Dictionary<string, List<(float Off, float Moved)>[]> off = new();
        /// <summary>How far off is the bot's idea of where an enemy will be, 12, 24 and 40 ticks from now?</summary>
        static void Guess(Player p, int t)
        {
            if (t == 0) open.Clear();
            for (int i = 0; i < open.Count; i++)
            {
                var o = open[i]; Entity e = o.Shot ? Main.projectile[o.Who] : Main.npc[o.Who]; int age = t - o.Born;
                if (!e.active || (o.Shot ? Main.projectile[o.Who].type : Main.npc[o.Who].type) != o.Type || age > 40 || p.dead || !o.Shot && Main.npc[o.Who].justHit) { open.RemoveAt(i--); continue; }
                var T = o.T; Vector2? head = null; if (T.Way == Fighter.Way.Segment) foreach (var q in open) if (q.Born == o.Born && !q.Shot && q.Who == T.Ahead) head = q.T.Pos + new Vector2(q.T.W, q.T.H) * 0.5f;
                Fighter.Advance(ref T, p.Center, p.Bottom.Y, head); o.T = T; open[i] = o;
                int k = age == 12 ? 0 : age == 24 ? 1 : age == 40 ? 2 : -1;
                if (k >= 0) { if (!off.TryGetValue(o.Name, out var l)) off[o.Name] = l = new List<(float, float)>[] { new(), new(), new() }; l[k].Add((Vector2.Distance(T.Pos, e.position), Vector2.Distance(e.position, o.From))); }
            }
            if (t % 15 != 0 || p.dead) return;
            foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0 && Vector2.Distance(n.Center, p.Center) < 420f) open.Add((false, n.whoAmI, n.type, n.TypeName, t, Fighter.Of(n), n.position));
            foreach (Projectile q in Main.ActiveProjectiles) if (q.hostile && q.damage > 0 && Vector2.Distance(q.Center, p.Center) < 420f) open.Add((true, q.whoAmI, q.type, q.Name, t, Fighter.Of(q), q.position));
        }
        static readonly Queue<(float b, bool d)> past = new();
        static readonly Dictionary<string, (int n, int hurt, int dead)> tally = new(); static string lastWhy = "";
        /// <summary>What was going on when it lost life: looking ahead, or kept from it, and by whom.</summary>
        static void Tally(Player p, int had, bool knew, string odd, BotPlayer bp)
        {
            int lost = had - Math.Max(0, p.statLife); var fi = bp.Fighter; past.Enqueue((Main.GameUpdateCount - fi.BeliefAt > 8 ? -1f : fi.Belief, (bp.Doing ?? "").StartsWith("dodging"))); if (past.Count > 60) past.Dequeue();
            if (lost >= 4 && knew) { var h = past.ToArray(); int L = h.Length; string At(int k) => L <= k ? "?" : h[L - 1 - k].b < 0 ? "-" : h[L - 1 - k].b.ToString("0.00"); NPC near = Main.npc.Where(n => n.active && !n.friendly && n.damage > 0).OrderBy(n => Vector2.Distance(n.Center, p.Center)).FirstOrDefault(); Console.WriteLine($"RESULT BLOW {lost} {(L > 6 && h[L - 6].d ? "dodging" : "not")} b3 {At(3)} b10 {At(10)} b20 {At(20)} b40 {At(40)} dodged {h.Count(q => q.d)} hunt {fi.LongShots} by {near?.TypeName} at {(near == null ? 0 : Vector2.Distance(near.Center, p.Center)):0} v {near?.velocity.Length():0.0} why {(Main.GameUpdateCount - fi.AskedAt > 3 ? "not-called" : fi.Shy == "" ? "looked" : fi.Shy.Replace(" ", "-"))} sight {near != null && Collision.CanHitLine(p.position, p.width, p.height, near.position, near.width, near.height)} doing {bp.Doing}"); }
            if (lost <= 0) return; string by = lost < 4 ? "burning/poison" : p.lavaWet ? "lava" : p.breath <= 0 ? "drowning" : "hit";
            string k = $"{(knew ? "KNOWN" : odd != "" ? "STRANGER " + odd : "nothing close")} | {by}"; var z = tally.GetValueOrDefault(k); tally[k] = (z.n + 1, z.hurt + lost, z.dead + (p.dead ? 1 : 0));
        }
        static void Tallied() { foreach (var kv in tally.OrderByDescending(q => q.Value.hurt).Take(45)) Console.WriteLine($"RESULT TALLY {kv.Value.hurt,6} life {kv.Value.n,5} times {kv.Value.dead,4} deaths  {kv.Key}"); }
        static readonly Dictionary<string, (int n, int hurt, int dead)> ledger = new(); static readonly List<(int t, string k, int lost)> recent = new();
        /// <summary>The same for a whole game: what cost the life, and what the last ten seconds before a death were made of.</summary>
        public static void Ledger(Player p, int had, bool was, bool knew, string odd, BotPlayer bp, int t)
        {
            if (was) return; int lost = had - Math.Max(0, p.statLife);
            if (lost > 0)
            {
                string by = lost < 4 ? "burning/poison" : p.lavaWet ? "lava" : p.breath <= 0 ? "drowning" : BotLog.Recent.Count >= 0 && !Main.npc.Any(n => n.active && !n.friendly && n.damage > 0 && Vector2.Distance(n.Center, p.Center) < 130f + n.width) && !Main.projectile.Any(q => q.active && q.hostile && Vector2.Distance(q.Center, p.Center) < 120f) ? "fall/trap/other" : "hit";
                string d = bp.Doing ?? ""; d = d.StartsWith("dodging") ? "dodging" : System.Text.RegularExpressions.Regex.Replace(d, @"[\d(].*", ""); if (d.Length > 26) d = d[..26];
                string k = $"{(p.position.Y / 16f > Main.UnderworldLayer ? "hell" : p.position.Y / 16f > Main.worldSurface ? "caves" : "top")} | {(knew ? "KNOWN" : odd != "" ? "STRANGER" : "nothing")} | {by} | {d}";
                recent.Add((t, k, lost)); var z = ledger.GetValueOrDefault(k); ledger[k] = (z.n + 1, z.hurt + lost, z.dead);
            }
            if (p.dead) { var last = recent.Where(q => q.t > t - 600).GroupBy(q => q.k).OrderByDescending(g => g.Sum(q => q.lost)).FirstOrDefault(); if (last != null) { var z = ledger[last.Key]; ledger[last.Key] = (z.n, z.hurt, z.dead + 1); } recent.Clear(); }
        }
        public static void Closed() { foreach (var kv in ledger.OrderByDescending(q => q.Value.hurt)) Console.WriteLine($"RESULT LEDGER {kv.Value.hurt} {kv.Value.n} {kv.Value.dead} {kv.Key}"); }
        static void Guessed()
        {
            float Mid(IEnumerable<float> v) { var a = v.OrderBy(x => x).ToArray(); return a.Length == 0 ? 0 : a[a.Length / 2]; }
            foreach (var kv in off.OrderByDescending(q => q.Value[1].Count).Take(30)) Console.WriteLine($"GUESS {kv.Value[1].Count,5} {kv.Key,-24} off by {Mid(kv.Value[0].Select(q => q.Off)):0} / {Mid(kv.Value[1].Select(q => q.Off)):0} / {Mid(kv.Value[2].Select(q => q.Off)):0} px, moved {Mid(kv.Value[0].Select(q => q.Moved)):0} / {Mid(kv.Value[1].Select(q => q.Moved)):0} / {Mid(kv.Value[2].Select(q => q.Moved)):0}");
        }

        static void Show(Player p, BotPlayer bp, int t)
        {
            Spot s = Runner.Where(p); var L = bp.Legs;
            Console.WriteLine($"SHOW {t} at {s} pos {p.position.X / 16:0.00},{(p.position.Y + p.height) / 16:0.00} v {p.velocity.X:0.0},{p.velocity.Y:0.0} life {p.statLife} breath {p.breath} doing {bp.Doing} | {L.Goal} job {bp.Job?.GetType().Name} {bp.Mode} said {BotLog.Recent.LastOrDefault()} guide {NPC.AnyNPCs(NPCID.Guide)} tnt {Pack.Count(p, i => i.type == ItemID.Dynamite)} doll {HellRun.HasDoll(p)} step {L.Current?.Kind} {L.Current?.From}->{L.Current?.To} dry {L.DryIn()} | keys {(p.controlLeft ? "L" : "")}{(p.controlRight ? "R" : "")}{(p.controlJump ? "J" : "")}{(p.controlDown ? "D" : "")}{(p.controlUseItem ? "U" : "")} hold {p.HeldItem.Name} aim {Player.tileTargetX},{Player.tileTargetY} wet {p.wet} liquid {string.Join(" ", Enumerable.Range(-3, 4).Select(k => Main.tile[s.X, s.Y + k].LiquidAmount + "/" + Main.tile[s.X + 1, s.Y + k].LiquidAmount + "/" + Main.tile[s.X + 2, s.Y + k].LiquidAmount))} filler {Pack.FillerCount(p)} pick {Pack.BestPick(p)} rise {string.Join(",", Enumerable.Range(-2, 5).Select(k => typeof(Surface).GetMethod("Rise", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { s.X + k, s.Y, 45 })))} foes {string.Join(" ", Main.npc.Where(n => n.active && !n.friendly && n.damage > 0 && Vector2.Distance(n.Center, p.Center) < 500).OrderBy(n => Vector2.Distance(n.Center, p.Center)).Take(4).Select(n => $"{n.TypeName}:{(n.Center.X - p.Center.X):0},{(n.Center.Y - p.Center.Y):0}/{n.life}"))} buffs {string.Join(",", p.buffType.Where(b => b > 0))}");
            if (t % (3 * int.Parse(Environment.GetEnvironmentVariable("TB_SHOW"))) != 0) return;
            for (int y = s.Y - 12; y <= s.Y + 5; y++) { string row = "SHOW   "; for (int x = s.X - 20; x <= s.X + 21; x++) row += x >= s.X && x <= s.X + 1 && y <= s.Y && y > s.Y - 3 ? '@' : Grid.Lava(x, y) ? 'L' : Grid.Solid(x, y) ? '#' : Grid.Platform(x, y) ? '=' : Grid.Damp(x, y) ? '~' : Main.tile[x, y].HasTile ? ',' : '.'; Console.WriteLine(row); }
        }

        /// <summary>
        /// tune folder candidates-file seconds shard shards first count salt: every candidate plays the same saved Wall fights. One line each: how many won, and what it cost in ticks, a lost fight counting ten minutes on top.
        /// </summary>
        public static void TuneRun(string[] a, Player p, BotPlayer bp, Action tick)
        {
            int secs = int.Parse(a[3]), shard = int.Parse(a[4]), shards = int.Parse(a[5]), first = int.Parse(a[6]), count = int.Parse(a[7]), salt = int.Parse(a[8]);
            var files = Directory.GetFiles(a[1], "*.wal", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray(); if (files.Length == 0) { Console.WriteLine("FAIL no fights"); return; }
            var lines = File.ReadAllLines(a[2]).Where(l => l.Contains('|')).ToArray(); Runner.ThinkTicks = 1f / 2600f; BotLog.Quiet = Environment.GetEnvironmentVariable("TB_LOUD") == null; var clock = System.Diagnostics.Stopwatch.StartNew();
            var basis = typeof(Tune).GetFields().Where(f => f.FieldType == typeof(float) && !f.IsLiteral).ToDictionary(f => f, f => f.GetValue(null));
            for (int c = shard; c < lines.Length; c += shards)
            {
                foreach (var kv in basis) kv.Key.SetValue(null, kv.Value);
                var q = lines[c].Split('|'); foreach (var kv in q[1].Split(';', StringSplitOptions.RemoveEmptyEntries)) { var z = kv.Split('='); typeof(Tune).GetField(z[0]).SetValue(null, float.Parse(z[1], System.Globalization.CultureInfo.InvariantCulture)); }
                int won = 0, n = 0, dead = 0; double cost = 0; var how = new System.Text.StringBuilder();
                for (int k = 0; k < count; k++)
                {
                    Moment m = Moment.Load(files[(first + k) % files.Length]); if (m.MaxX != Main.maxTilesX || m.MaxY != Main.maxTilesY) continue;
                    Main.rand = new Terraria.Utilities.UnifiedRandom(salt * 104729 + k * 7919 + 13); m.Put(p, bp); BotLog.Recent.Clear(); int t = 0, boss = 0; bool ok = false, dud = false; Main.hardMode = false;
                    for (; t < secs * 60 && !p.dead && !ok; t++) { Boss(ref boss, ref ok); if (t == 600 && boss == 0 && !ok) { dud = true; break; } if (bp.Mode != BotMode.Running) Moment.OnWards(p, bp); tick(); }
                    if (dud) continue;   // the doll found no lava in this copy: no fight, nothing to learn from
                    n++; if (ok) won++; else if (p.dead) dead++; cost += ok ? t : t + 26000 + 20000.0 * Math.Clamp(boss / 8000.0, 0, 1); how.Append(ok ? 'w' : p.dead ? 'x' : '-').Append(t / 60).Append(' ');
                }
                Console.WriteLine($"RESULT CAND {q[0]} {won} {n} {dead} {cost:0} {clock.Elapsed.TotalSeconds:0} {how}");
            }
        }

        /// <summary>moments folder seconds repeats [shard shards]: how many of them does it live through now?</summary>
        public static void Replay(string[] a, Player p, BotPlayer bp, Action tick)
        {
            int secs = int.Parse(a[2]), reps = int.Parse(a[3]), shard = a.Length > 5 ? int.Parse(a[4]) : 0, shards = a.Length > 5 ? int.Parse(a[5]) : 1;
            if (a[1] == "LIB") a[1] = (Environment.GetEnvironmentVariable("HERE") ?? "/root") + "/library";
            if (a[1] == "EXAM") a[1] = (Environment.GetEnvironmentVariable("HERE") ?? "/root") + "/exam";
            if (a[1] == "WLIB") a[1] = (Environment.GetEnvironmentVariable("HERE") ?? "/root") + "/walls";
            var files = Directory.GetFiles(a[1], a[0] == "walls" ? "*.wal" : "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Where((f, i) => i % shards == shard).ToArray();
            var clock = System.Diagnostics.Stopwatch.StartNew(); int lived = 0, all = 0; long ticks = 0; Runner.ThinkTicks = 1f / 2600f; BotLog.Quiet = Environment.GetEnvironmentVariable("TB_LOUD") == null;
            if (Environment.GetEnvironmentVariable("TB_DEMONS") == "learn")
            { string to = (Environment.GetEnvironmentVariable("TB_HOME") ?? "/root") + "/b/" + Path.GetFileName(Main.SavePath.TrimEnd('/')); Directory.CreateDirectory(to); lessons = new BinaryWriter(new GZipStream(File.Create(to + "/lessons.gz"), CompressionLevel.SmallestSize)); }
            foreach (string f in files)
            {
                Moment m = Moment.Load(f); if (m.MaxX != Main.maxTilesX || m.MaxY != Main.maxTilesY) continue;
                for (int r = 0; r < reps; r++)
                {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(r * 7919 + 13); m.Put(p, bp); BotLog.Recent.Clear(); int t = 0, low = p.statLife, boss = 0; bool won = false; Vector2 from = p.position; float far = 0;
                    int show = int.TryParse(Environment.GetEnvironmentVariable("TB_SHOW"), out int sh) ? sh : 0;
                    for (; t < secs * 60 && !p.dead && !won; t++) { if (a[0] == "walls") { Boss(ref boss, ref won); if (Environment.GetEnvironmentVariable("TB_ARROWS") != null) Arrows(); } if (show > 0 && r == 0 && t % show == 0) Show(p, bp, t); if (bp.Mode != BotMode.Running) Moment.OnWards(p, bp); int had = p.statLife; bool knew = Foresight.Knows(p, Tune.PeekNear); string odd = Foresight.Stranger; tick(); Tally(p, had, knew, odd, bp); if (guess) Guess(p, t); if (lessons != null) Watch(p, bp, t); ticks++; if (!p.dead) low = Math.Min(low, p.statLife); far = Math.Max(far, Vector2.Distance(from, p.position)); }
                    if (lessons != null) Learn(p, f, r);
                    all++; if (a[0] == "walls" ? won : !p.dead) lived++;
                    Console.WriteLine($"MOMENT {Path.GetFileName(Path.GetDirectoryName(f))}/{Path.GetFileNameWithoutExtension(f)} {r} {(a[0] == "walls" ? won ? "lived" : "died" : p.dead ? "died" : "lived")} {t}{(a[0] == "walls" ? $" boss {boss} lost {bp.Wall?.Doing}" : "")} life {(p.dead ? 0 : p.statLife)} low {low} far {far / 16:0} | {m.Cause} | now {(p.dead ? BotLog.Recent.LastOrDefault(l => l.Contains("died at")) : "")}");
                }
            }
            lessons?.Dispose();
            Tallied();
            if (guess) Guessed();
            Console.WriteLine($"RESULT moments lived {lived} of {all}, {ticks / 216000.0:0.00} game hours in {clock.Elapsed.TotalSeconds:0}s, {clock.Elapsed.TotalMilliseconds * 1000 / Math.Max(1, ticks):0} us a tick");
        }
    }
}
