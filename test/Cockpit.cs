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
    /// <summary>
    /// Test rig only: a seat in the game for an assistant. The game stands still between orders, which come as lines in a file, and answers in words.
    /// look [w h] | run ticks | until event ticks | key dir jump ticks | go x y | aim x y ticks | bot on/off | set Setting value | say what | save n | load n | foes | bag | quit
    /// </summary>
    public static class Cockpit
    {
        static string dir; static long tick; static bool auto = true; static Inputs? hand; static StreamWriter o; static readonly Dictionary<string, Moment> kept = new();
        static void Say(string s) { o.WriteLine(s); }
        static string Name(NPC n) => $"{n.TypeName}#{n.whoAmI}";
        public static void Fly(string[] a, Player p, BotPlayer bp, Action tickGame)
        {
            dir = Environment.GetEnvironmentVariable("TB_SEAT") ?? "/root/cockpit"; Directory.CreateDirectory(dir); int n = 0; string inbox = dir + "/in", outbox = dir + "/out";
            File.Delete(inbox); File.WriteAllText(outbox + ".ready", "0"); Runner.ThinkTicks = 1f / 2600f; var idle = System.Diagnostics.Stopwatch.StartNew();
            while (idle.Elapsed.TotalMinutes < 50)
            {
                if (!File.Exists(inbox)) { System.Threading.Thread.Sleep(20); continue; }
                string[] lines; try { lines = File.ReadAllLines(inbox); File.Delete(inbox); } catch { continue; }
                idle.Restart(); n++; using (o = new StreamWriter(outbox + "." + n)) foreach (var l in lines) { try { if (!Do(l.Trim(), p, bp, tickGame)) return; } catch (Exception e) { Say("ERROR " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); } }
                File.WriteAllText(outbox + ".ready", n.ToString());
            }
        }
        static void Step(Player p, BotPlayer bp, Action t) { Before(p); if (!auto) bp.Hand = hand ?? new Inputs(); else bp.Hand = null; t(); tick++; After(p); trail.Enqueue(p.Center / 16f); if (trail.Count > 600) trail.Dequeue(); }
        static bool Do(string l, Player p, BotPlayer bp, Action t)
        {
            var q = l.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (q.Length == 0) return true; float F(int i, float d) => q.Length > i && float.TryParse(q[i], System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
            Say("> " + l);
            switch (q[0])
            {
                case "pic": Picture(p, bp, (int)F(1, 70), (int)F(2, 40)); break;
                case "guess": Predict(p, (int)F(1, 60)); break;
                case "path": { var L = bp.Legs; Say($"{L.Steps.Count - L.Index} steps to go, goal {L.Goal}: " + string.Join(" ", L.Steps.Skip(L.Index).Take(24).Select(s => $"{s.Kind}>{s.To.X},{s.To.Y}"))); break; }
                case "why": { var fi = bp.Fighter; Say($"thinks carrying on costs {fi.Belief:0.00} of its life ({Main.GameUpdateCount - fi.BeliefAt} ticks ago), not dodging because \"{fi.Shy}\", nearest {Near(p)}"); foreach (var s in BotLog.Recent.TakeLast((int)F(1, 8))) Say("  " + s); break; }
                case "births": foreach (var s in births.TakeLast((int)F(1, 30))) Say("  " + s); break;
                case "tally": foreach (var kv in fate.OrderByDescending(z => z.Value)) Say($"  {kv.Value,4} {kv.Key}"); break;
                case "feel": Feel(p); break;
                case "odds": Odds(p, bp, (int)F(1, 25)); break;
                case "give": p.GetItem(0, new Item((int)F(1, 0), (int)F(2, 1)), GetItemSettings.InventoryUIToInventorySettings); Say("given"); break;
                case "planks": { var b = (Core.Bosses.WallBridge)typeof(HellRun).GetField("done", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(bp.Job); int n = 0; for (int x = Math.Min(b.From, b.To) + 12; x < Math.Max(b.From, b.To) - 12; x++) { int g = (int)F(1, 1); if ((x % 10) < g) { int y = b.DeckAt(x); Main.tile[x, y].ClearTile(); WorldGen.PlaceTile(x, y, TileID.Platforms, true, true); n++; } } Say($"{n} planks"); break; }
                case "hands": { NPC z = Main.npc.Where(n => n.active && n.type == NPCID.VoodooDemon).OrderBy(n => Vector2.Distance(n.Center, p.Center)).FirstOrDefault(); Say($"   {p.HeldItem.Name} anim {p.itemAnimation} use {p.controlUseItem} aim {(Main.MouseWorld.X - p.Center.X) / 16:0},{(Main.MouseWorld.Y - p.Center.Y) / 16:0} arrows {Pack.Count(p, i => i.ammo == AmmoID.Arrow)} flying {Main.projectile.Count(q => q.active && q.arrow && q.friendly)} long {bp.Fighter.LongShots} near {bp.Fighter.Nearest?.TypeName} {(z == null ? "" : $"demon {Where(p, z)} life {z.life} safe {HellRun.DollSafe(z)} shoot {HellRun.Shoot(z)} line {Collision.CanHitLine(p.position, p.width, p.height, z.position, z.width, z.height)}")} hurt {p.statLife}"); break; }
                case "spawn": Say("spawned #" + NPC.NewNPC(null, (int)p.Center.X + (int)(F(2, 0) * 16), (int)p.Center.Y + (int)(F(3, 0) * 16), (int)F(1, 66))); break;
                // hard: what the game does the moment the Wall falls. The conversion of the world runs on a thread of its own: how many ticks pass until it is through?
                case "hard":
                {
                    int hallow() { int c = 0; for (int x = 0; x < Main.maxTilesX; x += 4) for (int y = 0; y < Main.maxTilesY; y += 4) if (Main.tile[x, y].HasTile && TileID.Sets.Hallow[Main.tile[x, y].TileType]) c++; return c; }
                    Main.hardMode = false; var w = System.Diagnostics.Stopwatch.StartNew(); int gap = (int)F(1, 0), seenGo = -1, k = 0; WorldGen.StartHardmode();
                    for (; k < 200000 && (k < 3 || WorldGen.IsGeneratingHardMode); k++) { if (WorldGen.IsGeneratingHardMode && seenGo < 0) seenGo = k; if (k < 4 || k % 200 == 0) Say($"  +{k}: converting {WorldGen.IsGeneratingHardMode}, {w.ElapsedMilliseconds} ms, hallow {hallow()}"); Step(p, bp, t); if (gap > 0) System.Threading.Thread.Sleep(gap); }
                    Say($"  began at +{seenGo}, through at +{k}, {w.ElapsedMilliseconds} ms, hallow {hallow()}, next dice {Main.rand.Next(100000)} {WorldGen.genRand.Next(100000)}"); break;
                }
                case "quit": File.WriteAllText(dir + "/out.ready", "end"); return false;
                case "look": Look(p, bp, (int)F(1, 40), (int)F(2, 18)); break;
                case "foes": Foes(p, F(1, 2500)); break;
                case "bag": Say(string.Join(", ", p.inventory.Where(i => !i.IsAir).Select(i => $"{i.Name}{(i.stack > 1 ? " x" + i.stack : "")}"))); Say("wearing " + string.Join(", ", p.armor.Where(i => i != null && !i.IsAir).Select(i => i.Name)) + $"; buffs {string.Join(", ", p.buffType.Where(b => b > 0).Select(b => BuffID.Search.GetName(b)))}"); break;
                case "bot": auto = q[1] == "on"; hand = null; Say("the bot is " + (auto ? "steering" : "off, hands on")); break;
                case "set": typeof(Tune).GetField(q[1]).SetValue(null, F(2, 0)); break;
                case "save": { var m = new Moment(330); m.Take(p, bp, 0); kept[q[1]] = m; Say("kept"); break; }
                case "load": kept[q[1]].Put(p, bp); Say("back there"); Brief(p, bp); break;
                case "key": auto = false; hand = new Inputs { Dir = (int)F(1, 0), Jump = F(2, 0) > 0, Down = F(2, 0) < 0 }; Go(p, bp, t, (int)F(3, 30), null); break;
                case "aim": auto = false; hand = new Inputs { Aim = new Vector2(F(1, 0) * 16 + 8, F(2, 0) * 16 + 8), Use = true }; Go(p, bp, t, (int)F(3, 30), null); break;
                case "go": auto = true; bp.Start(new SpotGoal((int)F(1, 0), (int)F(2, 0), 2)); Go(p, bp, t, (int)F(3, 1800), "arrive"); break;
                case "run": Go(p, bp, t, (int)F(1, 60), null); break;
                case "until": Go(p, bp, t, (int)F(2, 3600), q[1]); break;
                default: Say("?"); break;
            }
            return true;
        }
        /// <summary>Lets time pass, and stops for what was asked, for a death, and tells what happened on the way.</summary>
        static void Go(Player p, BotPlayer bp, Action t, int ticks, string until)
        {
            var known = new HashSet<int>(Main.npc.Where(n => n.active).Select(n => n.whoAmI * 1000 + n.type % 1000)); int life = p.statLife, from = p.statLife; string doing = bp.Doing; int told = 0; int logs = BotLog.Recent.Count; string last = BotLog.Recent.LastOrDefault();
            for (int k = 0; k < ticks; k++)
            {
                bool was = p.dead; Step(p, bp, t); string stop = null;
                foreach (NPC n in Main.ActiveNPCs)
                {
                    int id = n.whoAmI * 1000 + n.type % 1000; if (!known.Add(id) || n.friendly) continue;
                    if (n.type == NPCID.VoodooDemon) { Say($"  +{k}: a VOODOO DEMON {Where(p, n)}"); if (until == "voodoo") stop = "voodoo"; }
                    else if (until == "spawn") { Say($"  +{k}: new {Name(n)} {Where(p, n)}"); stop = "spawn"; }
                }
                if (p.statLife < life - 3 && told++ < 12) Say($"  +{k}: lost {life - p.statLife}, now {p.statLife}, while {bp.Doing}; nearest {Near(p)}");
                if (until == "hurt" && p.statLife < life - 3) stop = "hurt"; life = p.statLife;
                if (bp.Doing != doing) { doing = bp.Doing; if (until == "change") stop = "change: " + doing; }
                if (BotLog.Recent.LastOrDefault() is string z && z != last) { last = z; if (!z.Contains("plan") && !z.Contains("goal") && told++ < 25) Say($"  +{k}: \"{z}\""); }
                if (p.dead && !was) stop = "DEAD"; if (until == "arrive" && bp.Mode != BotMode.Running) stop = "arrived";
                if (stop != null) { Say($"  stopped after {k + 1}: {stop}"); break; }
            }
            Brief(p, bp);
        }
        static string Near(Player p) { NPC n = Main.npc.Where(n => n.active && !n.friendly && n.damage > 0).OrderBy(n => Vector2.Distance(n.Center, p.Center)).FirstOrDefault(); return n == null ? "nobody" : Name(n) + " " + Where(p, n); }
        static string Where(Player p, Entity e) { var d = (e.Center - p.Center) / 16f; return $"{Math.Abs(d.X):0} {(d.X < 0 ? "left" : "right")} {Math.Abs(d.Y):0} {(d.Y < 0 ? "up" : "down")}, going {e.velocity.X:0.0},{e.velocity.Y:0.0}"; }
        static void Brief(Player p, BotPlayer bp)
        {
            Spot s = Runner.Where(p); Say($"tick {tick} at {s.X},{s.Y} v {p.velocity.X:0.0},{p.velocity.Y:0.0} {(p.velocity.Y == 0 ? "standing" : "in the air")}{(p.lavaWet ? " IN LAVA" : p.wet ? " in water" : "")} life {p.statLife}/{p.statLifeMax2} def {p.statDefense} breath {p.breath} {(Main.dayTime ? "day" : "night")} {Main.time / 3600:0.0}h | doing: {bp.Doing}{(bp.Legs?.Current is { } c ? $" [{c.Kind} {c.From.X},{c.From.Y}->{c.To.X},{c.To.Y}]" : "")} | {Main.npc.Count(n => n.active && !n.friendly)} monsters about");
        }
        static void Foes(Player p, float within)
        {
            foreach (NPC n in Main.npc.Where(n => n.active && !n.friendly && Vector2.Distance(n.Center, p.Center) < within).OrderBy(n => Vector2.Distance(n.Center, p.Center)).Take(24))
                Say($"  {Name(n)} {Where(p, n)}, life {n.life}/{n.lifeMax}, hits for {Math.Max(1, n.damage - p.statDefense / 2)}, {(Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height) ? "in sight" : "behind something")}{(Math.Abs(n.Center.X - p.Center.X) < 960 && Math.Abs(n.Center.Y - p.Center.Y) < 540 ? "" : ", off screen")}");
            foreach (Projectile z in Main.projectile.Where(z => z.active && z.hostile && Vector2.Distance(z.Center, p.Center) < 700).Take(10)) Say($"  shot {z.Name} {Where(p, z)}");
        }
        static void Look(Player p, BotPlayer bp, int w, int h)
        {
            Brief(p, bp); Spot s = Runner.Where(p); var at = new Dictionary<(int, int), char>(); int k = 0; var key = new List<string>();
            foreach (NPC n in Main.npc.Where(n => n.active && !n.friendly).OrderBy(n => Vector2.Distance(n.Center, p.Center)))
            { int x = (int)(n.Center.X / 16), y = (int)(n.Center.Y / 16); if (Math.Abs(x - s.X) > w || Math.Abs(y - s.Y) > h) continue; char c = (char)('A' + k++ % 26); at[(x, y)] = c; key.Add($"{c} {Name(n)} {n.life}hp"); }
            for (int y = s.Y - h; y <= s.Y + h; y++)
            {
                var b = new System.Text.StringBuilder();
                for (int x = s.X - w; x <= s.X + w; x++)
                {
                    if (!Grid.InBounds(x, y)) { b.Append('?'); continue; } Tile t = Main.tile[x, y];
                    b.Append(x >= s.X && x <= s.X + 1 && y <= s.Y && y > s.Y - 3 ? '@' : at.TryGetValue((x, y), out char c) ? c : Grid.Platform(x, y) ? '=' : Grid.Hurts(x, y) ? '!' : Grid.Solid(x, y) ? '#' : Grid.Lava(x, y) ? '~' : Grid.Wet(x, y) ? 'w' : t.HasTile ? ',' : ' ');
                }
                Say($"{y,5} |{b}|");
            }
            Say($"      columns {s.X - w}..{s.X + w}, @ is me, # solid, = platform, ~ lava, w water, ! hurts"); if (key.Count > 0) Say("  " + string.Join("; ", key));
        }
    
        static readonly Queue<Vector2> trail = new(); static readonly List<string> births = new(); static readonly Dictionary<string, int> fate = new();
        struct Seen { public int Type; public long Born; public Vector2 First, Last; public float Life, Near; public bool Sight; public int TimeLeft; public string Name; } static readonly Seen[] seen = new Seen[Main.maxNPCs];
        static void Before(Player p) { for (int i = 0; i < seen.Length; i++) { NPC n = Main.npc[i]; if (seen[i].Type != 0 && n.active) { seen[i].Last = (n.Center - p.Center) / 16f; seen[i].Life = n.life; seen[i].TimeLeft = n.timeLeft; } } }
        /// <summary>Who came and who went, and how: killed, or gone because it was too far off for too long.</summary>
        static void After(Player p)
        {
            for (int i = 0; i < seen.Length; i++)
            {
                NPC n = Main.npc[i]; ref Seen s = ref seen[i];
                if (s.Type != 0 && (!n.active || n.type != s.Type))
                {
                    string how = n.active ? "turned into " + n.TypeName : n.life <= 0 ? "killed" : s.TimeLeft <= 2 ? "timed out, off screen for long" : "gone, too far off"; string k = $"{s.Name}: {how}{(s.Sight ? "" : ", never in sight")}"; fate[k] = fate.GetValueOrDefault(k) + 1;
                    births.Add($"[{tick}] {s.Name}#{i} {how} after {(tick - s.Born) / 60}s, came at {s.First.X:0},{s.First.Y:0}, nearest {s.Near:0}, last at {s.Last.X:0},{s.Last.Y:0}, {(s.Sight ? "was" : "never")} in sight"); s.Type = 0;
                }
                if (n.active && !n.friendly && n.damage > 0 && s.Type == 0) { s = new Seen { Type = n.type, Born = tick, First = (n.Center - p.Center) / 16f, Near = 9999, Name = n.TypeName }; }
                if (s.Type != 0 && n.active) { s.Near = Math.Min(s.Near, Vector2.Distance(n.Center, p.Center) / 16f); if (!s.Sight && tick % 5 == 0) s.Sight = Vector2.Distance(n.Center, p.Center) < 960 && Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height); }
            }
        }
        /// <summary>What a body would sense: ground, ceiling, walls, danger, and which ways are open.</summary>
        static void Feel(Player p)
        {
            Spot s = Runner.Where(p); int down = 0, up = 0, l = 0, r = 0; while (down < 60 && !Grid.Support(s.X, s.Y + 1 + down) && !Grid.Support(s.X + 1, s.Y + 1 + down)) down++; while (up < 60 && !Grid.Blocks(s.X, s.Y - 3 - up) && !Grid.Blocks(s.X + 1, s.Y - 3 - up)) up++;
            while (l < 80 && !Grid.Blocks(s.X - 1 - l, s.Y) && !Grid.Blocks(s.X - 1 - l, s.Y - 1)) l++; while (r < 80 && !Grid.Blocks(s.X + 2 + r, s.Y) && !Grid.Blocks(s.X + 2 + r, s.Y - 1)) r++;
            float lava = 999; Point at = default; for (int x = s.X - 40; x <= s.X + 40; x++) for (int y = s.Y - 30; y <= s.Y + 40; y++) if (Grid.InBounds(x, y) && Grid.Lava(x, y)) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(s.X, s.Y)); if (d < lava) { lava = d; at = new Point(x, y); } }
            float load = 0; foreach (NPC n in Main.npc) if (n.active && !n.friendly && Math.Abs(n.Center.X - p.Center.X) < 2016 && Math.Abs(n.Center.Y - p.Center.Y) < 1134) load += n.npcSlots;
            Say($"floor {down} below, ceiling {up} above, open {l} left and {r} right, nearest lava {(lava > 900 ? "none" : $"{lava:0} away at {at.X},{at.Y}")}, depth {s.Y} of {Main.maxTilesY} (hell from {Main.UnderworldLayer}), monster load {load:0.0}, potion {(p.potionDelay > 0 ? p.potionDelay / 60 + "s" : "ready")}, holding {p.HeldItem.Name}");
        }
        /// <summary>Along the bridge: out of what the game would place while it stands there, how much is the hell kind, how much can fly to it, and how much of that comes from above the deck.</summary>
        static void Odds(Player p, BotPlayer bp, int step)
        {
            var b = bp.Job is HellRun h ? typeof(HellRun).GetField("done", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(h) as Core.Bosses.WallBridge : null; Spot me = Runner.Where(p);
            bool all = step >= 100; int lo = all ? 420 : b == null ? me.X : Math.Min(b.From, b.To) + 10, hi = all ? Main.maxTilesX - 420 : b == null ? me.X : Math.Max(b.From, b.To) - 10; if (all) b = null; var rnd = new Random(5); Say("   column deck | placed at all | hell kind | can reach me | on top of that not from below | open air above");
            for (int x = lo; x <= hi; x += step)
            {
                int y = all ? Main.maxTilesY - 166 : b == null ? me.Y : b.DeckAt(x) - 1; if (all) { int z = 0; while (z < 20 && !(Grid.Solid(x, y - z) == false && Grid.Solid(x, y - z - 2) == false)) z++; y -= z; } var air = Flood(x, y - 1, 100, 70, out int x0, out int y0, out int w, out int hh); int tries = 0, placed = 0, hell = 0, reach = 0, above = 0;
                for (int r = 0; r < 3000; r++)
                {
                    int gx = -1, gy = -1;
                    for (int m = 0; m < 50 && gx < 0; m++)
                    {
                        int a = rnd.Next(x - 84, x + 84), c = rnd.Next(y - 47, y + 47); if (!Grid.InBounds(a, c) || c >= Main.maxTilesY - 5 || Hard(a, c)) continue; if (Main.wallHouse[Main.tile[a, c].WallType]) continue;
                        for (int n = c; n < y + 47 && n < Main.maxTilesY - 2; n++) if (Hard(a, n)) { if (a < x - 62 || a > x + 62 || n < y - 35 || n > y + 35) { gx = a; gy = n; } break; }
                        if (gx >= 0) for (int q = gx - 1; q < gx + 1 && gx >= 0; q++) for (int z = gy - 3; z < gy; z++) if (Hard(q, z) || Grid.Lava(q, z)) { gx = -1; break; }
                    }
                    tries++; if (gx < 0) continue; placed++; if (gy <= Main.maxTilesY - 190) continue; hell++; int ix = gx - x0, iy = gy - 2 - y0; if (ix < 0 || iy < 0 || ix >= w || iy >= hh || !air[ix, iy]) continue; reach++; if (gy < y + 4) above++;
                }
                int up = 0; while (up < 60 && !Grid.Blocks(x, y - 3 - up)) up++;
                Say($"   {x,5} {y,5} | {100 * placed / tries,3}% | {100 * hell / tries,3}% | {100 * reach / tries,3}% | {100 * above / tries,3}% | {up}");
            }
        }
        static bool Hard(int x, int y) { Tile t = Main.tile[x, y]; return t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType]; }
        /// <summary>Everywhere a flyer two tiles wide and three high can get to from here.</summary>
        static bool[,] Flood(int sx, int sy, int rx, int ry, out int x0, out int y0, out int w, out int h)
        {
            x0 = sx - rx; y0 = sy - ry; w = 2 * rx + 1; h = 2 * ry + 1; int X0 = x0, Y0 = y0; var ok = new bool[w, h]; var q = new Queue<Point>();
            bool Free(int x, int y) { if (!Grid.InBounds(x + 1, y + 1) || !Grid.InBounds(x, y - 1)) return false; for (int i = 0; i < 2; i++) for (int j = -1; j < 2; j++) if (Grid.Solid(x + i, y + j) && !Grid.Platform(x + i, y + j)) return false; return true; }
            for (int d = 0; d < 6 && q.Count == 0; d++) if (Free(sx, sy - d)) { q.Enqueue(new Point(sx, sy - d)); ok[rx, ry - d] = true; }
            while (q.Count > 0) { var c = q.Dequeue(); foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int a = c.X + dx, e = c.Y + dy, i = a - X0, j = e - Y0; if (i < 0 || j < 0 || i >= w || j >= h || ok[i, j] || !Free(a, e)) continue; ok[i, j] = true; q.Enqueue(new Point(a, e)); } }
            return ok;
        }
        static void Predict(Player p, int ticks)
        {
            var stats = p.GetModPlayer<BotPlayer>().Legs.Stats; var f = new Foresight(); f.See(p, stats, 0, 0); foreach (var g in f.Guess(ticks)) { NPC n = Main.npc[g.who]; Say($"  {Name(n)} in {ticks} ticks at {(g.x + n.width / 2 - p.Center.X) / 16:0},{(g.y + n.height / 2 - p.Center.Y) / 16:0} from here, if I stand still"); }
        }
        /// <summary>Everything a picture needs, for a script to draw: the tiles, who is where and going where, the way it came and the way it wants to go.</summary>
        static void Picture(Player p, BotPlayer bp, int w, int h)
        {
            Spot s = Runner.Where(p); using var f = new StreamWriter(dir + "/pic.txt"); f.WriteLine($"{s.X - w} {s.Y - h} {2 * w + 1} {2 * h + 1}");
            for (int y = s.Y - h; y <= s.Y + h; y++) { var b = new System.Text.StringBuilder(); for (int x = s.X - w; x <= s.X + w; x++) { if (!Grid.InBounds(x, y)) { b.Append('?'); continue; } Tile t = Main.tile[x, y]; b.Append(Grid.Platform(x, y) ? '=' : Grid.Hurts(x, y) || Main.tile[x, y].HasTile && TileID.Sets.TouchDamageHot[t.TileType] ? '!' : Grid.Solid(x, y) ? (Ore.IsTile(t.TileType) ? 'o' : '#') : Grid.Lava(x, y) ? '~' : Grid.Wet(x, y) ? 'w' : t.HasTile ? (t.TileType == TileID.Heart ? 'h' : TileID.Sets.BasicChest[t.TileType] ? 'c' : t.TileType == TileID.Pots ? 'p' : ',') : t.WallType > 0 ? '.' : ' '); } f.WriteLine(b); }
            f.WriteLine($"P {p.Center.X / 16} {p.Center.Y / 16} {p.velocity.X} {p.velocity.Y} {p.statLife}/{p.statLifeMax2}");
            foreach (NPC n in Main.npc) if (n.active && !n.friendly && Vector2.Distance(n.Center, p.Center) < 2400) f.WriteLine($"N {n.Center.X / 16} {n.Center.Y / 16} {n.velocity.X} {n.velocity.Y} {n.width / 16f} {n.height / 16f} {n.TypeName.Replace(' ', '_')} {n.life}");
            foreach (Projectile z in Main.projectile) if (z.active) f.WriteLine($"S {z.Center.X / 16} {z.Center.Y / 16} {z.velocity.X} {z.velocity.Y} {(z.hostile ? 1 : 0)}");
            f.WriteLine("T " + string.Join(" ", trail.Where((_, i) => i % 4 == 0).Select(v => $"{v.X:0.0},{v.Y:0.0}"))); var L = bp.Legs; f.WriteLine("W " + string.Join(" ", L.Steps.Skip(L.Index).Take(80).Select(q => $"{q.To.X + 1},{q.To.Y - 1}"))); Say("drawn");
        }
    }
}
