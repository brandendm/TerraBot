using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot
{
    /// <summary>Test rig only: writes down what the real game does with a body, a few monsters and what flies between them, tick by tick, so that the small copy can be held against it.</summary>
    public static class Trace
    {
        const int Shots = 12;
        /// <summary>trace folder file scenes ticks netID count fight(0/1)</summary>
        public static void Run(string[] a, Player p, BotPlayer bp, Action tick, Action<int, bool> steer)
        {
            var files = Directory.GetFiles(a[1], "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            using var w = new BinaryWriter(File.Create(a[2])); int want = int.Parse(a[3]), T = int.Parse(a[4]), id = int.Parse(a[5]), count = int.Parse(a[6]), made = 0; bool fight = a[7] == "1", swim = a.Length > 8 && a[8] == "1"; var rnd = new Random(3);
            bool hell = id is 60 or 62 or 59 or 24; foreach (int k in Enumerable.Range(0, files.Length).OrderBy(_ => rnd.Next()))
            {
                if (made >= want) break;
                var m = Moment.Load(files[k]); if (m.MaxX != Main.maxTilesX || m.MaxY != Main.maxTilesY || hell != (m.Y0 + 90 > Main.UnderworldLayer)) continue;
                m.Put(p, bp); bp.Stop(); foreach (var n in Main.npc) n.active = false; foreach (var q in Main.projectile) q.active = false;
                for (int i = 0; i < p.buffType.Length; i++) { p.buffType[i] = 0; p.buffTime[i] = 0; }
                p.wet = p.lavaWet = p.honeyWet = false; p.wetCount = 0; if (Collision.WetCollision(p.position, p.width, p.height) || Collision.SolidCollision(p.position, p.width, p.height)) continue;
                var mine = new List<int>(); int put = 0;
                for (int c = 0; c < 300 && put < count; c++)
                {
                    var at = p.Center + new Vector2(rnd.Next(-420, 421), rnd.Next(-260, 200)); if (Collision.SolidCollision(at - new Vector2(24, 24), 56, 56) || !swim && Collision.WetCollision(at - new Vector2(24, 24), 56, 56)) continue;
                    int i = NPC.NewNPC(null, (int)at.X, (int)at.Y, id < 0 ? 1 : id); if (id < 0) { Main.npc[i].SetDefaults(id); Main.npc[i].position = at; } Main.npc[i].velocity = new Vector2(rnd.Next(-30, 31) / 10f, rnd.Next(-15, 16) / 10f); Main.npc[i].value = 0; put++; mine.Add(i);
                }
                if (put == 0) continue;
                // Tiles around it: 0 air, 1 solid, 2 half, 3-6 sloped, 7 platform, 8-11 sloped platform, +16 water, +32 lava, +64 burns to touch; high byte: how full of liquid.
                int hw = 80, hh = 60, X0 = Math.Clamp((int)(p.Center.X / 16) - hw, 5, Main.maxTilesX - 2 * hw - 5), Y0 = Math.Clamp((int)(p.Center.Y / 16) - hh, 5, Main.maxTilesY - 2 * hh - 5);
                w.Write(0x54524145); w.Write(X0); w.Write(Y0); w.Write(2 * hw); w.Write(2 * hh);
                for (int y = 0; y < 2 * hh; y++) for (int x = 0; x < 2 * hw; x++) w.Write(Code(X0 + x, Y0 + y));
                w.Write(put); w.Write(T); w.Write(id); w.Write(p.releaseJump); w.Write(Player.jumpSpeed); w.Write(Player.jumpHeight);
                foreach (int i in mine) { NPC n = Main.npc[i]; w.Write(n.width); w.Write(n.height); w.Write(n.damage); w.Write(n.defense); w.Write(n.lifeMax); w.Write(n.knockBackResist); }
                int dir = 0, hold = 0; bool jump = false; int hurt = 0, full = p.statLifeMax2;
                void Row()
                {
                    w.Write(p.position.X); w.Write(p.position.Y); w.Write(p.velocity.X); w.Write(p.velocity.Y); w.Write(dir); w.Write(jump); w.Write((byte)((p.dead ? 1 : 0) | (p.wet ? 2 : 0) | (p.lavaWet ? 4 : 0) | (p.HasBuff(BuffID.OnFire) ? 8 : 0) | (p.HasBuff(BuffID.Burning) ? 16 : 0) | (p.webbed || p.stickyBreak > 0 ? 32 : 0)));
                    w.Write(p.maxRunSpeed); w.Write(p.accRunSpeed); w.Write(p.runAcceleration); w.Write(p.runSlowdown); w.Write(p.jump);
                    w.Write(p.immune ? p.immuneTime : 0); w.Write(hurt); w.Write((int)p.statDefense); w.Write(Player.jumpSpeed); w.Write(Player.jumpHeight); w.Write(p.noKnockback);
                    foreach (int i in mine)
                    {
                        NPC n = Main.npc[i]; w.Write(n.active && n.netID == id); w.Write(n.position.X); w.Write(n.position.Y); w.Write(n.velocity.X); w.Write(n.velocity.Y); w.Write(n.oldVelocity.X); w.Write(n.oldVelocity.Y); w.Write(n.collideX); w.Write(n.collideY);
                        w.Write(n.direction); w.Write(n.directionY); w.Write(n.wet); for (int q = 0; q < 4; q++) w.Write(n.ai[q]); w.Write(n.life); w.Write(n.stairFall); w.Write((byte)((n.lavaWet ? 1 : 0)));
                    }
                    int balls = 0; foreach (NPC n in Main.npc) if (n.active && n.type == 25 && balls < 6) { balls++; w.Write(5000 + n.whoAmI); w.Write(25); w.Write(n.position.X); w.Write(n.position.Y); w.Write(n.velocity.X); w.Write(n.velocity.Y); w.Write(n.target == 255 ? 0f : 1f); w.Write(n.width); w.Write(n.height); w.Write(n.damage); }
                    for (int i = 0, c = balls; c < Shots; i++, c++)
                    {
                        while (i < 1000 && !(Main.projectile[i].active && Main.projectile[i].type is 1 or 44 && Main.projectile[i].active)) i++;
                        Projectile q = i < 1000 ? Main.projectile[i] : null; w.Write(q == null ? -1 : q.identity); w.Write(q?.type ?? 0); w.Write(q?.position.X ?? 0f); w.Write(q?.position.Y ?? 0f); w.Write(q?.velocity.X ?? 0f); w.Write(q?.velocity.Y ?? 0f); w.Write(q?.ai[0] ?? 0f); w.Write(q?.width ?? 0); w.Write(q?.height ?? 0); w.Write(q?.damage ?? 0);
                    }
                }
                Row();
                for (int t = 0; t < T; t++)
                {
                    if (hold-- <= 0) { hold = rnd.Next(5, 50); dir = rnd.Next(3) - 1; }
                    if (rnd.Next(jump ? 9 : 30) == 0) jump = !jump;
                    foreach (var n in Main.npc) if (n.active && n.type != 25 && !mine.Contains(n.whoAmI)) n.active = false;
                    if (!fight) { p.immuneTime = 1 << 28; p.immune = true; }
                    else if (t % 25 == 7)
                    {
                        NPC n = Main.npc[mine[rnd.Next(put)]]; if (n.active) { var v = n.Center - p.Center; v.Normalize(); Projectile.NewProjectile(null, p.Center, v * 9.6f + new Vector2(0, -0.3f), 1, 9, 2.5f, Main.myPlayer); }
                    }
                    p.statLife = full; steer(dir, jump); tick(); hurt = full - p.statLife; Row();
                }
                made++;
            }
            Console.WriteLine($"RESULT trace {made} scenes of {id}");
        }
        /// <summary>starts folder file: every recorded moment as a place to practise: the land, the body, the gear and what was around.</summary>
        public static void Starts(string[] a, Player p, BotPlayer bp, Action tick, Action<int, bool> steer)
        {
            var files = Directory.GetFiles(a[1], "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray(); int n0 = 0; using var w = new BinaryWriter(File.Create(a[2]));
            foreach (var file in files)
            {
                var m = Moment.Load(file); if (m.MaxX != Main.maxTilesX || m.MaxY != Main.maxTilesY) continue;
                m.Put(p, bp); bp.Stop(); foreach (var q in Main.projectile) q.active = false; var pos = p.position; var vel = p.velocity; int life = p.statLife;
                var near = Main.npc.Where(n => n.active && !n.friendly && n.damage > 0).Select(n => (n.netID, n.position, n.velocity, n.life)).ToArray(); foreach (var n in Main.npc) n.active = false;
                int lost = 0; steer(0, false); for (int i = 0; i < 3; i++) { p.immune = true; p.immuneTime = 60; tick(); foreach (var n in Main.npc) n.active = false; }
                Item bow = Pack.BowSlot(p) is int s and >= 0 ? p.inventory[s] : null; Item arrow = p.inventory.Skip(54).Concat(p.inventory.Take(54)).FirstOrDefault(i => i.stack > 0 && i.ammo == AmmoID.Arrow);
                int W = m.W, H = Moment.H; w.Write(0x53544152); w.Write(m.X0); w.Write(m.Y0); w.Write(W); w.Write(H); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) w.Write(Code(m.X0 + x, m.Y0 + y));
                w.Write(pos.X); w.Write(pos.Y); w.Write(vel.X); w.Write(vel.Y); w.Write(life); w.Write(p.statLifeMax2); w.Write((int)p.statDefense); w.Write(p.maxRunSpeed); w.Write(Math.Max(p.accRunSpeed, p.maxRunSpeed)); w.Write(p.runAcceleration); w.Write(p.runSlowdown); w.Write(Player.jumpSpeed); w.Write(Player.jumpHeight);
                w.Write(bow == null || arrow == null ? 0 : p.GetWeaponDamage(bow) + arrow.damage); w.Write(bow?.useTime ?? 30); w.Write((bow?.shootSpeed ?? 6.6f) + (arrow?.shootSpeed ?? 3f)); w.Write((bow?.knockBack ?? 0f) + (arrow?.knockBack ?? 2f)); w.Write(m.Y0 + 90 > Main.UnderworldLayer ? 1 : 0);
                var ok = near.Where(q => q.netID is 60 or 62 or 24 or 59 or 16 or 1 or -5 or -3 or -7 or -8 or -9).Take(8).ToArray(); w.Write(near.Length); w.Write(ok.Length); foreach (var q in ok) { w.Write(q.netID); w.Write(q.position.X); w.Write(q.position.Y); w.Write(q.velocity.X); w.Write(q.velocity.Y); w.Write(q.life); }
                n0++;
            }
            Console.WriteLine($"RESULT starts {n0}");
        }
        static readonly Foresight fore = new(); static readonly System.Diagnostics.Stopwatch clockP = new(); static int thinks;
        public static Func<Inputs?> Hands;
        /// <summary>loop folder setup out policy shard shards: the fights the small copy set up, played here. policy is pilot, still, run or bot.</summary>
        public static void Loop(string[] a, Player p, BotPlayer bp, Action tick)
        {
            if (a[1] == "LIB") a[1] = Environment.GetEnvironmentVariable("HERE") + "/library";
            var files = Directory.GetFiles(a[1], "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray(); var ok = new List<string>(); foreach (var f in files) { var m = Moment.Load(f); if (m.MaxX == Main.maxTilesX && m.MaxY == Main.maxTilesY) ok.Add(f); }
            using var r = new BinaryReader(File.OpenRead(a[2])); int n = r.ReadInt32(), shard = int.Parse(a[5]), shards = int.Parse(a[6]); string pol = a[4]; var clock = System.Diagnostics.Stopwatch.StartNew(); int most = a.Length > 7 ? int.Parse(a[7]) : 99999; using var w = new StreamWriter(a[3]);
            using var eyes = Environment.GetEnvironmentVariable("TB_EYES") != null ? new BinaryWriter(File.Create(a[3] + ".eyes")) : null;
            // script,file: what somebody pressed, one digit for three ticks each: 0 left, 1 nothing, 2 right, 3 to 5 the same and jump. TB_FILM: every third tick written down, for the studio.
            Dictionary<int, string> script = null; if (pol.StartsWith("script,")) script = File.ReadAllLines(pol.Substring(7)).Select(l => l.Split(' ')).Where(q => q.Length == 2).ToDictionary(q => int.Parse(q[0]), q => q[1]);
            using var filmTo = Environment.GetEnvironmentVariable("TB_FILM") is string ft ? new StreamWriter(ft) : null; var order = new List<int>();
            for (int f = 0; f < n; f++)
            {
                int place = r.ReadInt32(), life = r.ReadInt32(), max = r.ReadInt32(), def = r.ReadInt32(), head = r.ReadInt32(), c = r.ReadInt32(); var mobs = new (int id, float x, float y, float vx, float vy)[c]; for (int i = 0; i < c; i++) mobs[i] = ((int)r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                if (f % shards != shard || f / shards >= most) continue;
                var m = Moment.Load(ok[place]); Main.rand = new Terraria.Utilities.UnifiedRandom(f * 31 + 7); m.Put(p, bp); bp.Stop(); var pos = p.position; var vel = p.velocity; string acts = script != null && script.TryGetValue(f, out var sa) ? sa : null; if (script != null && acts == null) continue; var film = filmTo != null ? new System.Text.StringBuilder() : null;
                foreach (var q in Main.npc) q.active = false; foreach (var q in Main.projectile) q.active = false; for (int i = 0; i < p.buffType.Length; i++) { p.buffType[i] = 0; p.buffTime[i] = 0; }
                // Let its gear count again before it starts, as the setup did.
                Hands = () => new Inputs(); for (int i = 0; i < 3; i++) { p.immune = true; p.immuneTime = 60; tick(); foreach (var q in Main.npc) q.active = false; }
                p.position = pos; p.velocity = vel; p.fallStart = (int)(pos.Y / 16); p.immune = false; p.immuneTime = 0; p.statLife = life; p.lifeRegenTime = 0f; p.lifeRegenCount = 0; p.jump = 0; var mine = new HashSet<int>(); order.Clear();
                foreach (var b in mobs) { int i = NPC.NewNPC(null, 1000, 1000, b.id < 0 ? 1 : b.id); if (b.id < 0) Main.npc[i].SetDefaults(b.id); Main.npc[i].position = new Vector2(b.x, b.y); Main.npc[i].velocity = new Vector2(b.vx, b.vy); Main.npc[i].active = true; Main.npc[i].target = 0; Main.npc[i].value = 0; mine.Add(i); order.Add(i); }
                Array.Clear(LoopHands.Hurts); LoopHands.On = true; Console.WriteLine($"HIT fight {f}"); int kills = 0, t = 0; int kd = 0, kc = 0; bool kj = false; float x0 = p.position.X;
                Hands = () =>
                {
                    var io = new Inputs(); if (pol == "run") io.Dir = head; else if (acts != null) { int ak = t / 3 < acts.Length ? acts[t / 3] - '0' : 1; io.Dir = ak % 3 - 1; io.Jump = ak >= 3; }
                    else if (pol.StartsWith("peek"))
                    {
                        var q = pol.Split(','); int every = int.Parse(q[1]); if (kc-- <= 0) { kc = every - 1; int B(int id) { int z = p.FindBuffIndex(id); return z < 0 ? 0 : p.buffTime[z]; } clockP.Start(); fore.See(p, LoopHands.Stats, B(24), B(67)); (kd, kj) = fore.Think(head, int.Parse(q[2]), int.Parse(q[3]), float.Parse(q[4]) / 100f, 12, every); clockP.Stop(); thinks++; }
                        io.Dir = kd; io.Jump = kj;
                    }
                    else if (pol == "pilot") { if (kc-- <= 0) { kc = 2; Pilot.Knows(p, 99999f); (kd, kj) = Pilot.Steer(p, LoopHands.Stats, head); } io.Dir = kd; io.Jump = kj; }
                    if (eyes != null && t % 3 == 1 && t < 180) { Pilot.Knows(p, 99999f); Pilot.Steer(p, LoopHands.Stats, head); eyes.Write(f); eyes.Write(t - 1); eyes.Write((io.Dir + 1) + (io.Jump ? 3 : 0)); eyes.Write(p.position.X); eyes.Write(p.position.Y); foreach (float v in Pilot.Seen) eyes.Write(v); }
                    bp.Fighter.Look4Threats(p); if (pol == "bot" || pol == "botrun") { if (pol == "botrun") io.Dir = head; bp.Fighter.Dodge(p, LoopHands.Stats, ref io, head); }
                    bp.Fighter.Attack(p, ref io, false); return io;
                };
                var seenShots = new HashSet<int>(); int lastAnim = 0, fired = 0; long gaps = 0; int struck = 0, before = mine.Sum(i => Main.npc[i].life);
                for (; t < 840 && !p.dead; t++)
                {
                    if (film != null && t % 3 == 0)
                    {
                        film.Append(t == 0 ? "[" : ",[").Append($"{p.position.X:0},{p.position.Y:0},{p.statLife}"); for (int oi = 0; oi < order.Count; oi++) { var q = Main.npc[order[oi]]; if (q.active && mine.Contains(order[oi])) film.Append($",{oi},{q.position.X:0},{q.position.Y:0},{q.life}"); }
                        film.Append(",-1"); foreach (var q in Main.projectile) if (q.active) film.Append($",{(q.hostile ? 44 : 1)},{q.Center.X:0},{q.Center.Y:0}"); foreach (var q in Main.npc) if (q.active && q.type == 25) film.Append($",25,{q.Center.X:0},{q.Center.Y:0}"); film.Append(']');
                    }
                    int cx = (int)p.position.X / 16 - m.X0, cy = (int)p.position.Y / 16 - m.Y0; if (cx < 14 || cy < 14 || cx > m.W - 16 || cy > Moment.H - 16) break;
                    tick(); if (p.itemAnimation > lastAnim) { seenShots.Add(t); if (fired > 0) gaps += t - fired; fired = t; } lastAnim = p.itemAnimation; foreach (var q in Main.npc) if (q.active && q.type != 25 && !mine.Contains(q.whoAmI) && q.netID != -5) q.active = false; foreach (int i in mine.ToArray()) if (!Main.npc[i].active) { mine.Remove(i); if (Main.npc[i].life <= 0) kills++; }
                }
                Hands = null; LoopHands.On = false; w.WriteLine($"LOOP {f} {(p.dead ? 1 : 0)} {t} {kills} {LoopHands.Hurts.Sum()} {string.Join(" ", LoopHands.Hurts)} life {p.statLife} max {p.statLifeMax2}/{max} def {(int)p.statDefense}/{def} shots {seenShots.Count} time {t} use {p.HeldItem.useTime} {p.HeldItem.useAnimation} {p.HeldItem.autoReuse} name {p.HeldItem.Name}");
                if (film != null) filmTo.WriteLine($"{f} {place} {(p.dead ? 1 : 0)} [{film}]");
                p.dead = false; p.respawnTimer = 0;
            }
            Console.WriteLine($"RESULT loop {n} {clock.Elapsed.TotalSeconds:0}s, {clockP.Elapsed.TotalMilliseconds / Math.Max(1, thinks):0.00} ms a look");
        }
        /// <summary>foresee folder netID count: how well the small copy knows where one kind of enemy goes. Player stands still, places from the library.</summary>
        public static void Foresee(string[] a, Player p, BotPlayer bp, Action tick)
        {
            var ok = Directory.GetFiles(a[1], "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Where((f, i) => i % 7 == 0).ToList(); int id = int.Parse(a[2]), count = int.Parse(a[3]); int[] at = { 15, 30, 60 }; var off = new List<float>[] { new(), new(), new() }; var rnd = new Random(5); var still = new List<float>();
            for (int k = 0, tries = 0; k < count && tries < count * 6; tries++)
            {
                var m = Moment.Load(ok[rnd.Next(ok.Count)]); if (m.MaxX != Main.maxTilesX || m.MaxY != Main.maxTilesY) continue; m.Put(p, bp); bp.Stop(); foreach (var q in Main.npc) q.active = false; foreach (var q in Main.projectile) q.active = false; Hands = () => new Inputs();
                for (int i = 0; i < 40; i++) { p.immune = true; p.immuneTime = 60; p.statLife = p.statLifeMax2; tick(); foreach (var q in Main.npc) q.active = false; }
                if (p.velocity.Y != 0f || p.wet) continue; NPC n = null;
                for (int z = 0; z < 60 && n == null; z++) { int x = (int)(p.Center.X / 16) + (rnd.Next(2) * 2 - 1) * rnd.Next(8, 26), y = (int)(p.Center.Y / 16) + rnd.Next(-12, 12); if (Collision.SolidCollision(new Vector2(x * 16 - 30, y * 16 - 60), 60, 58) || !Grid.Solid(x, y)) continue; int w = NPC.NewNPC(null, x * 16, y * 16 - 2, id); n = Main.npc[w]; n.target = 0; }
                if (n == null) continue; k++; int who = n.whoAmI; for (int i = 0; i < 20 + rnd.Next(60); i++) { p.immune = true; p.immuneTime = 60; tick(); }
                for (int rep = 0; rep < 4 && n.active && n.type == id; rep++)
                {
                    foreach (var q in Main.npc) if (q.whoAmI != who) q.active = false; fore.See(p, LoopHands.Stats, 0, 0); var g = at.Select(z => fore.Guess(z).FirstOrDefault(q => q.who == who)).ToArray(); var from = n.position;
                    for (int t = 1; t <= 60 && n.active; t++) { p.immune = true; p.immuneTime = 60; p.statLife = p.statLifeMax2; n.life = n.lifeMax; tick(); foreach (var q in Main.npc) if (q.whoAmI != who) q.active = false; int j = Array.IndexOf(at, t); if (j >= 0) { off[j].Add(Vector2.Distance(n.position, new Vector2(g[j].x, g[j].y))); if (j == 2) still.Add(Vector2.Distance(n.position, from)); } }
                }
            }
            float Mid(List<float> l, double q) { l.Sort(); return l.Count == 0 ? -1 : l[(int)((l.Count - 1) * q)]; }
            Console.WriteLine($"RESULT foresee {id} {Lang.GetNPCNameValue(id)} n {off[0].Count} off after 15/30/60 ticks: middle {Mid(off[0], .5):0.0} {Mid(off[1], .5):0.0} {Mid(off[2], .5):0.0} | 9 in 10 under {Mid(off[0], .9):0} {Mid(off[1], .9):0} {Mid(off[2], .9):0} | it moved {Mid(still, .5):0}");
            Hands = null;
        }
        /// <summary>land file count: pieces of this world to practise in, half from hell, half from the caves. Gear is filled in later.</summary>
        public static void Land(string[] a)
        {
            using var w = new BinaryWriter(File.Create(a[1])); int count = int.Parse(a[2]); var rnd = new Random(Main.worldID); const int W = 200, H = 150;
            for (int k = 0; k < count; k++)
            {
                bool hell = k % 2 == 0; int x0 = rnd.Next(60, Main.maxTilesX - W - 60), y0 = hell ? Main.maxTilesY - 45 - H - rnd.Next(0, 30) : rnd.Next((int)Main.rockLayer - 40, Main.UnderworldLayer - H + 30);
                w.Write(0x4C414E44); w.Write(x0); w.Write(y0); w.Write(W); w.Write(H); w.Write(hell ? 1 : 0); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) w.Write(Code(x0 + x, y0 + y));
            }
            Console.WriteLine($"RESULT land {count}");
        }
        static ushort Code(int x, int y)
        {
            Tile t = Main.tile[x, y]; int c = 0;
            if (t.HasTile && !t.IsActuated)
            {
                if (Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]) c = t.IsHalfBlock ? 2 : t.Slope != 0 ? 2 + (int)t.Slope : 1;
                else if (Main.tileSolidTop[t.TileType] && (Main.tileSolid[t.TileType] || t.TileFrameY == 0)) c = t.Slope != 0 ? 7 + (int)t.Slope : 7;
            }
            if (t.LiquidAmount > 0) c += t.LiquidType == LiquidID.Lava ? 32 : 16;
            if (t.HasTile && !t.IsActuated && TileID.Sets.TouchDamageHot[t.TileType]) c += 64;
            return (ushort)(c | t.LiquidAmount << 8);
        }
    }

    public class LoopHands : Terraria.ModLoader.ModPlayer
    {
        public static readonly int[] Hurts = new int[9]; public static bool On; public static int Said; public static MoveStats Stats = MoveStats.Default;
        public override void PostUpdateRunSpeeds() => Stats = new MoveStats { MaxRun = Player.maxRunSpeed, AccRun = Math.Max(Player.accRunSpeed, Player.maxRunSpeed), Accel = Player.runAcceleration, Slow = Player.runSlowdown };
        public override void SetControls()
        {
            if (Trace.Hands == null || Player.whoAmI != Main.myPlayer) return; Inputs io = Trace.Hands() ?? new Inputs();
            Player.controlLeft = io.Dir < 0; Player.controlRight = io.Dir > 0; Player.controlJump = io.Jump; Player.controlDown = io.Down; Player.controlUp = false; Player.controlUseItem = io.Use; Player.controlUseTile = false; Player.controlHook = Player.controlMount = Player.controlThrow = false; Player.delayUseItem = false; Player.mouseInterface = false;
            if (io.Aim is Vector2 a) { Main.mouseX = (int)(a.X - Main.screenPosition.X); Main.mouseY = (int)(a.Y - Main.screenPosition.Y); }
        }
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damage) { if (On) Console.WriteLine($"STRIKE {target.netID} {damage}"); }
        /// <summary>Test rig only: what a potion of this kind would be worth, before the bot learns to get one.</summary>
        readonly Queue<string> road = new();
        public override void Kill(double damage, int hitDirection, bool pvp, Terraria.DataStructures.PlayerDeathReason why) { if (why.SourceOtherIndex == 0) BotLog.Write("FELL\n    " + string.Join("\n    ", road)); if (why.SourceOtherIndex == 0) { BotLog.Map("fall top", (int)(Player.position.X / 16), Player.fallStart + 14, 16, 20); BotLog.Map("fall end", (int)(Player.position.X / 16), (int)(Player.position.Y / 16) - 8, 16, 14); } }
        int lastPlate;
        /// <summary>Test rig only: what it was doing when it set off a trap.</summary>
        public override void PostUpdate()
        {
            if (Main.GameUpdateCount % 8 == 0 && !Player.dead) { var q = Player.GetModPlayer<BotPlayer>(); var c = q.Legs.Current; road.Enqueue($"{(int)(Player.position.X / 16)},{(int)((Player.position.Y + 42) / 16)} v{Player.velocity.X:0.0},{Player.velocity.Y:0.0} x{Player.position.X/16f:0.00} fs{Player.fallStart} {Player.HeldItem.Name}/{Player.itemAnimation} mouse {Main.MouseWorld.X/16f:0.0},{Main.MouseWorld.Y/16f:0.0} {c?.Kind} {c?.From}->{c?.To} {q.Doing}"); if (road.Count > 22) road.Dequeue(); }
            var p = Player; if (Main.GameUpdateCount - lastPlate < 60 || p.whoAmI != Main.myPlayer && !Main.dedServ) return;
            int l = (int)(p.position.X / 16f), r = (int)((p.position.X + p.width - 0.1f) / 16f), t = (int)(p.position.Y / 16f), b = (int)((p.position.Y + p.height - 0.1f) / 16f);
            for (int x = l; x <= r; x++) for (int y = t; y <= b; y++)
                if (WorldGen.InWorld(x, y) && Main.tile[x, y].HasTile && Terraria.ID.TileID.Sets.IsATrigger[Main.tile[x, y].TileType] && (Main.tile[x, y].RedWire || Main.tile[x, y].BlueWire || Main.tile[x, y].GreenWire || Main.tile[x, y].YellowWire))
                {
                    lastPlate = (int)Main.GameUpdateCount; var bp = p.GetModPlayer<BotPlayer>(); var s = bp.Legs.Current;
                    BotLog.Write($"PLATE {Main.tile[x, y].TileType}/{Main.tile[x, y].TileFrameY / 18} at {x},{y} touched, body {l}-{r},{t}-{b} v {p.velocity.X:0.0},{p.velocity.Y:0.0} step {s?.Kind} {s?.From}->{s?.To} doing {bp.Doing}"); return;
                }
        }
        public static int Gift;
        public override void PreUpdateBuffs() { if (Gift > 0 && Player.position.Y / 16f > Main.UnderworldLayer) Player.AddBuff(Gift, 120); }
        public override void OnHurt(Player.HurtInfo info)
        {
            if (!On) return; var s = info.DamageSource; int k = 8;
            if (s.SourceNPCIndex >= 0) k = Main.npc[s.SourceNPCIndex].type switch { 1 => 0, 16 => 1, 59 => 2, 60 => 3, 62 => 4, 24 => 5, 25 => 6, _ => 8 }; else if (s.SourceProjectileType == 44) k = 7; else if (s.SourceOtherIndex == 2) k = 7;
            Hurts[k] += info.Damage; Console.WriteLine($"HIT {k} {info.Damage} base {info.SourceDamage} def {(int)Player.statDefense} npc {(s.SourceNPCIndex >= 0 ? Main.npc[s.SourceNPCIndex].netID + " " + Main.npc[s.SourceNPCIndex].damage + " " + Main.npc[s.SourceNPCIndex].width + "x" + Main.npc[s.SourceNPCIndex].height : "-")}");
        }
    }
}
