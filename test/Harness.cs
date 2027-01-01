using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TerraBot.Core;

namespace TerraBot
{
    public class HarnessCommand : ModCommand
    {
        public override string Command => "t";
        public override CommandType Type => CommandType.Console;
        static MethodInfo upd = typeof(Main).GetMethod("DoUpdateInWorld", BindingFlags.NonPublic | BindingFlags.Instance);
        static System.Collections.Generic.Dictionary<string,int> tally = new(); static int errs; static System.Collections.Generic.HashSet<string> seenErr = new();
        public static bool Mobs = true, Slow;

        /// <summary>What the client counts on screen to know which biome it is in. Until 30 December the rig left this out, and no corruption, crimson or jungle ever sent its own monsters.</summary>
        internal static void Biomes(Player p)
        {
            if (Main.GameUpdateCount % 20 != 0 || p.whoAmI != 0) return;
            int cx = (int)(p.Center.X / 16), cy = (int)(p.Center.Y / 16), evil = 0, crim = 0, holy = 0, jungle = 0, snow = 0, sand = 0, shroom = 0, meteor = 0, dungeon = 0, stones = 0;
            for (int x = Math.Max(1, cx - 84); x < Math.Min(Main.maxTilesX - 1, cx + 85); x++) for (int y = Math.Max(1, cy - 61); y < Math.Min(Main.maxTilesY - 1, cy + 62); y++)
            {
                Tile t = Main.tile[x, y]; if (!t.HasTile) continue; int k = t.TileType;
                evil += TileID.Sets.CorruptBiome[k]; crim += TileID.Sets.CrimsonBiome[k]; holy += TileID.Sets.HallowBiome[k]; jungle += TileID.Sets.JungleBiome[k]; snow += TileID.Sets.SnowBiome[k]; sand += TileID.Sets.SandBiome[k]; shroom += TileID.Sets.MushroomBiome[k];
                if (k == TileID.Meteorite) meteor++; if (k == TileID.Tombstones) stones++; else if (k == TileID.Sunflower) stones--; if (Main.tileDungeon[k]) dungeon++;
            }
            int h = Math.Max(0, holy - evil - crim), e = Math.Max(0, evil - holy), c = Math.Max(0, crim - holy);
            { var sm = Main.SceneMetrics; sm.EvilTileCount = e; sm.BloodTileCount = c; sm.HolyTileCount = h; sm.JungleTileCount = jungle; sm.SnowTileCount = snow; sm.SandTileCount = sand; }
            p.ZoneCorrupt = e >= Terraria.SceneMetrics.CorruptionTileThreshold; p.ZoneCrimson = c >= Terraria.SceneMetrics.CrimsonTileThreshold; p.ZoneHallow = h >= Terraria.SceneMetrics.HallowTileThreshold; p.ZoneJungle = jungle >= Terraria.SceneMetrics.JungleTileThreshold && cy < Main.maxTilesY - 200;
            // Seven gravestones close together: night's monsters come by day as well. The rig did without until 31 December.
            if (Core.Tune.Biomes > 1f) { bool g0 = p.ZoneGraveyard; p.ZoneGraveyard = stones >= Terraria.SceneMetrics.GraveyardTileThreshold; if (p.ZoneGraveyard && !g0) BotLog.Write($"graveyard: {stones / 4} stones around {cx},{cy}", true); }
            p.ZoneSnow = snow >= Terraria.SceneMetrics.SnowTileThreshold; p.ZoneDesert = sand >= Terraria.SceneMetrics.DesertTileThreshold; p.ZoneGlowshroom = shroom >= Terraria.SceneMetrics.MushroomTileThreshold; p.ZoneMeteor = meteor >= Terraria.SceneMetrics.MeteorTileThreshold;
            p.ZoneDungeon = dungeon >= 250 && cy > Main.worldSurface && Main.wallDungeon[Main.tile[cx, cy].WallType]; int wall = Main.tile[cx, cy].WallType;
            p.ZoneUndergroundDesert = p.ZoneDesert && cy > Main.worldSurface && (WallID.Sets.Conversion.Sandstone[wall] || WallID.Sets.Conversion.HardenedSand[wall]);
        }

        /// <summary>Stands and shoots at one spot. For the weapon test.</summary>
        sealed class Gunner : IRaw { public Vector2 At; public bool Hold = true; public Runner Legs { get; } = new(); public bool Finished => false; public string Doing => "testing a weapon"; public Inputs Tick(Player p, in MoveStats stats, bool sync) => new Inputs { Aim = At, Use = Hold && (p.HeldItem.autoReuse || p.HeldItem.channel || p.releaseUseItem) }; }
        public static int MeterHits; public static long MeterHurt;
        public class Meter : ModPlayer { public override void OnHitNPC(NPC target, NPC.HitInfo hit, int done) { MeterHits++; MeterHurt += done; } }
        sealed class Puppet : IRaw { public Inputs Now; public Runner Legs { get; } = new(); public bool Finished => false; public string Doing => "held by the keys"; public Inputs Tick(Player p, in MoveStats stats, bool sync) => Now; }
        /// <summary>A job that only walks to a column, so that all the picking up on the way is live.</summary>
        sealed class Walker : IJob { readonly int x; public Walker(int x) { this.x = x; } public Runner Legs { get; } = new(); public bool Finished { get; private set; } public string Doing => "walking"; public Inputs Tick(Player p, in MoveStats stats, bool sync) { Legs.Stats = stats; Legs.Synchronous = sync; if (Legs.Want is not CaveGoal) Legs.Begin(new CaveGoal(x, Runner.Where(p).Y)); var io = Legs.Tick(p); Finished = Math.Abs(p.Center.X / 16f - x) < 4f; return io; } }
        static void Tick()
        {
            if (Slow) System.Threading.Thread.Sleep(1);
            Player p = Main.player[0];
            Liquid.curMaxLiquid = 25000; Liquid.cycles = 10;   // the client sets these from its quality settings; without them no water ever moves
            Main.hasFocus = true; Main.ignoreErrors = false; p.active = true; Main.gameMenu = false; Main.blockInput = false; Main.drawingPlayerChat = false;
            Main.screenPosition = p.Center - new Vector2(960, 540);
            Main.LocalPlayer.mouseInterface = false;
            Prof.start = Prof.N;
            try { upd.Invoke(Main.instance, new object[] { Stopwatch.StartNew() }); if (Prof.On) { Prof.Mark("l looks of tiles, rest", Prof.at); Prof.Mark("= whole update", Prof.start); } }
            catch (TargetInvocationException e) { errs++; var l = e.InnerException.ToString().Split((char)10); string k = l.Length > 1 ? l[1] : l[0]; if (seenErr.Add(k)) Console.WriteLine("ERR " + e.InnerException.GetType().Name + string.Join(" <", l.Skip(1).Take(4).Select(q => q.Trim().Split(" in ")[0]))); }
            if (global::TerraBot.Stubs.Convert) { global::TerraBot.Stubs.Convert = false; WorldGen.smCallBack(1); }
            if (!Mobs) foreach (var n in Main.npc) if (n.active && !n.friendly) n.active = false;
        }

        public override void Action(CommandCaller c, string input, string[] a)
        {
            Action job = null; job = () => { Main.OnTickForThirdPartySoftwareOnly -= job;
            try { Run(a); } catch (Exception e) { Console.WriteLine("FAIL " + e.ToString().Replace("\n", " / ")); }
            Console.WriteLine("TESTDONE"); }; Main.OnTickForThirdPartySoftwareOnly += job;
        }

        // ---- checkpoints: the world file plus what the player carries, and the finished bridge if there is one ----
        static string Home => Environment.GetEnvironmentVariable("TB_HOME") ?? "/root";
        static FieldInfo F(object o, string n) => o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        static void Snap(Player p, string name)
        {
            string dir = Home + "/checkpoints/" + name; System.IO.Directory.CreateDirectory(dir);
            var w = new List<string> { $"P {p.position.X} {p.position.Y} {p.statLife} {p.statLifeMax} {p.ConsumedLifeCrystals} {Main.dayTime} {Main.time}" };
            void It(string k, Item[] a) { for (int i = 0; i < a.Length; i++) if (a[i] != null && !a[i].IsAir) w.Add($"{k} {i} {a[i].type} {a[i].stack} {a[i].prefix}"); }
            It("I", p.inventory); It("A", p.armor); It("M", p.miscEquips); if (p.GetModPlayer<BotPlayer>().Job is HellRun { Scout: true }) w.Add("S");
            if (p.GetModPlayer<BotPlayer>().Job is HellRun h && F(h, "done").GetValue(h) is Core.Bosses.WallBridge b)
                w.Add($"B {b.From} {b.To} {F(b, "dir").GetValue(b)} {string.Join(",", (int[])F(b, "floors").GetValue(b))}");
            int net = Main.netMode; Terraria.IO.WorldFile.SaveWorld(false, true); Main.netMode = net;
            string wp = Main.ActiveWorldFileData.Path; System.IO.File.Copy(wp, dir + "/w.wld", true);
            string tw = System.IO.Path.ChangeExtension(wp, ".twld"); if (System.IO.File.Exists(tw)) System.IO.File.Copy(tw, dir + "/w.twld", true);
            System.IO.File.WriteAllLines(dir + "/p.txt", w); Console.WriteLine($"RESULT snapshot {name}");
        }
        static void Restore(Player p, string name)
        {
            Core.Bosses.WallBridge bridge = null;
            foreach (var i in p.inventory) i.TurnToAir(); scouting = false;
            foreach (var l in System.IO.File.ReadAllLines(Home + "/checkpoints/" + name + "/p.txt"))
            {
                var q = l.Split(' ');
                if (q[0] == "P") { p.position = new Vector2(float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture)); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); p.statLifeMax = int.Parse(q[4]); p.ConsumedLifeCrystals = int.Parse(q[5]); p.statLife = int.Parse(q[3]); Main.dayTime = bool.Parse(q[6]); Main.time = double.Parse(q[7]); }
                else if (q[0] == "S") scouting = true;
                else if (q[0] is "I" or "A" or "M") { var a = q[0] == "I" ? p.inventory : q[0] == "A" ? p.armor : p.miscEquips; a[int.Parse(q[1])] = new Item(int.Parse(q[2]), int.Parse(q[3]), int.Parse(q[4])); }
                else if (q[0] == "B")
                {
                    bridge = new Core.Bosses.WallBridge(); F(bridge, "origin").SetValue(bridge, int.Parse(q[1])); F(bridge, "edge").SetValue(bridge, int.Parse(q[2])); F(bridge, "dir").SetValue(bridge, int.Parse(q[3]));
                    // Preserve the complete older 900-tile routes on 600-tile builds.
                    F(bridge,"floors").SetValue(bridge,q[4].Split(',').Select(int.Parse).ToArray());
                }
            }
            if (bridge != null) { Trips.Hell(); var h = (HellRun)p.GetModPlayer<BotPlayer>().Job; F(h, "done").SetValue(h, bridge); F(h, "column").SetValue(h, bridge.From); }
        }

        static bool scouting;
        /// <summary>
        /// The save-state gym. gym STAGE MINUTES REPS SETTINGS/SETTINGS... on a saved moment of a whole game (see "save"): plays only that piece, today's bot (b) and every
        /// set of settings (1, 2, ...) from the same spot with the same first dice. caves: until it leaves for hell. down: until the bridge is done. hunt: until the Wall is beaten.
        /// </summary>
        static void Gym(string[] a)
        {
            BotLog.Quiet = true; string name = System.IO.Path.GetFileName(Main.SavePath.TrimEnd('/')), dir = Home + "/b/" + name, wp = Main.ActiveWorldFileData.Path; System.IO.Directory.CreateDirectory(dir);
            string snap = Main.ActiveWorldFileData.SeedText + "-" + (a[1] == "course" ? "down" : a[1] == "loot" ? "hunt" : a[1]); var arms = new List<string> { "" }; if (a.Length > 4) arms.AddRange(a[4].Split('/')); int reps = int.Parse(a[3]);
            var was = typeof(Tune).GetFields().Where(f => f.FieldType == typeof(float) && !f.IsLiteral && !f.IsInitOnly).ToDictionary(f => f, f => f.GetValue(null));
            for (int r = 0; r < reps; r++) for (int k = 0; k < arms.Count; k++)
            {
                int arm = (k + r) % arms.Count;
                // Every play in a process of its own (test/run.sh sets these). In one process whoever came later played worse: the same settings three times gave 89, 78 and 77 of 98 hunts.
                if (Environment.GetEnvironmentVariable("TB_ARM") is { Length: > 0 } only && only != $"{arm} {r}") continue;
                Main.rand = new Terraria.Utilities.UnifiedRandom(r * 7919 + 13); _ = WorldGen.genRand; WorldGen._genRand = new Terraria.Utilities.UnifiedRandom(r * 7919 + 13);
                System.IO.File.Copy($"{Home}/checkpoints/{snap}/w.wld", wp, true); System.IO.File.Copy($"{Home}/checkpoints/{snap}/w.twld", System.IO.Path.ChangeExtension(wp, ".twld"), true);
                Main.gameMenu = true; Main.netMode = 2; Terraria.IO.WorldFile.LoadWorld(false); Main.netMode = 0; Main.gameMenu = false;
                foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false; foreach (var q in Main.projectile) q.active = false; foreach (var i in Main.item) i.active = false;
                Main.bloodMoon = false; Main.eclipse = false; Main.wofNPCIndex = -1; Deathbed.Clear(); Surface.Clear(); NPC.setFireFlyChance(); BotLog.Recent.Clear(); tally.Clear(); seenFirst.Clear();
                foreach (var f in was) f.Key.SetValue(null, f.Value); Environment.SetEnvironmentVariable("TB_SET", arms[arm]); gymSay = $"GYM {snap} {(arm == 0 ? "b" : arm.ToString())} {r}";
                try { Run(new[] { "from", a[2], snap, "gym", a[1] }); } catch (Exception e) { Console.WriteLine("FAIL " + e.ToString().Replace("\n", " / ")); }
                BotLog.Write(Arrows.Say(), true);
                BotLog.Close(); System.IO.File.Copy(System.IO.Path.Combine(Main.SavePath, "TerraBot-log.txt"), $"{dir}/{(arm == 0 ? "b" : arm.ToString())}-{snap}-{r}.log", true);
            }
            gymSay = null;
        }
        static string gymSay;
        /// <summary>Practice for getting around: a hook, blocks, no monsters, and eight places in the caves to reach one after the other, the same for everyone.</summary>
        static Goal[] Course(Player p)
        {
            if (!Zip.IsHook(p.miscEquips[4])) p.miscEquips[4] = new Item(ItemID.AmethystHook); p.inventory[49] = new Item(ItemID.StoneBlock, 400); p.statLife = p.statLifeMax;
            var dice = new Random(Main.ActiveWorldFileData.Seed); var goals = new List<Goal>(); Spot at = Runner.Where(p);
            for (int k = 0; k < 200000 && goals.Count < 8; k++)
            {
                int x = at.X + dice.Next(-110, 111), y = Math.Clamp(at.Y + dice.Next(-70, 71), (int)Main.worldSurface + 5, Main.UnderworldLayer - 80); if (x < 300 || x > Main.maxTilesX - 300 || Math.Abs(x - at.X) + Math.Abs(y - at.Y) < 45) continue;
                bool ok = Grid.Solid(x, y + 1) && Grid.Solid(x + 1, y + 1) && !Grid.Hurts(x, y + 1) && !Grid.Hurts(x + 1, y + 1); for (int h = -1; h < 5 && ok; h++) for (int i = -2; i < 4; i++) ok &= Main.tile[x + i, y - Math.Max(0, h)].LiquidAmount == 0 && (i < 0 || i > 1 || !Grid.Blocks(x + i, y - Math.Max(0, h)));
                if (ok) { goals.Add(new SpotGoal(x, y)); at = new Spot(x, y); }
            }
            return goals.ToArray();
        }
        /// <summary>Has this piece of the game been played? caves, down or hunt.</summary>
        static bool Through(string stage, BotPlayer bp) => stage == "course" ? bp.Mode != BotMode.Running : stage == "caves" ? bp.Job is HellRun : stage == "loot" ? Main.hardMode && bp.Mode != BotMode.Running : stage == "down" ? bp.Job is HellRun h && F(h, "done").GetValue(h) != null : Main.hardMode;

        /// <summary>At home right after the Wall, with molten gear and the Pwnhammer as gifts.</summary>
        static void After(Player p, BotPlayer bp, string snap, bool raw = false, string bare = null)
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(5); foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false; foreach (var q in Main.projectile) q.active = false; foreach (var it in Main.item) it.active = false; Deathbed.Clear();
            Restore(p, snap); p.dead = false; Main.hardMode = true; Main.dayTime = true; Main.time = 3600; Main.bloodMoon = false; WorldGen.altarCount = 0;
            if (raw) { Molten.Forges.Clear(); p.statLife = p.statLifeMax2; bp.Later.Clear(); bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null; return; }   // as the Wall left it, in hell, nothing given
            int[] set = { ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves }; if (bare == null || bare.Contains("mail")) for (int i = 0; i < 3; i++) p.armor[i].SetDefaults(set[i]);
            if (bare != null && bare.Contains("plate")) { int[] pl = { ItemID.PlatinumHelmet, ItemID.PlatinumChainmail, ItemID.PlatinumGreaves }; for (int i = 0; i < 3; i++) p.armor[i].SetDefaults(pl[i]); }
            // bare: only what a real game has by then, the pickaxe and the hammer. "bow", "mail" and "plate" give one thing more.
            foreach (int gift in bare != null ? bare.Contains("bow") ? new[] { (int)ItemID.MoltenPickaxe, ItemID.Pwnhammer, ItemID.MoltenFury } : new[] { (int)ItemID.MoltenPickaxe, ItemID.Pwnhammer } : new[] { (int)ItemID.MoltenPickaxe, ItemID.Pwnhammer, ItemID.MoltenFury, ItemID.IronAnvil, ItemID.Furnace, ItemID.WorkBench }) if (!p.HasItem(gift)) { Stash.TossOne(p); p.GetItem(0, new Item(gift), GetItemSettings.NPCEntityToPlayerInventorySettings); }
            if (p.statLifeMax < 300) { p.statLifeMax = 300; p.ConsumedLifeCrystals = 10; } p.statLife = p.statLifeMax2;
            // deep: down in hell, where the pickaxe gets made, instead of at home
            if (bare == null || !bare.Contains("deep")) p.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 44); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); bp.Later.Clear(); bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null;
        }
        static void Settings()
        {
            foreach (var kv in (Environment.GetEnvironmentVariable("TB_SET") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            { var q = kv.Split('='); typeof(Tune).GetField(q[0]).SetValue(null, float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture)); }
        }
        static bool pooled;
        static void PutPool(BotPlayer bp)
        {
                // The lava pool behind rock from a real report, put right in front of the bridge.
                if (Environment.GetEnvironmentVariable("TB_POOL") != null && !pooled && bp.Job is HellRun { Building: { Length: >= 40 } pl } && pl.DeckAt(pl.To) > 100)
                {
                    pooled = true; int e = pl.To, dk = pl.DeckAt(pl.To), pd = Math.Sign(pl.To - pl.From);
                    string[] rows = { "#####......,......###", "#####LLLLLLLLLLLLLL##", "######LLLLLLLLLLLLL##", "#######LLLLLLLLLLLL##", "########LLLLLLLLLLLL#", "#########LLLLLLLLLL##", "##########LLLLLLLLL##", "###########LLLLLLL###", "############LLLLL#..#", "##############L##....", "#################....", "##################..." };
                    for (int rr = 0; rr < rows.Length; rr++) for (int cc = 0; cc <= 20; cc++)
                    {
                        int px = e + (17 - cc) * pd, py = dk - rows.Length + rr; Tile pt = Main.tile[px, py]; pt.ClearEverything();
                        if (rows[rr][cc] == '#') { pt.HasTile = true; pt.TileType = TileID.Ash; }
                        else if (rows[rr][cc] == 'L') { pt.LiquidAmount = 255; pt.LiquidType = LiquidID.Lava; }
                    }
                    BotLog.Write($"test: pool put at edge {e},{dk}");
                }
        }
        /// <summary>With TB_CMD set, run that by itself and quit. No typing into the console, so it works from any script.</summary>
        public static void Auto(string cmd)
        {
            int n = 0; Action go = null;
            go = () => { if (++n < 20) return; Main.OnTickForThirdPartySoftwareOnly -= go; Keep(); try { if (cmd != "make") Run(cmd.Split(' ')); } catch (Exception e) { Console.WriteLine("FAIL " + e.ToString().Replace("\n", " / ")); } Console.WriteLine("TESTDONE"); Console.Out.Flush(); BotLog.Close(); Environment.Exit(0); };
            Main.OnTickForThirdPartySoftwareOnly += go;
        }

        /// <summary>A world just made, put aside for the other games on it (test/run.sh). Whole or not at all: others may be looking.</summary>
        static void Keep()
        {
            if (Environment.GetEnvironmentVariable("TB_KEEP") is not { Length: > 0 } dir || System.IO.Directory.Exists(dir)) return;
            string wp = Main.ActiveWorldFileData.Path, half = dir + "." + Environment.ProcessId; System.IO.Directory.CreateDirectory(half); System.IO.File.Copy(wp, half + "/w.wld");
            string tw = System.IO.Path.ChangeExtension(wp, ".twld"); if (System.IO.File.Exists(tw)) System.IO.File.Copy(tw, half + "/w.twld");
            try { System.IO.Directory.Move(half, dir); } catch (System.IO.IOException) { System.IO.Directory.Delete(half, true); }
        }

        static Player Make()
        {
            Main.netMode = 0; Main.myPlayer = 0;
            Main.screenWidth = 1920; Main.screenHeight = 1080;
            var p = new Player { name = "Bot", whoAmI = 0, active = true };
            Main.player[0] = p;
            p.statLifeMax = 100; p.statLife = 100;
            for (int i = 0; i < p.inventory.Length; i++) p.inventory[i] ??= new Item();
            p.inventory[0].SetDefaults(ItemID.CopperShortsword); p.inventory[1].SetDefaults(ItemID.CopperPickaxe); p.inventory[2].SetDefaults(ItemID.CopperAxe);
            // For trying one thing on purpose instead of waiting for a chest to have it.
            int gift = 30; foreach (string g in (Environment.GetEnvironmentVariable("TB_GIVE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) { var q = g.Split(':'); p.inventory[gift++] = new Item(int.Parse(q[0]), q.Length > 1 ? int.Parse(q[1]) : 1); }
            p.Spawn(PlayerSpawnContext.SpawningIntoWorld);
            BotLog.Open();
            if (int.TryParse(Environment.GetEnvironmentVariable("TB_OFF"), out int off)) { int ox = Main.spawnTileX + off; p.position = new Vector2(ox * 16, (Grid.SurfaceY(ox) - 4) * 16); p.fallStart = (int)(p.position.Y / 16); }
            Main.BestiaryUI ??= (Terraria.GameContent.UI.States.UIBestiaryTest)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Terraria.GameContent.UI.States.UIBestiaryTest));
            return p;
        }

        /// <summary>Where the chests of a fresh world are and what they would fetch, for statistics.</summary>
        static void Chests()
        {
            using var w = new System.IO.StreamWriter(System.IO.Path.Combine(Main.SavePath, "chests.txt"));
            w.WriteLine($"W {Main.maxTilesX} {Main.maxTilesY} {Main.spawnTileX} {Main.spawnTileY} {(int)Main.worldSurface} {(int)Main.rockLayer} {Main.dungeonX}");
            foreach (var c in Main.chest)
            {
                if (c == null || c.item == null) continue; Tile t = Main.tile[c.x, c.y]; long sale = 0, coins = 0; bool boom = false; var names = new List<string>();
                foreach (var i in c.item) { if (i == null || i.IsAir) continue; names.Add(i.Name.Replace(' ', '_') + "x" + i.stack); if (i.IsACoin) coins += i.value / 5 * i.stack; else sale += i.value / 5 * i.stack; boom |= i.type is ItemID.Bomb or ItemID.Dynamite or ItemID.Grenade; }
                w.WriteLine($"C {t.TileType} {t.TileFrameX / 36} {t.WallType} {c.x} {c.y} {Grid.SurfaceY(c.x)} {(Chest.IsLocked(c.x, c.y) ? 1 : 0)} {sale} {coins} {(boom ? 1 : 0)} {string.Join(",", names)}");
            }
            foreach (int t in new[] { 166, 167, 168, 965 }) { var it = new Item(t); Console.WriteLine($"PRICE {it.Name} {it.value} use {it.useTime} anim {it.useAnimation} auto {it.autoReuse} speed {it.shootSpeed} boost {it.tileBoost}"); }
            foreach (int who in new[] { NPCID.Merchant, NPCID.Demolitionist }) if (Terraria.ModLoader.NPCShopDatabase.TryGetNPCShop(Terraria.ModLoader.NPCShopDatabase.GetShopName(who), out var sh)) foreach (var e in sh.ActiveEntries) Console.WriteLine($"SHOP {who} {e.Item.Name} {e.Item.value} if {string.Join("/", e.Conditions.Select(c => c.Description.Value))}");
            Console.WriteLine("RESULT chests done");
        }

        /// <summary>
        /// Many short tests in one server: multi label minutes mode from-rep to-rep checkpoint,checkpoint,... [seconds]
        /// Reloads the checkpoint's world in place, so nothing is spent on starting the game again.
        /// </summary>
        public static bool StockHunt;
        static bool Demons => Environment.GetEnvironmentVariable("TB_DEMONS") != null;
        static void Multi(string[] a)
        {
            BotLog.Quiet = true; string label = a[1], outDir = Home + "/b/" + label; System.IO.Directory.CreateDirectory(outDir);
            var sw = Stopwatch.StartNew(); double max = a.Length > 7 ? double.Parse(a[7]) : 1e9;
            for (int r = int.Parse(a[4]); r <= int.Parse(a[5]); r++)
                foreach (string snap in a[6].Split(','))
                {
                    if (sw.Elapsed.TotalSeconds > max) { Console.WriteLine($"RESULT stopped, out of time at {snap}-{r}"); return; }
                    double t0 = sw.Elapsed.TotalSeconds;
                    string wp = Main.ActiveWorldFileData.Path;
                    Main.rand = new Terraria.Utilities.UnifiedRandom(r * 7919 + 13);
                    System.IO.File.Copy($"{Home}/checkpoints/{snap}/w.wld", wp, true);
                    System.IO.File.Copy($"{Home}/checkpoints/{snap}/w.twld", System.IO.Path.ChangeExtension(wp, ".twld"), true);
                    Main.gameMenu = true; Main.netMode = 2;
                    Terraria.IO.WorldFile.LoadWorld(false);
                    Main.netMode = 0; Main.gameMenu = false;
                    foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false;
                    foreach (var q in Main.projectile) q.active = false;
                    foreach (var i in Main.item) i.active = false;
                    Main.bloodMoon = false; Main.eclipse = false; Main.wofNPCIndex = -1; Deathbed.Clear(); BotLog.Recent.Clear(); tally.Clear();
                    double t1 = sw.Elapsed.TotalSeconds;
                    StockHunt=a[3]=="paired" && (r%2==0)==(int.Parse(a[8])%2==0);
                    string[] command=a[3]=="paired"
                        ? new[]{"from",a[2],snap,"measure",(((r-1)/2)*17).ToString()}
                        : new[]{"from",a[2],snap,a[3]};
                    try { Run(command); } catch (Exception e) { Console.WriteLine("FAIL " + e.ToString().Replace("\n", " / ")); }
                    StockHunt=false;
                    BotLog.Close();
                    System.IO.File.Copy(System.IO.Path.Combine(Main.SavePath, "TerraBot-log.txt"), $"{outDir}/{snap}-{r}.log", true);
                    System.IO.File.WriteAllText($"{outDir}/{snap}-{r}.txt", $"load {t1 - t0:0.0}s run {sw.Elapsed.TotalSeconds - t1:0.0}s\n");
                }
            Console.WriteLine("RESULT multi done");
        }

        /// <summary>
        /// arena label fights enemy:count,enemy:count... seconds checkpoint: drops the bot in random caves of that world (or hell, for h in front of
        /// the enemy) with full life and the enemies nearby. The same fight number is the same cave and the same start every time.
        /// </summary>
        static void Arena(string[] a)
        {
            BotLog.Quiet = true; string dir = Home + "/b/" + a[1]; System.IO.Directory.CreateDirectory(dir);
            System.IO.File.Copy($"{Home}/checkpoints/{a[5]}/w.wld", Main.ActiveWorldFileData.Path, true);
            foreach (string foe in a[3].Split(','))
            {
                var q = foe.Split(':'); bool hell = q[0].StartsWith("h_"), weak = q[0].StartsWith("w_"), night = q[0].StartsWith("n_") || weak, drown = q[0] == "drown", shaft = q[0].StartsWith("p_"); int type = drown ? 0 : NPCID.Search.GetId(hell || night || shaft ? q[0][2..] : q[0]), count = int.Parse(q[1]);
                int dead = 0, lost = 0, kills = 0, secs = 0, n0 = 0, n = int.Parse(a[2]); var st = new int[8]; int ar0 = 0; double real = 0; var clock = Stopwatch.StartNew();
                for (int k = 0; k < n; k++)
                {
                    if (k % 25 == 0) { Main.gameMenu = true; Main.netMode = 2; Terraria.IO.WorldFile.LoadWorld(false); Main.netMode = 0; Main.gameMenu = false; }
                    foreach (var e in Main.npc) if (!e.townNPC) e.active = false;
                    foreach (var e in Main.projectile) e.active = false;
                    foreach (var e in Main.item) e.active = false;
                    Main.bloodMoon = false; Main.dayTime = !night; Main.time = 5000; Deathbed.Clear();
                    Player p = Make(); Restore(p, a[5]); var bp = p.GetModPlayer<BotPlayer>(); bp.Runner.Synchronous = true; Runner.ThinkTicks = 1f / 2600f;
                    var rnd = new Random(1000 + k); int cx = 0, cy = 0;
                    for (int tries = 0; tries < 200000; tries++)
                    {
                        int x = rnd.Next(400, Main.maxTilesX - 400), y = hell ? rnd.Next(Main.UnderworldLayer + 20, Main.maxTilesY - 60) : rnd.Next((int)Main.rockLayer + 20, Main.UnderworldLayer - 120), open = 0; bool ok = Grid.Solid(x, y + 1) && Grid.Solid(x + 1, y + 1);
                        for (int h = 0; h < 5 && ok; h++) ok = !Main.tile[x, y - h].HasTile && !Main.tile[x + 1, y - h].HasTile && Main.tile[x, y - h].LiquidAmount == 0;
                        if (drown)
                        {
                            y = rnd.Next((int)Main.worldSurface - 40, Main.UnderworldLayer - 60); ok = Grid.Solid(x, y + 1) && Grid.Solid(x + 1, y + 1);
                            for (int h = 0; h < 3 && ok; h++) for (int w = 0; w < 2; w++) ok &= !Main.tile[x + w, y - h].HasTile && Main.tile[x + w, y - h].LiquidAmount > 200 && Main.tile[x + w, y - h].LiquidType == LiquidID.Water;
                            if (!ok) continue; cx = x; cy = y; break;
                        }
                        if (night)
                        {
                            x = Main.spawnTileX + rnd.Next(-300, 300); y = Grid.SurfaceY(x) - 1; if (!Grid.InBounds(x, y) || Grid.Wet(x, y) || Grid.Solid(x, y) || Grid.Solid(x + 1, y) || !Grid.Solid(x, y + 1)) continue; cx = x; cy = y; break;
                        }
                        if (!ok) continue;
                        for (int i = -14; i <= 14; i += 2) for (int j = 1; j <= 10; j += 2) if (Grid.InBounds(x + i, y - j) && !Grid.Solid(x + i, y - j)) open++;
                        if (open < 38) continue;
                        cx = x; cy = y; break;
                    }
                    if (shaft)
                    {
                        // At the bottom of a narrow shaft with its feet in water, the potion just gone, and something coming down after it.
                        for (int x = cx - 8; x <= cx + 9; x++) for (int y = cy - 14; y <= cy + 14; y++) { var c = Main.tile[x, y]; c.ClearEverything(); if (x < cx - 1 || x > cx + 1 || y > cy || y < cy - 9) { c.HasTile = true; c.TileType = TileID.Stone; } else if (y >= cy - 1) c.LiquidAmount = 255; }
                    }
                    p.position = new Vector2(cx * 16 + 6, (cy + 1) * 16 - 42); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); p.statLife = p.statLifeMax; p.immuneTime = 0;
                    if (drown) { p.breath = p.breathMax * 4 / 10; Trips.Strong(); } else if (night) { if (weak) { p.statLifeMax = 100; p.ConsumedLifeCrystals = 0; for (int i = 0; i < 50; i++) if (p.inventory[i].damage > 0 || p.inventory[i].healLife > 0) p.inventory[i].TurnToAir(); for (int i = 0; i < 10; i++) p.armor[i].TurnToAir(); p.inventory[0].SetDefaults(ItemID.CopperPickaxe); p.inventory[1].SetDefaults(ItemID.WoodenBow); p.inventory[2].SetDefaults(ItemID.CopperAxe); p.inventory[3].SetDefaults(ItemID.WoodenArrow); p.inventory[3].stack = 200; } p.statLife = p.statLifeMax * 65 / 100; Trips.Strong(); } else Trips.Hell();
                    for (int i = 0; i < 5; i++) Tick();
                    int made = 0; var mine = new List<int>();
                    for (int tries = 0; !drown && tries < 4000 && made < count; tries++)
                    {
                        int x = shaft ? cx - rnd.Next(0, 2) : cx + rnd.Next(-26, 27), y = shaft ? cy - 7 : cy - rnd.Next(-2, 14);
                        if (!shaft && Math.Abs(x - cx) < 12 || !Grid.InBounds(x, y) || Grid.Solid(x, y) || Grid.Solid(x + 1, y) || Grid.Solid(x, y - 1) || Grid.Solid(x + 1, y - 1) || Main.tile[x, y].LiquidAmount > 0 || !Collision.CanHitLine(p.position, 20, 42, new Vector2(x * 16, y * 16), 16, 16)) continue;
                        int id = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), x * 16 + 8, y * 16 + 8, type); if (id < 200) { made++; mine.Add(id); }
                    }
                    if (shaft) { p.statLife = Math.Min(98, p.statLifeMax2); p.AddBuff(BuffID.PotionSickness, 3000); }
                    if (made == 0 && !drown) { n0++; continue; }
                    int t = 0, hp = p.statLife, d0 = bp.Runner.Deaths, limit = 60 * int.Parse(a[4]); double c0 = clock.Elapsed.TotalSeconds;
                    for (; t < limit && bp.Runner.Deaths == d0; t++) { Tick(); { st[0]++; if (bp.Doing.StartsWith("dodging")) st[1]++; var near = mine.Where(i => Main.npc[i].active).Select(i => Main.npc[i]).OrderBy(e => Vector2.Distance(e.Center, p.Center)).FirstOrDefault(); if (near != null) { float nd = Vector2.Distance(near.Center, p.Center); bool see = Collision.CanHitLine(p.position, 20, 42, near.position, near.width, near.height); if (nd < 500 && see) { st[2]++; if (p.itemAnimation > 0 && p.HeldItem.useAmmo > 0) st[3]++; else if (p.itemAnimation > 0 && p.HeldItem.pick > 0) st[4]++; else if (p.itemAnimation > 0 && p.HeldItem.createTile >= 0) st[5]++; else if (p.itemAnimation > 0) st[6]++; else st[7]++; } } } if (p.statLife < hp) lost += hp - p.statLife; hp = p.statLife; if (drown ? p.breath >= p.breathMax * 95 / 100 : !mine.Any(i => Main.npc[i].active)) break; }
                    real += clock.Elapsed.TotalSeconds - c0; secs += t;
                    if (drown && bp.Runner.Deaths > d0 && dead < 12)
                    {
                        Console.WriteLine($"DROWNED fight {n} start {cx},{cy} after {t} ticks at {(int)(p.Center.X / 16)},{(int)(p.Center.Y / 16)}: " + string.Join(" / ", BotLog.Recent.TakeLast(4)));
                        for (int yy = cy - 14; yy <= cy + 3; yy++) { string row = ""; for (int xx = cx - 14; xx <= cx + 15; xx++) row += Grid.Blocks(xx, yy) ? '#' : Main.tile[xx, yy].LiquidAmount > 0 ? '~' : '.'; Console.WriteLine("DROWNED   " + row); }
                    }
                    if (bp.Runner.Deaths > d0) dead++;
                    kills += mine.Count(i => !Main.npc[i].active);
                }
                n -= n0; string line = $"ARENA {foe} fights {n} deaths {dead} ({100.0 * dead / n:0}%) damage {lost / (double)n:0} per fight, gone {kills / (double)(n * count):0.00}, seconds {secs / 60.0 / n:0.0}, real {real:0}s";
                line += $" | dodging {100 * st[1] / Math.Max(1, st[0])}%, in sight {100 * st[2] / Math.Max(1, st[0])}%, of that bow {100 * st[3] / Math.Max(1, st[2])}% pick {100 * st[4] / Math.Max(1, st[2])}% block {100 * st[5] / Math.Max(1, st[2])}% sword {100 * st[6] / Math.Max(1, st[2])}% idle {100 * st[7] / Math.Max(1, st[2])}%";
                Console.WriteLine("RESULT " + line); System.IO.File.AppendAllText(dir + "/arena.txt", line + "\n");
            }
        }

        [System.Runtime.InteropServices.DllImport("/tmp/mvp.so", EntryPoint = "size")] static extern int mv_size(); [System.Runtime.InteropServices.DllImport("/tmp/mvp.so", EntryPoint = "obs")] static extern int mv_obs();
        [System.Runtime.InteropServices.DllImport("/tmp/mvp.so", EntryPoint = "see")] static extern void mv_see(byte[] m, int n, float[] o); [System.Runtime.InteropServices.DllImport("/tmp/mvp.so", EntryPoint = "place")] static extern void mv_place(byte[] m, byte[] t, float[] g, int fx, int fy, int tx, int ty, uint seed); [System.Runtime.InteropServices.DllImport("/tmp/mvp.so", EntryPoint = "one")] static extern int mv_one(byte[] m, int[] k, float[] st);
        static void Run(string[] a)
        {
            if (a[0] == "chests") { Chests(); return; }
            Runner.Clock = new();
            if (a[0] == "arena") { Settings(); Arena(a); return; }
            if (a[0] == "multi") { Multi(a); return; }
            if (a[0] == "gym") { Gym(a); return; }
            if (gymSay == null && Environment.GetEnvironmentVariable("TB_DICE") is string dice && int.TryParse(dice, out _)) { _ = WorldGen.genRand; WorldGen.totalX = WorldGen.totalD = 0; WorldGen.spawnDelay = 0; Main.rand = new Terraria.Utilities.UnifiedRandom(int.Parse(dice)); WorldGen._genRand = new Terraria.Utilities.UnifiedRandom(int.Parse(dice)); NPC.setFireFlyChance(); }
            Settings(); Player p = Make();
            Mobs = !a.Contains("nomobs");
            // Parallel restores of the same world can advance in lockstep.
            // Vary only pre-restore settling time, identically for paired versions.
            int settle=120;
            if(a[0]=="from" && a.Length>4 && a[3]=="measure")settle+=int.Parse(a[4]);
            for (int i = 0; i < settle; i++) Tick();
            Console.WriteLine($"spawned {Runner.Where(p)} vel {p.velocity} surface {Grid.SurfaceY(Main.spawnTileX)}");
            var bp = p.GetModPlayer<BotPlayer>();
            bp.Runner.Synchronous = !a.Contains("async"); Slow = a.Contains("async");
            if (a[0] == "tune") { Moments.TuneRun(a, p, bp, Tick); return; }
            if (a[0] is "moments" or "walls") { Moments.Replay(a, p, bp, Tick); return; }
            if (a[0] == "evolve") { Evolve.Run(a, p, bp, Tick); return; }
            if (a[0] == "land") { Trace.Land(a); return; }
            if (a[0] == "foresee") { Mobs = true; foreach (var id in a[2].Split(',')) Trace.Foresee(new[] { a[0], a[1], id, a[3] }, p, bp, Tick); return; }
            if (a[0] == "cockpit") { if (a.Length > 1 && a[1] != "fresh") { Restore(p, a[1]); if (bp.Mode != BotMode.Running) Trips.Hell(); } else Trips.Everything(); Mobs = true; Cockpit.Fly(a, p, bp, Tick); return; }
            if (a[0] == "loop") { Mobs = true; Trace.Loop(a, p, bp, Tick); return; }
            if (a[0] == "starts") { Mobs = false; Drive = true; Trace.Starts(a, p, bp, Tick, (d, j) => { gd = d; gj = j; }); Drive = false; return; }
            if (a[0] == "trace") { Mobs = true; Drive = true; Trace.Run(a, p, bp, Tick, (d, j) => { gd = d; gj = j; }); Drive = false; return; }
            if (a[0] == "act1")
            {
                // Everything earned from scratch except the summoning item, which takes an altar it can't look for yet.
                Runner.ThinkTicks = 1f / 2600f;
                p.GetModPlayer<BotPlayer>().Runner.Synchronous = true;
                Trips.Eye();
                var b = p.GetModPlayer<BotPlayer>(); int tt = 0; Core.Bosses.EyeFight ef = null; bool gave = false; var clock = Stopwatch.StartNew();
                for (; tt < 60 * 60 * 75 && b.Mode == BotMode.Running && clock.Elapsed.TotalSeconds < 190; tt++)
                {
                    Tick();
                    if (b.Job is Core.Bosses.EyeFight now)
                    {
                        ef = now;
                        if (!gave) { gave = true; if (Pack.Slot(p, i => i.type == ItemID.SuspiciousLookingEye) < 0) p.GetItem(0, new Item(ItemID.SuspiciousLookingEye), GetItemSettings.InventoryUIToInventorySettings);
                            int bw = Pack.BowSlot(p); Console.WriteLine($"RESULT ready at {tt / 3600}min life {p.statLifeMax2} def {p.statDefense} bow {(bw < 0 ? "none" : p.inventory[bw].Name)} arrows {Pack.Count(p, i => i.ammo == AmmoID.Arrow)} torches {Pack.Count(p, i => i.type == ItemID.Torch)} dirt {Pack.Count(p, i => i.type == ItemID.DirtBlock)} deaths {b.Runner.Deaths}"); }
                    }
                }
                Console.WriteLine($"RESULT {(ef != null && ef.Won ? "WIN" : "LOSS")} at {tt / 3600}min deaths {b.Runner.Deaths} hp {p.statLife} {(ef == null ? "never fought, " + b.Doing + " " + Runner.Where(p) : ef.Doing)} | {string.Join(" | ", BotLog.Recent.TakeLast(2))}");
                return;
            }
            if (a[0] == "eye") { EyeTest(int.Parse(a[1]), a.Contains("weak")); return; }
            if (a[0] == "sunk")
            {
                // sunk snapshot trials seconds: right after the Wall, and the Pwnhammer lies deep in the lava near where it stands. Does it get it, and how long does that take?
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f;
                for (int tr = 0; tr < int.Parse(a[2]); tr++)
                {
                    p.dead = false; p.respawnTimer = 0; After(p, bp, a[1], true); Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); foreach (var it in p.inventory) if (it.type == ItemID.Pwnhammer) it.TurnToAir();
                    var at = new List<Point>(); var h0 = Runner.Where(p); for (int x = h0.X - 90; x <= h0.X + 90; x++) for (int y = Main.UnderworldLayer; y < Main.maxTilesY - 50; y++) if (Grid.InBounds(x, y) && Grid.Blocks(x, y + 1) && !Main.tile[x, y].HasTile && Core.Sunk.Over(x, y) is >= 5 and <= 22) at.Add(new Point(x, y));
                    if (at.Count == 0) { Console.WriteLine("RESULT sunk no lava here"); return; } var q = at[new Random(tr * 31 + 7).Next(at.Count)]; int over = Core.Sunk.Over(q.X, q.Y);
                    int id = Item.NewItem(null, q.X * 16, q.Y * 16, 16, 16, ItemID.Pwnhammer); Main.item[id].velocity = default; int d0 = bp.Runner.Deaths, k = 0; string by = "", lastDo = ""; var job = new Spoils(true); bp.Job = job;
                    for (; k < int.Parse(a[3]) * 60 && !job.Finished && !Spoils.Has(p); k++) { bool was = p.dead; Tick(); if (p.dead && !was) by += " " + (BotLog.Recent.LastOrDefault(l => l.Contains("died at")) ?? "").Split(" while ").Last().Split(',')[0].Replace(' ', '_') + "@" + k / 60; if (k % 900 == 0) lastDo = bp.Doing; }
                    bool got = Spoils.Has(p); int g = k; for (int m = 0; got && m < 60 * 60 && !p.dead && bp.Runner.Deaths == d0; m++, k++) { if (job.Finished) break; Tick(); }
                    Console.WriteLine($"RESULT sunk {(got ? "GOT" : "no")} {g / 60}s, {over} rows of lava, {Math.Abs(q.X - h0.X)} off, {bp.Runner.Deaths - d0} deaths{by}, then {(k - g) / 60}s to {Runner.Where(p)} life {p.statLife}, {Pack.FillerCount(p)} blocks, last {lastDo}");
                }
                return;
            }
            if (a[0] == "home")
            {
                // home snapshot trials seconds: hardmode has just begun, it stands in hell with what it had when the Wall fell. Does it get home alive, on foot?
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; int ok = 0, dead = 0; double sum = 0;
                for (int tr = 0; tr < int.Parse(a[2]); tr++)
                {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false; foreach (var q in Main.projectile) q.active = false; Deathbed.Clear();
                    Restore(p, a[1]); p.dead = false; p.statLife = p.statLifeMax2; foreach (var it in p.inventory) if (it.type is ItemID.MagicMirror or ItemID.IceMirror or ItemID.RecallPotion or ItemID.PotionOfReturn) it.TurnToAir();
                    Trips.Home(); bp.Gear = null; int d0 = bp.Runner.Deaths, k = 0; string by = ""; var to = new Spot(Main.spawnTileX, Main.spawnTileY - 1);
                    for (; k < int.Parse(a[3]) * 60; k++) { bp.Gear = null; Tick(); if (p.dead || bp.Runner.Deaths > d0) { by = BotLog.Recent.LastOrDefault(l => l.Contains("died at")) ?? ""; break; } var h = Runner.Where(p); if (Math.Abs(h.X - to.X) < 40 && h.Y < Main.worldSurface + 10) break; }
                    bool died = p.dead || bp.Runner.Deaths > d0; bool home = !died && k < int.Parse(a[3]) * 60; if (home) { ok++; sum += k / 60.0; } if (died) dead++; int at = (int)(p.Center.Y / 16);
                    Console.WriteLine($"RESULT home {(home ? "home" : died ? "died" : "not yet")} {k / 60}s row {at} {by[(by.IndexOf(" while ") + 1)..]}"); p.dead = false; p.respawnTimer = 0;
                }
                Console.WriteLine($"RESULT home {ok} of {a[2]}, died {dead}, {(ok > 0 ? sum / ok : 0):0}s"); return;
            }
            if (a[0] == "meat")
            {
                // meat snapshot hour: at home with what it had when the Wall fell, but before hardmode. Six chunks or vertebrae from the surface.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; Restore(p, a[1]); Main.hardMode = false; Main.dayTime = true; Main.time = 3600 * double.Parse(a[2]); Main.bloodMoon = false; p.statLife = p.statLifeMax2; foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false; foreach (var it in p.inventory) if (it.type is ItemID.RottenChunk or ItemID.Vertebrae) it.TurnToAir();
                p.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 44); p.velocity = default; bp.Later.Clear(); bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null; var job = new Butcher(15); bp.Job = job; int k = 0, falls = 0; string marks = ""; int had = 0;
                for (; k < 15 * 3600 && !job.Finished; k++) { bool was = p.dead; Tick(); if (p.dead && !was) falls++; int m = Harvest.Meat(p); if (m > had) { had = m; marks += $" {m}@{k / 60}"; } }
                Console.WriteLine($"RESULT meat {had} after {k / 60}s,{marks}, {falls} deaths, at {Runner.Where(p)} | {string.Join(" / ", BotLog.Recent.Where(l => l.Contains("corruption at") || l.Contains("butcher:")))}"); return;
            }
            if (a[0] == "souls")
            {
                // souls snapshot trials seconds: at home after the Wall, with molten armor, pickaxe and bow and the Pwnhammer, palladium pickaxe and orichalcum anvil. The parts for a Mechanical Worm.
                bool boss = false, queued = false; Core.Bosses.DestroyerFight kill = null; Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; int ok = 0;
                for (int tr = 0; tr < int.Parse(a[2]); tr++)
                {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false; foreach (var q in Main.projectile) q.active = false; foreach (var it in Main.item) it.active = false; Deathbed.Clear();
                    Restore(p, a[1]); p.dead = false; Main.hardMode = true; Main.dayTime = true; Main.time = 3600; Main.bloodMoon = false; WorldGen.altarCount = 0;
                    int[] set = { ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves }; for (int i = 0; i < 3; i++) p.armor[i].SetDefaults(set[i]);
                    foreach (int gift in new[] { (int)ItemID.PalladiumPickaxe, ItemID.OrichalcumAnvil, ItemID.MoltenFury, ItemID.IronAnvil, ItemID.Furnace, ItemID.WorkBench }) if (!p.HasItem(gift)) { Stash.TossOne(p); p.GetItem(0, new Item(gift), GetItemSettings.NPCEntityToPlayerInventorySettings); }
                    if (p.statLifeMax < 300) { p.statLifeMax = 300; p.ConsumedLifeCrystals = 10; } p.statLife = p.statLifeMax2;
                    p.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 44); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); bp.Later.Clear(); bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null; var kc0 = (int[])NPC.killCount.Clone(); var job = new Harvest(); bp.Job = job; if (a.Length > 4) { foreach (var it in p.inventory) if (it.type is ItemID.PalladiumPickaxe or ItemID.OrichalcumAnvil) it.TurnToAir(); p.GetItem(0, new Item(ItemID.MoltenPickaxe), GetItemSettings.NPCEntityToPlayerInventorySettings); p.GetItem(0, new Item(ItemID.Pwnhammer), GetItemSettings.NPCEntityToPlayerInventorySettings); bp.Job = new Hardrock(); bp.Later.Enqueue(job); if (a.Length > 5) { Tune.Bombard = 1f; boss = true; } p.GetItem(0, new Item(ItemID.RottenChunk, 6), GetItemSettings.NPCEntityToPlayerInventorySettings); }
                    int k = 0, falls = 0; string how = "", marks = ""; for (; k < int.Parse(a[3]) * 60 && !(boss ? kill != null && kill.Finished : job.Finished); k++)
                    {
                        bool was = p.dead; if (boss && job.Finished && !queued) { queued = true; marks += $" worm {p.HasItem(ItemID.MechanicalWorm)}@{k / 60}"; if (!p.HasItem(ItemID.MechanicalWorm)) break; foreach (var next in Coffers.Destroyer()) { bp.Later.Enqueue(next); if (next is Core.Bosses.DestroyerFight df) kill = df; } } if (boss && queued && bp.Job is Core.Bosses.DestroyerFight && !marks.Contains("box")) marks += $" box@{k / 60} with {Pack.Count(p, i => i.type == ItemID.Dynamite)} sticks, {Pack.Count(p, i => i.type == ItemID.Chest)} chests, {Pack.FillerCount(p)} blocks, {Market.Purse(p) / 10000f:0.0} gold"; Tick(); if (p.dead && !was) { falls++; how += " " + (BotLog.Recent.LastOrDefault(l => l.Contains("died at")) ?? "").Split(": ").Last().Split(',')[0].Replace(' ', '_') + "@" + k / 60; }
                        
                    }
                    bool got = p.HasItem(ItemID.MechanicalWorm); if (got) ok++; { var kl = new List<string>(); for (int b = 1; b < NPC.killCount.Length; b++) if (NPC.killCount[b] > kc0[b]) kl.Add($"{Lang.GetNPCNameValue(Item.BannerToNPC(b))} {NPC.killCount[b] - kc0[b]}"); Console.WriteLine("RESULT kills: " + string.Join(", ", kl)); } Console.WriteLine($"RESULT souls {(kill?.Won == true ? "DESTROYER" : got ? "worm" : "no")} {k / 60}s,{marks}, {Harvest.Bag(p)}, {falls} deaths{how}, at {Runner.Where(p)}, {job.Doing} | {BotLog.Recent.LastOrDefault(l => l.Contains("harvest:"))}"); if (p.dead) { p.dead = false; p.respawnTimer = 0; }
                }
                Console.WriteLine($"RESULT souls {ok} of {a[2]}"); return;
            }
            if (a[0] == "altars")
            {
                // altars snapshot trials seconds: at home after the Wall, with molten armor, pickaxe and bow and the Pwnhammer. Altars, cobalt, mythril, anvil.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; int ok = 0;
                for (int tr = 0; tr < int.Parse(a[2]); tr++)
                {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false; foreach (var q in Main.projectile) q.active = false; foreach (var it in Main.item) it.active = false; Deathbed.Clear();
                    Restore(p, a[1]); p.dead = false; Main.hardMode = true; Main.dayTime = true; Main.time = 3600; Main.bloodMoon = false; WorldGen.altarCount = 0;
                    int[] set = { ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves }; for (int i = 0; i < 3; i++) p.armor[i].SetDefaults(set[i]);
                    foreach (int gift in new[] { (int)ItemID.MoltenPickaxe, ItemID.Pwnhammer, ItemID.MoltenFury, ItemID.IronAnvil, ItemID.Furnace, ItemID.WorkBench }) if (!p.HasItem(gift)) { Stash.TossOne(p); p.GetItem(0, new Item(gift), GetItemSettings.NPCEntityToPlayerInventorySettings); }
                    if (p.statLifeMax < 300) { p.statLifeMax = 300; p.ConsumedLifeCrystals = 10; } p.statLife = p.statLifeMax2;
                    p.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 44); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); bp.Later.Clear(); bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null; var job = new Hardrock(); bp.Job = job;
                    int k = 0, falls = 0; string how = "", marks = ""; int had = 0; bool pick = false; for (; k < int.Parse(a[3]) * 60 && !job.Finished; k++)
                    {
                        bool was = p.dead; Tick(); if (p.dead && !was) { falls++; how += " " + (BotLog.Recent.LastOrDefault(l => l.Contains("died at")) ?? "").Split(": ").Last().Split(',')[0].Replace(' ', '_') + "@" + k / 60; }
                        if (job.Altars > had) { had = job.Altars; marks += $" altar{had}@{k / 60}"; } if (!pick && (p.HasItem(ItemID.CobaltPickaxe) || p.HasItem(ItemID.PalladiumPickaxe))) { pick = true; marks += $" pick@{k / 60}"; }
                    }
                    if (Hardrock.HasAnvil(p)) ok++; Console.WriteLine($"RESULT altars {(Hardrock.HasAnvil(p) ? "anvil" : "no")} {k / 60}s,{marks}, {falls} deaths{how}, ore {string.Join("/", Ore.Hard.Select(h => Ore.Bars(p, h)))} bars, at {Runner.Where(p)}, {job.Doing} | {BotLog.Recent.LastOrDefault(l => l.Contains("hardrock:"))}"); if (p.dead) { p.dead = false; p.respawnTimer = 0; }
                }
                Console.WriteLine($"RESULT altars {ok} of {a[2]}"); return;
            }
            if (a[0] == "flinch")
            {
                // flinch snapshot every seconds: on its way down while something makes it flinch every so many ticks. How far does it get?
                Settings(); Mobs = false; Runner.ThinkTicks = 1f / 15f; Restore(p, a[1]); p.statLife = p.statLifeMax2; p.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 44); p.velocity = default; bp.Later.Clear(); bp.Job = null; bp.Start(new SpotGoal(Main.spawnTileX + 60, (int)Main.rockLayer + 60, 3)); bp.Gear = null;
                var from = Runner.Where(p); int every = int.Parse(a[2]), k = 0, still = 0, lost = 0; for (; k < int.Parse(a[3]) * 60 && bp.Mode == BotMode.Running; k++) { bp.Gear = null; if (k > 0 && k % 400 == 0) bp.Runner.Forget(); if (bp.Runner.Current == null && k > 300) lost++; if (every > 0 && k % every == 0 && bp.Runner.Current == null && k > 300) F(bp, "wasInterrupted").SetValue(bp, true); if (a.Length > 4 && bp.Runner.Current == null && k > 300 && p.velocity.Y == 0f && k % 5 == 0) p.velocity.Y = -6f; var w0 = p.position; Tick(); if (p.position == w0) still++; }
                var at = Runner.Where(p); Console.WriteLine($"RESULT flinch every {a[2]}: down {at.Y - from.Y} rows in {k / 60}s, stood still {still / 60}s, without a route {lost / 60f:0.0}s, {bp.Doing}"); return;
            }
            if (a[0] == "names")
            {
                // names: every item with what matters about it, for tools/census.py
                for (int i = 1; i < ItemID.Count; i++) { var it = new Item(i); if (it.IsAir) continue; Console.WriteLine($"RESULT ITEM {i}|{it.Name}|{it.pick}|{it.axe}|{it.hammer}|{(it.useAmmo == AmmoID.Arrow ? it.damage : 0)}|{it.defense}|{(it.CountsAsClass(DamageClass.Melee) && it.pick + it.axe + it.hammer == 0 ? it.damage : 0)}|{it.maxStack}"); } return;
            }
            if (a[0] == "phone")
            {
                // phone: map colours of blocks and walls and the names of monsters, for the phone page (phone/data.json).
                var M = typeof(Terraria.Map.MapHelper); try { Terraria.Map.MapHelper.Initialize(); } catch (Exception e) { Console.WriteLine("RESULT map " + e.Message); } var fl = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public; var cl = (Color[])M.GetField("colorLookup", fl).GetValue(null); var tl = (ushort[])M.GetField("tileLookup", fl).GetValue(null); var wl = (ushort[])M.GetField("wallLookup", fl).GetValue(null); string Hex(Color c) => $"{c.R:x2}{c.G:x2}{c.B:x2}";
                System.IO.File.WriteAllText("/tmp/phone.json", "{\"tiles\":\"" + string.Join("", Enumerable.Range(0, TileID.Count).Select(i => Hex(cl[tl[i]]))) + "\",\n\"walls\":\"" + string.Join("", Enumerable.Range(0, WallID.Count).Select(i => Hex(cl[wl[i]]))) + "\",\n\"solid\":\"" + string.Join("", Enumerable.Range(0, TileID.Count).Select(i => Main.tileSolid[i] ? "1" : "0")) + "\",\n\"npcs\":" + System.Text.Json.JsonSerializer.Serialize(Enumerable.Range(0, NPCID.Count).Select(i => Lang.GetNPCNameValue(i))) + ",\n\"size\":" + System.Text.Json.JsonSerializer.Serialize(Enumerable.Range(0, NPCID.Count).Select(i => { try { var q = new NPC(); q.SetDefaults(i); return new[] { q.width, q.height, q.aiStyle, Main.npcFrameCount[i] }; } catch (Exception) { return new[] { 30, 40, 0, 1 }; } }))
                    + ",\n\"shot\":" + System.Text.Json.JsonSerializer.Serialize(Enumerable.Range(0, ProjectileID.Count).Select(i => { try { var q = new Projectile(); q.SetDefaults(i); return new[] { q.width, q.height, q.arrow ? 1 : q.aiStyle == 7 ? 2 : q.aiStyle == 16 ? 3 : 0, Main.projFrames[i] }; } catch (Exception) { return new[] { 8, 8, 0, 1 }; } }))
                    + ",\n\"held\":\"" + string.Join("", Enumerable.Range(0, ItemID.Count).Select(i => { try { var q = new Item(); q.SetDefaults(i); return q.pick > 0 ? "p" : q.axe > 0 || q.hammer > 0 ? "a" : q.useAmmo == AmmoID.Arrow ? "b" : q.useAmmo > 0 ? "g" : q.createTile >= 0 ? "t" : q.damage > 0 && !q.noUseGraphic ? "s" : "o"; } catch (Exception) { return "o"; } })) + "\"}"); Console.WriteLine($"RESULT phone {TileID.Count} {cl.Length}"); return;
            }
            if (a[0] == "well")
            {
                // well: down through flooded caves, WIDE x DEEP, with a hook and an iron pickaxe, to a place 45 rows below the water. Branden's case.
                Settings(); Mobs = false; Runner.ThinkTicks = 1f / 2600f; bp.Stop(); int go = 0; foreach (var (wide, deep) in new[] { (12, 12), (12, 22), (30, 16), (30, 26), (50, 22), (50, 34) })
                {
                    go++; int cx = Main.spawnTileX + (go % 2 == 0 ? 300 : -300) + go * 11, top = (int)Main.rockLayer + 20; Practice.Become("caves"); p.QuickSpawnItem(null, ItemID.StoneBlock, 100);
                    for (int x = cx - wide / 2 - 30; x <= cx + wide / 2 + 30; x++) for (int y = top - 30; y < top + deep + 90; y++) { Tile tw = Main.tile[x, y]; bool inside = Math.Abs(x - cx) <= wide / 2; tw.ClearTile(); tw.LiquidAmount = 0; tw.WallType = 1; if (inside && y >= top - 9 && y < top + deep) { if (y >= top) { tw.LiquidType = LiquidID.Water; tw.LiquidAmount = 255; } } else if (!(inside && Math.Abs(x - cx) < 3 && y > top - 20 && y < top)) { tw.HasTile = true; tw.TileType = TileID.Stone; } }
                    for (int x = cx - wide / 2 - 30; x <= cx + wide / 2 + 30; x++) for (int y = top - 30; y < top + deep + 90; y++) WorldGen.SquareTileFrame(x, y); for (int x = cx - 2; x <= cx + 2; x++) { Tile tw = Main.tile[x, top - 1]; tw.HasTile = true; tw.TileType = TileID.Platforms; }
                    p.Teleport(new Vector2(cx * 16, (top - 4) * 16), 1); p.velocity = Vector2.Zero; p.statLife = p.statLifeMax2; p.breath = p.breathMax; for (int k = 0; k < 30; k++) Tick(); int y0 = top + deep + 45, hang = 0, under = 0, blocks = bp.Runner.BlocksPlaced; bp.Start(new SpotGoal(cx, y0, 4)); int j = 0; for (; j < 60 * 240 && !p.dead && Core.Runner.Where(p).Y < y0 - 5 && bp.Mode == BotMode.Running; j++) { Tick(); if (Grid.HeadUnder(p)) under++; if (p.grappling[0] >= 0) hang++; }
                    Console.WriteLine($"RESULT well {wide}x{deep}: {(p.dead ? "dead" : Core.Runner.Where(p).Y >= y0 - 5 ? "down" : "not down")} {j / 60f:0.0} s, under water {under / 60f:0.0}, on the hook {hang / 60f:0.0}, row {Core.Runner.Where(p).Y - top} of {deep + 45}, blocks {bp.Runner.BlocksPlaced - blocks}, life {p.statLife}"); bp.Stop(); for (int k = 0; k < 900 && p.dead; k++) Tick();
                } return;
            }
            if (a[0] == "cross")
            {
                // cross TRIES: only the bot's turns, through hell, always the same places in a world.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; bp.Stop();
                for (int go = 1; go <= int.Parse(a[1]); go++)
                {
                    Core.Duel.Seed = go * 101 + Main.ActiveWorldFileData.Seed; Core.Duel.Begin(a.Length > 2 ? int.Parse(a[2]) : 2); if (!Core.Duel.On) continue; int k = 0, pillar = 0, high = 9999; for (; k < 60 * 300 && Core.Duel.Now < Core.Duel.Phase.Between; k++) { Tick(); if (Core.Buddy.Bot.Legs.Current?.Kind == Move.Pillar) pillar++; high = Math.Min(high, (int)(Core.Buddy.Me.position.Y / 16f)); }
                    var sc = Core.Duel.Bots; Console.WriteLine($"RESULT cross {go}: won {sc.Won} part {sc.Part:0.00} ticks {sc.Ticks} dead {sc.Dead} taken {sc.Taken} pillar {pillar} high {high - Main.UnderworldLayer}"); Core.Duel.Quit(); for (int q = 0; q < 5; q++) Tick();
                } return;
            }
            if (a[0] == "net")
            {
                // net GEAR FIGHTS [hand]: the network in the real game, or the hand-written fight with the same gear.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; bp.Stop(); Core.Brain.Gear = int.Parse(a[1]); Core.Brain.Again = false; int kn = Array.FindIndex(Core.Duel.Tests, q => q.Key == "net");
                for (int go = 0; go < int.Parse(a[2]); go++)
                {
                    Core.Duel.Begin(kn); if (!Core.Duel.On) { Console.WriteLine("RESULT net: no place"); return; } int k = 0, air = 0, hits = 0, lifeWas = 0; float top = 0f; string by = ""; for (; k < 60 * 700 && Core.Duel.Now < Core.Duel.Phase.Between; k++)
                    {
                        Tick(); var bm = Core.Buddy.Me; if (a.Length > 3 && Core.Buddy.Bot.Job is Core.Bosses.NetFight) Core.Buddy.Bot.Job = new Core.Bosses.MechFight(true) { Arena = (int)(bm.Center.X / 16f) }; if (bm.velocity.Y != 0f) air++; top = Math.Max(top, Math.Abs(bm.velocity.X)); if (bm.statLife < lifeWas - 5) hits++; lifeWas = bm.statLife;
                        if (go == 0 && k == 300) Console.WriteLine($"RESULT gear def {bm.statDefense} life {bm.statLifeMax2} bow {bm.GetWeaponDamage(bm.inventory[0])}/{bm.inventory[0].useTime} wings {bm.wingTimeMax} logic {bm.wingsLogic} run {bm.accRunSpeed} max {bm.maxRunSpeed} acc {bm.runAcceleration} slow {bm.runSlowdown} jump {Player.jumpHeight}/{Player.jumpSpeed} potion {bm.potionDelay}");
                        if (go == 0 && k % 30 == 0 && k < 1500) Console.WriteLine($"RESULT   {k} x {bm.position.X / 16:0} y {bm.position.Y / 16:0} v {bm.velocity.X:0.0},{bm.velocity.Y:0.0} wing {bm.wingTime:0} life {bm.statLife} dir {bm.controlLeft}{bm.controlRight} jump {bm.controlJump} down {bm.controlDown}");
                    }
                    var sc = Core.Duel.Bots; Console.WriteLine($"RESULT net gear {a[1]}{(a.Length > 3 ? " hand" : "")}: won {sc.Won} part {sc.Part:0.00} seconds {sc.Ticks / 60} hits {hits} taken {sc.Taken} air {100 * air / Math.Max(1, k)}% top {top:0.0} errors {errs}"); Core.Duel.Quit(); for (int q = 0; q < 5; q++) Tick();
                } return;
            }
            if (a[0] == "watch")
            {
                // watch GEAR TIMES: the movement network as one sees it from the page of the networks, five flags, again and again.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; bp.Stop(); Core.Moves.Gear = int.Parse(a[1]); Core.Brain.Again = true; Core.Moves.Monsters = a.Contains("mobs"); Core.Moves.Bots = a.Contains("five") ? 5 : a.Contains("three") ? 3 : 1; double busy5 = 0, worst5 = 0; int cnt5 = 0; var w0 = p.position; var sw5 = Stopwatch.StartNew(); Core.Duel.Begin(Array.FindIndex(Core.Duel.Tests, q => q.Key == "move")); Console.WriteLine($"RESULT begin took {sw5.ElapsedMilliseconds} ms"); if (!Core.Duel.On) { Console.WriteLine("RESULT watch: no place"); return; }
                for (int k = 0; k < 60 * 1500 && (!Core.Moves.Here.TryGetValue(Core.Moves.Label, out var tl) || tl.Fights < int.Parse(a[2])); k++) { sw5.Restart(); Tick(); if (Core.Duel.Now == Core.Duel.Phase.BotPlays) { busy5 += sw5.Elapsed.TotalMilliseconds; worst5 = Math.Max(worst5, sw5.Elapsed.TotalMilliseconds); cnt5++; } if (Core.Duel.Race.Count > 1 && Core.Duel.Clock % 600 == 1 && Core.Duel.Now == Core.Duel.Phase.BotPlays) Console.WriteLine($"RESULT  race {Core.Duel.Clock / 60}s: {string.Join(", ", Core.Duel.Standing.Select(r => $"{r.Name} {r.Got} at {r.Body.position.X / 16:0},{r.Body.position.Y / 16:0} life {r.Body.statLife} {(r.End > 0 ? r.Won ? "WON" : r.Dead ? "DEAD" : "out" : "")}"))}, seen {Core.Duel.Watched.Name}"); if (Core.Duel.Now == Core.Duel.Phase.BotPlays && Core.Duel.Clock % 1800 == 1) Console.WriteLine($"RESULT  clock {Core.Duel.Clock / 60} flag {Core.Duel.Got} at {Core.Buddy.Me.position / 16f} holds {Core.Buddy.Me.HeldItem.Name} hook {Core.Buddy.Me.miscEquips[4].Name} boots {Core.Buddy.Me.armor[3].Name}"); }
                foreach (var q in Core.Moves.Here) Console.WriteLine($"RESULT watch {q.Key}: all five {q.Value.Won} of {q.Value.Fights}, {5 * q.Value.Gone / q.Value.Fights:0.0} flags"); Core.Duel.Quit(); for (int k = 0; k < 5; k++) Tick(); Films9(); Console.WriteLine($"RESULT home again {Vector2.Distance(p.position, w0):0}, errors {errs}, a tick {busy5 / Math.Max(1, cnt5):0.00} ms, worst {worst5:0}, players left {Main.player.Count(q => q.active)}"); return;
            }
            if (a[0] == "go")
            {
                // go GEAR TRIPS: the movement network on random trips in the real game, as in practice (movelearn.py worth). Nobody else about. Same sets as there.
                Settings(); Mobs = false; int kit = int.Parse(a[1]), many = int.Parse(a[2]), good = 0, bad = 0; double secs = 0, blocks = 0; bp.Start(new ColumnGoal(100, 100000)); bp.Gear = null; for (int i = 0; i < p.armor.Length; i++) p.armor[i].TurnToAir(); int slot = 3; void Put(int item) => p.armor[slot++] = new Item(item);
                if ((kit & 1) != 0) Put(ItemID.HermesBoots); if ((kit & 8) != 0) Put(ItemID.AngelWings); if ((kit & 16) != 0) Put(ItemID.CloudinaBottle); if ((kit & 32) != 0) Put(ItemID.Tabi); if ((kit & 64) != 0) Put(ItemID.LuckyHorseshoe); if ((kit & 384) != 0) { for (int i = 0; i < 50; i++) p.inventory[i].TurnToAir(); p.inventory[0] = new Item((kit & 256) != 0 ? ItemID.MoltenPickaxe : ItemID.IronPickaxe); p.inventory[1] = new Item(ItemID.StoneBlock, 50); } else for (int i = 0; i < 50; i++) p.inventory[i].TurnToAir(); p.miscEquips[4] = new Item((kit & 2) != 0 ? ItemID.IvyWhip : (kit & 4) != 0 ? ItemID.AmethystHook : 0);
                bool mobs5 = a.Contains("mobs"); if (mobs5) { Mobs = true; Main.hardMode = true; p.armor[0] = new Item(ItemID.MoltenHelmet); p.armor[1] = new Item(ItemID.MoltenBreastplate); p.armor[2] = new Item(ItemID.MoltenGreaves); } var rnd5 = new Random(kit * 31 + 7); var say5 = new System.Text.StringBuilder(); var trail5 = new Queue<string>(); var spots5 = new List<Vector2>(); for (int go5 = 0; go5 < many;)
                {
                    int cx5 = rnd5.Next(45, Main.maxTilesX - 265), cy5 = rnd5.Next((int)(Main.maxTilesY * .22f), Main.maxTilesY - 195); bool Stand(int x, int y) { for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { int k5 = Core.Mover.Kind(x + i, y + j); if (k5 is 1 or 6 or 4 or 8 or 9 or 10 || k5 == 3 && j < 2) return false; } return Core.Mover.Kind(x, y + 3) is 1 or 2 or 3 or 8 or 9 || Core.Mover.Kind(x + 1, y + 3) is 1 or 2 or 3 or 8 or 9; }
                    int gx5 = 0, gy5 = 0, sx5 = 0, sy5 = 0; bool ok5 = false; for (int k = 0; k < 60 && !ok5; k++) { gx5 = cx5 + rnd5.Next(3, 215); gy5 = cy5 + rnd5.Next(3, 143); ok5 = Stand(gx5, gy5); } if (!ok5) continue;
                    var mover = new Core.Mover(gx5, gy5, go5 + 1); ok5 = false; int far5 = 0; for (int k = 0; k < 80 && !ok5; k++) { sx5 = cx5 + rnd5.Next(3, 215); sy5 = cy5 + rnd5.Next(3, 143); if (!Stand(sx5, sy5) || Math.Abs(sx5 - gx5) + Math.Abs(sy5 - gy5) > 260) continue; p.position = new Vector2(sx5 * 16 + 6, (sy5 + 3) * 16 - 42); mover.Map(p); far5 = mover.Way(sx5, sy5); ok5 = far5 >= 25 && far5 <= ((kit & 384) != 0 ? 260 : 180); } if (!ok5) continue;
                    go5++; spots5.Clear(); bp.Job = null; if ((kit & 384) != 0) { for (int i = 1; i < 50; i++) p.inventory[i].TurnToAir(); p.inventory[1] = new Item(ItemID.StoneBlock, 50); } p.RemoveAllGrapplingHooks(); foreach (Projectile q in Main.projectile) q.active = false; p.velocity = Vector2.Zero; p.jump = 0; p.dashDelay = 0; p.fallStart = p.fallStart2 = sy5; p.statLifeMax = 200; p.ConsumedLifeCrystals = 5; p.statLife = p.statLifeMax2; p.ClearBuff(BuffID.Burning); p.ClearBuff(BuffID.OnFire); p.breath = p.breathMax; if (mobs5) { foreach (NPC q in Main.npc) if (!q.townNPC) q.active = false; p.ConsumedLifeCrystals = 15; p.statLifeMax = 400; p.statLife = 400; p.potionDelay = 0; p.ClearBuff(BuffID.PotionSickness); p.inventory[2] = new Item(ItemID.MoltenFury); p.inventory[3] = new Item(ItemID.HealingPotion, 30); p.inventory[54] = new Item(ItemID.UnholyArrow, 999); } bool old5 = a.Contains("old"); if (old5) { bp.Job = null; bp.Start(new SpotGoal(gx5, gy5 + 2, 1)); bp.Gear = null; } else bp.Job = mover; int t5 = 0, limit5 = 60 * (12 + far5 / 5); 
                    for (; t5 < limit5 && !p.dead && !mover.Finished; t5++) { int life5 = p.statLife; float vy5 = p.velocity.Y; if (t5 % 30 == 0) spots5.Add(p.position); if (t5 % 30 == 0 && spots5.Count > 8 && spots5.Skip(spots5.Count - 8).All(v => Vector2.Distance(v, p.position) < 40f)) { Console.WriteLine($"RESULT STILL trip {go5} tick {t5} at {Runner.Where(p)} {mover.State(p)}"); spots5.Clear(); } trail5.Enqueue($"{p.position.X:0},{p.position.Y / 16f:0.0} v{p.velocity.Y:0.0} fs{p.fallStart} g{(p.grappling[0] >= 0 ? 1 : 0)}"); if (trail5.Count > 90) trail5.Dequeue(); bool lava5 = p.lavaWet, fire5 = p.onFire || p.burned; Tick(); if (p.dead && life5 > 150) Console.WriteLine("RESULT trail " + string.Join(" | ", trail5.Where((_, i) => i % 6 == 0 || i > 82))); if (p.dead) Console.WriteLine($"RESULT   died: after {t5} ticks, life {life5} speed {vy5:0.0} {(lava5 || p.lavaWet ? "LAVA" : vy5 > 9 ? "FALL" : fire5 ? "FIRE" : "OTHER")} breath {p.breath} at {Runner.Where(p)} | {BotLog.Recent.LastOrDefault()}"); if (old5 && Math.Abs(p.Center.X - (gx5 * 16 + 16)) < 24f && Math.Abs(p.Bottom.Y - (gy5 + 3) * 16) < 26f) { good++; secs += t5 / 60.0; blocks += far5; break; } if (t5 == 0 && !old5) say5.AppendLine(FormattableString.Invariant($"{kit} {mover.Corner.X} {mover.Corner.Y} {sx5 * 16 + 6} {(sy5 + 3) * 16 - 42} {gx5} {gy5} ") + string.Join(' ', mover.LastLook.Select(v => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)))); }
                    if (mover.There) { good++; secs += t5 / 60.0; blocks += far5; } else if (p.dead) bad++; if (go5 <= 12) Console.WriteLine($"RESULT  trip {go5}: {far5} blocks, {(mover.There ? "there" : p.dead ? "dead" : "too slow")} in {t5 / 60.0:0.0} s, {mover.Way((int)(p.position.X / 16), (int)((p.position.Y + 41) / 16) - 2)} left"); for (int i = 0; i < 1200 && p.dead; i++) Tick();
                }
                System.IO.Directory.CreateDirectory("/tmp/land"); System.IO.File.WriteAllText($"/tmp/land/{Main.ActiveWorldFileData.Seed}.look{kit}", say5.ToString()); Console.WriteLine($"RESULT go {(a.Contains("old") ? "OLD LEGS" : "network")+(mobs5 ? " MOBS" : "")} kit {kit}: {good} of {many} there, {bad} dead, {blocks / Math.Max(.01, secs):0.0} blocks a second, run {p.accRunSpeed} wings {p.wingTimeMax} dash {p.dashType}, errors {errs}"); return;
            }
            if (a[0] == "ground" || a[0] == "body")
            {
                // land: the ground of this test world as one number a tile, for brain/move.c.  body GEAR: the real body with random keys from many places, written down tick by tick, to check the copy against.
                Settings(); Mobs = false; System.IO.Directory.CreateDirectory("/tmp/land"); string to = $"/tmp/land/{Main.ActiveWorldFileData.Seed}"; int lw = Main.maxTilesX, lh = Main.maxTilesY;
                byte Kind(int x, int y) => Core.Mover.Kind(x, y);
                var ground = new byte[8 + lw * lh]; BitConverter.GetBytes(lw).CopyTo(ground, 0); BitConverter.GetBytes(lh).CopyTo(ground, 4); for (int y = 0; y < lh; y++) for (int x = 0; x < lw; x++) ground[8 + y * lw + x] = Kind(x, y);
                System.IO.File.WriteAllBytes(to + ".bin", ground); Console.WriteLine($"RESULT land {lw} {lh}"); if (a[0] == "ground") return;
                int set = int.Parse(a[1]); var roller = new Random(set * 77 + 5); var keys = new Puppet(); bp.Start(new ColumnGoal(100, 100000)); bp.Gear = null; bp.Job = keys; for (int i = 0; i < p.armor.Length; i++) p.armor[i].TurnToAir(); if ((set & 1) != 0) p.armor[3] = new Item(ItemID.HermesBoots); p.miscEquips[4] = new Item((set & 2) != 0 ? ItemID.DualHook : (set & 4) != 0 ? ItemID.AmethystHook : 0); if ((set & 8) != 0) p.armor[4] = new Item(ItemID.AngelWings); if ((set & 16) != 0) p.armor[5] = new Item(ItemID.CloudinaBottle); if ((set & 32) != 0) p.armor[6] = new Item(ItemID.Tabi);
                p.statLifeMax = 500; var log = new System.Text.StringBuilder(); int parts = 0; for (int tries = 0; parts < 60 && tries < 400000; tries++)
                {
                    int x = roller.Next(300, lw - 300), y = roller.Next((int)Main.worldSurface + 20, lh - 260); bool fits = true; for (int i = -1; i < 3 && fits; i++) for (int j = -1; j < 3; j++) if (Kind(x + i, y + j) != 0) { fits = false; break; } if (!fits || Kind(x, y + 3) is not (1 or 8 or 9) || Kind(x + 1, y + 3) is not (1 or 8 or 9)) continue;
                    keys.Now = default; p.RemoveAllGrapplingHooks(); foreach (Projectile q in Main.projectile) q.active = false; p.position = new Vector2(x * 16 + 6, (y + 3) * 16 - 42); p.velocity = Vector2.Zero; p.dashDelay = 0; p.fallStart = p.fallStart2 = y; for (int i = 0; i < 20; i++) { Tick(); p.statLife = 500; } if (p.dead) { Console.WriteLine("RESULT died"); break; }
                    log.AppendLine(FormattableString.Invariant($"P {p.position.X} {p.position.Y}")); int dir = 1, v = 0; for (int i = 0; i < 240; i++) { if (i % 12 == 0) { dir = roller.Next(4) == 0 ? roller.Next(3) : dir; v = roller.Next(3) == 0 ? 0 : roller.Next(8) == 0 ? 2 : 1; } int hook = i % 24 == 6 && (set & 6) != 0 ? roller.Next(1, 10) : 0; keys.Now = new Inputs { Dir = dir - 1, Jump = v == 1, Down = v == 2, Hook = hook > 0 }; if (hook > 0) { float w = new float[] { 0, 25, 50, 70, 90, -25, -50, -70, -90 }[hook - 1] * MathF.PI / 180f; keys.Now.Aim = p.Center + new Vector2(MathF.Sin(w), -MathF.Cos(w)) * 200f; } Tick(); p.statLife = 500; log.AppendLine(FormattableString.Invariant($"{dir} {v} {hook} 0 {p.position.X} {p.position.Y} {p.velocity.X} {p.velocity.Y}")); }
                    parts++;
                }
                System.IO.File.WriteAllText($"{to}.body{set}", log.ToString()); Console.WriteLine($"RESULT body {parts}, speed {p.maxRunSpeed} {p.accRunSpeed} {p.runAcceleration} {p.runSlowdown} jump {Player.jumpSpeed} {Player.jumpHeight} wings {p.wingTimeMax}, errors {errs}"); return;
            }
            if (a[0] == "sim")
            {
                // The practice world of the mod against the one of brain/move.c, same ground, same dice, same keys. Needs /tmp/mvp.so.
                int trips = int.Parse(a[1]), size = mv_size(), obs = mv_obs(); var rs = new Random(5); var m6 = new byte[size + 64]; var o1 = new float[obs]; var o2 = new float[Core.Sim.OBS]; var st6 = new float[6]; Console.WriteLine($"RESULT obs {obs} {Core.Sim.OBS}"); int same = 0, ends = 0; double worstO = 0; var all6 = new Dictionary<string, int>();
                for (int tr = 0, tries = 0; tr < trips && tries < trips * 40; tries++)
                {
                    bool mob = tr % 2 == 1; var g = new Core.Sim.Gear { run = tr % 3 == 0 ? 3 : 6, acc = .08f, js = 5.01f, jh = 15, hp = 11, wup = 7.5f, hr = tr % 4 < 2 ? 300 : 0, hs = tr % 4 < 2 ? 10 : 0, hn = tr % 4 < 2 ? 1 : 0, wings = tr % 5 == 0 ? 100 : 0, cloud = tr % 7 == 0 ? 1 : 0, ds = tr % 6 == 0 ? 16.9f : 0, dd = tr % 6 == 0 ? 20 : 0, pick = tr % 3 == 1 ? 0 : 100, swing = tr % 3 == 1 ? 0 : 18, blocks = tr % 3 == 1 ? 0 : 50, life = mob ? 400 : 0, def = mob ? 12 : 0, dps = mob ? 40 : 0, foes = mob ? 13 : 0 };
                    int x0 = rs.Next(45, Main.maxTilesX - 265), y0 = rs.Next((int)(Main.maxTilesY * .25f), Main.maxTilesY - 195); var t0 = new byte[Core.Sim.CW * Core.Sim.CH]; for (int y = 0; y < Core.Sim.CH; y++) for (int x = 0; x < Core.Sim.CW; x++) t0[y * Core.Sim.CW + x] = Core.Mover.Kind(x0 + x, y0 + y); Point S() { for (int i = 0; i < 400; i++) { int x = rs.Next(5, Core.Sim.CW - 7), y = rs.Next(5, Core.Sim.CH - 9); if (Core.Sim.Stand(t0, x, y)) return new Point(x, y); } return default; }
                    Point to = S(), fr = S(); if (to == default || fr == default) continue; var d = Core.Sim.Flood(t0, to.X, to.Y, g); if (d[fr.Y * Core.Sim.CW + fr.X] is < 20 or > 600) continue; uint sd = (uint)rs.Next(1, 1 << 30); var me = new Core.Sim(); me.Begin(t0, d, g, fr.X, fr.Y, to.X, to.Y, sd); var ga = new float[] { g.run, g.js, g.jh, g.hr, g.hs, g.hn, g.wings, g.cloud, g.ds, g.dd, 0, g.pick, g.swing, g.blocks, g.life, g.def, g.dps, g.foes }; Array.Clear(st6); mv_place(m6, t0, ga, fr.X, fr.Y, to.X, to.Y, sd); tr++; var keys = new int[5]; string off = null; int st0 = 0;
                    for (; st0 < 1200; st0++)
                    {
                        me.Look(o2); mv_see(m6, 1, o1); for (int i = 0; i < obs && off == null; i++) { double e = Math.Abs(o1[i] - o2[i]); if (e > worstO && e <= .02) worstO = e; if (e > .02) off = $"step {st0} input {i}: {o1[i]} here {o2[i]}"; } if (off != null) break;
                        if (st0 % 5 == 0) { keys[0] = rs.Next(3); keys[1] = rs.Next(3); } keys[2] = rs.Next(8) == 0 ? rs.Next(1, 10) : 0; keys[3] = rs.Next(10) == 0 ? 1 : 0; keys[4] = rs.Next(6); me.Step(keys); for (int i = 0; i < 4; i++) me.Tick(); int ov = mv_one(m6, keys, st6); if (Math.Abs(st6[5] - me.Score) > .01f) { off = $"step {st0} marks {st6[5]} here {me.Score}"; break; } if (ov != me.over) { off = $"step {st0} end {ov} here {me.over} {me.End}, life {st6[4]} {me.life}"; break; } if (ov != 0) break;
                    }
                    if (off == null) { same++; if (me.over != 0) { ends++; all6[me.over + me.End] = all6.GetValueOrDefault(me.over + me.End) + 1; } } else Console.WriteLine($"RESULT trip {tr} gear {string.Join(",", ga)}: {off}");
                }
                Console.WriteLine($"RESULT sim: {same} of {trips} the same to the end, {ends} ended, worst {worstO:0.0000}, {string.Join(", ", all6.Select(q => q.Key + " " + q.Value))}"); return;
            }
            if (a[0] == "school")
            {
                // school ROUNDS GEAR WHERE [mobs] [build]: the crowd learns here; an exam of its own at the end, on other places.
                Settings(); bp.Stop(); Core.Crowd.Dice = 7; Core.Crowd.Size = 200; Core.Moves.Gear = int.Parse(a[2]); Core.Crowd.Where = int.Parse(a[3]); Core.Moves.Monsters = a.Contains("mobs"); Core.School.Testing = true; Core.Crowd.TestWait = a.Contains("wait"); if (!Core.Crowd.Begin()) { Console.WriteLine("RESULT school: no place"); return; }
                if (a.Contains("build")) { Core.Crowd.Build(); Core.Crowd.Empty(); var c7 = Core.Crowd.Corner; void P7(int brush, int wide, int x1, int y1, int x2, int y2) { Core.Crowd.Brush = brush; Core.Crowd.Wide = wide; Core.Crowd.Paint(new Point(c7.X + x1, c7.Y + y1), true); Core.Crowd.Paint(new Point(c7.X + x2, c7.Y + y2), true); Core.Crowd.Paint(default, false); } P7(3, 3, 85, 111, 92, 111); P7(1, 3, 110, 104, 110, 108); P7(5, 1, 70, 108, 70, 108); P7(5, 1, 130, 108, 130, 108); if (a.FirstOrDefault(q => q.StartsWith("only")) is { } on8) { Core.Crowd.Empty(); foreach (var ch in on8[4..]) { if (ch == 'l') P7(3, 3, 85, 111, 92, 111); if (ch == 's') P7(3, 3, 85, 111, 87, 111); if (ch == 'w') P7(1, 3, 110, 104, 110, 108); if (ch == 'c') { P7(5, 1, 70, 108, 70, 108); P7(5, 1, 130, 108, 130, 108); } } } if (a.Contains("grade")) { for (int gg = 0; gg < 10; gg++) { Core.Moves.Gear = gg; if (!Core.Crowd.Try()) { Console.WriteLine($"RESULT grade {gg}: {Core.Crowd.Note}"); continue; } var g1 = Core.School.Try(Core.Moves.Pick, new List<Core.School.Place> { Core.Crowd.Here }, Core.Crowd.Gear, 300); Console.WriteLine($"RESULT grade {gg} {Core.Moves.Gears[gg].Name}: {g1.There:0.00} there {g1.Dead:0.00} dead"); } return; } Console.WriteLine($"RESULT lesson {Core.Crowd.Try()} {Core.Crowd.Note}"); }
                var other = new List<Core.School.Place>(); for (int k = 0; k < 4000 && other.Count < 40; k++) if (Core.Crowd.Another() is { } pl) other.Add(pl); var net0 = Core.Moves.Pick; if (a.FirstOrDefault(q => q.StartsWith("hold")) is { } hd) Core.School.Hold = int.Parse(hd[4..]) / 100f; var lesson8 = a.Contains("build") ? new List<Core.School.Place> { Core.Crowd.Here } : other; Core.School.Begin(); var w8 = Stopwatch.StartNew(); int r8 = 0; double think = 0, worst8 = 0; string said = ""; var wt = new Stopwatch();
                while (Core.School.Rounds < int.Parse(a[1]) && w8.Elapsed.TotalMinutes < 60) { if (Core.Crowd.Reviewing) { int shown = 0; while (Core.Crowd.Chosen is { } cz && shown < 9) { shown++; for (int k = 0; k < 9000 && Core.Crowd.Seen.S.t < cz.S.t; k++) Tick(); var sz = Core.Crowd.Seen.S; if (r8 < 2) Console.WriteLine($"RESULT again bot {cz.Number} {cz.S.End} {cz.S.t}: same spot {MathF.Abs(sz.x - cz.S.x) + MathF.Abs(sz.y - cz.S.y):0.0}, alike {Core.Crowd.Like(cz, 1)}/{Core.Crowd.Like(cz, -1)}"); Core.Crowd.Say(cz, cz.S.over == 2 && !a.Contains("bad") ? 1 : -1); if (r8 < 2) Console.WriteLine("RESULT " + Core.Crowd.Note); } Core.Crowd.Next(); } wt.Restart(); Tick(); worst8 = Math.Max(worst8, wt.Elapsed.TotalMilliseconds); if (Core.School.Rounds != r8) { r8 = Core.School.Rounds; var wb = Stopwatch.StartNew(); while (Core.School.Busy) System.Threading.Thread.Sleep(20); think += wb.Elapsed.TotalSeconds; Console.WriteLine($"RESULT try {r8} at {w8.Elapsed.TotalSeconds:0} s: {string.Join("  ", Core.School.All.Select(f => $"{f.Name} {100 * f.Made.DefaultIfEmpty(0).Last():0}% {f.Form:0.00}"))} {(said != Core.School.Say && r8 % Core.School.Cut == 0 ? Core.School.Say + " " + Core.School.News : "")}"); said = Core.School.Say; if (r8 == 7) { Core.School.Vote(1, 1); Core.School.Vote(2, -1); Console.WriteLine("RESULT " + Core.School.News); } if (r8 == 8) { Core.Crowd.Line(); for (int k = 0; k < 30; k++) Tick(); Core.Crowd.Say(Core.Crowd.All[0], 1); Core.Crowd.Say(Core.Crowd.All[1], -1); Console.WriteLine($"RESULT vote: {Core.Crowd.All[1].S.End} {Core.Crowd.Note}"); } } }
                var gr = Core.Crowd.Gear; var at9 = Core.School.All.MaxBy(f => f.Form).Net; var e0 = Core.School.Try(net0, other, gr, 2400); var e1 = Core.School.Try(at9, other, gr, 2400); var e2 = Core.School.Mine is { } mn ? Core.School.Try(mn, other, gr, 2400) : e0; Console.WriteLine($"RESULT school {string.Join(" ", a)}: on 40 other places, 2400 trips each: before {e0.There:0.000} there {e0.Dead:0.000} dead; best family now {e1.There:0.000} {e1.Dead:0.000}; kept as his {e2.There:0.000} {e2.Dead:0.000}. thinking {think / Math.Max(1, r8):0.0} s a try, {w8.Elapsed.TotalMinutes:0.0} minutes, worst tick {worst8:0} ms, errors {errs}"); if (lesson8 != other) { var l0 = Core.School.Try(net0, lesson8, gr, 1200); var l1 = Core.School.Try(at9, lesson8, gr, 1200); Console.WriteLine($"RESULT on the lesson: before {l0.There:0.000} {l0.Dead:0.000}, now {l1.There:0.000} {l1.Dead:0.000}"); } Core.Crowd.Stop(); return;
            }
            if (a[0] == "hard")
            {
                // hard ROUNDS GEAR [show] [wheels]: a small pit of lava that nobody jumps. With an example, or beginning closer.
                Settings(); bp.Stop(); Core.Crowd.Dice = 7; Core.Crowd.Size = 100; Core.Moves.Gear = int.Parse(a[2]); Core.Crowd.Where = 0; Core.School.Testing = true; Core.Crowd.Wheels = a.Contains("wheels"); Core.Crowd.Begin(); Core.Crowd.Build(); Core.Crowd.Empty(); var c7 = Core.Crowd.Corner; void P7(int brush, int wide, int x1, int y1, int x2, int y2) { Core.Crowd.Brush = brush; Core.Crowd.Wide = wide; Core.Crowd.Paint(new Point(c7.X + x1, c7.Y + y1), true); Core.Crowd.Paint(new Point(c7.X + x2, c7.Y + y2), true); Core.Crowd.Paint(default, false); } P7(3, 3, 85, 111, 87, 111); Console.WriteLine($"RESULT hard {Core.Crowd.Try()} {Core.Crowd.Note}");
                var net0 = Core.Moves.Pick; var spot = new List<Core.School.Place> { Core.Crowd.Here }; var gr = Core.Crowd.Gear; Core.School.Begin();
                if (a.Contains("show")) { Core.Crowd.Play(); Core.Crowd.Pad = z => { int col = (int)(z.x / 16); return new[] { 2, col is >= 80 and < 92 ? 1 : 0, 0, 0, 0 }; }; for (int k = 0; k < 9000 && Core.Crowd.Playing; k++) Tick(); Core.Crowd.Pad = null; Console.WriteLine($"RESULT shown {Core.Crowd.Shown} {Core.Crowd.Note} letter {Core.Crowd.Letter().Length}"); System.IO.File.WriteAllText("/tmp/letter.txt", Core.Crowd.Letter()); }
                int r8 = 0; for (int k = 0; k < 400000 && Core.School.Rounds < int.Parse(a[1]); k++) { Tick(); if (Core.School.Rounds != r8) { r8 = Core.School.Rounds; while (Core.School.Busy) System.Threading.Thread.Sleep(20); Console.WriteLine($"RESULT try {r8}: {string.Join(" ", Core.School.All.Select(f => $"{100 * f.Made.DefaultIfEmpty(0).Last():0}%"))} stage {Core.Crowd.Stage} {Core.Crowd.Note}"); } }
                var e0 = Core.School.Try(net0, spot, gr, 400); var e1 = Core.School.Try(Core.School.All.MaxBy(f => f.Form).Net, spot, gr, 400); Console.WriteLine($"RESULT hard {string.Join(" ", a)}: from the very start before {e0.There:0.000}, now {e1.There:0.000} there {e1.Dead:0.000} dead, errors {errs}"); Core.Crowd.Stop(); return;
            }
            if (a[0] == "journey")
            {
                // journey TRIES [idea N]: the whole game as a board game, the copy against run.py, then the swarm learns.
                Core.Journey.Testing = true; var cmp = Core.Journey.Compare("/tmp/journey_sample.bin"); Console.WriteLine($"RESULT copy: {cmp}"); var jw = Stopwatch.StartNew(); var j0 = Core.Journey.Play(Core.Journey.GitHub, 2000, 99); var js = j0.OrderBy(q => q).ToArray(); Console.WriteLine($"RESULT played 2000 in {jw.Elapsed.TotalSeconds:0.0} s: won {j0.Count(q => q < 3000) / 2000f:0.000} median {js[1000]:0} average {j0.Average():0}");
                Core.Journey.Begin(); if (a.Contains("idea")) Core.Journey.Idea = int.Parse(a[Array.IndexOf(a, "idea") + 1]); if (Core.Journey.Idea >= 0) Console.WriteLine("RESULT idea " + Core.Journey.Say(Core.Journey.Idea)); int jr = 0; double worst9 = 0; for (int k = 0; k < 400000 && Core.Journey.Round <= int.Parse(a[1]); k++) { jw.Restart(); Tick(); Core.Journey.Tick(3f); worst9 = Math.Max(worst9, jw.Elapsed.TotalMilliseconds); if (Core.Journey.Busy) { int rd = Core.Journey.Round; while (Core.Journey.Busy) System.Threading.Thread.Sleep(10); Tick(); if (Core.Journey.Round == rd) Core.Journey.Line(); if (rd != jr) { jr = rd; Console.WriteLine($"RESULT try {rd} ({jw.Elapsed.TotalSeconds:0} s): {string.Join("  ", Core.Journey.Teams.Select(t => $"{t.Name} {100 * t.Won.DefaultIfEmpty(0).Last():0}% {t.Times.DefaultIfEmpty(0).Last():0} min"))} {(rd % 5 == 0 ? Core.Journey.Exam : "")} {Core.Journey.Note}"); } } }
                if (Core.Journey.Trial.Count > 0) Console.WriteLine($"RESULT trial with {Core.Journey.Trial.Average(t => t.With):0} without {Core.Journey.Trial.Average(t => t.Without):0}"); Console.WriteLine($"RESULT saves {string.Join(" ", Core.Journey.Saves.Select(q => q == null ? "-" : $"{q.T:0}"))} worst tick {worst9:0} ms, errors {errs}"); Core.Journey.Stop(); return;
            }
            if (a[0] == "help")
            {
                // help: a made-up place to be stuck at; it asks, somebody takes over, walks on and gives back; the crowd gets the spot.
                Settings(); for (int k = 0; k < 120; k++) Tick(); Core.BotLog.Open(); bp.Mode = Core.BotMode.Running; bp.Doing = "travelling"; var here = Core.Runner.Where(p); bp.Runner.Begin(new Core.ColumnGoal(here.X + 60)); for (int k = 0; k < 90; k++) bp.Runner.Tick(p); Core.Help.Mark(p); Core.Help.Stuck(bp, here); Console.WriteLine($"RESULT steps {bp.Legs.Steps.Count} spot {Core.Help.Last?.Length}");
                if (Core.Help.Last is { } raw) { Core.Help.Add(raw); bp.Mode = Core.BotMode.Off; Core.Crowd.Dice = 7; Core.Crowd.Size = 50; Core.Crowd.Where = 3; Core.Moves.Gear = 10; bool ok = Core.Crowd.Begin(); Console.WriteLine($"RESULT crowd there {ok} blank {Core.Crowd.Blank} note {Core.Crowd.Note}"); for (int k = 0; k < 9000 && ok && Core.Crowd.Runs < 50; k++) Tick(); Console.WriteLine($"RESULT {Core.Crowd.Made} of {Core.Crowd.Runs} made it, letter {Core.Crowd.Letter().Length}"); Core.Crowd.Stop(); } Console.WriteLine($"RESULT errors {errs}"); return;
            }
            void Films9()
            {
                if (System.IO.Directory.Exists(Core.Film.Folder)) foreach (string fl in System.IO.Directory.GetFiles(Core.Film.Folder)) { if (System.IO.Directory.Exists("/tmp/films")) System.IO.File.Copy(fl, "/tmp/films/" + a[0] + Main.ActiveWorldFileData.Seed + " " + System.IO.Path.GetFileName(fl), true); var c9 = Core.Film.Read(fl); var r9 = Core.Film.Load(fl); Console.WriteLine($"RESULT film {System.IO.Path.GetFileName(fl)} {new System.IO.FileInfo(fl).Length / 1024} KB: {c9?.Title} won {c9?.Won} {c9?.Ticks} hurt {c9?.Hurt} low {c9?.Low}; {r9?.Shots.Length} shots, {r9?.Marks.Count} marks, cast {string.Join(",", r9?.Cast.Select(q => q.Name + " " + q.Arm + " " + q.Damage) ?? new string[0])}, last life {string.Join(",", r9?.Shots[^1].Bots.Select(b => b.Life) ?? new short[0])}, most flying {r9?.Shots.Max(q => q.Flying.Length)}"); }
            }
            if (a[0] == "crowd")
            {
                // crowd SIZE GEAR WHERE ROUNDS [mobs]: many networks in this world, as on the page.
                Settings(); bp.Stop(); Core.Crowd.Dice = 7; Core.Crowd.Size = int.Parse(a[1]); Core.Moves.Gear = int.Parse(a[2]); Core.Crowd.Where = int.Parse(a[3]); Core.Moves.Monsters = a.Contains("mobs"); var h7 = p.position; var w7 = Stopwatch.StartNew(); if (!Core.Crowd.Begin()) { Console.WriteLine("RESULT crowd: no place"); return; } Console.WriteLine($"RESULT begin {w7.ElapsedMilliseconds} ms"); int last7 = 0, rounds7 = 0; double worst7 = 0;
                for (int k = 0; k < 200000 && rounds7 < int.Parse(a[4]); k++) { w7.Restart(); Tick(); if (Core.Crowd.Clock > 20) worst7 = Math.Max(worst7, w7.Elapsed.TotalMilliseconds); if (Core.Crowd.Runs != last7) { last7 = Core.Crowd.Runs; rounds7++; Console.WriteLine($"RESULT round: {Core.Crowd.There} there {Core.Crowd.Dead} dead {Core.Crowd.Slow} slow, fastest {Core.Crowd.Best:0.0} s, a tick {Core.Crowd.Cost:0.00} ms"); } }
                Console.WriteLine($"RESULT crowd {a[1]} {Core.Moves.Gears[Core.Moves.Gear].Name} {Core.Crowd.Places[Core.Crowd.Where]}: {Core.Crowd.Made} of {Core.Crowd.Runs}, {string.Join(", ", Core.Crowd.Ends.OrderByDescending(q => q.Value).Select(q => q.Value + " " + q.Key))}; worst tick {worst7:0} ms"); 
                if (a.Contains("votes")) { Core.Crowd.Line(); for (int k = 0; k < 20000 && Core.Crowd.There + Core.Crowd.Dead + Core.Crowd.Slow < Core.Crowd.Size; k++) { Tick(); if (Core.Crowd.Clock == 60) { Core.Crowd.Say(Core.Crowd.All[0], 1); Core.Crowd.Say(Core.Crowd.All[1], 1); Core.Crowd.Say(Core.Crowd.All[2], -1); } } var b0 = Core.Crowd.All[0].S; Console.WriteLine($"RESULT votes {Core.Crowd.Votes} {Core.Crowd.Note}; bot 1: {b0.over} score {b0.Score:0.00} near {b0.Near:0.00} time {b0.Time:0.00} pain {b0.Pain:0.00} lazy {b0.Lazy:0.00} end {b0.Last:0.0}; average {Core.Crowd.Average:0.00}, pops {Core.Crowd.Pops.Count}"); }
                if (a.Contains("build"))
                {
                    // A lesson in an empty hall: a pit of lava, a wall, two cacti.
                    Core.Crowd.Build(); Core.Crowd.Empty(); var c7 = Core.Crowd.Corner; void P7(int brush, int wide, int x1, int y1, int x2, int y2) { Core.Crowd.Brush = brush; Core.Crowd.Wide = wide; Core.Crowd.Paint(new Point(c7.X + x1, c7.Y + y1), true); Core.Crowd.Paint(new Point(c7.X + x2, c7.Y + y2), true); Core.Crowd.Paint(default, false); }
                    P7(3, 3, 85, 111, 92, 111); P7(1, 3, 110, 104, 110, 108); P7(5, 1, 70, 108, 70, 108); P7(5, 1, 130, 108, 130, 108); bool ok7 = Core.Crowd.Try(); Console.WriteLine($"RESULT lesson goes: {ok7} {Core.Crowd.Note}"); for (int k = 0; k < 20000 && ok7 && Core.Crowd.Runs < Core.Crowd.Size * 2; k++) Tick(); Console.WriteLine($"RESULT {Core.Crowd.Job} ready {Core.Crowd.Ready} done {Core.Crowd.Done}"); Console.WriteLine($"RESULT {Core.Crowd.Lesson(out float g7)} {g7}, trail {Core.Crowd.Trail.Count}, {string.Join(", ", Core.Crowd.Ends.Select(q => q.Value + " " + q.Key))}; first of the table: bot {Core.Crowd.Table[0].Number} {Core.Crowd.Table[0].S.over} {Core.Crowd.Table[0].S.t / 60f:0.0}"); var g8 = (byte[])Core.Crowd.Ground.Clone(); Core.Crowd.Line(); for (int k = 0; k < 9000 && Core.Crowd.There + Core.Crowd.Dead + Core.Crowd.Slow < Core.Crowd.Size; k++) { Tick(); if (Core.Crowd.Clock == 40) for (int q = 0; q < 12; q++) Core.Crowd.Say(Core.Crowd.All[q], q < 10 ? 1 : -1); } Console.WriteLine($"RESULT saved in {Main.SavePath}"); Core.Crowd.Save(); Core.Crowd.Open(); Console.WriteLine($"RESULT opened: {g8.SequenceEqual(Core.Crowd.Ground)} {Core.Crowd.Note} on {!Core.Crowd.Building}"); P7(2, 12, 100, 20, 100, 125); Core.Crowd.Build(); P7(2, 12, 100, 5, 100, 145); Console.WriteLine($"RESULT walled off: {Core.Crowd.Try()} {Core.Crowd.Note}");
                }
                Core.Crowd.Stop(); for (int k = 0; k < 5; k++) Tick(); Console.WriteLine($"RESULT home {Vector2.Distance(h7, p.position):0} ghost {p.ghost} errors {errs}"); return;
            }
            if (a[0] == "team")
            {
                // team BOTS GEAR FIGHTS [mixed]: several networks against one pair of Twins.
                Settings(); Mobs = true; bp.Stop(); Core.Brain.Bots = int.Parse(a[1]); Core.Brain.Gear = int.Parse(a[2]); Core.Brain.Mixed = a.Contains("mixed"); if (a.Contains("found")) { Core.Brain.NextFind(); Console.WriteLine("RESULT found " + Core.Brain.Finding + ": " + Core.Brain.Found.Say()); } Core.Brain.Again = true; var h9 = p.position; Core.Duel.Begin(Array.FindIndex(Core.Duel.Tests, q => q.Key == "net")); var was9 = Core.Duel.Phase.Off; int got9 = 0; double busy9 = 0; int n9 = 0; var w9 = Stopwatch.StartNew(); bool changed = false;
                for (int k = 0; k < 400000 && got9 < int.Parse(a[3]) && Core.Duel.On; k++)
                {
                    w9.Restart(); Tick(); if (Core.Duel.Now == Core.Duel.Phase.BotPlays) { busy9 += w9.Elapsed.TotalMilliseconds; n9++; } if (!changed && Core.Duel.Clock == 300 && a.Contains("anew")) { changed = true; Core.Brain.Arm = 1; Core.Duel.Anew(); Console.WriteLine($"RESULT anew: {Core.Duel.Now} {Core.Duel.Race.FirstOrDefault()?.Arm}"); }
                    if (Core.Duel.Now == Core.Duel.Phase.Between && was9 != Core.Duel.Phase.Between) { got9++; Console.WriteLine($"RESULT fight {Core.Duel.Say(Core.Duel.Bots)}: {string.Join("; ", Core.Duel.Race.Select(r => $"{r.Arm} {r.Damage} ({r.Damage / Math.Max(1, r.End / 60)} a s) chased {r.Chased / 60} {(r.Dead ? "dead " + r.End / 60 : "alive")}"))}"); } was9 = Core.Duel.Now;
                }
                Films9();
                Core.Duel.Quit(); for (int k = 0; k < 5; k++) Tick(); Console.WriteLine($"RESULT team home {Vector2.Distance(h9, p.position):0} errors {errs} a tick {busy9 / Math.Max(1, n9):0.00} ms players {Main.player.Count(q => q.active)}"); return;
            }
            if (a[0] == "discover")
            {
                // discover SEED MINUTES [BUDGET]: plans against the real Twins, evolution on an island of its own. Or: discover try FIGHTS PLAN PLAN ...: the same plans again and again.
                Settings(); Mobs = true; bp.Stop(); Core.Brain.Bots = 1; Core.Brain.Gear = 0; Core.Brain.Again = false; Core.Film.Off = true; var clk = Stopwatch.StartNew(); int kt9 = Array.FindIndex(Core.Duel.Tests, q => q.Key == "net"); int fights = 0;
                (bool Won, float Part, float Secs, int Taken, bool Dead) Once(Core.Bosses.Plan pl)
                {
                    Core.Brain.Found = pl; if (!Core.Duel.On) Core.Duel.Begin(kt9); else Core.Duel.Anew(); int e0 = errs; for (int k = 0; k < 20000 && Core.Duel.On && Core.Duel.Now != Core.Duel.Phase.Between; k++) Tick(); fights++; var s9 = Core.Duel.Bots; return (s9.Won, s9.Part, s9.Ticks / 60f, s9.Taken, s9.Dead);
                }
                if (a[1] == "try")
                {
                    int many9 = int.Parse(a[2]); foreach (string str in a.Skip(3)) { Core.Bosses.Plan pl = str == "net" ? null : Core.Bosses.Plan.Parse(str); int w9 = 0; float t9 = 0, h9 = 0, part = 0; for (int i = 0; i < many9; i++) { var q = Once(pl); if (q.Won) { w9++; t9 += q.Secs; } h9 += q.Taken; part += q.Part; } Console.WriteLine(FormattableString.Invariant($"RESULT tried|{str}|{w9}|{many9}|{(w9 > 0 ? t9 / w9 : 0):0.0}|{h9 / many9:0}|{part / many9:0.000}|{pl?.Work ?? 0:0}|{pl?.Say() ?? "the network as it is"}")); }
                    Core.Duel.Quit(); return;
                }
                var r9 = new Random(int.Parse(a[1])); double mins = double.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); float budget = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 120f; Console.WriteLine("RESULT pool " + Core.Bosses.Plan.Counts); var pop = new List<(Core.Bosses.Plan P, float F)>();
                while (clk.Elapsed.TotalMinutes < mins)
                {
                    Core.Bosses.Plan pl = null; for (int k = 0; k < 400; k++) { Core.Bosses.Plan Pick() => Enumerable.Range(0, 3).Select(_ => pop[r9.Next(pop.Count)]).MaxBy(q => q.F).P; pl = pop.Count < 24 || r9.Next(12) == 0 ? Core.Bosses.Plan.Any(r9) : Core.Bosses.Plan.Child(Pick(), Pick(), r9); if (pl.Work <= budget) break; } if (pl.Work > budget) continue;
                    var f1 = Once(pl); float Mark((bool Won, float Part, float Secs, int Taken, bool Dead) q) => q.Won ? 1000f - q.Secs - q.Taken * .1f : 500f * q.Part - 100f; float m9 = Mark(f1); int w = f1.Won ? 1 : 0, n = 1; if (m9 > 300f) { var f2 = Once(pl); var f3 = Once(pl); m9 = (m9 + Mark(f2) + Mark(f3)) / 3f; w += (f2.Won ? 1 : 0) + (f3.Won ? 1 : 0); n = 3; }
                    Console.WriteLine(FormattableString.Invariant($"RESULT plan|{pl}|{w}|{n}|{f1.Secs:0.0}|{f1.Taken}|{f1.Part:0.000}|{pl.Work:0}|{m9:0.0}")); pop.Add((pl, m9)); if (pop.Count > 40) pop.Remove(pop.MinBy(q => q.F));
                }
                foreach (var q in pop.OrderByDescending(q => q.F).Take(5)) Console.WriteLine(FormattableString.Invariant($"RESULT best|{q.F:0}|{q.P}|{q.P.Work:0} min|{q.P.Say()}")); Console.WriteLine($"RESULT discover: {fights} fights in {clk.Elapsed.TotalMinutes:0.0} min, errors {errs}"); Core.Duel.Quit(); return;
            }
            if (a[0] == "prickle")
            {
                // How a rolling cactus and falling sand behave, measured in the game: what touching costs, how fast they come, what a hit takes.
                Settings(); Mobs = false; bp.Start(new ColumnGoal(100, 100000)); bp.Gear = null; var still = new Puppet(); bp.Job = still; int tx = Main.spawnTileX, ty = (int)Main.worldSurface + 60;
                Console.WriteLine($"RESULT sets: cactus touch {TileID.Sets.TouchDamageImmediate[484]}, sand smothers {TileID.Sets.Suffocate[53]}, cut {Main.tileCut[484]}, solid {Main.tileSolid[484]}, falling {string.Join(",", Enumerable.Range(0, TileLoader.TileCount).Where(i => TileID.Sets.Falling[i]))}, boulders {string.Join(",", Enumerable.Range(0, TileLoader.TileCount).Where(i => TileID.Sets.Boulders[i]))}");
                void Room() { foreach (Projectile q in Main.projectile) q.active = false; for (int x = tx - 50; x <= tx + 50; x++) for (int y = ty - 30; y <= ty + 12; y++) { Tile tt = Main.tile[x, y]; tt.ClearEverything(); if (y > ty || Math.Abs(x - tx) > 40) { tt.HasTile = true; tt.TileType = TileID.Stone; } } }
                void Cactus(int x, int y) { for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) { Tile tt = Main.tile[x + i, y + j]; tt.HasTile = true; tt.TileType = 484; tt.TileFrameX = (short)(i * 18); tt.TileFrameY = (short)(j * 18); } }
                void Put(float x) { p.position = new Vector2(x, (ty + 1) * 16 - 42); p.velocity = Vector2.Zero; p.fallStart = p.fallStart2 = ty + 1; p.statLifeMax = 500; p.statLife = p.statLifeMax2 = 500; p.immune = false; p.immuneTime = 0; still.Now = default; for (int i = 0; i < 30; i++) Tick(); p.statLife = 500; }
                Room(); Cactus(tx + 4, ty - 1); Put(tx * 16); still.Now = new Inputs { Dir = 1 }; int before = p.statLife; for (int i = 0; i < 60; i++) { Tick(); if (i % 15 == 14) Console.WriteLine($"RESULT touch {i}: x {p.position.X / 16 - tx:0.0} life {p.statLife}"); }
                for (int way = 0; way < 2; way++) { Room(); Put(tx * 16); if (way == 0) { Cactus(tx + 12, ty - 1); WorldGen.KillTile(tx + 12, ty - 1); } else { for (int i = -1; i < 3; i++) { Tile tt = Main.tile[tx + i, ty - 12]; tt.HasTile = true; tt.TileType = TileID.Stone; } Cactus(tx, ty - 14); WorldGen.KillTile(tx, ty - 12); WorldGen.KillTile(tx + 1, ty - 12); } for (int i = 0; i < 200; i++) { Tick(); foreach (Projectile q in Main.ActiveProjectiles) if (i % 20 == 0) Console.WriteLine($"RESULT roll {way} t{i}: {q.type} {q.Name} at {q.Center.X / 16 - tx:0.0} {q.Center.Y / 16 - ty:0.0} v {q.velocity.X:0.0} {q.velocity.Y:0.0} dmg {q.damage} hostile {q.hostile} life {p.statLife}"); } }
                for (int high = 1; high <= 6; high += 5) { Room(); Put(tx * 16); for (int i = -1; i < 3; i++) for (int j = 0; j <= high; j++) { Tile tt = Main.tile[tx + i, ty - 9 - j]; tt.HasTile = true; tt.TileType = j == 0 ? TileID.Stone : TileID.Sand; } for (int i = -1; i < 3; i++) WorldGen.KillTile(tx + i, ty - 9); for (int i = 0; i < 240; i++) { Tick(); int f = 0; float vy = 0, yy = 0; foreach (Projectile q in Main.ActiveProjectiles) { f++; vy = q.velocity.Y; yy = q.Center.Y / 16 - ty; } if (i % 20 == 0) Console.WriteLine($"RESULT sand {high} t{i}: falling {f} v {vy:0.00} y {yy:0.0} life {p.statLife} at {p.position.Y / 16 - ty:0.0} sand on body {Enumerable.Range(0, 2).Sum(q1 => Enumerable.Range(-2, 3).Count(q2 => Main.tile[tx + q1, ty + q2].HasTile))}"); } }
                return;
            }
            if (a[0] == "dip")
            {
                // dip DEPTH: a wide pool with a life crystal on its floor and a plank across. Does it take the crystal along on the way over, and live?
                Settings(); Mobs = false; Runner.ThinkTicks = 1f / 2600f; int deep = int.Parse(a[1]), tx = Main.spawnTileX, ty = (int)Main.worldSurface + 60; p.miscEquips[4] = new Item(a.Length > 2 ? ItemID.AmethystHook : 0); p.GetItem(0, new Item(ItemID.Wood, 100), GetItemSettings.InventoryUIToInventorySettings);
                for (int x = tx - 60; x <= tx + 60; x++) for (int y = ty - 25; y <= ty + deep + 8; y++) { Tile tt = Main.tile[x, y]; tt.ClearEverything(); bool pool = Math.Abs(x - tx) <= 25; if (y > ty + (pool ? deep : 0)) { tt.HasTile = true; tt.TileType = TileID.Stone; } else if (pool && y > ty) { tt.LiquidType = LiquidID.Water; tt.LiquidAmount = 255; } if (y == ty && pool && Math.Abs(x - tx) > 4) { tt.HasTile = true; tt.TileType = TileID.WoodBlock; } }
                WorldGen.RangeFrame(tx - 61, ty - 26, tx + 61, ty + deep + 9); for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) { Tile tt = Main.tile[tx + 9 + i, ty + deep - 1 + j]; tt.HasTile = true; tt.TileType = TileID.Heart; tt.TileFrameX = (short)(i * 18); tt.TileFrameY = (short)(j * 18); } bool there = Main.tile[tx + 9, ty + deep].TileType == TileID.Heart; p.position = new Vector2((tx - 45) * 16, (ty + 1) * 16 - 42); p.velocity = Vector2.Zero; p.fallStart = p.fallStart2 = ty + 1; p.statLifeMax = 100; p.ConsumedLifeCrystals = 0; p.statLife = 100;
                bp.Start(new ColumnGoal(tx + 45, 100000)); bp.Gear = null; bp.Job = new Core.Bosses.MechFight(true); int k = 0, low = 999; bool got = false; var walk = new Walker(tx + 45); bp.Job = walk; for (; k < 60 * 90 && !p.dead && !walk.Finished; k++) { Tick(); low = Math.Min(low, p.breath); got |= p.ConsumedLifeCrystals > 0; }
                Console.WriteLine($"RESULT dip {deep}: crystal there {there}, eaten {got}, dead {p.dead}, across {walk.Finished}, {k / 60} s, lowest air {low}, life {p.statLife}, errors {errs}"); return;
            }
            if (a[0] == "worth")
            {
                foreach (int it0 in new[] { ItemID.CopperShortsword, ItemID.IronPickaxe, ItemID.GoldBow, ItemID.AmethystHook, ItemID.GrapplingHook, ItemID.MoltenPickaxe, ItemID.Megashark, ItemID.HallowedRepeater, ItemID.AngelWings, ItemID.DaedalusStormbow, ItemID.AdamantiteMask, ItemID.HallowedPlateMail, ItemID.ShroomiteBreastplate, ItemID.Tsunami, ItemID.Phantasm, ItemID.VortexBreastplate, ItemID.Zenith, ItemID.SDMG, ItemID.TerrasparkBoots, ItemID.AnkhShield, ItemID.HolyArrow, ItemID.IronskinPotion, ItemID.Minishark, ItemID.RangerEmblem, ItemID.TerraBlade }) Console.WriteLine($"RESULT {Lang.GetItemNameValue(it0)}: {string.Join(" / ", Core.Worth.Say(it0))} | now {Core.Worth.Now(it0):0.0}");
                for (int tb = 1; tb < 6; tb++) { var l = Core.Own.All(tb); var no = l.Where(q1 => Core.Worth.Of(q1) == null).ToList(); Console.WriteLine($"RESULT tab {tb}: {no.Count} of {l.Count} without a price: {string.Join(", ", no.Take(45).Select(q1 => Lang.GetItemNameValue(q1)))}"); }
                System.IO.File.WriteAllText("/tmp/items.csv", Core.Worth.Table()); System.IO.File.WriteAllText("/tmp/stages.csv", Core.Stages.Table()); for (int st = 0; st < Core.Stages.All.Length; st++) { var ol = Core.Stages.Offers(st); var bt = Core.Stages.Bot(st); Console.WriteLine($"RESULT stage {st + 1} {Core.Stages.All[st].Name}: {ol.Count} offers; bot {(bt == null ? "-" : bt.Games + " games " + bt.Life + " life " + bt.Defense + " def " + string.Join(",", bt.Items.Take(14).Select(q1 => Lang.GetItemNameValue(q1.Item))))}"); for (int kd = 0; kd < 7; kd++) Console.WriteLine($"RESULT stage {st + 1} {Core.Stages.Kinds[kd]}: " + string.Join(", ", ol.Where(q1 => (int)q1.Kind == kd && q1.Shoots).Take(12).Select(q1 => $"{Lang.GetItemNameValue(q1.Item)} {q1.Net:0.0} ({q1.Work:0.0}-{q1.Saves:0.0})"))); Console.WriteLine($"RESULT stage {st + 1} guide impossible: " + string.Join(", ", Core.Stages.All[st].Guide.Where(q1 => Core.Worth.At(q1, Core.Stages.All[st].Step) >= Core.Worth.Impossible).Select(q1 => Lang.GetItemNameValue(q1)))); } foreach (var f in Core.Fights.Ready) { var z = Core.Worth.Sum(f.Armor.Concat(f.Arms).Concat(f.Worn).Concat(f.Ammo)); Console.WriteLine($"RESULT set {f.Name}: ready {z.Ready:0} work {z.Work:0} unknown {z.Unknown}, latest {string.Join(" ", f.Armor.Concat(f.Arms).Concat(f.Worn).Concat(f.Ammo).Where(q1 => Core.Worth.Of(q1) != null).OrderByDescending(q1 => Core.Worth.Of(q1).Minutes).Take(3).Select(q1 => Lang.GetItemNameValue(q1) + " " + Core.Worth.Of(q1).Step))}"); }
                var bk = Core.Deaths.Tests; Console.WriteLine($"RESULT deaths {bk.Games} games {bk.All}: {string.Join(", ", bk.Causes.Take(12).Select(c => $"{c.Name} {c.Count} [{c.Foe}]"))}"); return;
            }
            if (a[0] == "arms")
            {
                // arms FROM TO: every weapon in the real game against a big target that stands still, from 10, 30 and 60 blocks and from below. Plain arrows and bullets, no armor. Damage and hits a second.
                Settings(); Mobs = true; bp.Stop(); Main.dayTime = false; int tx = Main.spawnTileX, ty = 150; var list = Core.Own.All(2); int from = int.Parse(a[1]), to = Math.Min(list.Count, int.Parse(a[2]));
                for (int x = tx - 90; x <= tx + 90; x++) for (int y = ty - 70; y <= ty + 6; y++) { Tile tt = Main.tile[x, y]; tt.ClearEverything(); if (y > ty) { tt.HasTile = true; tt.TileType = TileID.ObsidianBrick; } } WorldGen.RangeFrame(tx - 91, ty - 71, tx + 91, ty + 7);
                p.statLifeMax = 500; p.ConsumedLifeCrystals = 15; p.ConsumedLifeFruit = 20; p.statManaMax = 200; p.ConsumedManaCrystals = 9; for (int i = 0; i < p.inventory.Length; i++) p.inventory[i].TurnToAir(); for (int i = 0; i < 10; i++) p.armor[i].TurnToAir(); p.miscEquips[4].TurnToAir();
                var g = new Gunner(); bp.Start(new ColumnGoal(tx, 100000)); bp.Gear = null; bp.Job = g; (int dx, int dy)[] spots = { (10, 0), (30, 0), (60, 0), (12, -35) };
                for (int n = from; n < to; n++)
                {
                    int type = list[n]; Item c = ContentSamples.ItemsByType[type]; if (c.shoot > 0 && c.shoot < ProjectileID.Sets.Explosive.Length && ProjectileID.Sets.Explosive[c.shoot] && c.damage <= 0) continue; var res = new List<string>();
                    foreach (var (dx, dy) in spots)
                    {
                        foreach (Projectile q in Main.projectile) q.active = false; foreach (NPC q in Main.npc) q.active = false; for (int i = 0; i < 58; i++) p.inventory[i].TurnToAir(); p.ClearBuff(BuffID.OnFire); p.inventory[0] = new Item(type); if (c.maxStack > 1) p.inventory[0].stack = c.maxStack; p.selectedItem = 0; p.itemAnimation = p.itemTime = p.reuseDelay = 0;
                        int ammo = c.useAmmo == AmmoID.Arrow ? ItemID.WoodenArrow : c.useAmmo == AmmoID.Bullet ? ItemID.MusketBall : c.useAmmo > 0 ? ItemID.Sets.IsFood.Length > 0 ? Core.Own.All(3).Where(q => ContentSamples.ItemsByType[q].ammo == c.useAmmo).DefaultIfEmpty(c.useAmmo).First() : 0 : 0; if (ammo > 0) { p.inventory[54] = new Item(ammo); p.inventory[54].stack = 999; }
                        p.position = new Vector2((tx - 30) * 16, (ty + 1) * 16 - 42); p.velocity = Vector2.Zero; p.fallStart = ty; p.statLife = p.statLifeMax2; Vector2 aim = p.Center + new Vector2(dx * 16, dy * 16 - (dy == 0 ? 20 : 0)); int who = NPC.NewNPC(p.GetSource_Misc("t"), (int)aim.X, (int)aim.Y + 50, NPCID.BlueSlime); NPC tg = Main.npc[who]; void Pin() { tg.active = true; tg.aiStyle = -1; tg.width = tg.height = 100; tg.Center = aim; tg.velocity = Vector2.Zero; tg.noGravity = tg.noTileCollide = true; tg.knockBackResist = 0f; tg.damage = 0; tg.defense = 0; tg.lifeMax = tg.life = 5000000; tg.target = 0; tg.timeLeft = 9999; }
                        Pin(); int up = 0; long top = -1; foreach (int hi in dx <= 10 ? new[] { 0 } : new[] { 0, 3, 7, 13, 22 }) { g.At = aim - new Vector2(0, hi * 16); long sum = 0; for (int k = 0; k < 110; k++) { Pin(); p.statMana = p.statManaMax2; Tick(); if (k > 30) sum += Math.Max(0, 5000000 - tg.life); } if (sum > top) { top = sum; up = hi; } } g.At = aim - new Vector2(0, up * 16); for (int k = 0; k < 40; k++) { Pin(); Tick(); } MeterHits = 0; MeterHurt = 0; long lost = 0; for (int k = 0; k < 420; k++) { int life0 = tg.life; Pin(); p.statMana = p.statManaMax2; p.manaSick = false; if (p.position.X != (tx - 30) * 16) { p.position.X = (tx - 30) * 16; p.velocity.X = 0f; } Tick(); lost += Math.Max(0, 5000000 - tg.life); }
                        res.Add(FormattableString.Invariant($"{lost / 7f:0},{MeterHits / 7f:0.0}")); tg.active = false;
                    }
                    Console.WriteLine($"RESULT arm|{type}|{ItemID.Search.GetName(type)}|{(c.CountsAsClass(DamageClass.Ranged) ? "ranged" : c.CountsAsClass(DamageClass.Melee) ? "melee" : c.CountsAsClass(DamageClass.Magic) ? "magic" : "summon")}|{string.Join("|", res)}");
                }
                Console.WriteLine($"RESULT arms done, errors {errs}"); return;
            }
            if (a[0] == "blast")
            {
                // blast BOMBS STICKS: hardmode hell, wants hellstone with a weak pickaxe. How many pieces a bomb, how many for nothing, and does it live?
                Settings(); Mobs = false; Main.hardMode = true; Runner.ThinkTicks = 1f / 2600f; bp.Stop(); var rnd = new Random(Main.ActiveWorldFileData.Seed); int gx = 0, gy = 0; for (int k = 0; k < 400000; k++) { gx = rnd.Next(Main.maxTilesX / 4, Main.maxTilesX * 3 / 4); gy = rnd.Next(Main.UnderworldLayer + 20, Main.maxTilesY - 45); if (!Grid.Solid(gx, gy + 1) || !Grid.Solid(gx + 1, gy + 1)) continue; bool ok = true; for (int i = -2; i < 4 && ok; i++) for (int h = 0; h < 4; h++) ok &= !Grid.Blocks(gx + i, gy - h) && Main.tile[gx + i, gy - h].LiquidAmount == 0; if (!ok) continue; int near = 0; for (int i = -40; i < 40; i++) for (int j = -20; j < 20; j++) if (Main.tile[gx + i, gy + j].HasTile && Main.tile[gx + i, gy + j].TileType == TileID.Hellstone) near++; if (near > 40) break; }
                p.position = new Vector2(gx * 16, (gy + 1) * 16 - 42); p.velocity = Vector2.Zero; p.fallStart = gy + 1; p.statLifeMax = 400; p.ConsumedLifeCrystals = 15; p.statLife = 400; for (int i = 0; i < 58; i++) if (p.inventory[i].pick <= 0) p.inventory[i].TurnToAir(); p.miscEquips[4] = new Item(ItemID.AmethystHook); void Put(int t0, int n0) { if (n0 > 0) { var it = new Item(t0); it.stack = n0; p.GetItem(0, it, GetItemSettings.InventoryUIToInventorySettings); } } Put(ItemID.Bomb, int.Parse(a[1])); Put(ItemID.Dynamite, int.Parse(a[2])); Put(ItemID.StoneBlock, 200); Put(ItemID.IronAnvil, 1); Put(ItemID.Obsidian, 25);
                int Rocks() { int n = 0; for (int x = gx - 120; x < gx + 120; x++) for (int y = Main.UnderworldLayer; y < Main.maxTilesY - 10; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Hellstone) n++; return n; }
                bp.Start(new ColumnGoal(gx, 100000)); bp.Gear = null; var qu = new Quest(ItemID.MoltenPickaxe) { Limit = 60 * 60 * 5 }; bp.Job = qu; int was = Rocks(), had = p.inventory.Sum(i => i.type is ItemID.Bomb or ItemID.Dynamite ? i.stack : 0), kt = 0, lastN = had, got = 0, empty = 0, rock = was, check = -1; for (; kt < 60 * 60 * 5 && !p.dead && bp.Job != null; kt++) { Tick(); int left = p.inventory.Sum(i => i.type is ItemID.Bomb or ItemID.Dynamite ? i.stack : 0); if (left < lastN) { lastN = left; check = kt + 340; rock = Rocks(); got++; } if (kt == check && Rocks() == rock) empty++; if (left == 0 && kt > check + 300) break; got = had - left; }
                Console.WriteLine($"RESULT blast: used {got} of {had}, for nothing {empty}, rock broken {was - Rocks()}, in the bag {p.inventory.Sum(i => i.type == ItemID.Hellstone ? i.stack : 0)} ore {p.inventory.Sum(i => i.type == ItemID.HellstoneBar ? i.stack : 0)} bars, dead {p.dead}, {kt / 60} s, {bp.Doing}, errors {errs}"); return;
            }
            if (a[0] == "puddle")
            {
                // puddle DEPTH AMOUNT: in a pit with a thin film of lava on its floor. Does it get out?
                Settings(); Mobs = false; Runner.ThinkTicks = 1f / 2600f; int tx = Main.spawnTileX, ty = 200, deep = int.Parse(a[1]); p.statLifeMax = 400; p.ConsumedLifeCrystals = 15; p.statLife = 400; if (a.Length > 3) p.miscEquips[4] = new Item(ItemID.AmethystHook); p.GetItem(0, new Item(ItemID.StoneBlock, 200), GetItemSettings.InventoryUIToInventorySettings);
                for (int x = tx - 40; x <= tx + 40; x++) for (int y = ty - 30; y <= ty + 12; y++) { Tile tt = Main.tile[x, y]; tt.ClearEverything(); bool pit = a.Length > 4 ? x == tx || x == tx + 1 : Math.Abs(x - tx) <= 2; if (y > ty + (pit ? deep : 0)) { tt.HasTile = true; tt.TileType = TileID.ObsidianBrick; } else if (pit && y == ty + deep) { tt.LiquidType = LiquidID.Lava; tt.LiquidAmount = byte.Parse(a[2]); } }
                WorldGen.RangeFrame(tx - 41, ty - 31, tx + 41, ty + 13); p.position = new Vector2(tx * 16, (ty + deep + 1) * 16 - 42); p.velocity = Vector2.Zero; bp.Start(new ColumnGoal(tx + 25, 2)); int k = 0; for (; k < 60 * 30 && !p.dead && p.Bottom.Y > (ty + 1) * 16 + 4; k++) { Tick(); if (k % 40 == 5) Console.WriteLine($"at {k} {Runner.Where(p)} life {p.statLife} lavaWet {p.lavaWet} wet {p.wet} in {Grid.InLava(p)} {bp.Doing} step {bp.Legs.Current?.Kind} dir {p.controlLeft}{p.controlRight} jump {p.controlJump} use {p.controlUseItem} {p.HeldItem.Name} hook {p.grappling[0]}"); }
                Console.WriteLine($"RESULT puddle: out {!p.dead && p.Bottom.Y <= (ty + 1) * 16 + 4}, dead {p.dead}, life {p.statLife}, {k} ticks, {bp.Doing}"); return;
            }
            if (a[0] == "tower")
            {
                // tower GAP: a building of six floors of platforms, GAP blocks apart, with walls; to the top of it.
                Settings(); Mobs = false; Runner.ThinkTicks = 1f / 2600f; int gap = int.Parse(a[1]), tx = Main.spawnTileX, ty = 150; p.miscEquips[4] = new Item(ItemID.AmethystHook); for (int i = 0; i < 30; i++) if (!p.inventory[i].IsAir && i > 2) p.inventory[i].TurnToAir(); p.GetItem(0, new Item(ItemID.StoneBlock, 300), GetItemSettings.InventoryUIToInventorySettings);
                for (int x = tx - 9; x <= tx + 9; x++) for (int y = ty - 6 * gap - 8; y <= ty; y++) { Tile tt = Main.tile[x, y]; tt.ClearEverything(); bool wall = Math.Abs(x - tx) == 9 || y == ty, floor = (ty - y) % gap == 0 && y >= ty - 6 * gap; if (wall || floor) { tt.HasTile = true; tt.TileType = wall || Math.Abs(x - tx) > 5 ? TileID.ObsidianBrick : TileID.Platforms; } if (!wall) tt.WallType = WallID.ObsidianBrickUnsafe; } WorldGen.RangeFrame(tx - 11, ty - 6 * gap - 10, tx + 11, ty + 2);
                p.position = new Vector2(tx * 16, ty * 16 - 42); p.velocity = default; bp.Start(new SpotGoal(tx, ty - 6 * gap - 1, 2)); bp.Gear = null; int k = 0; for (; k < 60 * 120 && bp.Mode == BotMode.Running; k++) { p.statLife = p.statLifeMax2; Tick(); }
                Console.WriteLine($"RESULT tower {gap}: {k / 60f:0.0}s, at {Runner.Where(p)}, top {ty - 6 * gap - 1}, climbs {Rungs.Climbs}, missed {Rungs.Misses}, blocks left {Pack.FillerCount(p)}"); return;
            }
            if (a[0] == "hop")
            {
                // hop GAP: how high does the person's body get in the arena, with one press held, and pressing again and again?
                Runner.ThinkTicks = 1f / 2600f; Mobs = false; bp.Stop(); Terraria.GameInput.PlayerInput.Triggers.Initialize(); Core.Duel.Gap = int.Parse(a[1]); Core.Duel.Begin(3); for (int k = 0; k < 40000 && Core.Duel.Now < Core.Duel.Phase.Between; k++) Tick(); Core.Duel.YourTurn(); for (int k = 0; k < 200; k++) Tick();
                void Jump(bool d) => Terraria.GameInput.PlayerInput.Triggers.Current.KeyStatus["Jump"] = d; var b = Core.Buddy.Me; Console.WriteLine($"RESULT worn {string.Join(", ", b.armor.Take(8).Select(i => i.Name))}, rocket {b.rocketBoots}, my {Main.myPlayer}, {Core.Duel.Now}");
                foreach (int way in new[] { 0, 1 }) { Jump(false); for (int k = 0; k < 240; k++) { b.statLife = 400; b.immune = true; b.immuneTime = 60; Tick(); } float y0 = b.Bottom.Y, top = y0; for (int k = 0; k < 200; k++) { Jump(way == 0 || k % 30 < 26); b.statLife = 400; b.immune = true; b.immuneTime = 60; Tick(); top = Math.Min(top, b.Bottom.Y); } Console.WriteLine($"RESULT {(way == 0 ? "one press held" : "pressing again")}: {(y0 - top) / 16f:0.0} blocks up, stands {(y0 - b.Bottom.Y) / 16f:0.0} up, {Core.Duel.Now}"); } return;
            }
            if (a[0] == "own")
            {
                // own list | own Name:n,Name:n armor,armor weapon,weapon : what the lists hold; or such a fight, bot first, and does a person's turn end well?
                if (a[1] == "list") { for (int tb = 0; tb < 6; tb++) { var l = Core.Own.All(tb); Console.WriteLine($"RESULT tab {tb}: {l.Count}: {string.Join(", ", l.Take(tb == 0 ? 70 : 12).Select(q => Core.Own.Name(tb, q)))} ... {string.Join(", ", l.TakeLast(tb == 0 ? 40 : 5).Select(q => Core.Own.Name(tb, q)))}"); } return; }
                if (a[1] == "safe")
                {
                    // Does the shelter hold? Zombies and an Eye around a standing player, with and without.
                    Settings(); Mobs = true; bp.Stop(); Player me = Main.player[0]; me.statLifeMax = 400;
                    foreach (bool on in new[] { true, false }) { foreach (NPC n in Main.npc) n.active = false; me.statLife = 400; me.breath = 5; foreach (int kind in new[] { NPCID.Zombie, NPCID.Zombie, NPCID.EyeofCthulhu, NPCID.DemonEye }) NPC.NewNPC(me.GetSource_Misc("t"), (int)me.Center.X + 40, (int)me.Center.Y - 20, kind, 0, 0, 0, 0, 0, 0); int left = 400; for (int q = 0; q < 900 && !me.dead; q++) { if (on) Core.Haven.Hold(); Tick(); left = Math.Min(left, me.statLife); } Console.WriteLine($"RESULT shelter {on}: lowest life {left}, dead {me.dead}, enemies {Main.npc.Count(n => n.active && !n.friendly)}"); }
                    return;
                }
                if (a[1] == "again")
                {
                    // His bug: summon, start over, wait with a zombie in the old boss's place. Is the button still there and does the boss come?
                    Settings(); Mobs = true; bp.Stop(); Terraria.GameInput.PlayerInput.Triggers.Initialize(); Core.Own.Load(Core.Fights.Ready[0]); Core.Duel.Begin(Core.Duel.Tests.Length - 1, 0, 0, true); int bad = 0, came = 0;
                    for (int go = 0; go < 6; go++)
                    {
                        int q = 0; for (; q < 600 && !Core.Duel.Calm; q++) Tick(); for (q = 0; q < 300; q++) { if (q % 50 == 10) for (int z = 0; z < 3; z++) NPC.NewNPC(Core.Buddy.Me.GetSource_Misc("t"), (int)Core.Buddy.Me.Center.X + 500, (int)Core.Buddy.Me.Center.Y - 40, NPCID.Zombie); Tick(); if (!Core.Duel.Calm) { bad++; break; } }
                        Core.Duel.Summon(); for (q = 0; q < 120; q++) Tick(); if (NPC.AnyNPCs(NPCID.KingSlime) && !Core.Duel.Calm) came++; Core.Duel.YourTurn();
                    }
                    Console.WriteLine($"RESULT again: button gone by itself {bad} of 6, boss came {came} of 6, errors {errs}"); Core.Duel.Quit(); return;
                }
                if (a[1] == "sets")
                {
                    foreach (var f in Core.Fights.Ready) { Core.Own.Load(f); string l = string.Join("|", Core.Own.Lines()); var g = Core.Own.Parse(Core.Own.Lines()); Core.Own.Load(g); bool same = l == string.Join("|", Core.Own.Lines()); var odd = f.Foes.Where(q => !Core.Own.All(0).Contains(q.Type)).Select(q => "foe " + q.Type).Concat(new[] { f.Armor, f.Arms, f.Ammo, f.Worn, f.Extra }.SelectMany((z, i) => z.Where(tt => !Core.Own.All(i + 1).Contains(tt)).Select(tt => ItemID.Search.GetName(tt)))); Console.WriteLine($"RESULT set {f.Name}: same {same}, not in the lists: {string.Join(" ", odd)}"); }
                    Console.WriteLine("RESULT blasts " + string.Join(", ", Core.Own.All(2).Where(tt => ContentSamples.ItemsByType[tt].damage <= 0).Select(tt => Core.Own.Name(2, tt)))); Console.WriteLine($"RESULT saving: {Core.Fights.Save()}, {Core.Fights.Save()}, mine {Core.Fights.Mine.Count}, first {Core.Fights.All("")[0].Name}"); Core.Fights.Drop(Core.Fights.Mine[0]); Console.WriteLine($"RESULT after delete {Core.Fights.Mine.Count}"); return;
                }
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; bp.Stop(); Terraria.GameInput.PlayerInput.Triggers.Initialize(); int I(string n) => ItemID.Search.GetId(n);
                if (a[1].StartsWith("set")) { var f = Core.Fights.Ready[int.Parse(a[1][3..])]; a = new[] { "own", string.Join(",", f.Foes.Select(q => NPCID.Search.GetName(q.Type) + ":" + q.Many)), string.Join(",", f.Armor.Select(tt => ItemID.Search.GetName(tt))), string.Join(",", f.Arms.Select(tt => ItemID.Search.GetName(tt))) }; }
                foreach (string foes in a[1].Split('/'))
                {
                    Core.Own.Clear(); foreach (var q in foes.Split(',')) { var z = q.Split(':'); for (int i = 0; i < int.Parse(z[1]); i++) Core.Own.Pick(0, NPCID.Search.GetId(z[0])); } foreach (var q in a[2].Split(',')) Core.Own.Pick(1, I(q)); foreach (var q in a[3].Split(',')) Core.Own.Pick(2, I(q)); int down = (NPC.downedMoonlord ? 1 : 0) + (NPC.downedPlantBoss ? 1 : 0) + (NPC.downedBoss1 ? 1 : 0);
                    Core.Duel.Begin(Core.Duel.Tests.Length - 1, 0, 0); int k = 0, peak = 0; for (; k < 60 * 700 && Core.Duel.Now < Core.Duel.Phase.Between; k++) { Tick(); peak = Math.Max(peak, Core.Own.Left()); }
                    Console.WriteLine($"RESULT own {Core.Own.Title}: bot {Core.Duel.Say(Core.Duel.Bots)}, most life {peak}, killed {Core.Own.Killed}, def {Core.Buddy.Me.statDefense}"); Core.Duel.YourTurn(); for (k = 0; k < 300; k++) Tick(); Console.WriteLine($"RESULT   you: calm {Core.Duel.Calm}, bag {string.Join(" ", Main.LocalPlayer.inventory.Where(i => !i.IsAir).Select(i => i.Name + "x" + i.stack))}"); Core.Duel.Summon(); for (k = 0; k < 120; k++) Tick();
                    foreach (NPC n in Main.ActiveNPCs) if (Core.Own.Is(n)) for (int g = 0; g < 50 && n.active; g++) n.StrikeInstantKill(); for (k = 0; k < 2400 && Core.Duel.Now != Core.Duel.Phase.Done; k++) { Tick(); if (k % 60 == 0) foreach (NPC n in Main.ActiveNPCs) if (Core.Own.Is(n) && !n.dontTakeDamage) n.StrikeInstantKill(); }
                    Console.WriteLine($"RESULT   all struck down: {Core.Duel.Now} {Core.Duel.Result} {Core.Duel.Say(Core.Duel.Yours)}"); Core.Duel.Quit(); for (k = 0; k < 5; k++) Tick(); int down2 = (NPC.downedMoonlord ? 1 : 0) + (NPC.downedPlantBoss ? 1 : 0) + (NPC.downedBoss1 ? 1 : 0); Console.WriteLine($"RESULT   after: marks {down}->{down2}, hard {Main.hardMode}, bosses {Main.npc.Count(n => n.active && n.boss)}, my {Main.myPlayer}, errors {errs}");
                } return;
            }
            if (a[0] == "solo")
            {
                // solo K: a person alone in the arena: waits, summons by button, then by the item.
                Settings(); Mobs = true; bp.Stop(); Terraria.GameInput.PlayerInput.Triggers.Initialize(); Core.Duel.Begin(int.Parse(a[1]), 0, 1, true); for (int k = 0; k < 900; k++) Tick(); int Boss() => Main.npc.Count(n => n.active && n.boss);
                void Say(string w) => Console.WriteLine($"RESULT {w}: {Core.Duel.Now} calm {Core.Duel.Calm} clock {Core.Duel.Clock} bosses {Boss()} my {Main.myPlayer} life {Main.LocalPlayer.statLife} bag {string.Join(" ", Main.LocalPlayer.inventory.Where(i => !i.IsAir).Select(i => i.Name))} {Core.Duel.Result}");
                Say("waiting"); Core.Duel.Summon(); for (int k = 0; k < 120; k++) Tick(); Say("button"); Core.Duel.YourTurn(); for (int k = 0; k < 300; k++) Tick(); Say("again"); var me = Main.LocalPlayer; me.selectedItem = Array.FindIndex(me.inventory, i => i.type is ItemID.MechanicalEye or ItemID.MechanicalSkull);
                Terraria.GameInput.PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = true; for (int k = 0; k < 20; k++) Tick(); Terraria.GameInput.PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = false; for (int k = 0; k < 60; k++) Tick(); Say("item"); for (int k = 0; k < 20000 && Core.Duel.Now != Core.Duel.Phase.Done; k++) Tick(); Say("end"); Core.Duel.Quit(); Tick(); Console.WriteLine($"RESULT after my {Main.myPlayer} ghost {p.ghost} errors {errs}"); return;
            }
            if (a[0] == "duel")
            {
                // duel K: the bot's turn, then a person who only stands there; is everything put back afterwards?
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; bp.Stop(); Terraria.GameInput.PlayerInput.Triggers.Initialize(); p.inventory[5].SetDefaults(ItemID.Wood); p.inventory[5].stack = 7; var at0 = p.position; double t0 = Main.time;
                if (a.Length > 3) { Core.Duel.Gap = int.Parse(a[2]); Core.Duel.Floors = int.Parse(a[3]); } foreach (int which in a[1].Split(',').Select(int.Parse))
                {
                    for (int q = 0; q < 200; q++) Tick(); { int wv = int.Parse(Environment.GetEnvironmentVariable("TB_DEMONS") ?? "0"); Core.Duel.Begin(which, wv % 10, wv / 10); } Console.WriteLine("RESULT has " + Core.Duel.Counted); int hearts = 0; if (!Core.Duel.On) { Console.WriteLine($"RESULT duel {which}: no place"); continue; } long sum = Core.Duel.Sum; int k = 0; for (; k < 60 * 700 && Core.Duel.Now < Core.Duel.Phase.Between; k++) { Tick(); if (k == 260 && which > 2) Console.WriteLine("RESULT later " + Core.Duel.Counted); if (which > 2 && Environment.GetEnvironmentVariable("TB_MECH") != null) Wiring.UpdateMech(); hearts = Math.Max(hearts, Main.item.Count(i => i.active && i.type is 58 or 1734 or 1867)); }
                    Console.WriteLine($"RESULT hearts at once {hearts}"); Console.WriteLine($"RESULT duel {Core.Duel.What.Name}: bot {Core.Duel.Say(Core.Duel.Bots)}, trail {Core.Duel.Trail.Count}, land changed {Core.Duel.Sum != sum}, at {Core.Buddy.Me.position / 16}, bag {Core.Buddy.Me.inventory.Count(i => !i.IsAir)}"); Core.Duel.YourTurn(); for (int q = 0; q < 5; q++) Tick();
                    Console.WriteLine($"RESULT land put back {Core.Duel.Sum == sum}, {string.Join(" ", Main.LocalPlayer.inventory.Where(i => !i.IsAir).Select(i => i.Name + "x" + i.stack))}, head {Main.LocalPlayer.armor[0].Name}, my {Main.myPlayer}, bag {Main.LocalPlayer.inventory.Count(i => !i.IsAir)}, life {Main.LocalPlayer.statLife}"); for (k = 0; k < 800; k++) Tick(); Core.Duel.YourTurn(); Tick(); Console.WriteLine($"RESULT again: try {Core.Duel.Try}, {Core.Duel.Now}, clock {Core.Duel.Clock}, land put back {Core.Duel.Sum == sum}, my {Main.myPlayer}, life {Main.LocalPlayer.statLife}, bag {Main.LocalPlayer.inventory.Count(i => !i.IsAir)}");
                    for (k = 0; k < 60 * 700 && Core.Duel.Now != Core.Duel.Phase.Done; k++) { Core.Duel.Summon(); Tick(); }
                    Console.WriteLine($"RESULT you {Core.Duel.Say(Core.Duel.Yours)}: {Core.Duel.Result}, clock {Core.Duel.Clock}"); Core.Duel.Quit(); for (int q = 0; q < 5; q++) Tick();
                    Console.WriteLine($"RESULT after: my {Main.myPlayer}, ghost {p.ghost}, bag {p.inventory.Count(i => !i.IsAir)}, moved {(p.position - at0).Length():0}, day {Main.dayTime} {Main.time:0}, second player {Main.player[1].active}, bosses {Main.npc.Count(n => n.active && n.boss)}, errors {errs}, wins {Core.Duel.Wins(Core.Duel.Tests[which].Key)}");
                    foreach (var tf in System.IO.Directory.GetFiles(Core.Tape.Folder)) { Console.WriteLine($"RESULT tape {System.IO.Path.GetFileName(tf)} {new System.IO.FileInfo(tf).Length / 1024} KB"); if (tf.EndsWith("csv")) { var tl = System.IO.File.ReadAllLines(tf); foreach (var q in tl.Take(5).Concat(tl.Where(z => z.StartsWith("N,") || z.StartsWith("HURT")).Take(2)).Concat(tl.Skip(tl.Length / 2).Take(1))) Console.WriteLine("RESULT   " + q); } }
                } return;
            }
            if (a[0] == "buddy")
            {
                // buddy SECS: somebody stands at the spawn point, the bot plays as the second character.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; bp.Stop(); p.statLifeMax = 400; p.statLife = 400; p.inventory[5].SetDefaults(ItemID.Wood); p.inventory[5].stack = 7; Console.WriteLine($"RESULT joined {Core.Buddy.Join()}"); Core.Buddy.As(Trips.UpToTheWall); int deaths0 = 0; Terraria.GameInput.PlayerInput.Triggers.Initialize(); void Press(bool d) => Terraria.GameInput.PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = d; var clock = Stopwatch.StartNew(); int k = 0;
                for (; k < int.Parse(a[1]) * 60 && Core.Buddy.On && Core.Buddy.Bot.Mode != BotMode.Off; k++)
                {
                    Tick(); if (k < 7200 || k > 11000) p.statLife = Math.Max(p.statLife, 200); if (Main.myPlayer != (Core.Buddy.Driving ? 1 : 0)) { Console.WriteLine("RESULT stayed swapped"); break; }
                    // Two minutes in: watching for a minute with a zombie next to the person, then steering for half a minute, then a visit.
                    if (k == 7201) { UI.Viewer.Follow = true; p.statLife = 300; for (int z = 0; z < 4; z++) NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)p.Center.X + 60 - z * 40, (int)p.Center.Y, NPCID.Zombie); } if (k == 10800) { Console.WriteLine($"RESULT watched: me {p.position} life {p.statLife} ghost {p.ghost}, zombies after me {Main.npc.Count(n => n.active && n.type == NPCID.Zombie && n.target == 0)}"); UI.Viewer.Follow = false; }
                    if (k is 9000 or 12000) Press(true); if (k is 9002 or 12002) { Console.WriteLine($"RESULT click seen {Main.mouseLeft} at {k}"); Press(false); } if (k is 9004 or 12004) Console.WriteLine($"RESULT let go {!Main.mouseLeft}");
                    if (k == 12100) UI.Viewer.FreeCam = true; if (k == 12105) Press(true); if (k == 12107) { Console.WriteLine($"RESULT camera: click seen {Main.mouseLeft}, bot's body uses it {Core.Buddy.Me.controlUseItem}"); Press(false); UI.Viewer.FreeCam = false; }
                    if (k == 11000) { Console.WriteLine($"RESULT back: ghost {p.ghost}"); Core.Buddy.Bot.ToggleControl(); } if (k == 12700) { Console.WriteLine($"RESULT steering {Core.Buddy.Driving}, my {Main.myPlayer}, bag {Main.LocalPlayer.inventory.Count(i => !i.IsAir)}, person ghost {p.ghost}"); Core.Buddy.Bot.ToggleControl(); }
                    if (k == 12900) { Core.Buddy.GoTo(); Console.WriteLine($"RESULT visit: {p.position} at {Core.Buddy.Me.position}, my {Main.myPlayer}, ghost {p.ghost}"); } var b = Core.Buddy.Me;
                    if (k % 7200 == 0) Console.WriteLine($"RESULT {k / 3600} min: bot {(int)(b.Center.X / 16)},{(int)(b.Center.Y / 16)} life {b.statLife}/{b.statLifeMax} def {b.statDefense} deaths {Core.Buddy.Bot.Runner.Deaths} bag {b.inventory.Count(i => !i.IsAir)} {Core.Buddy.Bot.Doing} | me {(int)(p.Center.X / 16)},{(int)(p.Center.Y / 16)} life {p.statLife} bag {p.inventory.Count(i => !i.IsAir)} dead {p.dead}, {clock.Elapsed.TotalSeconds:0}s real");
                }
                string end = $"{Core.Buddy.Bot.Outcome}, deaths {Core.Buddy.Bot.Runner.Deaths}, bag {Core.Buddy.Me.inventory.Count(i => !i.IsAir)}, hard {Main.hardMode}"; Core.Buddy.Leave(); Core.Buddy.Join(); Console.WriteLine($"RESULT buddy end {k / 60}s: {end}, after coming back bag {Core.Buddy.Me.inventory.Count(i => !i.IsAir)}, errors {errs}"); return;
            }
            if (a[0] == "nap")
            {
                // nap SNAP TRIALS CLOCK: from the worm in the bag to the dead Destroyer, in the morning, with a bed. How long until it is there?
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f;
                for (int tr = 0; tr < int.Parse(a[2]); tr++)
                {
                    After(p, bp, a[1], false, "barebow"); Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); NPC.downedMechBoss1 = false; Main.time = int.Parse(a[3]);
                    foreach (var (gt, gn) in new[] { ((int)ItemID.MechanicalWorm, 1), (ItemID.Dynamite, 90), (ItemID.Chest, 3), (ItemID.DirtBlock, 300), (ItemID.Bed, 1), (ItemID.HealingPotion, 10) }) { Stash.TossOne(p); p.GetItem(0, new Item(gt, gn), GetItemSettings.NPCEntityToPlayerInventorySettings); }
                    var job = new Core.Bosses.DestroyerFight(); bp.Job = job; int k = 0, up = 0, came = 0; for (; k < 25 * 3600 && !job.Finished; k++) { Tick(); if (up == 0 && job.Boxed) up = k; if (came == 0 && NPC.AnyNPCs(NPCID.TheDestroyer)) came = k; }
                    Console.WriteLine($"RESULT nap: box {up / 60}s, boss {came / 60}s, end {k / 60}s, won {job.Won}, {job.Doing} | {string.Join(" / ", BotLog.Recent.Where(l => l.Contains("slept") || l.Contains("sky box")).TakeLast(3))}");
                } return;
            }
            if (a[0] == "mech")
            {
                // mech SNAP twins|prime gear trials: after the Destroyer, with the repeater from its bars. gear: 0 own armor, 1 cobalt, 2 adamantite, 3 hallowed.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; int won = 0;
                for (int tr = 0; tr < int.Parse(a[4]); tr++)
                {
                    After(p, bp, a[1], false, "barebow"); Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); NPC.downedMechBoss1 = true; NPC.downedMechBoss2 = NPC.downedMechBoss3 = false; Main.dayTime = true; Main.time = 48000; foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false;
                    int g = int.Parse(a[3]); int[] set = g == 1 ? new[] { (int)ItemID.CobaltMask, ItemID.CobaltBreastplate, ItemID.CobaltLeggings } : g == 2 ? new[] { (int)ItemID.AdamantiteMask, ItemID.AdamantiteBreastplate, ItemID.AdamantiteLeggings } : g == 3 ? new[] { (int)ItemID.HallowedHelmet, ItemID.HallowedPlateMail, ItemID.HallowedGreaves } : null;
                    if (set != null) for (int i = 0; i < 3; i++) p.armor[i].SetDefaults(set[i]); bool tw = a[2] == "twins";
                    foreach (var (gt, gn) in new[] { (tw ? (int)ItemID.MechanicalEye : ItemID.MechanicalSkull, 1), (ItemID.HallowedRepeater, 1), (ItemID.UnholyArrow, 900), (ItemID.GreaterHealingPotion, 6), (ItemID.DirtBlock, 260) }) { Stash.TossOne(p); p.GetItem(0, new Item(gt, gn), GetItemSettings.NPCEntityToPlayerInventorySettings); }
                    var job = new Core.Bosses.MechFight(tw); bp.Job = job; int k = 0; for (; k < 9 * 3600 && !job.Finished; k++) Tick(); if (job.Won) won++;
                    Console.WriteLine($"RESULT mech {a[2]} gear {g} def {p.statDefense}: {BotLog.Recent.LastOrDefault(l => l.StartsWith("the Twins") || l.StartsWith("Skeletron Prime"))} {k / 60}s");
                }
                Console.WriteLine($"RESULT mech {a[2]} gear {a[3]}: {won} of {a[4]} won"); return;
            }
            if (a[0] == "jump")
            {
                // jump SNAP point seconds: the practice starts of the menu, 0 to 6.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; Restore(p, a[1]); p.statLife = p.statLifeMax2; bp.Later.Clear(); Practice.Points[int.Parse(a[2])].Jump(); int k = 0; string was = "";
                for (; k < int.Parse(a[3]) * 60; k++) { Tick(); if (k % 900 == 0 && bp.Doing != was) { was = bp.Doing; Console.WriteLine($"RESULT   {k / 60}s {was} at {Runner.Where(p)}, hardmode {Main.hardMode}"); } }
                Console.WriteLine($"RESULT jump {Practice.Points[int.Parse(a[2])].Name}: {bp.Doing}, {bp.Runner.Deaths} deaths, Destroyer {NPC.downedMechBoss1}"); return;
            }
            if (a[0] == "quest")
            {
                // quest snapshot seconds item [boss]: with boss it goes on to the Destroyer.
                //  from right after the Wall, with the same gifts as "souls ... all": does the planner get it by itself?
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; bool boss = a.Length > 4 && a[4].StartsWith("boss"), raw = a.Length > 4 && a[4].StartsWith("raw"); After(p, bp, a[1], raw, a.Length > 4 && a[4].Contains("bare") ? a[4] : null); bool wakes = raw && a[4].Contains("bed"); if (raw && a[4].Contains("plate")) { int[] pl = { ItemID.PlatinumHelmet, ItemID.PlatinumChainmail, ItemID.PlatinumGreaves }; for (int g = 0; g < 3; g++) p.armor[g].SetDefaults(pl[g]); } var woke = p.position; if (raw && a[4].StartsWith("rawglass")) { foreach (var (gi, gn) in new[] { ((int)ItemID.Obsidian, 24), (ItemID.Dynamite, 10) }) { int lack = gn - Pack.Count(p, z => z.type == gi); if (lack > 0) { Stash.TossOne(p); p.GetItem(0, new Item(gi, lack), GetItemSettings.NPCEntityToPlayerInventorySettings); } } } if (a.Length > 4 && a[4] == "bossarmor") { int[] plate = { ItemID.AdamantiteMask, ItemID.AdamantiteBreastplate, ItemID.AdamantiteLeggings }; for (int g = 0; g < 3; g++) p.armor[g].SetDefaults(plate[g]); }   // how much would better armor be worth?
                int id = ItemID.Search.GetId(a[3]), k = 0, falls = 0, worst = 0; var stood = p.position; int still = 0, idle = 0; var spots = new List<string>(); string how = "", marks = "", lastly = ""; var job = new Core.Quest(id); bp.Job = job; if (boss) Tune.Bombard = 1f; bool queued = false; Core.Bosses.DestroyerFight kill = null; var had = new HashSet<int>(); foreach (var it in p.inventory) had.Add(it.type);
                for (; k < int.Parse(a[2]) * 60 && (boss ? !(kill != null && kill.Finished) && !(job.Finished && !queued && !p.HasItem(id)) : !job.Finished); k++)
                {
                    if (boss && job.Finished && !queued) { queued = true; marks += $" WORM@{k / 60}"; foreach (var nx in Coffers.Destroyer()) { bp.Later.Enqueue(nx); if (nx is Core.Bosses.DestroyerFight df) kill = df; } }
                    if (queued && bp.Job is Core.Bosses.DestroyerFight && !marks.Contains("box")) marks += $" box@{k / 60} with {Pack.Count(p, i => i.type == ItemID.Dynamite)} sticks, {Pack.Count(p, i => i.type == ItemID.Chest)} chests, {Pack.FillerCount(p)} blocks, {Market.Purse(p) / 10000f:0.0} gold";
                    if (Vector2.Distance(p.position, stood) > 48f || p.dead) { if (still > 60 * 20) spots.Add($"{still / 60}s {bp.Job?.Doing} at {Runner.Where(p)}@{k / 60}"); stood = p.position; still = 0; } else if (++still > 60 * 20) idle++;
                    bool was = p.dead; int al = job.Altars; Tick(); worst = Math.Max(worst, Core.Quest.Ticks); if (wakes && was && !p.dead) { p.position = woke; p.velocity = default; p.fallStart = (int)(p.position.Y / 16); }   // as if from a bed in hell
                    if (p.dead && !was) { falls++; how += " " + (BotLog.Recent.LastOrDefault(l => l.Contains("died at")) ?? "").Split(": ").Last().Split(',')[0].Replace(' ', '_') + "@" + k / 60; }
                    if (job.Altars > al) marks += $" altar{job.Altars}@{k / 60}"; if (k % 60 == 0) foreach (var it in p.inventory) if (!it.IsAir && job.Plan != null && Core.Quest.Keep.Contains(it.type) && had.Add(it.type)) marks += $" {it.Name.Replace(" ", "")}@{k / 60}";
                    if (k % 1800 == 0 && job.Doing != lastly) { lastly = job.Doing; Console.WriteLine($"RESULT   {k / 60}s {lastly} at {Runner.Where(p)}"); }
                }
                Console.WriteLine($"RESULT quest {(kill?.Won == true ? "GOT DESTROYER" : queued || p.HasItem(id) ? "GOT" : "no")} {k / 60}s,{marks}, {falls} deaths{how}, at {Runner.Where(p)}, {(bp.Job ?? job).Doing}, planning at most {worst}ms | {job.Plan}"); Console.WriteLine($"RESULT stood {idle / 60}s: {string.Join(" | ", spots.Take(8))}"); foreach (var (n, v) in job.Spent) Console.WriteLine($"RESULT spent {n}: {v.All / 60}s, there {v.There / 60}s, got {v.Got}"); return;
            }
            if (a[0] == "roost")
            {
                // roost snapshot seconds: right after the Wall, bed and walls in the bag (given): does the bedroom get built?
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; Tune.Bed = Tune.Bunk = 1f; After(p, bp, a[1], true); foreach (var (gi, gn) in new[] { ((int)ItemID.Bed, 1), (ItemID.WoodWall, 60) }) { Stash.TossOne(p); p.GetItem(0, new Item(gi, gn), GetItemSettings.NPCEntityToPlayerInventorySettings); }
                var job = new Core.Roost(); bp.Job = job; int d0 = bp.Runner.Deaths, k = 0; for (; k < int.Parse(a[2]) * 60 && !job.Finished; k++) { Tick(); if (k % 1200 == 0) Console.WriteLine($"RESULT   {k / 60}s {job.Doing} at {Runner.Where(p)}"); }
                Console.WriteLine($"RESULT roost {(BotLog.Recent.Any(l => l.Contains("roost: bed is ready")) ? "BED" : "no")} {k / 60}s, {bp.Runner.Deaths - d0} deaths | {BotLog.Recent.LastOrDefault(l => l.Contains("roost:"))}"); return;
            }
            if (a[0] == "nest")
            {
                // nest snapshot seconds: a bed and forty walls, from the moment it goes down to hell.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; Tune.Bed = 1f; Restore(p, a[1]); p.statLife = p.statLifeMax2; bp.Later.Clear(); bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null;
                var job = new Core.Nest(int.Parse(a[2])); bp.Job = job; int d0 = bp.Runner.Deaths, k = 0, wood = Core.Gear.Wood(p), webs = Pack.Count(p, i => i.type == ItemID.Cobweb);
                for (; k < int.Parse(a[2]) * 60 + 15000 && !job.Finished; k++) { Tick(); if (k % 1800 == 0) Console.WriteLine($"RESULT   {k / 60}s {job.Doing} at {Runner.Where(p)}"); }
                Console.WriteLine($"RESULT nest {(Carpenter.HasBed(p) ? "BED" : "no")} {k / 60}s, walls {Pack.Count(p, i => i.createWall > 0)}, had wood {wood} webs {webs}, {bp.Runner.Deaths - d0} deaths, at {Runner.Where(p)} | {BotLog.Recent.LastOrDefault(l => l.Contains("plan (") || l.Contains("nest:"))}"); return;
            }
            if (a[0] == "glaze")
            {
                // glaze snapshot seconds: twenty pieces of obsidian on the way to hell, from the moment it goes down.
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; if (Tune.Obsidian == 0f) Tune.Obsidian = 24f; if (Tune.Pails == 0f) Tune.Pails = 7f; Tune.Pour = 1f; Restore(p, a[1]); p.statLife = p.statLifeMax2; bp.Later.Clear(); bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null;
                var job = new Core.Glaze(int.Parse(a[2])); bp.Job = job; int d0 = bp.Runner.Deaths, had = Glass.Has(p), k = 0; string marks = ""; int most = had, pk = Pack.BestPick(p);
                for (; k < int.Parse(a[2]) * 60 + 600 && !job.Finished; k++) { Tick(); if (Glass.Has(p) / 5 > most / 5) { most = Glass.Has(p); marks += $" {most}@{k / 60}"; } if (k % 1800 == 0) Console.WriteLine($"RESULT   {k / 60}s {job.Doing} at {Runner.Where(p)}, {Pack.Count(p, i => i.type == ItemID.EmptyBucket)}+{Pack.Count(p, i => i.type == ItemID.WaterBucket)} buckets"); }
                Console.WriteLine($"RESULT glaze {(Glass.Has(p) >= 20 ? "GOT" : "no")} {k / 60}s, {had} to {Glass.Has(p)},{marks}, {bp.Runner.Deaths - d0} deaths, pick {(pk < 0 ? 0 : p.inventory[pk].pick)}, bombs {Pack.Count(p, i => i.type == ItemID.Bomb)} sticks {Pack.Count(p, i => i.type == ItemID.Dynamite)}, at {Runner.Where(p)} | {BotLog.Recent.LastOrDefault(l => l.Contains("glaze:"))}"); return;
            }
            if (a[0] == "glass")
            {
                // glass snapshot: how much obsidian lies in this world by itself, in pieces of how many, and how far from home; and where lava and water lie close together.
                Restore(p, a[1]); var left = new HashSet<Point>(); for (int x = 300; x < Main.maxTilesX - 300; x++) for (int y = 100; y < Main.maxTilesY - 5; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Obsidian) left.Add(new Point(x, y));
                int all = left.Count; var lumps = new List<(int n, Point at)>(); while (left.Count > 0) { var q = new Queue<Point>(); var f = left.First(); left.Remove(f); q.Enqueue(f); int n = 0; while (q.Count > 0) { var c = q.Dequeue(); n++; for (int dx = -3; dx <= 3; dx++) for (int dy = -3; dy <= 3; dy++) { var o = new Point(c.X + dx, c.Y + dy); if (left.Remove(o)) q.Enqueue(o); } } lumps.Add((n, f)); }
                Console.WriteLine($"RESULT glass {all} tiles in {lumps.Count} places, 10 or more: {lumps.Count(l => l.n >= 10)}, 20 or more: {lumps.Count(l => l.n >= 20)}; nearest of 10+: {string.Join(" ", lumps.Where(l => l.n >= 10).OrderBy(l => Math.Abs(l.at.X - Main.spawnTileX) + Math.Abs(l.at.Y - Main.spawnTileY)).Take(5).Select(l => $"{l.n}@{l.at.X - Main.spawnTileX},{l.at.Y}"))}; rock {Main.rockLayer:0} hell {Main.UnderworldLayer}"); return;
            }
            if (a[0] == "book")
            {
                // book snapshot items: how would the planner get these, from what is in the bag?
                After(p, bp, a[1]); var watch = Stopwatch.StartNew(); Core.Book.Refresh(); Console.WriteLine($"RESULT read in {watch.ElapsedMilliseconds}ms, {Core.Book.Ways.Count} items from the world, {Core.Book.Cost.Count(c => c < Core.Book.Never)} reachable");
                foreach (string q in a[2].Split(',')) { int id = ItemID.Search.GetId(q); watch.Restart(); var b = Core.Blueprint.For(p, id, 1, 0); Console.WriteLine($"RESULT {q} #{id} in {watch.Elapsed.TotalMilliseconds:0}ms, alone {Core.Book.Cost[id]:0}s | {b}"); if (Core.Book.Ways.TryGetValue(id, out var ws)) foreach (var w in ws) Console.WriteLine($"RESULT   {w.How} {w.At} {w.Each:0}s prey {(w.Prey == null ? "" : string.Join("/", w.Prey.Select(z => NPCID.Search.GetName(z))))}"); }
                return;
            }
            if (a[0] == "low")
            {
                // low snapshot: how far down could the box over the Destroyer be, by how far it walks? Wyverns need the row to be above 0.45 of the surface line plus half a spawn screen.
                Restore(p, a[1]); string say = ""; foreach (int far in new[] { 50, 150, 300, 500, 800 }) { int bestRow = 0, bestX = 0; for (int c = Main.spawnTileX - far; c <= Main.spawnTileX + far; c += 3) { int hi = Main.maxTilesY; for (int q = -30; q <= 30; q += 2) hi = Math.Min(hi, Grid.SurfaceY(c + q)); if (hi > bestRow) { bestRow = hi; bestX = c - Main.spawnTileX; } } say += $" {far}:{bestRow - 75}@{bestX}"; }
                Console.WriteLine($"RESULT low need {Main.worldSurface * 0.45 + 48:0}, box row by reach{say}"); return;
            }
            if (a[0] == "worm")
            {
                // worm snapshot trials seconds bow,arrow,armor,life,sticks depth rise: the Destroyer against a finished platform in the sky, and with depth > 0 a row of chests that far below its edge.
                Settings(); Mobs = true; var g = a[4].Split(','); int depth = int.Parse(a[5]), rise = int.Parse(a[6]), won = 0;
                for (int tr = 0; tr < int.Parse(a[2]); tr++)
                {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false; foreach (var q in Main.projectile) q.active = false; foreach (var it in Main.item) it.active = false; Deathbed.Clear();
                    p.ghost = false; if (p.dead) { p.dead = false; p.respawnTimer = 0; for (int w = 0; w < 5; w++) Tick(); } Restore(p, a[1]); p.dead = false; Main.hardMode = true; Main.dayTime = false; Main.time = 600; Main.raining = false; Main.bloodMoon = false; NPC.downedMechBoss1 = false;
                    foreach (var it2 in p.inventory) it2.TurnToAir(); int[] set = g[2] == "molten" ? new[] { (int)ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves } : new[] { (int)ItemID.MythrilHat, ItemID.MythrilChainmail, ItemID.MythrilGreaves }; for (int i = 0; i < 3; i++) p.armor[i].SetDefaults(set[i]);
                    (int, int)[] bag = { (int.Parse(g[0]), 1), (ItemID.MoltenPickaxe, 1), (ItemID.DirtBlock, 400), (ItemID.MechanicalWorm, 1), (ItemID.GreaterHealingPotion, 6), (ItemID.Dynamite, Math.Max(1, int.Parse(g[4]))) }; for (int i = 0; i < bag.Length; i++) { p.inventory[i].SetDefaults(bag[i].Item1); p.inventory[i].stack = bag[i].Item2; }
                    p.inventory[54].SetDefaults(int.Parse(g[1])); p.inventory[54].stack = 1000; p.statLifeMax = int.Parse(g[3]); p.statLife = p.statLifeMax; p.ConsumedLifeCrystals = (p.statLifeMax - 100) / 20;
                    int c = a.Length > 8 ? (Village.Standing ? Village.Site.X : Main.spawnTileX) + int.Parse(a[8]) : Main.spawnTileX + 120 + 90 * tr, half = Core.Bosses.Perch.Half, high = Main.maxTilesY; for (int x = c - 60; x <= c + 60; x++) high = Math.Min(high, Grid.SurfaceY(x)); int rw = high - rise;
                    int chests = 0, wide = depth, low = a.Length > 7 ? rw + int.Parse(a[7]) : high; for (int x = c - 6; x <= c + 6; x++) for (int y = rw - 8; y < rw + 4; y++) Main.tile[x, y].ClearEverything();
                    for (int x = c - 3; x <= c + 3; x++) for (int y = rw - 4; y <= rw; y++) if ((y == rw || y == rw - 4 || Math.Abs(x - c) == 3) && !(x == c && y == rw)) { var bt = Main.tile[x, y]; bt.HasTile = true; bt.TileType = TileID.Stone; }
                    for (int x = c - wide; x < c + wide; x++) { for (int y = low - 6; y < low; y++) Main.tile[x, y].ClearEverything(); var bt = Main.tile[x, low]; bt.ClearEverything(); bt.HasTile = true; bt.TileType = TileID.Stone; } for (int x = c - wide; x < c + wide; x += 2) if (WorldGen.PlaceChest(x, low - 1) >= 0) chests++;
                    bool make = a.Length > 9; if (make) { c += 40; rw = Grid.SurfaceY(c); p.inventory[6].SetDefaults(ItemID.Chest); p.inventory[6].stack = 3; p.inventory[7].SetDefaults(ItemID.Wood); p.inventory[7].stack = 20; Main.dayTime = true; Main.time = 45000; Tune.Bombard = 1f; } p.position = new Vector2(c * 16 - 2, rw * 16 - 42); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); int d0 = bp.Runner.Deaths, k = 0; bp.Later.Clear(); bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null;
                    var f = make ? new Core.Bosses.DestroyerFight() : new Core.Bosses.DestroyerFight { perch = Core.Bosses.Perch.Made(c, rw), Boxed = true }; bp.Job = f; for (; k < int.Parse(a[3]) * 60 && !f.Finished && bp.Runner.Deaths == d0; k++) { bp.Gear = null; Tick(); }
                    if (f.Won) won++; int left = 0; for (int x = c - wide; x < c + wide; x++) if (Main.tile[x, low - 1].HasTile && Main.tile[x, low - 1].TileType == TileID.Containers) left++;
                    Console.WriteLine($"RESULT worm {(f.Won ? "won" : bp.Runner.Deaths > d0 ? "died" : "no")} {k / 60}s, chests {chests} (left {left / 2}), its life {f.Life}, mine {p.statLife}, sticks left {Pack.Count(p, i => i.type == ItemID.Dynamite)}, town {Main.npc.Count(n => n.active && n.townNPC)} near {p.townNPCs:0} row {rw} of {Main.worldSurface:0}, arrows {Pack.Count(p, i => i.ammo == AmmoID.Arrow)} | {BotLog.Recent.LastOrDefault(l => l.Contains("hurt by") || l.Contains("died at"))}"); p.dead = false; p.respawnTimer = 0;
                }
                Console.WriteLine($"RESULT worm {won} of {a[2]}"); return;
            }
            if (a[0] == "molten")
            {
                // molten snapshot trials seconds obsidian: the Wall has just fallen, with this much obsidian in the bag (the only gift). Does it get the Molten Pickaxe, and what else?
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; int ok = 0; if (Tune.Molten == 0f) Tune.Molten = 1f;
                for (int tr = 0; tr < int.Parse(a[2]); tr++)
                {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); foreach (var n in Main.npc) if (n.active && !n.townNPC) n.active = false; foreach (var q in Main.projectile) q.active = false; foreach (var it in Main.item) it.active = false; Deathbed.Clear();
                    Restore(p, a[1]); p.dead = false; p.statLife = p.statLifeMax2; if (Stash.FreeSlots(p) < 2) Stash.TossOne(p); p.GetItem(0, a[4][0] == 'w' ? new Item(ItemID.WaterBucket, int.Parse(a[4][1..])) : new Item(ItemID.Obsidian, int.Parse(a[4])), GetItemSettings.NPCEntityToPlayerInventorySettings); if (p.inventory.All(i => i.createTile != TileID.Anvils)) { Stash.TossOne(p); p.GetItem(0, new Item(ItemID.IronAnvil), GetItemSettings.NPCEntityToPlayerInventorySettings); }
                    // Older saves don't know what it saw while building the bridge.
                    if (WorldNotes.Bridge is { } br) for (int c = Math.Min(br.From, br.To); c <= Math.Max(br.From, br.To); c += 40) { var was = p.position; p.position = new Vector2(c * 16, br.DeckAt(c) * 16 - p.height); Molten.Look(p); p.position = was; }
                    int d0 = bp.Runner.Deaths, k = 0, falls = 0; string how = ""; var bed = p.position; var job = new Molten(); bool worth = Molten.Worth(p); bp.Gear = null; bp.Runner.Forget(); bp.Later.Clear(); bp.Job = job; bp.Mode = BotMode.Running;
                    for (; k < int.Parse(a[3]) * 60 && !job.Finished; k++) { bool was = p.dead; Tick(); if (p.dead && !was) { falls++; if (a.Length < 6) break; how += " " + (BotLog.Recent.LastOrDefault(l => l.Contains("died at")) ?? "").Split(new[] { "while " }, 2, StringSplitOptions.None).Last().Split(' ', 2)[0] + ">" + (BotLog.Recent.LastOrDefault(l => l.Contains("died at")) ?? "").Split(": ").Last().Split(' ')[0]; } if (was && !p.dead) { p.position = bed; p.velocity = Vector2.Zero; p.fallStart = (int)(bed.Y / 16); } }
                    bool got = p.HasItem(ItemID.MoltenPickaxe); if (got) ok++;
                    Console.WriteLine($"RESULT molten {(got ? "pickaxe" : p.dead ? "died" : "no")} {k / 60}s worth {worth}, forges {Molten.Forges.Count}, {Pack.Count(p, i => i.type == ItemID.Hellstone)} ore, {Pack.Count(p, i => i.type == ItemID.HellstoneBar)} bars, {Pack.Count(p, i => i.type == ItemID.Obsidian)} obsidian, {Pack.Count(p, i => i.type == ItemID.WaterBucket)} water, {p.statDefense} defense, bow {Gear.Shot(p)}, {Pack.Count(p, Stash.Explosive)} explosives, {falls} deaths{how} | {(p.dead ? BotLog.Recent.LastOrDefault(l => l.Contains("died at")) : BotLog.Recent.LastOrDefault(l => l.Contains("molten:")))}"); p.dead = false; p.respawnTimer = 0;
                }
                Console.WriteLine($"RESULT molten {ok} of {a[2]}"); return;
            }
            if (a[0] == "pour")
            {
                // pour: a bucket of water emptied over a pool of lava, from different heights, in hell and in the caves. How much obsidian comes of it?
                Mobs = false; foreach (bool hell in new[] { false, true }) foreach (int h in new[] { 1, 2, 4, 7, 12 }) foreach (int wide in new[] { 6, 14, 30 })
                {
                    int x0 = Main.spawnTileX + 200, y0 = hell ? Main.UnderworldLayer + 60 : (int)Main.rockLayer + 100; for (int x = x0 - 20; x <= x0 + 20; x++) for (int y = y0 - 18; y <= y0 + 8; y++) { var tl = Main.tile[x, y]; tl.ClearEverything(); if (y > y0 + 2 || Math.Abs(x - x0) > wide / 2) { tl.HasTile = true; tl.TileType = TileID.Stone; } else if (y >= y0) { tl.LiquidAmount = 255; tl.LiquidType = LiquidID.Lava; } }
                    p.position = new Vector2(x0 * 16, (y0 - 40) * 16); for (int k = 0; k < 30; k++) { p.velocity = Vector2.Zero; p.statLife = 100; Tick(); }
                    int c = 0; for (int b = 0; b < 4; b++) { var wt = Main.tile[x0 + (b % 2 == 0 ? 0 : wide / 4), y0 - h]; wt.LiquidType = LiquidID.Water; wt.LiquidAmount = 255; Liquid.AddWater(x0 + (b % 2 == 0 ? 0 : wide / 4), y0 - h); for (int k = 0; k < 420; k++) { p.position = new Vector2(x0 * 16, (y0 - 40) * 16); p.velocity = Vector2.Zero; p.statLife = 100; Tick(); } if (b == 0) for (int x = x0 - 20; x <= x0 + 20; x++) for (int y = y0 - 18; y <= y0 + 8; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Obsidian) c++; }
                    int n = 0; for (int x = x0 - 20; x <= x0 + 20; x++) for (int y = y0 - 18; y <= y0 + 8; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Obsidian) n++;
                    Console.WriteLine($"RESULT pour {(hell ? "hell" : "caves")} from {h} over {wide} wide: {c} from one, {n} from four");
                }
                return;
            }
            if (a[0] == "pail")
            {
                // pail TRIES EMPTIES BOMBS SECONDS: a cave with a pool of water left and one of lava right of it. How much obsidian ends up in the bag?
                Settings(); Mobs = false; Runner.ThinkTicks = 1f / 2600f; if (Tune.Pails == 0f) Tune.Pails = 7f; if (Tune.Obsidian == 0f) Tune.Obsidian = 24f; Tune.Pour = 1f;
                for (int tr = 0; tr < int.Parse(a[1]); tr++)
                {
                    Main.rand = new Terraria.Utilities.UnifiedRandom(tr * 7919 + 5); int x0 = Main.spawnTileX + (tr % 2 == 0 ? 1 : -1) * (250 + tr / 2 * 115), y0 = (int)Main.rockLayer + 90, low = tr % 4; for (int w = 0; w < 1200 && p.dead; w++) Tick(); foreach (var it in Main.item) it.active = false; foreach (var n in Main.npc) if (!n.townNPC) n.active = false;
                    for (int x = x0 - 50; x <= x0 + 50; x++) for (int y = y0 - 20; y <= y0 + 14; y++)
                    {
                        var tl = Main.tile[x, y]; tl.ClearEverything(); bool wp = x > x0 - 30 && x < x0 - 14 && y > y0 && y < y0 + 6, lp = x > x0 + 12 && x < x0 + 30 && y > y0 && y < y0 + 9;
                        if ((y > y0 || y < y0 - 14 || Math.Abs(x - x0) > 46) && !wp && !lp) { tl.HasTile = true; tl.TileType = TileID.Stone; } else if (wp) { tl.LiquidType = LiquidID.Water; tl.LiquidAmount = 255; } else if (lp && y > y0 + low) { tl.LiquidType = LiquidID.Lava; tl.LiquidAmount = 255; }
                    }
                    for (int i = 0; i < 58; i++) p.inventory[i].TurnToAir(); (int, int)[] bag = { (ItemID.SilverPickaxe, 1), (ItemID.WoodenBow, 1), (ItemID.WoodenArrow, 200), (ItemID.DirtBlock, 100), (ItemID.EmptyBucket, int.Parse(a[2])), (ItemID.Bomb, Math.Max(1, int.Parse(a[3]))) }; for (int i = 0; i < bag.Length; i++) p.inventory[i] = new Item(bag[i].Item1, bag[i].Item2);
                    if (a[3] == "0") p.inventory[0] = new Item(ItemID.GoldPickaxe); p.dead = false; p.statLifeMax = 200; p.statLife = 200; p.position = new Vector2(x0 * 16, y0 * 16 - 26); p.velocity = default; p.fallStart = (int)(p.position.Y / 16);
                    int d0 = bp.Runner.Deaths, k = 0, most = 0; bp.Gear = null; bp.Runner.Forget(); bp.Later.Clear(); bp.Start(new ColumnGoal(x0, 100000)); bp.Gear = null; bp.Job = new Walk(() => new SpotGoal(x0 + (k / 1200 % 2 == 0 ? 4 : -4), y0, 0), "waiting about");
                    for (; k < int.Parse(a[4]) * 60 && bp.Runner.Deaths == d0 && Glass.Has(p) < 20; k++) { if (bp.Job == null) bp.Job = new Walk(() => new SpotGoal(x0 + (k / 1200 % 2 == 0 ? 4 : -4), y0, 0), "waiting about"); Tick(); int n = 0; if (k % 60 == 0) { for (int x = x0 + 5; x <= x0 + 35; x++) for (int y = y0; y <= y0 + 9; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Obsidian) n++; most = Math.Max(most, n + Glass.Has(p)); } }
                    Console.WriteLine($"RESULT pail lava {low} lower: {Glass.Has(p)} obsidian in {k / 60}s, {most} made, {Pack.Count(p, i => i.type == ItemID.WaterBucket)} full, {Pack.Count(p, i => i.type == ItemID.EmptyBucket)} empty, deaths {bp.Runner.Deaths - d0}, {bp.Doing}");
                }
                return;
            }
            if (a[0] == "scan")
            {
                // scan snapshot: what lies around in this world, and how far from where it stands.
                Restore(p, a[1]); var me = Runner.Where(p); 
                foreach (string q in a[2].Split(',')) { int ty = TileID.Search.GetId(q); var d = new List<int>(); int hell = 0; for (int x = 45; x < Main.maxTilesX - 45; x++) for (int y = 60; y < Main.maxTilesY - 40; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ty) { d.Add(Math.Abs(x - me.X) + Math.Abs(y - me.Y)); if (y > Main.UnderworldLayer) hell++; } d.Sort();
                    Console.WriteLine($"RESULT scan {q}: {d.Count}, {hell} in hell, nearest {(d.Count > 0 ? d[0] : -1)}, to its way down {(ty == TileID.Obsidian && WorldNotes.Way.Count > 0 ? string.Join("/", new[] { 25, 50, 80, 120 }.Select(z => Near(ty, z).ToString())) : "")} of {WorldNotes.Way.Count}, within 100 {d.Count(z => z < 100)}, 200 {d.Count(z => z < 200)}, 400 {d.Count(z => z < 400)}, 800 {d.Count(z => z < 800)}"); }
                if (a[2].StartsWith("DemonAltar")) { var L = new List<string>(); for (int x = 45; x < Main.maxTilesX - 45; x++) for (int y = 60; y < Main.maxTilesY - 40; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.DemonAltar && Main.tile[x, y].TileFrameX % 54 == 0 && Main.tile[x, y].TileFrameY == 0) { int ev = 0; for (int i = -15; i <= 15; i++) for (int j = -15; j <= 15; j++) if (Grid.InBounds(x + i, y + j) && Main.tile[x + i, y + j].TileType is TileID.Ebonstone or TileID.Crimstone) ev++; L.Add($"{x - Main.spawnTileX}/{y - (int)Main.worldSurface}{(ev > 60 ? "e" : "")}"); } Console.WriteLine($"RESULT scan altars rock layer at +{Main.rockLayer - Main.worldSurface:0}, dungeon {Main.dungeonX - Main.spawnTileX}: {string.Join(" ", L)}"); }
                if (System.IO.File.Exists("/tmp/pts/" + a[1])) { var P = System.IO.File.ReadAllLines("/tmp/pts/" + a[1]).Select(l => l.Split(' ').Select(int.Parse).ToArray()).ToArray(); foreach (int ty in new[] { (int)TileID.Obsidian, TileID.DemonAltar }) { var seen = new HashSet<Point>(); int dry = 0, first = -1, best = 0; foreach (var w in P) { int here = 0; for (int x = w[1] - 60; x <= w[1] + 60; x++) for (int y = w[2] - 33; y <= w[2] + 33; y++) if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ty) { here++; if (seen.Add(new Point(x, y)) && !Grid.Lava(x, y - 1) && !Grid.Lava(x - 1, y) && !Grid.Lava(x + 1, y)) dry++; } if (here > best) best = here; if (here >= 20 && first < 0) first = w[0] / 3600; }
                    Console.WriteLine($"RESULT route {TileID.Search.GetName(ty)}: on screen {seen.Count}, {dry} not next to lava, {best} at once, first 20 at minute {first}"); } }
                int Near(int ty, int r) { var seen = new HashSet<Point>(); foreach (var w in WorldNotes.Way) for (int x = w.X - r; x <= w.X + r; x++) for (int y = w.Y - Math.Min(r, 35); y <= w.Y + Math.Min(r, 35); y++) if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ty) seen.Add(new Point(x, y)); return seen.Count; }
                return;
            }
            if (a[0] == "blast")
            {
                // blast: which tiles a stick of dynamite breaks before and in hardmode, by trying it.
                Settings(); foreach (bool hard in new[] { false, true }) { Main.hardMode = hard; var say = new List<string>();
                    foreach (string q in a[1].Split(',')) { int ty = TileID.Search.GetId(q), x = Main.spawnTileX, y = (int)Main.worldSurface + 60; for (int i = -6; i <= 6; i++) for (int j = -6; j <= 6; j++) { Main.tile[x + i, y + j].ClearEverything(); if (i * i + j * j > 1 && i * i + j * j < 20) WorldGen.PlaceTile(x + i, y + j, ty, true, true); }
                        int had = 0; for (int i = -6; i <= 6; i++) for (int j = -6; j <= 6; j++) if (Main.tile[x + i, y + j].HasTile) had++; foreach (var it in Main.item) it.active = false;
                        var z = Projectile.NewProjectileDirect(null, new Vector2(x * 16 + 8, y * 16 + 8), Vector2.Zero, ProjectileID.Dynamite, 250, 10f, 0); z.timeLeft = 4; p.position = new Vector2(x * 16 - 1200, y * 16); for (int k = 0; k < 10; k++) { p.statLife = p.statLifeMax; Tick(); }
                        int left = 0; for (int i = -6; i <= 6; i++) for (int j = -6; j <= 6; j++) if (Main.tile[x + i, y + j].HasTile && Main.tile[x + i, y + j].TileType == ty) left++; say.Add($"{q} {had}->{left}, {Main.item.Where(i => i.active).Sum(i => i.stack)} items"); }
                    Console.WriteLine($"RESULT blast hardmode {hard}: {string.Join(" | ", say)}"); } return;
            }
            if (a[0] == "facts")
            {
                // What the game says itself: recipes of an item, who drops it, and what a boss can take.
                void Rec(int id) { for (int q = 0; q < Recipe.numRecipes; q++) if (Main.recipe[q].createItem.type == id) { var rc = Main.recipe[q]; Console.WriteLine($"RESULT recipe {rc.createItem.Name} x{rc.createItem.stack}: {string.Join(", ", rc.requiredItem.Select(z => z.Name + " x" + z.stack))} at {string.Join("/", rc.requiredTile.Select(z => TileID.Search.GetName(z)))}{(rc.Conditions.Count > 0 ? " if " + string.Join(",", rc.Conditions.Select(c => c.Description.Value)) : "")}"); } }
                void Drop(int id) { var l = new List<string>(); for (int n = -65; n < NPCID.Count; n++) { try { foreach (var r in Main.ItemDropsDB.GetRulesForNPCID(n, false)) { var o = new List<Terraria.GameContent.ItemDropRules.DropRateInfo>(); r.ReportDroprates(o, new Terraria.GameContent.ItemDropRules.DropRateInfoChainFeed(1f)); foreach (var d in o) if (d.itemId == id) l.Add($"{Lang.GetNPCNameValue(n)} {d.dropRate:0.###} x{d.stackMin}-{d.stackMax}{(d.conditions is { Count: > 0 } ? " [" + string.Join(",", d.conditions.Select(c => c.GetType().Name)) + "]" : "")}"); } } catch { } } var it = new Item(id); Console.WriteLine($"RESULT item {it.Name}: dmg {it.damage} use {it.useTime} pick {it.pick} hammer {it.hammer} shoot {it.shootSpeed} value {it.value} | drops: {string.Join("; ", l.Distinct().Take(12))}"); }
                foreach (string q in a[1].Split(',')) { int id = ItemID.Search.GetId(q); Drop(id); Rec(id); }
                foreach (string q in a[2].Split(',')) { var n = new NPC(); n.SetDefaults(NPCID.Search.GetId(q)); Console.WriteLine($"RESULT npc {n.TypeName}: life {n.lifeMax} def {n.defense} dmg {n.damage}"); }
                foreach (int pr in new[] { ProjectileID.Dynamite, ProjectileID.Bomb, ProjectileID.Grenade, ProjectileID.HolyArrow, ProjectileID.IchorArrow, ProjectileID.JestersArrow, ProjectileID.UnholyArrow, ProjectileID.HellfireArrow }) { var z = new Projectile(); z.SetDefaults(pr); Console.WriteLine($"RESULT shot {z.Name}: pierce {z.penetrate} static immunity {z.usesIDStaticNPCImmunity} local {z.usesLocalNPCImmunity} {z.localNPCHitCooldown}"); }
                return;
            }
            if (a[0] == "wallmath")
            {
                var eye = new NPC(); eye.SetDefaults(NPCID.WallofFleshEye); var mouth = new NPC(); mouth.SetDefaults(NPCID.WallofFlesh);
                Console.WriteLine($"RESULT mouth life {mouth.lifeMax} def {mouth.defense} dmg {mouth.damage} | eye life {eye.lifeMax} def {eye.defense}");
                void W(int g, int am) { var gi = new Item(g); int dm = gi.damage + (am > 0 ? new Item(am).damage : 0); int e1 = Math.Max(1, dm - eye.defense / 2), m1 = Math.Max(1, dm - mouth.defense / 2);
                    Console.WriteLine($"RESULT {gi.Name}{(am > 0 ? " + " + new Item(am).Name : "")}: eye hit {e1}, hits {Math.Ceiling(8000.0 / e1)}, {8000.0 / e1 * gi.useTime / 60:0}s | mouth {m1} | buy {gi.value / 10000.0:0.####}g"); }
                foreach (int g in new[] { ItemID.GoldBow, ItemID.PlatinumBow, ItemID.DemonBow, ItemID.TendonBow, ItemID.MoltenFury }) foreach (int am in new[] { ItemID.FlamingArrow, ItemID.JestersArrow, ItemID.UnholyArrow, ItemID.HellfireArrow }) W(g, am);
                foreach (int g in new[] { ItemID.Musket, ItemID.TheUndertaker, ItemID.Minishark, ItemID.PhoenixBlaster }) { W(g, ItemID.MusketBall); W(g, ItemID.MeteorShot); }
                W(ItemID.Grenade, 0); W(ItemID.Bomb, 0); W(ItemID.Beenade, 0); W(ItemID.WaterBolt, 0);
                foreach (int want in new[] { ItemID.MoltenFury, ItemID.PhoenixBlaster, ItemID.HellstoneBar, ItemID.JestersArrow, ItemID.DemonBow, ItemID.TendonBow, ItemID.NightmarePickaxe, ItemID.DeathbringerPickaxe, ItemID.HellfireArrow, ItemID.MeteorShot, ItemID.SuspiciousLookingEye })
                    for (int q = 0; q < Recipe.numRecipes; q++) if (Main.recipe[q].createItem.type == want) { var rc = Main.recipe[q]; Console.WriteLine($"RESULT recipe {rc.createItem.Name} x{rc.createItem.stack}: {string.Join(", ", rc.requiredItem.Select(z => z.Name + " x" + z.stack))} at {string.Join("/", rc.requiredTile.Select(z => TileID.Search.GetName(z)))}"); }
                foreach (int pk in new[] { ItemID.GoldPickaxe, ItemID.PlatinumPickaxe, ItemID.NightmarePickaxe, ItemID.DeathbringerPickaxe }) Console.WriteLine($"RESULT pick {new Item(pk).Name} {new Item(pk).pick}");
                return;
            }
            if (a[0] == "eyemath")
            {
                var e = new NPC(); e.SetDefaults(NPCID.EyeofCthulhu);
                Console.WriteLine($"RESULT eye life {e.lifeMax} def {e.defense} dmg {e.damage}");
                foreach (int b in new[] { ItemID.WoodenBow, ItemID.IronBow, ItemID.SilverBow, ItemID.GoldBow, ItemID.PlatinumBow })
                    foreach (int ar in new[] { ItemID.WoodenArrow, ItemID.FlamingArrow, ItemID.JestersArrow })
                    {
                        var bi = new Item(b); var ai = new Item(ar); int hit = Math.Max(1, bi.damage + ai.damage - e.defense / 2);
                        Console.WriteLine($"RESULT {bi.Name}+{ai.Name}: hit {hit}, arrows {Math.Ceiling(e.lifeMax / (double)hit)}, seconds {e.lifeMax / (double)hit * bi.useTime / 60:0}");
                    }
                return;
            }
            if (a[0] == "hell2")
            {
                // hell2 hot|any trials seed mobs seconds: dropped somewhere in hell, on a hot floor or anywhere at all, with a bridge still to build. What kills it there?
                Settings(); Mobs = a[4] == "1"; Runner.ThinkTicks = 1f / 2600f; var rnd = new Random(int.Parse(a[3])); int n = int.Parse(a[2]), secs = int.Parse(a[5]); bool hot = a[1] == "hot", over = a[1] is "lava" or "drop", drop = a[1] == "drop", pond = a[1] == "wet", spider = a[1] == "weakcave" && secs == 30, weak = a[1] is "weak" or "weakcave", rock = a[1] == "boulder"; var rocks = new Dictionary<Point, Point>();
                var spots = new List<Point>(); int U = Main.UnderworldLayer;
                if (rock) for (int x = 200; x < Main.maxTilesX - 200; x++) for (int y = (int)Main.worldSurface; y < U; y++)
                {
                    if (!Main.tile[x, y].HasTile || Main.tile[x, y].TileType != TileID.PressurePlates || Grid.Blocks(x, y - 1) || Grid.Blocks(x + 1, y) || Grid.Blocks(x + 1, y - 2)) continue; float best = 1e9f; Point rk = default;
                    for (int u = x - 25; u <= x + 25; u++) for (int v = y - 45; v < y - 2; v++) if (Main.tile[u, v].HasTile && Main.tile[u, v].TileType == TileID.Boulder && Main.tile[u, v].TileFrameX == 0 && Main.tile[u, v].TileFrameY == 0) { float d = Math.Abs(u - x) * 2 + y - v; if (d < best) { best = d; rk = new Point(u, v); } }
                    if (best < 1e9f) { spots.Add(new Point(x, y)); rocks[new Point(x, y)] = rk; }
                }
                if (!rock) for (int x = 420; x < Main.maxTilesX - 420; x++) for (int y = drop || pond || a[1] == "weakcave" ? (int)Main.worldSurface : U + 5; y < Main.maxTilesY - 40; y++)
                {
                    if (pond) { if (y > U - 30 || (x * 3 + y) % 11 != 0) continue; bool all = true; for (int c = 0; c < 2; c++) for (int d = -3; d <= 0; d++) all &= !Grid.Blocks(x + c, y + d) && Main.tile[x + c, y + d].LiquidAmount > 200 && Main.tile[x + c, y + d].LiquidType == LiquidID.Water; if (all) spots.Add(new Point(x, y)); continue; }
                    if (a[1] == "weakcave" && (y > U - 60 || (spider ? Main.tile[x, y].WallType != WallID.SpiderUnsafe : (x + y * 3) % 13 != 0))) continue; if (!over && !Grid.Support(x, y + 1)) continue; if (over) { int z = 1; while (z < (drop ? 100 : 40) && !Grid.Support(x, y + z) && !Grid.Support(x + 1, y + z) && !Grid.BadLiquid(x, y + z)) z++; if (drop) { if (z < 38 || z >= 100 || !Grid.Support(x, y + z) && !Grid.Support(x + 1, y + z) || (x + y) % 7 != 0) continue; } else if (z < 4 || z >= 40 || !Grid.BadLiquid(x, y + z) || (x + y) % 7 != 0) continue; } bool ok = true; for (int k = 0; k < 2 && ok; k++) for (int h = 0; h < 3 && ok; h++) ok = !Grid.Blocks(x + k, y - h) && Main.tile[x + k, y - h].LiquidAmount == 0;
                    if (ok && drop && secs == 31) { bool web = false; for (int z = 1; z < 45 && !web; z++) web = Main.tile[x, y + z].HasTile && Main.tile[x, y + z].TileType == TileID.Cobweb; ok = web; }
                    if (ok && (!hot || TileID.Sets.TouchDamageHot[Main.tile[x, y + 1].TileType] && Grid.Solid(x, y + 1))) spots.Add(new Point(x, y));
                }
                Console.WriteLine($"RESULT hell2 {spots.Count} spots"); int died = 0, done = 0; float burn = 0; var why = new Dictionary<string, int>();
                for (int i = 0; i < n && spots.Count > 0; i++)
                {
                    var at = spots[rnd.Next(spots.Count)]; if (!over && !pond && !rock && !Grid.Support(at.X, at.Y + 1) || Grid.Blocks(at.X, at.Y) || Grid.Blocks(at.X + 1, at.Y - 2)) { i--; if (rnd.Next(2000) == 0) break; continue; }
                    foreach (var np in Main.npc) if (np.active && !np.townNPC) np.active = false; foreach (var pr in Main.projectile) pr.active = false;
                    foreach (var it in p.inventory) it.TurnToAir(); for (int q = 0; q < p.buffType.Length; q++) { p.buffType[q] = 0; p.buffTime[q] = 0; }
                    int[] kit = { ItemID.GoldPickaxe, 1, ItemID.GoldBow, 1, ItemID.WoodenArrow, 400, ItemID.StoneBlock, 600, ItemID.LesserHealingPotion, 6, ItemID.Wood, 80, ItemID.WoodPlatform, 60, ItemID.Torch, 40, ItemID.WorkBench, 1 }; for (int q = 0; q < kit.Length; q += 2) p.inventory[q / 2] = new Item(kit[q], kit[q + 1]);
                    p.armor[0] = new Item(ItemID.IronHelmet); p.armor[1] = new Item(ItemID.IronChainmail); p.armor[2] = new Item(ItemID.IronGreaves);
                    p.dead = false; p.statLifeMax = weak ? 200 : 180; p.statLife = weak ? 80 : over ? 160 : 140; p.ConsumedLifeCrystals = 5; p.position = new Vector2(at.X * 16 + rnd.Next(0, 12), (at.Y + 1) * 16 - 42); p.velocity = over ? new Vector2((float)rnd.NextDouble() * 6f - 3f, rnd.Next(0, 9)) : Vector2.Zero; p.miscEquips[4] = a.Length > 6 && a[6] != "0" ? new Item(int.Parse(a[6])) : new Item(); p.fallStart = (int)(p.position.Y / 16); if (weak) { p.AddBuff(BuffID.PotionSickness, 3000); p.potionDelay = 3000; } p.breath = pond ? p.breathMax * rnd.Next(35, 75) / 100 : p.breathMax; p.RemoveAllGrapplingHooks(); WorldNotes.Bridge = null;
                    bp.Start(new ColumnGoal(at.X, 100000)); bp.Job = new HellRun(); int d0 = bp.Runner.Deaths, b = 0, k2 = 0, still = 0; Vector2 was2 = p.position; BotLog.Write($"DROP {i} at {at}", true); string lastDo = "";
                    if (spider)
                    {
                        p.statLifeMax = 140; p.statLife = 140; p.inventory[1] = new Item(ItemID.IronBow); p.armor[0] = new Item(); p.armor[2] = new Item(); p.potionDelay = 0; p.ClearBuff(BuffID.PotionSickness); int put = 0;
                        for (int tr = 0; tr < 4000 && put < 5; tr++) { int sx = at.X + rnd.Next(-26, 27), sy = at.Y + rnd.Next(-14, 15); if (Math.Abs(sx - at.X) < 12 || Grid.Blocks(sx, sy) || Grid.Blocks(sx + 1, sy) || Grid.Blocks(sx, sy - 1) || !Grid.Support(sx, sy + 1)) continue; int id = NPC.NewNPC(null, sx * 16 + 8, sy * 16 + 16, NPCID.WallCreeper); Main.npc[id].timeLeft = 3600; put++; }
                    }
                    if (rock) { var rk = rocks[at]; for (int c = 0; c < 4; c++) Main.tile[rk.X + c % 2, rk.Y + c / 2].ClearTile(); Projectile.NewProjectile(null, rk.X * 16 + 15.5f, rk.Y * 16 + 16f, 0f, 0f, ProjectileID.Boulder, 70, 10f); p.statLifeMax = 120; p.statLife = 110; p.velocity.X = rnd.Next(-3, 4); }
                    var hist = new Queue<string>();
                    for (; k2 < secs * 60 && !p.dead && bp.Runner.Deaths == d0; k2++)
                    {
                        bp.Gear = null; Tick(); if (p.HasBuff(BuffID.Burning)) b++; lastDo = bp.Doing;
                        hist.Enqueue($"{k2} {p.position.X / 16f:0.0},{p.Bottom.Y / 16f:0.0} v{p.velocity.X:0.0},{p.velocity.Y:0.0} hp{p.statLife} {(p.controlLeft ? "L" : "")}{(p.controlRight ? "R" : "")}{(p.controlJump ? "J" : "")}{(p.controlDown ? "D" : "")}{(p.controlUseItem ? "u" : "")} {p.HeldItem.Name}/{p.itemAnimation} aim {Main.MouseWorld.X / 16f - at.X:0.0},{Main.MouseWorld.Y / 16f - at.Y:0.0} {bp.Doing}"); if (hist.Count > 240) hist.Dequeue();
                        if (bp.Job is HellRun { Building: not null }) break;
                    }
                    bool dd = p.dead || bp.Runner.Deaths != d0; if (dd) { died++; string lastDeath = System.Text.RegularExpressions.Regex.Match(BotLog.Recent.LastOrDefault(q => q.Contains("died at")) ?? "?", @": ([^:(]*) \(").Groups[1].Value; string w = lastDeath + " / " + System.Text.RegularExpressions.Regex.Replace(lastDo, @"\d+", "N"); why[w] = why.GetValueOrDefault(w) + 1; } else done += bp.Job is HellRun { Building: not null } ? 1 : 0; burn += b;
                    if (b > 200 || dd) { BotLog.Write($"DRILL {i} at {at} {(dd ? "DIED" : "")} burnt {b} after {k2} doing {lastDo}", true); int cc = 0; foreach (var hq in hist) if (cc++ % 6 == 0) BotLog.Write("  H " + hq); BotLog.Map("where it was", (int)(p.position.X / 16), (int)(p.position.Y / 16), 14, 9); }
                    if (p.dead) { p.dead = false; p.respawnTimer = 0; p.Spawn(PlayerSpawnContext.ReviveFromDeath); }
                }
                Console.WriteLine($"RESULT hell2 {a[1]} trials {n} died {died} started a bridge {done} burning {burn / 60f / n:0.0}s each"); foreach (var kv in why.OrderByDescending(q => q.Value)) Console.WriteLine($"RESULT   {kv.Value} {kv.Key}"); return;
            }
            if (a[0] == "crater")
            {
                // crater snapshot trials seconds mobs: a hole blown into the middle of a finished bridge, doll and dynamite in the bag. Does it get across to the end it wants to start from?
                Runner.ThinkTicks = 1f / 2600f; Mobs = a[4] == "1"; Restore(p, a[1]); var rnd = new Random(9); int good = 0; double sum = 0; if (bp.Job is not HellRun h0) { Console.WriteLine("RESULT crater no bridge"); return; }
                var br = (Core.Bosses.WallBridge)F(h0, "done").GetValue(h0); int L0 = Math.Min(br.From, br.To), R0 = Math.Max(br.From, br.To), goal = (L0 + R0) / 2 < Main.maxTilesX / 2 ? -1 : 1;
                for (int tr = 0; tr < int.Parse(a[2]); tr++)
                {
                    int cx = L0 + 150 + rnd.Next(Math.Max(1, R0 - L0 - 300)), cy = br.DeckAt(cx) + 1, rad = 5 + rnd.Next(6);
                    for (int x = cx - rad; x <= cx + rad; x++) for (int y = cy - rad; y <= cy + rad; y++) if ((x - cx) * (x - cx) + (y - cy) * (y - cy) < rad * rad) WorldGen.KillTile(x, y, noItem: true);
                    for (int w = 0; w < 2; w++)
                    {
                        if ((w == 0 ? 1 : -1) != ((br.From + br.To) / 2 < Main.maxTilesX / 2 ? -1 : 1)) continue;
                        // From either side, along the bridge with the planner, as before a fight and on patrol.
                        int from = cx + (w == 0 ? -rad - 12 : rad + 12), to = cx + (w == 0 ? rad + 60 : -rad - 60), k = 0; p.dead = false; p.statLife = p.statLifeMax2; p.position = new Vector2(from * 16, br.DeckAt(from) * 16 - 42); p.velocity = Vector2.Zero; p.fallStart = (int)(p.position.Y / 16); p.RemoveAllGrapplingHooks();
                        F(h0, "walk").SetValue(h0, w == 0 ? 1 : -1); F(h0, "stretch").SetValue(h0, w == 0 ? 1 : -1); F(h0, "launchFails").SetValue(h0, 0); bp.Legs.Forget(); bool over = false;
                        for (; k < 60 * int.Parse(a[3]) && !p.dead && bp.Job == h0; k++) { p.inventory[37] = new Item(ItemID.Dynamite, 40); p.inventory[36] = new Item(ItemID.GuideVoodooDoll); bp.Gear = null; Tick(); int hx = Runner.Where(p).X; if (w == 0 ? hx >= cx + rad + 6 : hx <= cx - rad - 6) { over = true; break; } }
                        if (over) { good++; sum += k / 60.0; } Console.WriteLine($"RESULT crater {rad} at {cx},{cy} {(w == 0 ? "to the right" : "to the left")}: {(over ? "over" : p.dead ? "died" : "not over")} {k / 60}s at {Runner.Where(p)}, {bp.Doing}"); if (p.dead) { p.dead = false; p.respawnTimer = 0; }
                    }
                }
                Console.WriteLine($"RESULT crater {good} of {a[2]}, {(good > 0 ? sum / good : 0):0}s"); return;
            }
            if (a[0] == "reroom")
            {
                // reroom snapshot trials seconds mobs: the Guide's room on a finished bridge, blown up by a stick somewhere in it, him gone. Is there a room again, and how soon?
                Runner.ThinkTicks = 1f / 2600f; Mobs = a[4] == "1"; Restore(p, a[1]); var rnd = new Random(5); int good = 0, tried = 0; double sum = 0;
                if (bp.Job is not HellRun hr) { Console.WriteLine("RESULT reroom no bridge"); return; }
                Core.Lodge L() => (Core.Lodge)F(hr, "lodge").GetValue(hr); var bridge = (Core.Bosses.WallBridge)F(hr, "done").GetValue(hr);
                void Kit() { foreach (var it in p.inventory) if (it.type is ItemID.GuideVoodooDoll) it.TurnToAir(); if ((L()?.Stands ?? false) || tried > 0) p.inventory[37] = new Item(ItemID.Dynamite, 40); if (Gear.Wood(p) < 80) p.inventory[38] = new Item(ItemID.Wood, 80); if (Pack.FillerCount(p) < 200) p.inventory[39] = new Item(ItemID.StoneBlock, 300); p.statLife = p.statLifeMax2; }
                void At(int x) { p.dead = false; p.position = new Vector2(x * 16, bridge.DeckAt(x) * 16 - 42); p.velocity = Vector2.Zero; p.fallStart = (int)(p.position.Y / 16); p.RemoveAllGrapplingHooks(); }
                At((bridge.From + bridge.To) / 2); int k = 0; for (; k < 60 * 400 && !(L()?.Stands ?? false) && bp.Job == hr; k++) { Kit(); bp.Gear = null; Tick(); if (p.dead) At((bridge.From + bridge.To) / 2); }
                if (!(L()?.Stands ?? false)) { Console.WriteLine($"RESULT reroom no first room in {k / 60}s"); return; }
                for (; tried < int.Parse(a[2]); tried++)
                {
                    var l = L(); var site = (Point)F(l, "site").GetValue(l); int way = l.Way, cx = site.X + rnd.Next(-1, 10), cy = site.Y - 1; F(l, "leaving").SetValue(l, 0); F(l, "digging").SetValue(l, 0);
                    for (int x = cx - 7; x <= cx + 7; x++) for (int y = cy - 7; y <= cy + 7; y++) if ((x - cx) * (x - cx) + (y - cy) * (y - cy) < 49) { WorldGen.KillTile(x, y, noItem: true); if ((x - cx) * (x - cx) + (y - cy) * (y - cy) < 36) Main.tile[x, y].WallType = 0; }
                    foreach (var g in Main.npc) if (g.active && g.type == NPCID.Guide) { g.homeless = true; g.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 60); }
                    At(l.Edge + way * 40); int d0 = bp.Runner.Deaths; bool died = false; bool gone = false;
                    for (k = 0; k < int.Parse(a[3]) * 60 && bp.Job == hr; k++) { Kit(); bp.Gear = null; Tick(); if (p.dead) { died = true; break; } bool st = L()?.Stands ?? false; if (!st) gone = true; if (st && gone) break; }
                    bool ok = gone && (L()?.Stands ?? false); if (ok) { good++; sum += k / 60.0; }
                    Console.WriteLine($"RESULT reroom stick at {cx - site.X}: {(ok ? "room again" : died ? "died" : "none")} {k / 60}s, me {Runner.Where(p)} site {site}, {bp.Doing}"); if (died) { p.dead = false; p.respawnTimer = 0; p.statLife = 100; }
                    if (!ok && !died) break;
                }
                Console.WriteLine($"RESULT reroom {good} of {tried + (tried < int.Parse(a[2]) ? 1 : 0)}, {(good > 0 ? sum / good : 0):0}s"); return;
            }
            if (a[0] == "tunnel")
            {
                // tunnel trials seed seconds hook: on its way down to hell it stands somewhere near a pyramid's tunnel, in the caves. Does it come away with what is in the chest?
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; var rnd = new Random(int.Parse(a[2])); var spots = new List<Point>(); int got = 0, tried = 0, dd = 0; string all = "";
                for (int x = 300; x < Main.maxTilesX - 300; x++) for (int y = (int)Main.worldSurface + 5; y < Main.UnderworldLayer - 80; y++)
                {
                    if ((x + y * 3) % 5 != 0 || Grid.Blocks(x, y) || Grid.Blocks(x + 1, y) || Grid.Blocks(x, y - 2) || Grid.Blocks(x + 1, y - 2) || Grid.Blocks(x, y - 1) || Grid.Blocks(x + 1, y - 1) || !Grid.Support(x, y + 1) || Main.tile[x, y].LiquidAmount > 0) continue;
                    int n = 0; for (int u = x - 30; u <= x + 30; u += 3) for (int v = y - 18; v <= y + 18; v += 3) if (Main.tile[u, v].WallType == WallID.SandstoneBrick) n++; if (n > 6) spots.Add(new Point(x, y));
                }
                Console.WriteLine($"RESULT tunnel {spots.Count} spots"); if (spots.Count == 0) return;
                for (; tried < int.Parse(a[1]); tried++)
                {
                    var at = spots[rnd.Next(spots.Count)]; foreach (var np in Main.npc) if (np.active && !np.townNPC) np.active = false;
                    foreach (var it in p.inventory) it.TurnToAir(); int[] kit = { ItemID.GoldPickaxe, 1, ItemID.GoldBow, 1, ItemID.WoodenArrow, 400, ItemID.StoneBlock, 600, ItemID.LesserHealingPotion, 6, ItemID.Wood, 80, ItemID.WoodPlatform, 60, ItemID.Torch, 40, ItemID.WorkBench, 1 }; for (int q = 0; q < kit.Length; q += 2) p.inventory[q / 2] = new Item(kit[q], kit[q + 1]);
                    p.dead = false; p.statLifeMax = 180; p.statLife = 180; p.position = new Vector2(at.X * 16, (at.Y + 1) * 16 - 42); p.velocity = Vector2.Zero; p.fallStart = (int)(p.position.Y / 16); p.miscEquips[4] = a[4] != "0" ? new Item(int.Parse(a[4])) : new Item(); p.RemoveAllGrapplingHooks();
                    bp.Start(new ColumnGoal(at.X, 100000)); bp.Job = new HellRun(); bp.ForgetTomb(); int d0 = bp.Runner.Deaths, k = 0; bool ok = false; BotLog.Write($"TUNNEL {tried} from {at}", true);
                    int from = BotLog.Recent.Count; string end = "never looked";
                    for (; k < int.Parse(a[3]) * 60 && !p.dead && bp.Runner.Deaths == d0; k++)
                    {
                        bp.Gear = null; Tick(); string l = BotLog.Recent.LastOrDefault(q => q.Contains("pyramid:") || q.Contains("TUNNEL ")) ?? ""; if (l.Contains("pyramid:")) end = l[(l.IndexOf("pyramid:") + 9)..];
                        if (l.Contains("got what was in it")) { ok = true; break; } if (l.Contains("can't") || l.Contains("won't") || l.Contains("no way")) break;
                    }
                    if (ok) got++; if (p.dead || bp.Runner.Deaths != d0) { dd++; end = "died, " + end; if (p.dead) { p.dead = false; p.respawnTimer = 0; p.Spawn(PlayerSpawnContext.ReviveFromDeath); } }
                    Console.WriteLine($"RESULT tunnel from {at}: {k / 60}s {end}");
                }
                Console.WriteLine($"RESULT tunnel got it {got} of {tried}, died {dd}"); return;
            }
            if (a[0] == "tomb")
            {
                Settings(); Mobs = true; Runner.ThinkTicks = 1f / 2600f; int cx = int.Parse(a[1]);
                { int ty = 9999, tx = 0, cnt = 0; for (int x = cx - 100; x < cx + 100; x++) for (int y = 100; y < 700; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.SandstoneBrick) { cnt++; if (y < ty) { ty = y; tx = x; } } Console.WriteLine($"RESULT top brick {tx},{ty} of {cnt}, surface there {Grid.SurfaceY(tx)}, above it type {Main.tile[tx, ty - 1].TileType} {Main.tile[tx, ty - 1].HasTile} wall {Main.tile[tx, ty].WallType}"); for (int y = ty - 6; y < ty + 44; y += 2) { string rz = ""; for (int x = tx - 60; x < tx + 60; x += 2) { var tz = Main.tile[x, y]; rz += !tz.HasTile ? tz.WallType == 34 ? "_" : "." : tz.TileType == TileID.SandstoneBrick ? "#" : tz.TileType == TileID.Sand ? "s" : "o"; } Console.WriteLine("RESULT " + rz); } } int sx = cx + int.Parse(a[2]), to = cx - Math.Sign(int.Parse(a[2])) * 260;
                p.inventory[1] = new Item(ItemID.IronPickaxe); p.inventory[2] = new Item(ItemID.IronAxe); p.inventory[20] = new Item(ItemID.StoneBlock, 200); p.inventory[21] = new Item(ItemID.WoodenArrow, 400); p.inventory[22] = new Item(ItemID.IronBow); p.inventory[23] = new Item(ItemID.Torch, 30);
                p.position = new Vector2(sx * 16, (Grid.SurfaceY(sx) - 4) * 16); p.fallStart = (int)(p.position.Y / 16); Main.dayTime = true; Main.time = 8000;
                bp.Start(new ColumnGoal(sx, 100000)); bp.Job = new Walk(() => new SpotGoal(to, Grid.SurfaceY(to) - 1, 4), "walking past"); int q0 = 0; for (; q0 < 60 * 240 && bp.Mode == BotMode.Running && bp.Job != null; q0++) { bp.Gear = null; Tick(); }
                Console.WriteLine($"RESULT tomb {q0 / 60}s deaths {bp.Runner.Deaths} at {Runner.Where(p)} wears {string.Join(",", p.armor.Skip(3).Take(5).Where(i => !i.IsAir).Select(i => i.Name))}"); return;
            }
            if (a[0] == "yank")
            {
                // Along a floor, 150 tiles: on foot, the bot as it is, and yanks at the floor ahead one after the other. yank HOOK [ceiling height] [bumps: every so many tiles a step of one]
                Settings(); Mobs = false; Runner.ThinkTicks = 1f / 2600f; int ox = 1000, oy = 180, tall = a.Length > 2 ? int.Parse(a[2]) : 12, bump = a.Length > 3 ? int.Parse(a[3]) : 0; float hook0 = Tune.Hook;
                void Way() { var d = new Random(7); int y = oy; for (int x = ox - 12; x <= ox + 175; x++) { if (bump > 0 && x > ox && x % bump == 0) y = Math.Clamp(y + (d.Next(2) * 2 - 1), oy - 3, oy + 3); for (int v = oy - 45; v <= oy + 12; v++) { var tl = Main.tile[x, v]; tl.ClearEverything(); if (v > y || v <= y - tall || x < ox - 8) { tl.HasTile = true; tl.TileType = TileID.Stone; } } } }
                void Try(string say, int item, Yank by)
                {
                    Way(); p.RemoveAllGrapplingHooks(); foreach (var q in Main.projectile) q.active = false; foreach (var i in p.inventory) i.TurnToAir(); foreach (var i in p.armor) i.TurnToAir(); p.miscEquips[4] = item > 0 ? new Item(item) : new Item(); p.inventory[1] = new Item(ItemID.IronPickaxe); p.inventory[20] = new Item(ItemID.StoneBlock, 300);
                    p.position = new Vector2((ox - 4) * 16, (oy + 1) * 16 - 42); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); p.statLife = p.statLifeMax; bp.Job = null; bp.Later.Clear(); bp.Gear = null; for (int k = 0; k < 30; k++) Tick();
                    int life = p.statLife, th = Zip.Throws, tk = 0; bp.Runner.Forget(); bp.Start(new SpotGoal(ox + 165, oy, 4)); if (by != null) bp.Job = by;
                    for (; tk < 3600 && p.position.X < (ox + 150) * 16; tk++) { bp.Gear = null; Tick(); }
                    Console.WriteLine($"RESULT yank {say}: {tk} ticks, {150f * 16 / tk:0.00} px a tick, {(by != null ? by.Thrown : Zip.Throws - th)} throws, lost {life - p.statLife} life, at {p.position.X / 16 - ox:0}");
                }
                int hk = int.Parse(a[1]); Try("on foot", 0, null); Try("bot today", hk, null); foreach (float y in new[] { 8f, 15f, 25f }) { Tune.Yank = y; Try($"bot, Yank={y}", hk, null); } Tune.Yank = 0f;
                foreach (int far in new[] { 9, 18 }) foreach (int near in new[] { 24, 60 }) foreach (bool air in new[] { false, true }) Try($"chain {far} tiles ahead, lets go at {near} px, throws {(air ? "in the air" : "from the ground")}", hk, new Yank(far, near, air, oy));
                return;
            }
            if (a[0] == "bedtrip")
            {
                // A bed for a saved hunt: sets up camp, goes home through a hole in its wall, is put back on the deck, mends it, and goes home the plain way, which has to end in the bed. bedtrip SAVE
                Settings(); Tune.Bed = 1f; Mobs = false; Runner.ThinkTicks = 1f / 2600f; Restore(p, a[1]); if (bp.Mode != BotMode.Running) Trips.Hell(); var h = bp.Job as HellRun; var br = (Core.Bosses.WallBridge)F(h, "done").GetValue(h);
                void Give(int slot, int type, int n) { p.inventory[slot] = new Item(type, n); }
                Give(40, ItemID.Bed, 1); Give(41, ItemID.WoodWall, 80); Give(42, ItemID.StoneBlock, 300); Give(43, ItemID.MagicMirror, 1); Give(44, ItemID.WoodPlatform, 60);
                foreach (var i in p.inventory) if (i.type == ItemID.GuideVoodooDoll) i.TurnToAir(); foreach (var n in Main.npc) if (n.active && n.type == NPCID.Guide) n.active = false;
                void Deck() { int x = (br.From + br.To) / 2; p.RemoveAllGrapplingHooks(); p.position = new Vector2(x * 16, br.DeckAt(x) * 16 - 42); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); p.statLife = p.statLifeMax2; }
                bool Until(Func<bool> done, int limit, string what) { int k = 0; for (; k < limit && !done(); k++) { p.statLife = p.statLifeMax2; Tick(); } Console.WriteLine($"RESULT bedtrip {what}: {(done() ? "yes" : "NO")} after {k / 60}s, at {Runner.Where(p)}, {bp.Doing}"); return done(); }
                bool Bed() { p.FindSpawn(); return p.SpawnX >= 0 && Player.CheckSpawn(p.SpawnX, p.SpawnY); }
                bool Top() => p.position.Y / 16f < Main.worldSurface && Math.Abs(p.Center.X / 16f - Main.spawnTileX) < 60; bool InBed() => Math.Abs(p.Center.X / 16f - p.SpawnX) < 4 && Math.Abs(p.Bottom.Y / 16f - p.SpawnY) < 3;
                Deck(); if (!Until(() => WorldNotes.Camped && Bed(), 60 * 240, "camp built and spawn set")) return;
                var camp = (Camp)F(h, "camp").GetValue(h); Deck(); bp.Later.Clear(); bp.Job = Trips.WalkHome(); if (!Until(Top, 60 * 90, "home through the hole")) return;
                Console.WriteLine($"RESULT bedtrip bed works while there is a hole: {Bed()}");
                var h2 = new HellRun(); F(h2, "done").SetValue(h2, br); F(h2, "camp").SetValue(h2, camp); bp.Job = null; for (int k = 0; k < 120; k++) Tick(); p.position = new Vector2((camp.Site.X - camp.Side * 12) * 16, br.DeckAt(camp.Site.X - camp.Side * 12) * 16 - 42); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); Trips.Hell(); bp.Later.Clear(); bp.Job = h2; if (!Until(() => Bed() && (bool)F(h2, "camped").GetValue(h2), 60 * 120, "mended")) return;
                bp.Job = null; p.Teleport(new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 48)); for (int k = 0; k < 60; k++) Tick(); p.Spawn(PlayerSpawnContext.RecallFromItem); for (int k = 0; k < 5; k++) Tick(); Console.WriteLine($"RESULT bedtrip mirror from home leads to the bed: {InBed()}, at {Runner.Where(p)}");
                return;
            }
            if (a[0] == "mash")
            {
                // Somebody gets through a one-block hole with a hook. Press everything at random until it happens here too, and print how.
                Settings(); Mobs = false; int ox = 1000, oy = 200; var rnd = new Random(int.Parse(a[2])); 
                void Fill(int x0, int y0, int x1, int y1, bool on) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { var tl = Main.tile[x, y]; tl.ClearEverything(); if (on) { tl.HasTile = true; tl.TileType = TileID.Stone; } } }
                foreach (string kind in new[] { "side3", "up2", "side1", "side2", "up1", "down1" }) foreach (int thick in new[] { 1 })
                {
                    int size = kind[^1] - 48, grabs = 0, ok = 0, tried = 0; string how = ""; var clock = Stopwatch.StartNew(); Rectangle hole, goal;
                    while (clock.ElapsedMilliseconds < 20000)
                    {
                        tried++; Fill(ox - 16, oy - 16, ox + 26, oy + 16, true); Fill(ox - 10, oy - 10, ox + 20, oy + 10, false);
                        if (kind[0] == 's') { int hy = oy + rnd.Next(4, 11 - size + 1); int back = ox + 5 + thick + rnd.Next(1, 7); Fill(back, oy - 10, back + 1, oy + 10, true); hole = new Rectangle(ox + 5, hy, thick, size); Fill(ox + 5, oy - 10, ox + 4 + thick, oy + 10, true); p.position = new Vector2((ox + rnd.Next(-6, 3)) * 16, (oy + 8) * 16 + 6); }
                        else { int hx = ox + rnd.Next(-4, 5); bool up = kind[0] == 'u'; int back = up ? oy - rnd.Next(3, 9) : oy + thick + rnd.Next(2, 8); Fill(ox - 10, back, ox + 20, back, true); hole = new Rectangle(hx, oy, size, thick); Fill(ox - 10, oy, ox + 20, oy - 1 + thick, true); p.position = new Vector2((ox + rnd.Next(-6, 6)) * 16, up ? (oy + 8) * 16 + 6 : (oy - 3) * 16 + 6); }
                        Fill(hole.X, hole.Y, hole.Right - 1, hole.Bottom - 1, false);
                        p.RemoveAllGrapplingHooks(); p.velocity = Vector2.Zero; p.statLife = 100; foreach (var i in p.inventory) i.TurnToAir(); p.miscEquips[4] = new Item(int.Parse(a[1]));
                        bp.Start(new ColumnGoal(ox, 100000)); bp.Job = new Mash(rnd, hole); bool past = false; var trace = new List<string>(); int k = 0;
                        for (; k < 240 && !past; k++) { Tick(); if (p.grappling[0] >= 0) grabs++; if (k > 230 || true) trace.Add($"{p.position.X / 16f - hole.X:0.00},{p.position.Y / 16f - hole.Y:0.00} v{p.velocity.X:0.0},{p.velocity.Y:0.0} g{p.grappling[0]} L{(p.controlLeft ? 1 : 0)}R{(p.controlRight ? 1 : 0)}U{(p.controlUp ? 1 : 0)}D{(p.controlDown ? 1 : 0)}J{(p.controlJump ? 1 : 0)}H{(p.controlHook ? 1 : 0)}"); past = kind[0] == 's' ? p.position.X >= hole.Right * 16 - 2 : kind[0] == 'u' ? p.position.Y + 42 <= hole.Y * 16 + 2 : p.position.Y >= hole.Bottom * 16 - 2; }
                        if (past) { ok++; if (how == "") how = string.Join(" | ", trace.Skip(Math.Max(0, trace.Count - 22))); }
                    }
                    Console.WriteLine($"RESULT mash {kind} thick {thick}: {ok} of {tried}, hooked {grabs} ticks  {how}");
                }
                return;
            }
            if (a[0] == "gap")
            {
                // Can a hook pull the body through a hole that is too small? A clean room, a wall, a hole, a block to hook behind it.
                Mobs = false; bp.Job = null; bp.Gear = null; foreach (var i in p.inventory) i.TurnToAir(); p.miscEquips[4] = new Item(int.Parse(a[1]));
                int ox = 1000, oy = 200;
                void Fill(int x0, int y0, int x1, int y1, bool on) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { var tl = Main.tile[x, y]; tl.ClearEverything(); if (on) { tl.HasTile = true; tl.TileType = TileID.Stone; } } }
                foreach (bool upright in new[] { false, true }) foreach (int size in new[] { 1, 2, 3 }) foreach (int thick in new[] { 1, 3, 8 })
                {
                    int through = 0, tried = 0, entered = 0;
                    for (int off = -24; off <= 24; off += 3) foreach (int start in new[] { 40, 90 })
                    {
                        Fill(ox - 14, oy - 20, ox + 34, oy + 20, true); Fill(ox - 12, oy - 18, ox + 32, oy + 18, false);
                        Vector2 from, hold; 
                        if (!upright) { Fill(ox + 5, oy - 18, ox + 4 + thick, oy + 18, true); Fill(ox + 5, oy, ox + 4 + thick, oy + size - 1, false); Fill(ox + 5 + thick + 4, oy - 1, ox + 5 + thick + 4, oy + size, true);
                            from = new Vector2((ox + 5) * 16 - start - 20, oy * 16 + size * 8 - 21 + off); hold = new Vector2((ox + 5 + thick + 4) * 16 + 8, oy * 16 + size * 8); }
                        else { Fill(ox - 12, oy - 2 - thick, ox + 32, oy - 3, true); Fill(ox, oy - 2 - thick, ox + size - 1, oy - 3, false); Fill(ox - 1, oy - 2 - thick - 5, ox + size, oy - 2 - thick - 5, true);
                            from = new Vector2(ox * 16 + size * 8 - 10 + off, (oy - 2) * 16 + start); hold = new Vector2(ox * 16 + size * 8, (oy - 2 - thick - 5) * 16 + 8); }
                        p.RemoveAllGrapplingHooks(); p.position = from; p.velocity = Vector2.Zero; p.statLife = 100; if (Collision.SolidCollision(p.position, 20, 42)) continue; tried++;
                        int id = Projectile.NewProjectile(p.GetSource_FromThis(), hold, Vector2.Zero, p.miscEquips[4].shoot, 0, 0, 0); Main.projectile[id].ai[0] = 0; Main.projectile[id].Center = hold;
                        bool In() => !upright ? p.position.X + 20 > (ox + 5) * 16 + 4 : p.position.Y < (oy - 2) * 16 - 4; bool Out() => !upright ? p.position.X >= (ox + 5 + thick) * 16 : p.position.Y + 42 <= (oy - 2 - thick) * 16; bool en = false, ou = false;
                        for (int k = 0; k < 60 && !ou; k++) { Tick(); en |= In(); ou |= Out(); }
                        if (en) entered++; if (ou) through++;
                    }
                    Console.WriteLine($"RESULT gap {(upright ? "shaft up" : "tunnel sideways")} {size} wide, {thick} thick: through {through}, got in {entered}, of {tried}");
                }
                return;
            }
            if (a[0] == "splash")
            {
                // A shaft with a puddle at the bottom: which drops does it take, and what do they cost? splash [depths] [water, 255 is a full row] [flat | step: a hole with the water in it under one foot | ice: thin ice halfway, that many rows of it as water]
                Mobs = false; Runner.ThinkTicks = 1f / 2600f; int ox = 1000, oy = 180;
                void Rock(int x0, int y0, int x1, int y1, bool on) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { var tl = Main.tile[x, y]; tl.ClearEverything(); if (on) { tl.HasTile = true; tl.TileType = TileID.Stone; } } }
                foreach (string kit in new[] { "nothing", "bottle", "carpet" }) foreach (string ds in a[1].Split(',')) foreach (string ws in a[2].Split(','))
                {
                    int deep = int.Parse(ds), water = int.Parse(ws); Rock(ox - 30, oy - 20, ox + 30, oy + deep + 12, true); Rock(ox - 8, oy - 6, ox + 8, oy, false); Rock(ox + 4, oy + 1, ox + 5, oy + deep, false);
                    string floor = a.Length > 3 ? a[3] : "flat"; bool ice = floor == "ice"; if (floor.StartsWith("step")) { int hx = ox + (floor == "step" ? 5 : 4); Rock(hx, oy + deep + 1, hx, oy + deep + 1, false); var hole = Main.tile[hx, oy + deep + 1]; hole.LiquidAmount = (byte)Math.Min(255, water); hole.LiquidType = LiquidID.Water; }
                    if (ice) for (int y = oy + 16; y < oy + 16 + water; y++) for (int x = ox + 4; x <= ox + 5; x++) { var tl = Main.tile[x, y]; tl.HasTile = true; tl.TileType = TileID.BreakableIce; }
                    for (int up = 0, left = floor == "flat" ? water : 0; left > 0; up++, left -= 255) for (int x = ox + 4; x <= ox + 5; x++) { var tl = Main.tile[x, oy + deep - up]; tl.LiquidAmount = (byte)Math.Min(255, left); tl.LiquidType = LiquidID.Water; }
                    foreach (var i in p.inventory) i.TurnToAir(); foreach (var i in p.armor) i.TurnToAir(); if (kit != "nothing") p.armor[3] = new Item(kit == "bottle" ? ItemID.CloudinaBottle : ItemID.FlyingCarpet);
                    p.inventory[1] = new Item(ItemID.IronPickaxe); p.inventory[20] = new Item(ItemID.StoneBlock, 300);
                    p.position = new Vector2((ox - 6) * 16, (oy + 1) * 16 - 42); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); p.ConsumedLifeCrystals = 15; p.statLifeMax = 400; p.statLife = 400; bp.Job = null; bp.Later.Clear(); bp.Gear = null; for (int k = 0; k < 40; k++) Tick();
                    p.statLife = 400; bp.Runner.Forget(); int d0 = bp.Runner.Deaths; bp.Start(new SpotGoal(ox + 4, oy + deep, 2)); int tk = 0, far = 0, low = 400, was = 400, hit = 0; string how = "";
                    for (; tk < 60 * 60 && bp.Runner.Deaths == d0 && bp.Mode == BotMode.Running && Runner.Where(p).Y < oy + deep; tk++) { bp.Gear = null; Tick(); if (a.Length > 4) Console.WriteLine($"RESULT  . {tk} y {p.position.Y / 16 - oy:0.0} v {p.velocity.Y:0.0} fallen {(int)(p.position.Y / 16) - p.fallStart} jump {p.jump} ctl {p.controlJump} wet {p.wet} life {p.statLife} {bp.Doing}"); if (p.velocity.Y > 0f) far = Math.Max(far, (int)(p.position.Y / 16) - p.fallStart); if (bp.Doing.Contains("fall") && how == "") how = "caught itself"; if (p.statLife < was) hit += was - p.statLife; was = p.statLife; low = Math.Min(low, was); }
                    for (int k = 0; k < 60 && !p.dead && bp.Runner.Deaths == d0; k++) { Tick(); if (p.statLife < was) hit += was - p.statLife; was = p.statLife; }
                    Console.WriteLine($"RESULT splash {floor} {kit} deep {deep} water {water}: {tk} ticks, longest fall {far}, lost {hit} life{(bp.Runner.Deaths > d0 || p.dead ? ", DEAD" : "")} {how}, wet {p.wet}, at {Runner.Where(p).Y - oy}, left {Main.tile[ox + 4, oy + deep].LiquidAmount}");
                    for (int k = 0; k < 900 && p.dead; k++) Tick();
                }
                return;
            }
            if (a[0] == "pool")
            {
                // From given places, down through whatever is there: how often up for air, how far it got.
                Settings(); Mobs = false; Runner.ThinkTicks = 1f / 2600f; int all = 0;
                {
                    int wx = 0, wy = 0; for (int y = 900; y < 980 && wx == 0; y++) for (int x = 3290; x < 3330 && wx == 0; x++) if (Main.tile[x, y].LiquidAmount > 200 && Main.tile[x, y - 3].LiquidAmount > 200 && Grid.Solid(x, y + 1) && Grid.Solid(x, y + 2) && Grid.Solid(x, y + 3) && Grid.Solid(x, y + 4)) { wx = x; wy = y; }
                    for (int k = 1; k <= 3; k++) WorldGen.KillTile(wx, wy + k); string flow = ""; for (int i = 0; i < 600; i++) { Tick(); if (i % 60 == 0) flow += $" {Main.tile[wx, wy].LiquidAmount}/{Main.tile[wx, wy + 1].LiquidAmount}/{Main.tile[wx, wy + 3].LiquidAmount}"; }
                    Console.WriteLine($"RESULT flow at {wx},{wy}:{flow} num {Liquid.numLiquid} buffer {LiquidBuffer.numLiquidBuffer} max {Liquid.maxLiquid} cur {Liquid.curMaxLiquid} panic {Liquid.panicMode} errs {errs}");
                }
                foreach (string at in a[1].Split(';'))
                {
                    var q = at.Split(','); int x = int.Parse(q[0]), y = int.Parse(q[1]); while (Grid.Blocks(x, y) || Grid.Blocks(x + 1, y) || Grid.Blocks(x, y - 1) || Grid.Blocks(x, y - 2) || !Grid.Support(x, y + 1) && !Grid.Support(x + 1, y + 1)) { if (++y > int.Parse(q[1]) + 25) { y = int.Parse(q[1]); x++; } }
                    foreach (var i in p.inventory) if (i.type is ItemID.DirtBlock or ItemID.StoneBlock) i.TurnToAir(); p.inventory[20] = new Item(ItemID.StoneBlock, 200); p.inventory[1] = new Item(ItemID.CopperPickaxe); p.inventory[21] = new Item(ItemID.WoodenArrow, 400); p.inventory[22] = new Item(ItemID.IronBow);
                    p.position = new Vector2(x * 16 + 6, (y + 1) * 16 - 42); p.velocity = default; p.fallStart = (int)(p.position.Y / 16); p.statLifeMax = 160; p.statLife = 160; p.breath = p.breathMax; bp.Job = null; bp.Later.Clear(); bp.Runner.Forget(); bp.Start(new BankGoal(3500, new List<Point>()));
                    int ups = 0, d0 = bp.Runner.Deaths, wet = 0, tk = 0; string was = ""; for (; tk < 60 * 75 && Runner.Where(p).Y < y + 110 && bp.Mode == BotMode.Running && bp.Runner.Deaths == d0; tk++) { bp.Gear = null; Tick(); if (Grid.HeadUnder(p)) wet++; string now = bp.Doing.Contains("for air") ? "a" : bp.Runner.Goal is AirGoal ? "b" : ""; if (now != "" && was == "") ups++; was = now; }
                    all += tk; Console.WriteLine($"RESULT pool {x},{y}: {tk / 60}s, up for air {ups}, under water {wet / 60}s, down {Runner.Where(p).Y - y} of 110, {(bp.Runner.Deaths > d0 ? "died" : bp.Mode == BotMode.Running ? "not there" : "arrived")}");
                }
                Console.WriteLine($"RESULT pool all {all / 60}s"); return;
            }
            if (a[0] == "ghost") { GhostTest(p); return; }
            int limit = 60 * 60 * int.Parse(a[1]);
            if (a[0] == "cross") bp.Start(new ColumnGoal(Grid.Shore(1)), new ColumnGoal(Grid.Shore(-1)));
            else if (a[0] == "shore") bp.Start(new ColumnGoal(Grid.Shore(int.Parse(a[2]))));
            else if (a[0] == "east") bp.Start(new ColumnGoal(Math.Min(Main.maxTilesX - 380, Main.spawnTileX + int.Parse(a[2]))));
            else if (a[0] == "deep") bp.Start(new SpotGoal(Main.spawnTileX + 60, (int)Main.rockLayer + 100, 3), new ColumnGoal(Main.spawnTileX, 3));
            if (a.Contains("ff")) { UI.FastForward.Speed = 4; try { new Terraria.Graphics.Light.TileLightScanner().GetTileLight(p.position.ToTileCoordinates().X, (int)Main.rockLayer + 50, out var lv); Console.WriteLine("min at light underground " + lv); } catch (Exception e) { Console.WriteLine("min at light " + e.Message); } }
            uint g0 = Main.GameUpdateCount;
            if (a[0] == "from" && a.Length > 3 && a[3].StartsWith("worm"))
            {
                Restore(p, a[2]); bp.Job = null; var g = (a[3].Contains(':') ? a[3][5..] : Environment.GetEnvironmentVariable("TB_WORM") ?? "436,51,mythril,200").Split(',');
                Main.hardMode = true; Main.dayTime = true; Main.time = 45000; Main.raining = false;
                foreach (var i in p.inventory) i.TurnToAir(); foreach (var i in p.armor) if (i.headSlot >= 0 || i.bodySlot >= 0 || i.legSlot >= 0) i.TurnToAir();
                int[] set = g[2] == "molten" ? new[] { (int)ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves } : g[2] == "mythril" ? new[] { (int)ItemID.MythrilHat, ItemID.MythrilChainmail, ItemID.MythrilGreaves } : new[] { (int)ItemID.OrichalcumHelmet, ItemID.OrichalcumBreastplate, ItemID.OrichalcumLeggings };
                for (int i = 0; i < 3; i++) p.armor[i].SetDefaults(set[i]);
                (int, int)[] bag = { (int.Parse(g[0]), 1), (ItemID.MoltenPickaxe, 1), (ItemID.DirtBlock, 400), (ItemID.Wood, 60), (ItemID.MechanicalWorm, 1), (ItemID.GreaterHealingPotion, 6), (g.Length > 4 ? ItemID.Dynamite : ItemID.Torch, g.Length > 4 ? int.Parse(g[4]) : 1) };
                for (int i = 0; i < bag.Length; i++) { p.inventory[i].SetDefaults(bag[i].Item1); p.inventory[i].stack = bag[i].Item2; }
                p.inventory[54].SetDefaults(int.Parse(g[1])); p.inventory[54].stack = 1000;
                p.statLifeMax = int.Parse(g[3]); p.statLife = p.statLifeMax; p.ConsumedLifeCrystals = (p.statLifeMax - 100) / 20;
                p.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 44); p.velocity = default; p.fallStart = (int)(p.position.Y / 16);
                bp.Start(new ColumnGoal(Main.spawnTileX, 100000)); bp.Gear = null; bp.Job = new Core.Bosses.DestroyerFight();
                BotLog.Write($"test: gear handed out for the bench: {string.Join(" ", g)}");
            }
            else if (a[0] == "route")
            {
                // Planner only: how long is the way down it would take, as it adds it up itself, and how long does it think?
                foreach (int side in new[] { -300, 300, -700, 700 })
                {
                    var at = new Spot(Main.spawnTileX, Main.spawnTileY - 1); int column = Main.maxTilesX / 2 + side; var was = new Dictionary<Point, (bool, ushort)>(); double ms = 0, worst = 0, total = 0; int plans = 0, nodes = 0, empty = 0, digs = 0; bool ok = false;
                    var goal = new SpotGoal(column, Main.UnderworldLayer - 20, 25);
                    while (plans < 60 && empty < 5)
                    {
                        var res = new PathFinder(new PathRequest { Start = at, Goal = goal, Pick = 55, DigTime = 17, Blocks = 900, Greed = goal.Greed * (1 << empty), Rough = empty == 0 }).Find();
                        plans++; ms += res.Millis; worst = Math.Max(worst, res.Millis); nodes += res.Expanded;
                        if (res.Steps.Count > 0 && !res.ReachesGoal && goal.Estimate(res.End) >= goal.Estimate(at) - 10f && empty < 4) { empty++; continue; }
                        if (res.Steps.Count == 0) { empty++; if (empty == 5) { Console.WriteLine($"DEAD {at} expanded {res.Expanded} flow {new Flow(new PathRequest { Start = at, Goal = goal, Pick = 55, DigTime = 17 }, new TileMap(at.X, at.Y)).At(at):0} est {goal.Estimate(at):0} left {Main.UnderworldLayer - 20 - at.Y}"); for (int ry = at.Y - 7; ry < at.Y + 6; ry++) { string row = ""; for (int rx = at.X - 14; rx < at.X + 16; rx++) row += rx >= at.X && rx <= at.X + 1 && ry <= at.Y && ry > at.Y - 3 ? "@" : Grid.Lava(rx, ry) ? "L" : Grid.Solid(rx, ry) ? (Grid.DigTicks(rx, ry, 55, 17) < 0 ? "X" : "#") : Grid.Hurts(rx, ry) ? "!" : Grid.Wet(rx, ry) ? "~" : Main.tile[rx, ry].HasTile ? "," : "."; Console.WriteLine("  " + row); } } continue; }
                        empty = 0; foreach (var st in res.Steps)
                        {
                            total += st.Cost; digs += st.Digs.Length;
                            void Keep(Point k) { if (!was.ContainsKey(k)) was[k] = (Main.tile[k.X, k.Y].HasTile, Main.tile[k.X, k.Y].TileType); }
                            foreach (Point k in st.Digs) { Keep(k); Main.tile[k.X, k.Y].Get<TileWallWireStateData>().HasTile = false; }
                            if (st.Place is Point pk && !Main.tile[pk.X, pk.Y].HasTile) { Keep(pk); var pt = Main.tile[pk.X, pk.Y]; pt.HasTile = true; pt.TileType = TileID.Dirt; }
                        }
                        at = res.End;
                        if (res.ReachesGoal) { ok = true; break; }
                    }
                    foreach (var kv in was) { var rt = Main.tile[kv.Key.X, kv.Key.Y]; rt.HasTile = kv.Value.Item1; rt.TileType = kv.Value.Item2; }
                    Console.WriteLine($"ROUTE side {side} ok {ok} sec {total / 60:0} digs {digs} plans {plans} nodes {nodes} ms {ms:0} worst {worst:0} flows {Flow.Built} {Flow.Spent / Math.Max(1, Flow.Built):0} end {at}");
                }
            }
            else if (a[0] == "from") { Restore(p, a[2]); if (a.FirstOrDefault(q => q.StartsWith("planks")) is string pl && F(bp.Job, "done").GetValue(bp.Job) is Core.Bosses.WallBridge pw) { int each = int.Parse(pl[6..]), wide = each > 10 ? each : 9999, mid = (pw.From + pw.To) / 2; if (each > 10) each = 10; for (int x = Math.Min(pw.From, pw.To) + 12; x < Math.Max(pw.From, pw.To) - 12; x++) if (x % 10 < each && Math.Abs(x - mid) < wide / 2) { int y = pw.DeckAt(x); Main.tile[x, y].ClearTile(); WorldGen.PlaceTile(x, y, TileID.Platforms, true, true); } } if (a.Contains("grenades")) p.GetItem(0, new Item(ItemID.Grenade, 25), GetItemSettings.InventoryUIToInventorySettings); if (a.Length > 3 && a[3] == "battle") LoopHands.Gift = Terraria.ID.BuffID.Battle; if (a.Length > 3 && a[3] == "hell") Trips.Hell(); if (a.Length > 3 && (a[3] is "night" or "blood")) { p.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 42); p.fallStart = (int)(p.position.Y / 16); p.statLife = 100; Main.dayTime = false; Main.time = 0; Main.bloodMoon = a[3] == "blood"; bp.Job ??= new HellRun(); if (bp.Mode != BotMode.Running) Trips.Hell(); } }
            // Under a gap in the finished bridge, on three blocks, like the one that kept hopping there.
            if (a[0] == "from" && a.Length > 3 && a[3] == "hole" && bp.Job is HellRun or null)
            {
                Trips.Hell(); int hx = (int)(p.position.X / 16f), dy = 0; for (int x = 400; x < Main.maxTilesX - 400 && dy == 0; x++) for (int y = Main.UnderworldLayer; y < Main.maxTilesY - 60; y++) if (Enumerable.Range(0, 60).All(q => Grid.Solid(x + q, y) && !Grid.Blocks(x + q, y - 1) && !Grid.Blocks(x + q, y - 3))) { bool open = true; for (int q = y + 1; q < y + 14; q++) for (int c = x + 24; c < x + 40; c++) if (Grid.Blocks(c, q)) open = false; if (open) { hx = x + 32; dy = y; break; } }
                Console.WriteLine($"HOLE {hx},{dy}");
                if (dy > 0) { for (int x = hx - 24; x < hx; x++) Main.tile[x, dy].ClearTile(); for (int x = hx - 1; x < hx + 2; x++) { WorldGen.PlaceTile(x, dy + 9, Terraria.ID.TileID.Dirt, true, true); } p.position = new Vector2(hx * 16, (dy + 9) * 16 - 42); p.velocity = Vector2.Zero; p.fallStart = dy; }
            }
            if(a[0]=="from" && a.Length>3 && a[3]=="measure")
            {
                bool removed=HellRun.HasDoll(p);
                if(removed)foreach(var item in p.inventory)if(item.type==ItemID.GuideVoodooDoll)item.TurnToAir();
                if (Environment.GetEnvironmentVariable("TB_BED") != null) { for (int i = 40; i < 44; i++) p.inventory[i].TurnToAir(); p.inventory[40] = new Item(ItemID.Bed); p.inventory[41] = new Item(ItemID.WoodWall, 48); p.inventory[42] = new Item(ItemID.WoodPlatform, 12); if (Pack.FillerCount(p) < 200) p.inventory[43] = new Item(ItemID.StoneBlock, 300); }
                Runner.ThinkTicks=1f/2600f;
                int start=errs,frames=0,under=0,empty=0,ammo=Pack.Count(p,i=>i.ammo==AmmoID.Arrow);
                var m=new HuntMeter();
                HuntMeter.Active=m;
                try {
                    for(;frames<limit && bp.Mode==BotMode.Running && errs==start && !HellRun.HasDoll(p);frames++){
                        Tick();
                        if(p.dead || p.Center.Y/16<Main.UnderworldLayer)continue;
                        under++;
                        if(frames%60==0 && Pack.BowSlot(p)<0)empty++;
                        m.Sample(p,bp);
                    }
                }finally{HuntMeter.Active=null;}
                Console.WriteLine($"RESULT HUNT {a[2]} stock={(StockHunt?1:0)} settle={settle} t={frames} under={under} doll={(HellRun.HasDoll(p)?1:0)} deaths={bp.Runner.Deaths} s={m.Spawns} k={m.Kills} vd={m.Demons} seen={m.Seen.Count} skip={m.Skip.Count} unsafeOnly={m.Skip.Except(m.Safe).Count()} safe={m.Safe.Count} vk={m.Dead} ammo={ammo} empty={empty} removed={(removed?1:0)} errs={errs-start}");
                return;
            }
            if(a[0]=="from" && a.Length>3 && a[3].StartsWith("wall-"))
            {
                var bridge=(Core.Bosses.WallBridge)F(bp.Job,"done").GetValue(bp.Job);
                int free=Array.FindIndex(p.inventory,0,50,i=>i.IsAir);
                if(free<0)throw new Exception("no supply slot");
                int ammo=Pack.Count(p,i=>i.ammo==AmmoID.Arrow);
                var settings=a[3].Split('-');
                int type=Core.Bosses.WallFight.TypeFor(settings[1]);
                int count=type switch {ItemID.Grenade=>160,ItemID.Dynamite=>32,ItemID.Bomb=>80,ItemID.Beenade=>180,_=>throw new Exception("unknown weapon")};
                p.inventory[free]=new Item(type,count);
                bool supplied=!HellRun.HasDoll(p), guide=NPC.AnyNPCs(NPCID.Guide);
                if(supplied)
                {
                    int spare=Array.FindIndex(p.inventory,0,50,i=>i.IsAir);
                    if(spare<0)throw new Exception("no doll slot");
                    p.inventory[spare]=new Item(ItemID.GuideVoodooDoll);
                }
                WallDamage.Self=0;
                BotLog.Write($"Guide={NPC.AnyNPCs(NPCID.Guide)} doll={HellRun.HasDoll(p)}",true);
                
                int initial=Pack.Count(p,i=>i.type==type);
                var fight=Core.Bosses.WallFight.Start(p,bridge,int.Parse(settings[2]),type,settings.Length>3?int.Parse(settings[3]):-70);
                // Audit only. Snapshot remaining floor on spawn. No audit data reaches the job.
                var floorTiles=new List<Point>();
                int lostAhead=0;
                int spawn=-1,left=-1,tick=0,startErr=errs;
                for(;tick<limit && !p.dead && !fight.Finished && bp.Mode==BotMode.Running && errs==startErr;tick++)
                {
                    Tick();
                    if(spawn>=0)
                    {
                        for(int j=floorTiles.Count-1;j>=0;j--)
                        {
                            Point pt=floorTiles[j];
                            if(Grid.Solid(pt.X,pt.Y))continue;
                            if((pt.X*16+8-p.Center.X)*fight.Direction>=-10)lostAhead++;
                            floorTiles.RemoveAt(j);
                        }
                    }
                    if(fight.Dropped && tick%8==0 && spawn<0) {
                        foreach(var it in Main.ActiveItems)
                            if(it.type==ItemID.GuideVoodooDoll && it.velocity!=default)
                                BotLog.Write($"flying {it.Center/16} v {it.velocity}");
                    }
                    if(tick%600==0)BotLog.Write($"tick {tick} {Runner.Where(p)} {bp.Doing} guide={NPC.AnyNPCs(NPCID.Guide)} doll={HellRun.HasDoll(p)}",true);
                    foreach(var n in Main.ActiveNPCs)
                        if(n.type==NPCID.WallofFlesh){
                            if(spawn<0)
                            {
                                spawn=tick;
                                for(int j=0;j<=bridge.Length;j++)
                                {
                                    int x=fight.Bank+j*fight.Direction,y=bridge.DeckAt(x);
                                    if(Grid.InBounds(x,y) && Grid.Solid(x,y))floorTiles.Add(new Point(x,y));
                                }
                            }
                            foreach(var q in Main.ActiveProjectiles)
                                if(q.owner==p.whoAmI && q.type==ProjectileID.Dynamite && (q.timeLeft==3 || q.timeLeft==200))
                                    BotLog.Write($"fuse {q.timeLeft} dx={(q.Center.X-n.Center.X)*fight.Direction:0} dy={q.Center.Y-n.Center.Y:0} me={(p.Center.X-q.Center.X)*fight.Direction:0} hp={left}");
                            left=n.life;
                            if(tick%300==0)BotLog.Write($"Wall HP {left}, player {p.statLife}, gap {Math.Abs(p.Center.X-n.Center.X):0}, at {Runner.Where(p)}",true);
                            break;
                        }
                }
                var reason=BotLog.Recent.LastOrDefault(s=>s.Contains("died at"))??fight.Doing;
                Console.WriteLine($"RESULT WALL {a[2]} {a[3]} win={fight.Won} spawn={spawn} ticks={(spawn<0?0:tick-spawn)} hp={Math.Max(0,p.statLife)} def={p.statDefense} left={(fight.Won?0:left)} arrows={ammo}/{Pack.Count(p,i=>i.ammo==AmmoID.Arrow)} stock={initial}/{Pack.Count(p,i=>i.type==type)} used={fight.Used} deaths={bp.Runner.Deaths} drop={fight.Dropped} errs={errs-startErr} guide={guide} supplied={supplied} ahead={lostAhead} self={WallDamage.Self} at={Runner.Where(p)} reason={reason}");
                return;
            }
            var snaps = new HashSet<string>(); string tag = Main.ActiveWorldFileData.SeedText;
            if (a[0] == "skies")
            {
                NPC.downedBoss1 = true; Terraria.GameContent.Events.LanternNight.NextNightIsLanternNight = true; Main.dayTime = true; Main.time = 53900; Terraria.GameContent.Events.LanternNight.LanternNightsOnCooldown = 0;
                for (int i = 0; i < 400; i++) Tick(); Console.WriteLine($"RESULT lantern {Terraria.GameContent.Events.LanternNight.LanternsUp} day {Main.dayTime} time {Main.time} errs {errs}");
                Main.dayTime = true; Main.time = 100; Main.StartSlimeRain(false); for (int i = 0; i < 200; i++) Tick(); Console.WriteLine($"RESULT slime {Main.slimeRain} time {Main.time} errs {errs}"); Main.StopSlimeRain(false); for (int i = 0; i < 200; i++) Tick(); Console.WriteLine($"RESULT after time {Main.time} errs {errs}");
                return;
            }
            if (a[0] == "loot") Trips.Loot();
            if (a[0] is "hell")
            {
                p.ConsumedLifeCrystals = 5; p.statLifeMax = p.statLife = 200;
                p.armor[0].SetDefaults(ItemID.SilverHelmet); p.armor[1].SetDefaults(ItemID.GoldChainmail); p.armor[2].SetDefaults(ItemID.GoldGreaves);
                void G(int s, int id, int n) { p.inventory[s].SetDefaults(id); p.inventory[s].stack = n; }
                G(3, ItemID.DemonBow, 1); G(4, ItemID.WoodenArrow, 300); G(5, ItemID.SilverPickaxe, 1); G(6, ItemID.StoneBlock, 350); G(7, ItemID.DirtBlock, 350); G(8, ItemID.LesserHealingPotion, 4); G(10, ItemID.SilverBroadsword, 1); G(11, ItemID.Torch, 30); G(12, ItemID.WorkBench, 1); G(13, ItemID.Wood, 60);
                Trips.Hell();
            }
            if (a[0] == "village")
            {
                void V(int s, int id, int n) { p.inventory[s].SetDefaults(id); p.inventory[s].stack = n; }
                V(3, ItemID.DemonBow, 1); V(4, ItemID.WoodenArrow, 300); V(5, ItemID.SilverPickaxe, 1); V(6, ItemID.DirtBlock, 300); V(7, ItemID.Wood, 150); V(8, ItemID.Torch, 20); V(9, ItemID.GoldCoin, 9); V(10, ItemID.Bomb, 3); p.armor[1].SetDefaults(ItemID.GoldChainmail);
                bp.Start(new ColumnGoal(Runner.Where(p).X, 100000)); NPC.downedBoss1 = true; p.statLifeMax = 200; bp.Job = new Village(); bp.Later.Enqueue(new Market(14)); bp.Later.Enqueue(new HellRun());
            }
            if (a[0] == "all") { Core.Real.Dir = Environment.GetEnvironmentVariable("TB_LIVE"); Core.Census.On = true; Core.Census.Reset(); if (a.Length > 2 && a[2] == "far") Trips.PastTheWall(); else Trips.Everything(); }
            if (a[0] == "mend") { Trips.Everything(); bp.Later.Clear(); foreach (var j in new Core.IJob[] { new Core.Chop(150), new Core.DirtRun(260), new Core.Village(), new Smash(), new Core.AwaitGuide() }) bp.Later.Enqueue(j); }
            if (a[0] == "strong") Trips.Strong();
            if (a[0] == "act2") Trips.EyeAndOn();
            if (a[0] == "lootshore") { bp.Start(new ColumnGoal(Grid.Shore(1))); bp.Job = new Caver(); }
            if (a.Length > 4 && a[3] == "gym")
            {
                if (a[4] == "course") { Mobs = false; bp.Start(Course(p)); bp.Gear = null; } else if (a[4] == "caves") Trips.Everything(); else if (a[4] == "down") { Trips.Hell(); ((HellRun)bp.Job).Scout = scouting; }
                bp.FullRun = a[4] != "course";
            }
            Runner.ThinkTicks = 1f / 2600f;
            bool gaveEye = false, gifted = false; int stillX = 0, stillY = 0, stillT = 0, dump = 0; var sw = Stopwatch.StartNew();
            int t = 0; long last = 0;
            if (Prof.On) Console.WriteLine($"PROF village {Village.Standing} at {Village.Site}, {Village.Count()} rooms, bridge {WorldNotes.Bridge != null}"); Prof.Clear(); long begun = Prof.N;
            for (; t < limit && bp.Mode == BotMode.Running; t++)
            {
                int had0 = p.statLife; bool dead0 = p.dead, knew0 = a[0] == "all" && Foresight.Knows(p, Tune.PeekNear); string odd0 = Foresight.Stranger;
                long pt = Prof.N; Tick(); Print(p, t); pt = Prof.Mark("= tick", pt); if (a[0] == "all" && Core.Real.Dir != null) Core.Real.Tick(bp, System.IO.Path.GetFileName(Main.SavePath.TrimEnd('/')), t); if (a[0] == "all") Moments.Ledger(p, had0, dead0, knew0, odd0, bp, t); { string dk = System.Text.RegularExpressions.Regex.Replace(bp.Doing ?? "", @"dodging.*|\(.*\)", m => m.Value.StartsWith("d") ? "dodging" : ""); if (bp.Doing != null && bp.Doing.StartsWith("going for") && bp.Legs.Current != null) dk += " [" + bp.Legs.Current.Kind + (bp.Legs.Current.Digs.Length > 0 ? " dig" : "") + "]"; tally[dk] = tally.GetValueOrDefault(dk) + 1; }
                pt = Prof.Mark("rig ledger, tally", pt);
                if ((a[0] is "act2" or "all") && bp.Job is Core.Bosses.EyeFight && Pack.Slot(p, i => i.type == ItemID.SuspiciousLookingEye) < 0 && !gaveEye) { gaveEye = true; p.GetItem(0, new Item(ItemID.SuspiciousLookingEye), GetItemSettings.InventoryUIToInventorySettings); }
                if (sw.Elapsed.TotalSeconds > (a[0] is "strong" or "act2" or "hell" or "all" or "from" ? Tune.Beyond > 0f ? 3500 : 1900 : 170)) { Console.WriteLine("out of real time"); break; }
                if (Environment.GetEnvironmentVariable("TB_BED") != null && t == 5) { for (int i = 40; i < 44; i++) p.inventory[i].TurnToAir(); p.inventory[40] = new Item(ItemID.Bed); p.inventory[41] = new Item(ItemID.WoodWall, 48); p.inventory[42] = new Item(ItemID.WoodPlatform, 12); if (Pack.FillerCount(p) < 200) p.inventory[43] = new Item(ItemID.StoneBlock, 300); }
                pt = Prof.Mark("rig gap", pt); if (a[0] is "from" or "all" or "hell") Census(p, t); pt = Prof.Mark("rig census", pt); if (a[0] == "all" && t % 60 == 0) Town(p, t);
                if (a.Contains("bdrill")) Drill.Build(p, bp, t);
                if (a.FirstOrDefault(q => q.StartsWith("drill")) is string dr) { Drill.Rep = dr.Length > 5 ? int.Parse(dr[5..]) : 0; Drill.Tick(p, bp, t); }
                if (Environment.GetEnvironmentVariable("TB_DOLL") != null && t == 5) { p.inventory[40].SetDefaults(ItemID.GuideVoodooDoll); p.inventory[41].SetDefaults(ItemID.Dynamite); p.inventory[41].stack = 34; BotLog.Write("test: doll and dynamite handed out"); }
                if (Environment.GetEnvironmentVariable("TB_HOT") != null && t % 1800 == 300 && p.velocity.Y == 0f && !p.dead) { var hs = Runner.Where(p); for (int hx = hs.X - 9; hx < hs.X + 10; hx++) if (Grid.Solid(hx, hs.Y + 1)) Main.tile[hx, hs.Y + 1].ResetToType(TileID.Hellstone); BotLog.Write($"test: hot floor at {hs}, life {p.statLife}"); hotAt = t; }
                if (t == hotAt + 420) BotLog.Write($"test: life {p.statLife} seven seconds later");
                if (Environment.GetEnvironmentVariable("TB_PANES") is string pn && t == 5 && bp.Job is HellRun ph && F(ph, "done").GetValue(ph) is Core.Bosses.WallBridge pb)
                { int lo = Math.Min(pb.From, pb.To), hi = Math.Max(pb.From, pb.To), n = int.Parse(pn), done = 0; for (int i = 0; i < n; i++) { int c = lo + (hi - lo) * (2 * i + 1) / (2 * n); for (int k = 0; k < 8; k++) if (Grid.Solid(c + k, pb.DeckAt(c + k))) { Main.tile[c + k, pb.DeckAt(c + k)].ResetToType(TileID.Platforms); done++; } } BotLog.Write($"test: {done} tiles of platform in the deck"); }
                if (t < 10) pooled = false; PutPool(bp);
                pt = Prof.Mark("rig gap", pt); if (a[0] is "all" or "from" or "hell") Moments.Watch(p, bp, t, Home); pt = Prof.Mark("rig moments", pt);
                if (Environment.GetEnvironmentVariable("TB_RUNWAY") != null && t == 5) { int ry = Main.spawnTileY - 32; for (int rx = Main.spawnTileX - 110; rx < Main.spawnTileX + 110; rx++) if (!Main.tile[rx, ry].HasTile) WorldGen.PlaceTile(rx, ry, TileID.Dirt, true, true); BotLog.Write($"test: runway at row {ry}"); }
                if (Environment.GetEnvironmentVariable("TB_FULL") is string fu && t == 5) { int n = 0; for (int i = 10; i < 50; i++) if (p.inventory[i].IsAir) { p.inventory[i].SetDefaults(fu == "own" ? ItemID.CloudinaBottle : n % 2 == 0 ? ItemID.Amethyst : ItemID.Spear); n++; } BotLog.Write($"test: filled {n} slots", true); }
                if (Environment.GetEnvironmentVariable("TB_DRY") != null && t == 5) for (int i = 0; i < 58; i++) if (p.inventory[i].ammo == AmmoID.Arrow || p.inventory[i].createTile == TileID.WorkBenches) p.inventory[i].TurnToAir();
                if (Environment.GetEnvironmentVariable("TB_DEMONS") == "wake" && t == 1800) { BotLog.Write("test: a doll falls into lava"); NPC.SpawnWOF(p.Center + new Vector2(200, 200)); }
                if (Demons && Environment.GetEnvironmentVariable("TB_DEMONS") != "wake" && t % 3600 == 1800 && bp.Job is HellRun { Ready: true } && !NPC.AnyNPCs(NPCID.VoodooDemon))
                { int side = Main.rand.NextBool() ? 1 : -1; NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)p.Center.X + side * 700, (int)p.Center.Y + (Environment.GetEnvironmentVariable("TB_DEMONS") == "low" ? 330 : -160), NPCID.VoodooDemon); BotLog.Write("test: a Voodoo Demon handed out"); }
                if ((a.Contains("gift") || Demons) && !gifted && bp.Job is HellRun gh && F(gh, "done").GetValue(gh) != null) { gifted = true; p.GetItem(0, new Item(ItemID.Dynamite, 32), GetItemSettings.InventoryUIToInventorySettings); BotLog.Write("test: 32 dynamite handed out, Guide " + (NPC.AnyNPCs(NPCID.Guide) ? "alive" : "dead")); }
                if (a[0]=="hell" && a.Length>=5 && a[2]=="paired" && bp.Job is HellRun trip &&
                    F(trip,"done").GetValue(trip)!=null && !p.dead && !p.wet && p.velocity.Y==0)
                {
                    string label=a[3], checkpoint=label+"-bridge";
                    Snap(p,checkpoint);
                    BotLog.Close();
                    System.IO.File.Copy(System.IO.Path.Combine(Main.SavePath,"TerraBot-log.txt"),Home+"/b/"+label+"/construction.log",true);
                    Multi(new[]{"multi",label,"20","paired","1",a[4],checkpoint,"1400",tag});
                    return;
                }
                if (gymSay != null && Through(a[4], bp)) { t++; break; }
                // For the gym: the game as it is when a piece begins. The rest of the game isn't played.
                if (t % 5 == 0 && a.Contains("save") && !p.dead && p.velocity.Y == 0f)
                {
                    if (bp.Job is Caver && snaps.Add("caves")) Snap(p, tag + "-caves");
                    if (bp.Job is HellRun sr) { if (F(sr, "done").GetValue(sr) != null) { Snap(p, tag + "-hunt"); break; } if (sr.Building == null && snaps.Add("down")) Snap(p, tag + "-down"); }
                }
                if (t % 30 == 0 && a.Contains("snap") && p.velocity.Y == 0 && !p.dead)
                {
                    if (bp.Job is HellRun hr)
                    {
                        if (F(hr, "done").GetValue(hr) != null && snaps.Add("bridge")) Snap(p, tag + "-bridge");
                        else if (p.position.Y / 16 > Main.UnderworldLayer + 12 && hr.Building == null && snaps.Add("hell")) Snap(p, tag + "-hell");
                    }
                }
                if (t % 60 == 0) { var hh = Runner.Where(p); if (Math.Abs(hh.X - stillX) + Math.Abs(hh.Y - stillY) > 8) { stillX = hh.X; stillY = hh.Y; stillT = t; } else if (t - stillT > 3600 && t - stillT < 3600 + 240 && !bp.Shelter.Active) dump = 40; }
                if (dump > 0) { dump--; var L = bp.Legs; Console.WriteLine($"min at STILL {t} {Runner.Where(p)} v={p.velocity} doing={bp.Doing} want={L.Want} goal={L.Goal} step={L.Current?.Kind} {L.Current?.From}->{L.Current?.To} wait={L.Waiting} plans={L.Plans} rep={L.Replans} dodg={bp.Fighter.Dodging} near={bp.Fighter.Nearest?.TypeName} {bp.Fighter.NearestDistance:0} wet={p.wet} br={p.breath} item={p.HeldItem.Name}/{p.itemAnimation} dir={p.controlLeft}{p.controlRight}{p.controlJump}"); }
                pt = Prof.Mark("rig rest", pt); if (t % 1200 == 1199) { var gg = Goals.Now(bp); BotLog.Write($"min at GOAL {t / 3600} {gg.Step} {gg.Title} | {gg.Progress} | next {Goals.Next(gg)} || {bp.Doing}"); if (t % 12000 == 11999 && gg.Step > 0) BotLog.Write($"countdown {t / 60}s: goal {gg.Step} left {Goals.Left(bp, gg.Step)}s, run {Goals.Clock(Goals.LeftInAll(bp, gg.Step))}, spent {string.Join('/', bp.GoalTicks.Select(q => q / 60))} of {bp.RunTicks / 60}"); }
                if (t % 3600 == 3599) { Console.WriteLine($" {t / 3600 + 1}min at {Runner.Where(p)} hp {p.statLife} blocks {Pack.FillerCount(p)} replans {bp.Runner.Replans} deaths {bp.Runner.Deaths} doing {bp.Doing} max {p.statLifeMax2} def {p.statDefense} max {p.statLifeMax2} {(Main.dayTime?"day":"night")}"); }
            }
            if (gymSay != null) { Console.WriteLine($"{gymSay} {(Through(a[4], bp) ? 1 : 0)} {t} {bp.Runner.Deaths} real {sw.Elapsed.TotalSeconds:0}"); return; }
            Prof.Mark("= loop", begun); Prof.Own(); foreach (var kv in Prof.T.Where(q => q.Value > Stopwatch.Frequency / 10)) Console.WriteLine($"PROF {kv.Key} {kv.Value * 1000 / Stopwatch.Frequency}ms");
            if (Runner.Clock != null) foreach (var kv in Runner.Clock.OrderByDescending(q => q.Value.t).Take(26)) Console.WriteLine($"CLOCK {kv.Key} n {kv.Value.n} ticks {kv.Value.t} each {kv.Value.t / (double)Math.Max(1, kv.Value.n):0.0}");
            foreach (var kv in tally.OrderByDescending(q => q.Value).Take(24)) Console.WriteLine($"TALLY {kv.Value} {kv.Key}");
            // Some of the worlds as they are right after the Wall, to build the rest of the game on.
            if (a[0] == "all" && Main.hardMode && !p.dead && Main.ActiveWorldFileData.Seed % 5 == 0)
            {
                for (int k = 0; k < 600 && WorldGen.IsGeneratingHardMode; k++) System.Threading.Thread.Sleep(100);
                string n = System.IO.Path.GetFileName(Main.SavePath.TrimEnd('/')); Snap(p, n + "-after");
                System.IO.Directory.CreateDirectory(Home + "/b/" + n); foreach (var f in System.IO.Directory.GetFiles(Home + "/checkpoints/" + n + "-after")) System.IO.File.Copy(f, Home + "/b/" + n + "/after-" + System.IO.Path.GetFileName(f), true);
            }
            if (a.Any(q => q.StartsWith("drill"))) Drill.Sum();
            if (a[0] == "all" && Core.Real.Dir != null) Core.Real.Write(bp, "over");
            if (a[0] == "all") Moments.Closed();
            var r = bp.Runner; if (a[0] is "loot" or "strong" or "act2" or "hell" or "all") Console.WriteLine("min at END max " + p.statLifeMax2 + " def " + p.statDefense + " items: " + string.Join(", ", p.inventory.Concat(p.armor).Where(i => i != null && !i.IsAir).Select(i => i.Name + (i.stack > 1 ? "x" + i.stack : ""))));
            Console.WriteLine($"RESULT gameticks={Main.GameUpdateCount - g0} frames={t} avgspeed={UI.FastForward.Actual:0.0} {string.Join(' ', a)} ok={r.Finished && bp.Mode == BotMode.Off} time={TimeSpan.FromSeconds(t / 60.0):mm\\:ss} at {Runner.Where(p)} def={p.statDefense} dodges={bp.Fighter.Dodges} replans={r.Replans} stuck={r.Stuck} deaths={r.Deaths} dug={r.TilesDug} plans={r.Plans} avgplan={r.PlanMillis / Math.Max(1, r.Plans):0}ms real={sw.Elapsed.TotalSeconds:0}s errs={errs}");
            if (!r.Finished) { var h = Runner.Where(p); Map(h.X, h.Y, 45, 16); if (r.Current != null) Console.WriteLine($"step {r.Current.Kind} {r.Current.From}->{r.Current.To}"); }
        }

        /// <summary>TB_PRINT=file: a line a tick on what the game looks like, to find where two runs of the same game part.</summary>
        static System.IO.StreamWriter prints; static readonly FieldInfo dieAt = typeof(Terraria.Utilities.UnifiedRandom).GetField("inext", BindingFlags.NonPublic | BindingFlags.Instance), dieSeeds = typeof(Terraria.Utilities.UnifiedRandom).GetField("SeedArray", BindingFlags.NonPublic | BindingFlags.Instance);
        static void Print(Player p, int t)
        {
            if (Environment.GetEnvironmentVariable("TB_PRINT") is not { } file) return; prints ??= new System.IO.StreamWriter(file) { AutoFlush = true };
            string Die(Terraria.Utilities.UnifiedRandom r) { int h = 17; foreach (int v in (int[])dieSeeds.GetValue(r)) h = h * 31 + v; return $"{dieAt.GetValue(r)}/{h:x}"; }
            var sb = new System.Text.StringBuilder(); foreach (var n in Main.npc) if (n.active) sb.Append($" {n.whoAmI}:{n.type}@{n.position.X:0.##},{n.position.Y:0.##}");
            int items = 0; foreach (var i in Main.item) if (i.active) items += i.type * i.stack; int bag = 0; foreach (var i in p.inventory) bag += i.type * i.stack;
            prints.WriteLine($"{t} me {p.position.X:0.##},{p.position.Y:0.##} | rand {Die(Main.rand)} | gen {Die(WorldGen.genRand)} | liquid {Liquid.numLiquid},{LiquidBuffer.numLiquidBuffer} | items {items} | bag {bag} | npc{sb} | wind {Main.windSpeedCurrent:0.####} time {Main.time}");
        }

        static readonly HashSet<string> seenFirst = new();
        static void Town(Player p, int t)
        {
            void First(string k, bool yes) { if (yes && seenFirst.Add(k)) BotLog.Write($"FIRST {k} at {t / 3600.0:0.0} {(Main.dayTime ? "day" : "night")}"); }
            First("village", Village.Count() >= 3); First("50 silver", Market.Purse(p) >= 5000); First("explosive", Pack.Slot(p, Stash.Explosive) >= 0); First("life", p.statLifeMax > 100);
            foreach (var (n, k) in new[] { (NPCID.Merchant, "Merchant"), (NPCID.Nurse, "Nurse"), (NPCID.Demolitionist, "Demolitionist") }) First(k, NPC.AnyNPCs(n));
        }
        static readonly int[] was = new int[201]; static int births; static float load; static int loadN; static readonly Dictionary<string,float> stay = new();
        static readonly Dictionary<string,int> born = new();
        static int hotAt = -9999;
        class Carrier { public int born, life, near, sight, below, alive; public float close, dx, dy; }
        static readonly Carrier[] carriers = new Carrier[201];
        static void Census(Player p, int t)
        {
            bool hell = p.position.Y / 16 > Main.UnderworldLayer;
            for (int i = 0; i < 200; i++)
            {
                var n = Main.npc[i]; var c = carriers[i];
                if (c != null && (!n.active || n.type != NPCID.VoodooDemon))
                { BotLog.Write($"carrier gone after {(t - c.born) / 60}s: last life {c.life}, near {c.near / 60}s, in sight {c.sight / 60}s, below {c.below / 60}s, closest {c.close:0} px, player alive {c.alive / 60}s, last at dx {c.dx:0} dy {c.dy:0}, doll near {(Main.item.Any(q => q.active && q.type == ItemID.GuideVoodooDoll))}, wall {Main.wofNPCIndex >= 0}, doing {p.GetModPlayer<BotPlayer>().Doing}"); carriers[i] = null; }
                if (!n.active || n.type != NPCID.VoodooDemon) continue;
                if (carriers[i] == null) { carriers[i] = c = new Carrier { born = t, close = 99999 }; BotLog.Write($"carrier born at dx {n.Center.X - p.Center.X:0} dy {n.Center.Y - p.Center.Y:0} while {p.GetModPlayer<BotPlayer>().Doing}"); }
                c.life = n.life; c.dx = n.Center.X - p.Center.X; c.dy = n.Center.Y - p.Center.Y; float d = Vector2.Distance(n.Center, p.Center); c.close = Math.Min(c.close, d);
                if (Math.Abs(c.dx) < 960 && Math.Abs(c.dy) < 540) { c.near++; if (Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height)) c.sight++; }
                if (n.Center.Y > p.Bottom.Y + 8) c.below++; if (!p.dead) c.alive++;
            }
            for (int i = 0; i < 200; i++) { var n = Main.npc[i]; int ty = n.active && !n.townNPC && (n.realLife < 0 || n.realLife == n.whoAmI) && !n.dontCountMe ? n.type : 0; if (ty != was[i] && ty != 0 && hell) { births++; born[n.TypeName] = born.GetValueOrDefault(n.TypeName) + 1; } was[i] = ty; }
            if (hell && !p.dead) { load += p.nearbyActiveNPCs; loadN++; if (t % 60 == 0) foreach (var n in Main.npc) if (n.active && !n.townNPC && (n.realLife < 0 || n.realLife == n.whoAmI) && !n.dontCountMe && Math.Abs(n.Center.X - p.Center.X) < NPC.sWidth * 2.1 && Math.Abs(n.Center.Y - p.Center.Y) < NPC.sHeight * 2.1) { string k = n.TypeName + (n.Center.Y > p.Bottom.Y + 8 ? " below" : ""); stay[k] = stay.GetValueOrDefault(k) + n.npcSlots; } }
            if (loadN > 0 && loadN % 36000 == 0 && hell) { BotLog.Write($"census: {loadN / 3600.0:0.0} min in hell, {births} births ({births / (loadN / 3600f):0.0}/min), load {load / loadN:0.0} of 10, born: {string.Join(", ", born.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value))}; slots taken: {string.Join(", ", stay.OrderByDescending(k => k.Value).Take(12).Select(k => $"{k.Key} {k.Value / (loadN / 60f):0.0}"))}"); loadN++; }
        }

        static void Map(int cx, int cy, int w, int h)
        {
            for (int y = cy - h; y <= cy + h; y++)
            {
                var sb = new System.Text.StringBuilder("M ");
                for (int x = cx - w; x <= cx + w; x++)
                {
                    var t = Main.tile[x, y];
                    char ch = Grid.Solid(x, y) ? (t.TileType == 0 || t.TileType == 2 ? '#' : t.TileType == 1 ? 'S' : 'X') : Grid.Platform(x, y) ? '=' : Grid.Lava(x, y) ? 'L' : Grid.Wet(x, y) ? '~' : t.HasTile ? (Grid.Hurts(x, y) ? '!' : ',') : '.';
                    if (x >= cx && x <= cx + 1 && y <= cy && y > cy - 3) ch = '@';
                    sb.Append(ch);
                }
                Console.WriteLine(sb);
            }
        }

        static void EyeTest(int runs, bool weak)
        {
            Runner.ThinkTicks = 1f / 2600f;
            int wins = 0;
            for (int n = 0; n < runs; n++)
            {
                foreach (var e in Main.npc) if (!e.townNPC) e.active = false;
                foreach (var e in Main.projectile) e.active = false;
                foreach (var e in Main.item) e.active = false;
                Main.myPlayer = 0;
                Player p = Make();
                p.ConsumedLifeCrystals = weak ? 0 : 2; p.statLifeMax = weak ? 100 : 140; p.statLife = p.statLifeMax;
                p.armor[0].SetDefaults(weak ? ItemID.WoodHelmet : ItemID.SilverHelmet); p.armor[1].SetDefaults(weak ? ItemID.IronChainmail : ItemID.IronChainmail); if (!weak) p.armor[2].SetDefaults(ItemID.WoodGreaves);
                int k = 3; void Give(int id, int c) { p.inventory[k].SetDefaults(id); p.inventory[k].stack = c; k++; }
                Give(weak ? ItemID.LeadBow : ItemID.GoldBow, 1); Give(ItemID.WoodenArrow, 300); Give(ItemID.Torch, 30); Give(ItemID.DirtBlock, 200);
                if (!weak) { Give(ItemID.LesserHealingPotion, 4); Give(ItemID.GoldBroadsword, 1); }
                Give(ItemID.SuspiciousLookingEye, 1);
                Main.dayTime = false; Main.time = 60; Main.bloodMoon = false;
                for (int i = 0; i < 90; i++) Tick();
                var bp = p.GetModPlayer<BotPlayer>(); bp.Runner.Synchronous = true;
                var f = Core.Bosses.EyeFight.Start(p);
                int t = 0, low = 2800, life0 = p.statLife, phase = 0; string last = "";
                for (; t < 60 * 60 * 9 && !f.Finished && bp.Runner.Deaths == 0; t++)
                {
                    Tick();
                    foreach (var e in Main.npc) if (e.active && e.type == NPCID.EyeofCthulhu) { low = Math.Min(low, e.life); if (e.ai[0] >= 2) phase = 2; }
                }
                foreach (var l in BotLog.Recent) if (l.StartsWith("died")) last = l;
                if (f.Won) { wins++; low = 0; }
                Console.WriteLine($"RESULT {(f.Won ? "WIN " : "LOSS")} t={t / 60}s bossLeft={low} phase={(phase == 2 ? 2 : 1)} hp={p.statLife} def={p.statDefense} arrows={Pack.Count(p, i => i.ammo == AmmoID.Arrow)} dodges={bp.Fighter.Dodges} {(f.Won ? "" : last == "" ? f.Doing : last)}");
            }
            Console.WriteLine($"RESULT wins {wins}/{runs}");
        }

        // Random inputs on the real player and on the ghost: do they agree?
        static int gd; static bool gj; public static bool Drive;
        static void GhostTest(Player p)
        {
            var rnd = new Random(5); Mobs = false; Drive = true;
            double worst = 0; int bad = 0, n = 0;
            for (int trial = 0; trial < 300; trial++)
            {
                for (int i = 0; i < 20; i++) { gd = 0; gj = false; Tick(); }
                if (p.velocity.Y != 0 || p.wet) { gd = rnd.Next(2) * 2 - 1; for (int i = 0; i < 60; i++) Tick(); continue; }
                Ghost g = Ghost.From(p, GhostDriver.Seen);
                int hold = rnd.Next(1, 17); gd = rnd.Next(3) - 1; double e = 0;
                for (int t = 0; t < 60; t++)
                {
                    gj = t < hold; g.Step(gd, gj); Tick();
                    float dd = Vector2.Distance(g.Pos, p.position); if (dd > 0.3f && e <= 0.3f && bad < 8) Console.WriteLine($"trial {trial} splits t={t} hold={hold} dir={gd} d={dd:0.00} real {p.position} {p.velocity} j{p.jump} ghost {g.Pos} {g.Vel} j{g.Jump}"); e = Math.Max(e, dd);
                }
                n++; if (e > 2) { bad++; if (bad < 6) Console.WriteLine($"trial {trial} hold {hold} dir {gd} err {e:0.0} real {p.position} {p.velocity} ghost {g.Pos} {g.Vel}"); }
                worst = Math.Max(worst, e);
            }
            Drive = false; Console.WriteLine($"calls {GhostDriver.Calls} upd {GhostDriver.Upd} dead {p.dead} ghost {p.ghost} active {p.active} my {Main.myPlayer} net {Main.netMode} gm {Main.gameMenu} ie {Main.ignoreErrors}");
            Console.WriteLine($"GHOST trials={n} off-by->2px={bad} worst={worst:0.0}px");
        }
        public class GhostDriver : ModPlayer
        {
            public static MoveStats Seen = MoveStats.Default;
            public override void PostUpdateRunSpeeds() => Seen = new MoveStats { MaxRun = Player.maxRunSpeed, AccRun = Math.Max(Player.accRunSpeed, Player.maxRunSpeed), Accel = Player.runAcceleration, Slow = Player.runSlowdown };
            public static int Calls, Upd; public override void PreUpdate() => Upd++; public override void SetControls() { Calls++; if (!Drive) return; Player.controlLeft = gd < 0; Player.controlRight = gd > 0; Player.controlJump = gj; Player.controlDown = false; }
        }
    }
}
namespace TerraBot { using Terraria; public class Prof : Terraria.ModLoader.ModSystem { public static System.Collections.Generic.SortedDictionary<string,long> T = new();
  static void Add(string k, long t0) { T.TryGetValue(k, out long v); T[k] = v + System.Diagnostics.Stopwatch.GetTimestamp() - t0; }
  public static long N => System.Diagnostics.Stopwatch.GetTimestamp();
  // TBPROF=2: every larger method of the bot, its own time without what it calls, and how often. Other threads aren't counted.
  static readonly System.Collections.Generic.List<string> names = new(); static readonly long[] own = new long[20000], times = new long[20000]; static readonly int[] stack = new int[4000]; static int depth, main; static long since;
  public static void In(int id) { if (System.Environment.CurrentManagedThreadId != main) return; long n = N; if (depth > 0) own[stack[depth - 1]] += n - since; if (depth < 3999) stack[depth++] = id; times[id]++; since = N; }
  public static void Out(int id) { if (System.Environment.CurrentManagedThreadId != main) return; long n = N; while (depth > 0) { int k = stack[--depth]; own[k] += n - since; since = n; if (k == id) break; } since = N; }
  public static void Clear() { T.Clear(); System.Array.Clear(own); System.Array.Clear(times); depth = 0; main = System.Environment.CurrentManagedThreadId; }
  public static void Own() { foreach (int i in System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(System.Linq.Enumerable.Range(0, names.Count), i => own[i]), 40)) if (own[i] > 0) System.Console.WriteLine($"PROF own {own[i] * 1000 / System.Diagnostics.Stopwatch.Frequency}ms {names[i]} x{times[i]}"); }
  public static bool On; public static long Mark(string k, long t0) { if (On) Add(k, t0); return N; }
  static void Whole(System.Type c, string m) { try { var i = c.GetMethod(m, (System.Reflection.BindingFlags)60, null, System.Type.EmptyTypes, null); string k = c.Name + "." + m;
    Terraria.ModLoader.MonoModHooks.Add(i, (System.Action<System.Action>)(o => { long t = N; o(); Add(k, t); }));
    } catch (System.Exception e) { System.Console.WriteLine("PROF no " + c.Name + "." + m + " " + e.GetType().Name); } }
  public override void PreUpdatePlayers() => at = Mark("a before players", start); public override void PostUpdatePlayers() => at = Mark("b players", at);
  public override void PreUpdateNPCs() => at = Mark("c gap", at); public override void PostUpdateNPCs() => at = Mark("d spawn, bestiary, npcs", at);
  public override void PostUpdateGores() => at = Mark("e gores", at); public override void PostUpdateProjectiles() => at = Mark("f projectiles", at); public override void PostUpdateItems() => at = Mark("g items", at);
  public override void PostUpdateDusts() => at = Mark("h dust", at); public override void PreUpdateTime() => at = Mark("i texts", at); public override void PostUpdateTime() => at = Mark("j time", at);
  public override void PostUpdateEverything() => at = Mark("k world, invasion", at); public static long start, at;
  public override void Load() { if (System.Environment.GetEnvironmentVariable("TBPROF") == null) return; On = true;
   Whole(typeof(Terraria.WorldGen), "UpdateWorld_Inner");
   if (System.Environment.GetEnvironmentVariable("TBPROF") == "2")
   {
    foreach (var c in typeof(global::TerraBot.Core.BotPlayer).Assembly.GetTypes()) if (c.Namespace is "TerraBot.Core" or "TerraBot.Core.Bosses" && !c.ContainsGenericParameters)
     foreach (var m in c.GetMethods((System.Reflection.BindingFlags)62))
     {
      if (m.IsGenericMethod || m.IsAbstract || m.GetMethodBody() is not { } b || b.GetILAsByteArray().Length < 150) continue; int id = names.Count; names.Add(c.Name + "." + m.Name);
      try { Terraria.ModLoader.MonoModHooks.Modify(m, il =>
       {
        var q = new MonoMod.Cil.ILCursor(il); q.EmitLdcI4(id); q.EmitCall(typeof(Prof).GetMethod("In"));
        while (q.TryGotoNext(MonoMod.Cil.MoveType.AfterLabel, i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ret)) { q.EmitLdcI4(id); q.EmitCall(typeof(Prof).GetMethod("Out")); q.Index++; }
       }); } catch { }
     }
   }
   Terraria.On_WorldGen.UpdateWorld += o => { long t = N; o(); Add("UpdateWorld", t); };
   Terraria.On_NPC.SpawnNPC += o => { long t = N; o(); Add("SpawnNPC", t); };
   Terraria.On_Player.Update += (o, s, i) => { long t = N; o(s, i); Add("Player(+bot)", t); };
   Terraria.On_Liquid.UpdateLiquid += o => { long t = N; o(); Add("Liquid", t); };
   Terraria.On_Main.UpdateTime += o => { long t = N; o(); Add("Time", t); };
   Terraria.On_Dust.UpdateDust += o => { long t = N; o(); Add("Dust", t); };
   Terraria.On_SceneMetrics.ScanAndExportToMain += (Terraria.On_SceneMetrics.orig_ScanAndExportToMain o, Terraria.SceneMetrics m, Terraria.SceneMetricsScanSettings q) => { long t = N; o(m, q); Add("SceneScan", t); };
   Terraria.ModLoader.MonoModHooks.Add(typeof(global::TerraBot.Core.BotPlayer).GetMethod("SetControls"), (System.Action<System.Action<global::TerraBot.Core.BotPlayer>, global::TerraBot.Core.BotPlayer>)((o, s) => { long t = N; o(s); Add("Bot", t); }));
  } }
 class NoSky : Terraria.Graphics.Effects.CustomSky { bool on; public override void Update(Microsoft.Xna.Framework.GameTime t) { } public override void Draw(Microsoft.Xna.Framework.Graphics.SpriteBatch b, float min, float max) { } public override bool IsActive() => on; public override void Reset() => on = false; public override void Activate(Microsoft.Xna.Framework.Vector2 p, params object[] a) => on = true; public override void Deactivate(params object[] a) => on = false; }
 public class Stubs : Terraria.ModLoader.ModSystem { public static bool Convert; public override void Load() {
  // Nobody connects from outside: looking for a router to open a port in took ten seconds of every start.
  Terraria.Netplay.UseUPNP = false; global::TerraBot.Core.Fighter.Unhurried = true;
  // The Wall falls and the game converts the world on a thread of its own, with the same dice the running game uses. In the real game that takes 7 seconds; in the rig,
  // where ticks fly by, 98 to 181 seconds of game, depending on how busy the machine was: from there on no game could be repeated. Here: in one piece, at the end of that tick.
  Terraria.On_WorldGen.StartHardmode += o => { if (Terraria.Main.netMode != 1 && !Terraria.Main.hardMode) { Terraria.Main.hardMode = true; Convert = true; } };
  if (System.Environment.GetEnvironmentVariable("TB_FAST") != null)
  {
   // Growing plants everywhere is half the work once the houses stand. Then all of it runs every tick, as people move in through it, but what grows does so
   // only near the player and near homes. The rest of the world keeps growing at a quarter of the speed, as before the houses.
   int n = 0; bool part = false, all = System.Environment.GetEnvironmentVariable("TB_GROW") == "all"; var homes = new System.Collections.Generic.List<(int x, int y)>(); var col = new bool[8900]; int px = 0, py = 0;
   Terraria.On_WorldGen.UpdateWorld += o =>
   {
    part = ++n % 4 != 0; if (part && !Village.Standing) return; if (all) part = false;
    if (n % 60 == 1 || homes.Count == 0) { homes.Clear(); homes.Add((Main.spawnTileX, Main.spawnTileY)); if (Village.Site != default) homes.Add((Village.Site.X, Village.Site.Y)); foreach (var q in Main.npc) if (q.active && q.townNPC && !q.homeless) homes.Add((q.homeTileX, q.homeTileY));
     System.Array.Clear(col); foreach (var (x, y) in homes) for (int i = System.Math.Max(0, x - 79); i < System.Math.Min(col.Length, x + 80); i++) col[i] = true; }
    var at = Main.LocalPlayer.Center; px = (int)(at.X / 16f); py = (int)(at.Y / 16f);
    o(); part = false;
   };
   bool Near(int i, int j)
   {
    if (i - px < 130 && px - i < 130 && j - py < 90 && py - j < 90) return true; if (!col[i]) return false;
    foreach (var (x, y) in homes) if (System.Math.Abs(i - x) < 80 && System.Math.Abs(j - y) < 60) return true; return false;
   }
   Terraria.On_WorldGen.UpdateWorld_OvergroundTile += (o, i, j, c, w) => { if (!part || Near(i, j)) o(i, j, c, w); };
   Terraria.On_WorldGen.UpdateWorld_UndergroundTile += (o, i, j, c, w) => { if (!part || Near(i, j)) o(i, j, c, w); };
   // Only for the eye, and nobody looks.
   Terraria.GameContent.Drawing.On_TileDrawing.Update += (o, s) => { };
   Terraria.GameContent.Drawing.On_WallDrawing.Update += (o, s) => { };
   Terraria.On_Main.UpdateParticleSystems += (o, s) => { };
   Terraria.GameContent.Bestiary.On_NPCWasNearPlayerTracker.ScanWorldForFinds += (o, s) => { };
   Terraria.On_CombatText.UpdateCombatText += o => { };
   Terraria.On_PopupText.UpdateItemText += o => { };
  }
  if (System.Environment.GetEnvironmentVariable("TB_CMD") is string auto) HarnessCommand.Auto(auto);
  Terraria.On_Lighting.Clear += o => { };
  Terraria.On_Lighting.AddLight_int_int_float_float_float += (o, a, b, c, d, e) => { };
  Terraria.On_CombatText.NewText_Rectangle_Color_string_bool_bool += (o, a, b, c, d, e) => 0;
  Terraria.On_Player.SavePlayer += (o, f, m) => { };
  Terraria.GameContent.Achievements.On_AchievementsHelper.HandleSpecialEvent += (o, q, e) => { };
  Terraria.On_Player.ManageSpecialBiomeVisuals += (o, s, a, b, c) => { };
  Terraria.On_NetMessage.SyncDisconnectedPlayer += (o, i) => { };
  Terraria.On_Netplay.UpdateConnectedClients += o => { };
  Terraria.On_Gore.NewGore_Vector2_Vector2_int_float += (o, a, b, c, d) => 600;
  Terraria.On_Gore.NewGore_IEntitySource_Vector2_Vector2_int_float += (o, q, a, b, c, d) => 600;
  Terraria.On_Dust.NewDust += (o, a, b, c, d, e, g, h, i, j) => 6000;
  Terraria.On_Dust.UpdateDust += o => { };
  // A server has no skies. Without these the first lantern night, slime rain or party throws every tick, and the clock and the liquids stand still for good.
  foreach (string sky in new[] { "Lantern", "Slime", "Party", "Martian", "Ambience", "CreditsRoll", "Vortex", "Nebula", "Stardust", "Solar", "MonolithVortex", "MonolithNebula", "MonolithStardust", "MonolithSolar", "MonolithMoonLord" })
   try { Terraria.Graphics.Effects.SkyManager.Instance[sky] = new NoSky(); } catch (System.Exception e) { System.Console.WriteLine("ERR sky " + e.Message); }
  Terraria.On_PopupText.NewText_PopupTextContext_Item_int_bool_bool += (o, c, i, s, n, l) => -1;
  Terraria.On_Lighting.GetColor_int_int += (o, a, b) => Microsoft.Xna.Framework.Color.White;
  Terraria.GameContent.Achievements.On_AchievementsHelper.HandleRunning += (o, s) => { };
  Terraria.On_Player.ItemCheck_PlayInstruments += (o, s, i) => { };
  Terraria.On_Player.UpdateBiomes += (o, s) => { float y = s.position.Y / 16f; s.ZoneOverworldHeight = y < Main.worldSurface; s.ZoneDirtLayerHeight = y >= Main.worldSurface && y < Main.rockLayer; s.ZoneRockLayerHeight = y >= Main.rockLayer && y < Main.maxTilesY - 200; s.ZoneUnderworldHeight = y >= Main.maxTilesY - 200; s.ZoneSkyHeight = y <= Main.worldSurface * 0.35; if (Core.Tune.Biomes > 0f) HarnessCommand.Biomes(s); };
  Terraria.On_Player.ForceUpdateBiomes += (o, s) => { };
  Terraria.On_Player.SetPlayerDataToOutOfClassFields += (o, s) => { };
  Terraria.On_Main.GetAreaToLight += (Terraria.On_Main.orig_GetAreaToLight o, out int a, out int b, out int c, out int d) => { a=0;b=0;c=0;d=0; };
} } }

namespace TerraBot
{
    public class WallDamage : ModPlayer
    {
        public static int Self;
        public override void OnHurt(Player.HurtInfo h)
        {
            if(h.DamageSource.SourcePlayerIndex==Player.whoAmI)Self+=h.Damage;
            if(Player.GetModPlayer<BotPlayer>().Wall is {Dropped:true,Finished:false})
            {
                var source=h.DamageSource;
                string cause=source.SourceNPCIndex>=0 ? Main.npc[source.SourceNPCIndex].TypeName :
                    source.SourceProjectileType>0 ? Lang.GetProjectileName(source.SourceProjectileType).Value :
                    "other "+source.SourceOtherIndex;
                BotLog.Write($"wall hurt {h.Damage} by {cause}, life {Player.statLife}");
            }
        }
    }
}

namespace TerraBot
{
    // Observer only. Count hostile NPC events in Hell and identifiable firing opportunities.
    public sealed class HuntMeter
    {
        public static HuntMeter Active;
        public int Spawns,Kills,Demons,Dead;
        public HashSet<int> Seen=new(),Skip=new(),Safe=new();
        internal readonly Dictionary<int,int> ids=new();
        internal int serial;
        public void Sample(Player p,BotPlayer bp)
        {
            foreach(var n in Main.ActiveNPCs)
            {
                if(n.type!=NPCID.VoodooDemon)continue;
                Vector2 d=n.Center-p.Center;
                if(Math.Abs(d.X)>960 || Math.Abs(d.Y)>540)continue;
                if(!ids.TryGetValue(n.whoAmI,out int id))ids[n.whoAmI]=id=++serial;
                Seen.Add(id);
                if(n.dontTakeDamage || d.Length()-n.width*.5f>(bp.Fighter.LongShots?760:Tune.Range) ||
                   !Collision.CanHitLine(p.position,p.width,p.height,n.position,n.width,n.height))continue;
                if(HellRun.DollSafe(n))Safe.Add(id);else Skip.Add(id);
            }
        }
    }
}

namespace TerraBot
{
    public sealed class HuntEvents : GlobalNPC
    {
        static bool Enemy(NPC n)=>n.Center.Y/16>=Main.UnderworldLayer && !n.friendly && !n.townNPC && !n.CountsAsACritter && n.damage>0 && n.realLife<0;
        public override void OnSpawn(NPC n,Terraria.DataStructures.IEntitySource source)
        {
            var m=HuntMeter.Active;
            if(m==null || !Enemy(n))return;
            m.Spawns++;
            if(n.type==NPCID.VoodooDemon){m.Demons++;m.ids[n.whoAmI]=++m.serial;}
        }
        public override void OnKill(NPC n)
        {
            if(HuntMeter.Active==null || !Enemy(n))return;
            HuntMeter.Active.Kills++;
            if(n.type==NPCID.VoodooDemon)HuntMeter.Active.Dead++;
        }
    }
}

// Combat-test observer: never changes a projectile, player, or NPC.
namespace TerraBot
{
    public sealed class WallStickMeter : GlobalProjectile
    {
        static bool Active(Projectile q) => q.type==ProjectileID.Dynamite
            && q.owner==Main.myPlayer && Main.LocalPlayer.GetModPlayer<BotPlayer>().Wall is {Dropped:true,Finished:false};
        static string Context(Projectile q)
        {
            var p=Main.LocalPlayer;
            NPC w=null; foreach(var n in Main.ActiveNPCs)if(n.type==NPCID.WallofFlesh){w=n;break;}
            return $"p {p.Center.X:F0},{p.Center.Y:F0} wall {(w==null?0:w.Center.X):F0},{(w==null?0:w.Center.Y):F0} hp {w?.life ?? 0}";
        }
        public override void OnSpawn(Projectile q,Terraria.DataStructures.IEntitySource source)
        {
            if(Active(q))BotLog.Write($"stick spawn {q.identity} pos {q.Center.X:F0},{q.Center.Y:F0} vel {q.velocity.X:F2},{q.velocity.Y:F2} {Context(q)}");
        }
        public override void OnKill(Projectile q,int timeLeft)
        {
            if(Active(q))BotLog.Write($"stick blast {q.identity} pos {q.Center.X:F0},{q.Center.Y:F0} {Context(q)}");
        }
        public override void OnHitNPC(Projectile q,NPC n,NPC.HitInfo hit,int damageDone)
        {
            if(Active(q) && (n.type==NPCID.WallofFlesh || n.type==NPCID.WallofFleshEye))
                BotLog.Write($"stick hit {q.identity} {n.TypeName} {damageDone}");
        }
    }

    /// <summary>Test rig only: holes in two rooms, one chair gone, and the Guide dead.</summary>
    class Smash : Core.IJob
    {
        public Core.Runner Legs { get; } = new(); public bool Finished { get; private set; } public string Doing => "smashing";
        public Core.Inputs Tick(Terraria.Player p, in Core.MoveStats s, bool sync)
        {
            var v = Core.Village.Site; int st = Core.Village.Step;
            for (int k = 0; k < Core.Village.Rooms; k++) { Terraria.WorldGen.KillTile(v.X + k * st + 2, v.Y - 5, noItem: true); if (k % 2 == 0) Terraria.WorldGen.KillTile(v.X + k * st + 6, v.Y - 1, noItem: true); }
            for (int h = 1; h <= 3; h++) Terraria.WorldGen.KillTile(v.X + st, v.Y - h, noItem: true);
            foreach (Terraria.NPC n in Terraria.Main.ActiveNPCs) if (n.type == Terraria.ID.NPCID.Guide) n.StrikeInstantKill();
            Core.BotLog.Write("SMASHED, " + Core.Village.Count() + " livable", true); Finished = true; return default;
        }
    }
}
namespace TerraBot { public class Mash : IJob
{
    readonly Random r; readonly Rectangle hole; int left; Vector2 at; Inputs io; bool hook;
    public Mash(Random r, Rectangle hole) { this.r = r; this.hole = hole; }
    public bool Finished => false; public Runner Legs { get; } = new(); public string Doing => "mashing"; public bool AllowShelter => false;
    public Inputs Tick(Player p, in MoveStats stats, bool sync)
    {
        if (left-- <= 0) { left = r.Next(2, 22); io = new Inputs { Dir = r.Next(-1, 2), Jump = r.Next(3) == 0, Down = r.Next(4) == 0, Up = r.Next(4) == 0, Hook = r.Next(2) == 0 };
            }
        // Straight through a point of the hole, wherever it stands by then.
        var q = new Vector2((hole.X + hole.Width / 2f) * 16 + at.X, (hole.Y + hole.Height / 2f) * 16 + at.Y); io.Aim = p.Center + Vector2.Normalize(q - p.Center) * 400f; if (left == 0) at = new Vector2(r.Next(-9, 10), r.Next(-9, 10)); 
        return io;
    }
} }

namespace TerraBot
{
    /// <summary>Runs right and hooks the floor so many tiles ahead, lets go near it, and again.</summary>
    public class Yank : IJob
    {
        readonly int far, near, floor; readonly bool air; int wait, held; public int Thrown;
        public Yank(int far, int near, bool air, int floor) { this.far = far; this.near = near; this.air = air; this.floor = floor; }
        public bool Finished => false; public Runner Legs { get; } = new(); public string Doing => "yanking"; public bool AllowShelter => false;
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs { Dir = 1 }; if (wait > 0) wait--; Vector2 mid = p.position + new Vector2(10f, 21f);
            if (p.grappling[0] >= 0)
            {
                held++; Projectile q = Main.projectile[p.grappling[0]]; if ((q.Center.X - mid.X < near || held > 40) && p.releaseJump) { io.Jump = true; wait = 2; held = 0; }
                return io;
            }
            held = 0; foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.aiStyle == 7) return io;
            if (wait == 0 && p.releaseHook && (air || p.velocity.Y == 0f))
            {
                int x = (int)(mid.X / 16f) + far, y = (int)(p.Bottom.Y / 16f) - 3; while (y < floor + 8 && !Grid.Blocks(x, y)) y++;
                io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Hook = true; Thrown++; wait = 2;
            }
            // A step in the way: hop.
            if (p.velocity.Y == 0f && p.velocity.X == 0f) io.Jump = p.releaseJump;
            return io;
        }
    }
}
namespace TerraBot
{
    /// <summary>Where the arrows end up: in somebody or in a block, during the Wall fight and otherwise.</summary>
    public class Arrows : GlobalProjectile
    {
        public static readonly int[] Hit = new int[2], Block = new int[2];
        static int Now => Main.wofNPCIndex >= 0 ? 1 : 0;
        public override void OnHitNPC(Projectile q, NPC n, NPC.HitInfo i, int d) { if (q.arrow && q.friendly) Hit[Now]++; }
        public override bool OnTileCollide(Projectile q, Vector2 v) { if (q.arrow && q.friendly) Block[Now]++; return true; }
        public static string Say() { string s = $"ARROWS hit {Hit[0]} block {Block[0]} | wall: hit {Hit[1]} block {Block[1]}"; Hit[0] = Hit[1] = Block[0] = Block[1] = 0; return s; }
    }
}
