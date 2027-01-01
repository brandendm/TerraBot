using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// Branden against the bot, at what the bot is weak in. The bot plays first, then he does, from the same place with the same bag and life, in a body that is there for that only: his own character waits.
    /// Afterwards the blocks, the time and the bosses beaten are put back as they were. Who won is kept, and what the bot has won three times running counts as mastered.
    /// </summary>
    public class Duel : ModSystem
    {
        public enum Phase { Off, BotCount, BotPlays, Between, YouCount, YouPlay, Done }
        public sealed class Test { public string Key, Name, Rule; public int Limit; public Func<Setup> Make; }
        /// <summary>Where it begins, what is in the bag, what the bot does about it, and how far one has come.</summary>
        public sealed class Setup { public Rectangle Area; public Vector2 At; public Action Bag, Fill, Start = () => { }, Bot, Each, Call; public Func<float> Part; public Func<bool> Won, There; }
        public struct Score { public bool Won, Dead; public int Ticks, Taken; public float Part; }

        public static readonly Test[] Tests =
        {
            new() { Key = "hell", Name = "Race down to hell", Rule = "From the spawn point to the Underworld. The faster one wins.", Limit = 480, Make = Down },
            new() { Key = "caves", Name = "Cave race: five flags", Rule = "Touch the five flags in order. The arrow points to the next one.", Limit = 240, Make = Flags },
            new() { Key = "cross", Name = "Through hell: 300 blocks", Rule = "300 blocks sideways through hell, lava and all. The arrow shows the way.", Limit = 240, Make = Cross },
            new() { Key = "twins", Name = "The Twins", Rule = "Kill them, or take more of their life than the other.", Limit = 300, Make = () => Mech(true) },
            new() { Key = "prime", Name = "Skeletron Prime", Rule = "Kill it, or take more of its life than the other.", Limit = 300, Make = () => Mech(false) },
            new() { Key = "water", Name = "Through a water cave", Rule = "The cave is flooded. Follow the arrow to the flag before the air runs out.", Limit = 240, Make = Water },
            new() { Key = "move", Name = "The movement network: five flags", Rule = "It taught itself to get about with whatever it carries. It digs and builds only if it has a pickaxe. Monsters come if you turn them on.", Limit = 240, Make = Travel },
            new() { Key = "net", Name = "The network against the Twins", Rule = "It taught itself. Nobody showed it anything, and no code of the bot helps it here.", Limit = 540, Make = () => Mech(true) },
            new() { Key = "own", Name = "Your own fight", Rule = "Kill all of them, or take more of their life than the other.", Limit = 600, Make = () => Mech(false, true) },
        };

        /// <summary>What one can have once the Destroyer is dead, which is when these two come. Same: the bot can use it too; if not, it takes the repeater.</summary>
        public sealed record Arms(string Name, string What, bool Same, int Head, (int Type, int Count)[] Bag);
        public static readonly Arms[] Weapons =
        {
            new("Hallowed Repeater", "holy arrows, both of you", true, ItemID.AdamantiteMask, new[] { ((int)ItemID.HallowedRepeater, 1), (ItemID.HolyArrow, 1998) }),
            new("Daedalus Stormbow", "holy arrows from the sky, both of you", true, ItemID.AdamantiteMask, new[] { ((int)ItemID.DaedalusStormbow, 1), (ItemID.HolyArrow, 5000) }),
            new("Megashark", "crystal bullets, both of you", true, ItemID.AdamantiteMask, new[] { ((int)ItemID.Megashark, 1), (ItemID.CrystalBullet, 5000) }),
            new("Excalibur and Light Disc", "melee for you, repeater for the bot", false, ItemID.AdamantiteHelmet, new[] { ((int)ItemID.Excalibur, 1), (ItemID.LightDisc, 1) }),
            new("Golden Shower and Crystal Storm", "magic for you, repeater for the bot", false, ItemID.AdamantiteHeadgear, new[] { ((int)ItemID.GoldenShower, 1), (ItemID.CrystalStorm, 1), (ItemID.GreaterManaPotion, 60) }),
        };
        public static int Weapon { get; private set; } static bool person;
        public static bool Armed(int k) => Tests[k].Key is "twins" or "prime"; public static bool Mine => What?.Key == "own"; public static bool Netted => What?.Key == "net"; public static bool Moving => What?.Key == "move";

        public static Rectangle Space => setup?.Area ?? default;
        public static Phase Now { get; private set; } public static bool On => Now != Phase.Off;
        public static Test What { get; private set; } public static Score Bots, Yours; public static string Result { get; private set; } = "";
        /// <summary>Nobody moves before the count is over.</summary>
        public static bool Still => Now is Phase.BotCount or Phase.YouCount or Phase.Between or Phase.Done;
        /// <summary>In the arena, in gear, and no boss yet: the person calls it when ready, and only then the clock starts.</summary>
        public static bool Calm { get; private set; }
        /// <summary>Without the bot: for practice, nothing is counted.</summary>
        public static bool Solo;
        public static void Summon() { if (Now == Phase.YouPlay && Calm) Buddy.As(setup.Call); }
        public static bool Hands => Now is Phase.YouCount or Phase.YouPlay;
        public static int Clock { get; private set; } public static int Count { get; private set; }
        public static readonly List<Vector2> Trail = new();
        /// <summary>One of several networks on the same five flags. Each finds its own way; they meet the same monsters and the same holes that the others dug.</summary>
        public sealed class Racer { public int Slot, Got, End, Last; public string Name; public Color Tint; public bool Won, Dead; public readonly List<Vector2> Trail = new(); public long Damage; public int Chased; public string Arm = ""; public Player Body => Main.player[Slot]; public float Left => Got >= Flag.Length ? 0f : Vector2.Distance(Body.Center, Flag[Got].ToWorldCoordinates()); }
        public static readonly List<Racer> Race = new(); static int watch; static readonly Color[] Tints = { new(90, 220, 120), new(90, 170, 255), new(255, 170, 70), new(255, 110, 160), new(190, 140, 255) };
        /// <summary>The one on the screen: whoever was picked, or if that one is out, the one in front.</summary>
        public static Racer Watched { get { if (Race.Count < 2 || !On) return null; Racer r = Race[watch % Race.Count]; return r.End == 0 ? r : Standing.FirstOrDefault(q => q.End == 0) ?? Standing.First(); } }
        public static IEnumerable<Racer> Standing => Race.OrderByDescending(r => r.Won).ThenBy(r => r.Won ? r.End : 0).ThenByDescending(r => r.Got).ThenBy(r => r.Dead).ThenBy(r => r.Left);
        public static void WatchNext() { UI.Viewer.FreeCam = false; for (int k = 1; k <= Race.Count; k++) if (Race[(watch + k) % Race.Count].End == 0) { watch = (watch + k) % Race.Count; return; } }
        /// <summary>There already, or dead: it waits for the others.</summary>
        public static bool Out(int slot) { foreach (Racer r in Race) if (r.Slot == slot) return Race.Count > 1 && r.End > 0; return false; }
        public static void Drop(int slot) { foreach (Racer r in Race) if (r.Slot == slot && r.End == 0) r.End = Math.Max(1, Clock); }
        /// <summary>So many at once, in the two tests where that goes.</summary>
        public static int Team => Moving ? Moves.Bots : Netted ? Brain.Bots : 1;
        /// <summary>Counts for the table: who did how much.</summary>
        public static void Dealt(int slot, int n) { if (Now == Phase.BotPlays) foreach (Racer r in Race) if (r.Slot == slot) r.Damage += n; }
        /// <summary>Other gear, other weapons, more of them: from the start, without leaving.</summary>
        public static void Anew()
        {
            if (!On || Hands || !(Moving || Netted)) return; rested = 0; if (Moving) { var before = (setup, Flag); setup = Travel(); land.Back(); if (setup == null) (setup, Flag) = before; else { land = new Land(setup.Area); ground = false; UI.Viewer.Look(setup.At); } } else { land.Back(); setup.Fill?.Invoke(); } bool free = UI.Viewer.FreeCam; Trail.Clear(); Ready(false); UI.Viewer.FreeCam = free;
        }
        /// <summary>Everybody against the same two bosses. Their life is that of one pair for each bot.</summary>
        static void Fight()
        {
            setup.Each?.Invoke(); Clock++; foreach (Racer r in Race) { r.Body.ghost = false; if (r.End == 0 && r.Body.dead) { r.End = Clock; r.Dead = true; } }
            foreach (NPC q in Main.ActiveNPCs) if (q.type is NPCID.Retinazer or NPCID.Spazmatism) foreach (Racer r in Race) if (q.target == r.Slot && r.End == 0) r.Chased++;
            bool won = setup.Won(), over = won || Race.All(r => r.End > 0) || Clock >= What.Limit * 60 || Clock > 240 && !setup.There(); if (!over) return; foreach (Racer r in Race) { if (r.End == 0) { r.End = Clock; r.Won = won; } r.Body.GetModPlayer<BotPlayer>().Stop(); }
            Bots = new Score { Won = won, Dead = Race.All(r => r.Dead), Ticks = Clock, Part = won ? 1f : setup.Part() }; Brain.Count($"{Race.Count} together, {Brain.Label}", won, Bots.Part); BotLog.Write($"team of {Race.Count}: {(won ? "won" : "lost")} after {Time(Clock)}: {string.Join(", ", Race.OrderByDescending(r => r.Damage).Select(r => $"{r.Name} {r.Arm} {r.Damage}, chased {r.Chased / 60} s{(r.Dead ? ", dead" : "")}"))}", true); Now = Phase.Between; rested = 0; Clear();
        }
        static void Lap()
        {
            setup.Each?.Invoke(); Clock++; bool over = Clock >= What.Limit * 60;
            foreach (Racer r in Race)
            {
                if (r.End > 0) continue; Player b = r.Body; r.Trail.Add(b.position); Spot s = Runner.Where(b); if (r.Got < Flag.Length && Math.Abs(s.X - Flag[r.Got].X) <= 2 && Math.Abs(s.Y - Flag[r.Got].Y) <= 2) { r.Got++; r.Last = Clock; }
                r.Won = r.Got >= Flag.Length; r.Dead = b.dead; if (r.Won || r.Dead || over || Clock - r.Last > 75 * 60 || b.GetModPlayer<BotPlayer>().Mode == BotMode.Off) { r.End = Clock; b.velocity = Vector2.Zero; }
            }
            flag = Watched.Got; if (Race.Any(r => r.End == 0)) return;
            Racer best = Standing.First(); Bots = new Score { Won = best.Won, Dead = best.Dead, Ticks = best.End, Part = best.Got / (float)Flag.Length }; Trail.Clear(); Trail.AddRange(best.Trail); flag = best.Got; watch = Race.IndexOf(best);
            foreach (Racer r in Race) { Moves.Count(Moves.Label, r.Got, r.Won); r.Body.GetModPlayer<BotPlayer>().Stop(); }
            BotLog.Write($"race of {Race.Count}: {string.Join(", ", Standing.Select(r => $"{r.Name} {r.Got} flags{(r.Won ? " in " + Time(r.End) : r.Dead ? ", dead" : ", stuck")}"))}", true); Now = Phase.Between; rested = 0; Clear();
        }
        /// <summary>For tests: the same place every time.</summary>
        public static int Seed; static int away, rested; static bool ground; static Setup setup; static Land land; static int life, taken, flag; static Random dice;

        // ---- what there is to do ----
        static void Give(int type, int n = 1) { while (n > 0) { var it = new Item(type); it.stack = Math.Min(n, it.maxStack); n -= it.stack; Buddy.Me.GetItem(Buddy.Me.whoAmI, it, GetItemSettings.NPCEntityToPlayerInventorySettings); } }
        static void Life(int most) { var p = Buddy.Me; p.statLifeMax = most; p.ConsumedLifeCrystals = Math.Clamp((most - 100) / 20, 0, 15); p.statLife = most; }
        static Vector2 Feet(int x, int floor) => new(x * 16, floor * 16 - 42);

        static Setup Down()
        {
            float from = Main.spawnTileY, to = Main.UnderworldLayer;
            return new Setup
            {
                Area = new Rectangle(Main.spawnTileX - 400, 60, 800, Main.maxTilesY - 110), At = Feet(Main.spawnTileX, Main.spawnTileY),
                Bag = () => { Practice.Become("shopped"); Give(ItemID.StoneBlock, 700); Give(ItemID.Torch, 40); }, Bot = Trips.Hell,
                Part = () => Math.Clamp((Buddy.Me.Bottom.Y / 16f - from) / (to - from), 0f, 1f), Won = () => Buddy.Me.Bottom.Y / 16f > to
            };
        }

        /// <summary>A place to stand in the open: ground for two, air above, nothing that burns.</summary>
        static bool Good(int x, int y)
        {
            if (!Grid.InBounds(x, y) || !Grid.Solid(x, y + 1) || !Grid.Solid(x + 1, y + 1) || Grid.Hurts(x, y + 1) || Grid.Hurts(x + 1, y + 1)) return false;
            for (int h = 0; h < 5; h++) for (int i = -2; i < 4; i++) { Tile t = Main.tile[x + i, y - h]; if (t.HasTile && Main.tileSolid[t.TileType] || t.LiquidAmount > 0) return false; } return true;
        }

        /// <summary>Five places one can get to through the air, one after the other, for somebody who can't dig.</summary>
        static Setup Travel()
        {
            int top = (int)Main.worldSurface + 30, low = Main.UnderworldLayer - 90; int maps = 0; var probe = new Player(); if (Moves.Gears[Moves.Gear].Pick is > 0 and int spade) probe.inventory[0] = new Item(spade); if (Moves.Gears[Moves.Gear].Hook is > 0 and int line) probe.miscEquips[4] = new Item(line); for (int k = 0; k < 200000 && maps < 400; k++)
            {
                int x = Main.spawnTileX + dice.Next(-1200, 1201), y = dice.Next(top, low); if (!Good(x, y)) continue; Point start = new(x, y), at = start; var goals = new List<Point>(); if (x < 300 || x > Main.maxTilesX - 300) continue;
                while (goals.Count < 5)
                {
                    var look = new Mover(at.X, at.Y - 2); probe.position = new Vector2(at.X * 16, at.Y * 16); look.Map(probe); maps++; Point to = default;
                    for (int t = 0; t < 1500 && to == default; t++) { int u = at.X + dice.Next(-90, 91), v = Math.Clamp(at.Y + dice.Next(-45, 46), top, low); if (look.Way(u, v - 2) is int d && d >= 35 && d <= (Moves.Gears[Moves.Gear].Pick > 0 ? 220 : 150) && Good(u, v)) to = new Point(u, v); } if (to == default) break; goals.Add(at = to);
                }
                if (goals.Count < 5) continue; var all = goals.Append(start).ToList(); int l = all.Min(g => g.X), r = all.Max(g => g.X), u0 = all.Min(g => g.Y), d0 = all.Max(g => g.Y); Flag = goals.ToArray(); flag = 0;
                return new Setup
                {
                    Area = new Rectangle(l - 60, u0 - 60, r - l + 120, d0 - u0 + 120), At = Feet(start.X, start.Y + 1),
                    Bag = () => { Life(200); var g = Moves.Gears[Moves.Gear]; for (int i = 0; i < g.Worn.Length; i++) Buddy.Me.armor[3 + i].SetDefaults(g.Worn[i]); if (g.Hook > 0) Buddy.Me.miscEquips[4].SetDefaults(g.Hook); if (Moves.Monsters) { Life(400); int[] suit = { ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves }; for (int i = 0; i < 3; i++) Buddy.Me.armor[i].SetDefaults(suit[i]); Give(ItemID.MoltenFury); Give(ItemID.HellfireArrow, 999); Give(ItemID.HealingPotion, 10); } if (g.Pick > 0) { Give(g.Pick); Give(ItemID.StoneBlock, 200); } Give(ItemID.Torch, 99); },
                    Bot = () => { var m = new Mover(goals[0].X, goals[0].Y - 2, dice.Next()); foreach (var g in goals.Skip(1)) m.Then(g.X, g.Y - 2); Buddy.Bot.Start(new ColumnGoal(goals[0].X, 100000)); Buddy.Bot.Gear = null; Buddy.Bot.Job = m; },
                    Each = () => { if (Moves.Monsters) return; foreach (NPC n in Main.npc) if (n.active && !n.friendly && !n.CountsAsACritter && !n.townNPC && !n.boss) n.active = false; }, Part = () => flag / 5f, Won = () => flag >= 5
                };
            }
            return null;
        }

        static Setup Flags()
        {
            Point at = default; int top = (int)Main.worldSurface + 40, low = Main.UnderworldLayer - 120;
            for (int k = 0; k < 300000 && at == default; k++) { int x = Main.spawnTileX + dice.Next(-500, 501), y = dice.Next(top, low); if (Good(x, y)) at = new Point(x, y); }
            if (at == default) return null; Point start = at; var goals = new List<Point>();
            for (int k = 0; k < 300000 && goals.Count < 5; k++)
            {
                int x = at.X + dice.Next(-80, 81), y = Math.Clamp(at.Y + dice.Next(-45, 46), top, low); if (Math.Abs(x - at.X) + Math.Abs(y - at.Y) < 45 || !Good(x, y)) continue; at = new Point(x, y); goals.Add(at);
            }
            if (goals.Count < 5) return null; int l = goals.Min(g => g.X), r = goals.Max(g => g.X), u = goals.Min(g => g.Y), d = goals.Max(g => g.Y); l = Math.Min(l, start.X); r = Math.Max(r, start.X); u = Math.Min(u, start.Y); d = Math.Max(d, start.Y);
            Flag = goals.ToArray();
            return new Setup
            {
                Area = new Rectangle(l - 120, u - 100, r - l + 240, d - u + 200), At = Feet(start.X, start.Y + 1),
                Bag = () => { Practice.Become("caves"); Give(ItemID.StoneBlock, 200); Give(ItemID.Rope, 100); }, Bot = () => Buddy.Bot.Start(goals.Select(g => (Goal)new SpotGoal(g.X, g.Y, 1)).ToArray()),
                Part = () => flag / 5f, Won = () => flag >= 5
            };
        }
        public static Point[] Flag { get; private set; } = Array.Empty<Point>(); public static Point? Next => On && Now != Phase.Done && flag < Flag.Length ? Flag[flag] : null;
        /// <summary>Where to go, for the arrow at the player: the flag, down, or sideways.</summary>
        public static Vector2? Goal { get { if (!On || setup == null || Now == Phase.Done) return null; if (Next is Point f) return new Vector2(f.X * 16 + 16, f.Y * 16); var c = Buddy.Me.Center; return What.Key == "hell" ? new Vector2(c.X, Main.UnderworldLayer * 16f) : What.Key == "cross" ? new Vector2(setup.At.X + toward * 4800f, c.Y) : null; } } public static int Got => flag;

        /// <summary>Which way and how far it still is, for the tests that go to a place and not to a flag.</summary>
        public static string Ahead { get { if (!On || setup == null) return ""; Player b = Buddy.Me; if (What.Key == "hell") return $"{Math.Max(0, Main.UnderworldLayer - b.Bottom.Y / 16f):0} blocks to go down"; if (What.Key == "cross") return $"{Math.Max(0f, 300f * (1f - setup.Part())):0} blocks to the {(toward > 0 ? "right" : "left")}"; return ""; } }
        static int toward;
        static Setup Cross()
        {
            for (int k = 0; k < 300000; k++)
            {
                int x = Main.spawnTileX + dice.Next(-900, 901), y = dice.Next(Main.UnderworldLayer + 20, Main.maxTilesY - 60), dir = dice.Next(2) * 2 - 1; if (x < 750 || x > Main.maxTilesX - 750 || !Good(x, y)) continue;
                bool lava = false; for (int i = -5; i < 7 && !lava; i++) for (int h = -3; h < 5; h++) lava |= Main.tile[x + i, y + h].LiquidAmount > 0; if (lava) continue; toward = dir;
                return new Setup
                {
                    Area = new Rectangle(x - 450, Main.UnderworldLayer - 120, 900, Main.maxTilesY - Main.UnderworldLayer + 110), At = Feet(x, y + 1),
                    Bag = () => { Practice.Become("bridge"); Give(ItemID.StoneBlock, 250); Give(ItemID.FlamingArrow, 200); }, Bot = () => Buddy.Bot.Start(Tune.Below > 0f ? new CaveGoal(x + dir * 308, y) : new ColumnGoal(x + dir * 303, 1)),
                    Part = () => Math.Clamp((Buddy.Me.Center.X / 16f - x) * dir / 300f, 0f, 1f), Won = () => (Buddy.Me.Center.X / 16f - x) * dir >= 300f
                };
            }
            return null;
        }

        /// <summary>A stretch of cave, closed off all round and filled up: the flag is 65 to 90 blocks away, longer than one breath if one dawdles.</summary>
        static Setup Water()
        {
            int top = (int)Main.worldSurface + 60, low = Main.UnderworldLayer - 140;
            for (int k = 0; k < 400000; k++)
            {
                int x = Main.spawnTileX + dice.Next(-600, 601), y = dice.Next(top, low), gx = x + dice.Next(65, 91) * (dice.Next(2) * 2 - 1), gy = y + dice.Next(-18, 19); if (!Good(x, y) || !Good(gx, gy)) continue;
                var pool = new Rectangle(Math.Min(x, gx) - 14, Math.Min(y, gy) - 26, Math.Abs(gx - x) + 30, Math.Abs(gy - y) + 46); int open = 0; bool bad = false;
                for (int i = pool.X; i < pool.Right && !bad; i++) for (int j = pool.Y; j < pool.Bottom; j++) { Tile t = Main.tile[i, j]; if (!t.HasTile || !Main.tileSolid[t.TileType]) open++; if (t.LiquidAmount > 0 && t.LiquidType != LiquidID.Water || t.HasTile && t.TileType is TileID.Containers or TileID.Containers2) { bad = true; break; } }
                if (bad || open < pool.Width * pool.Height * 0.3f) continue; Flag = new[] { new Point(gx, gy) };
                return new Setup
                {
                    Area = new Rectangle(pool.X - 60, pool.Y - 60, pool.Width + 120, pool.Height + 120), At = Feet(x, y + 1), Fill = () => Flood(pool),
                    Bag = () => { Practice.Become("caves"); Give(ItemID.StoneBlock, 100); }, Bot = () => Buddy.Bot.Start(new SpotGoal(gx, gy, 1)),
                    Part = () => Math.Clamp(1f - Math.Abs(Buddy.Me.Center.X / 16f - gx) / Math.Abs(gx - x), 0f, 1f), Won = () => flag >= 1
                };
            }
            return null;
        }
        static void Flood(Rectangle r)
        {
            for (int x = r.X - 2; x < r.Right + 2; x++) for (int y = r.Y - 2; y < r.Bottom + 2; y++)
            {
                Tile t = Main.tile[x, y]; bool rim = !r.Contains(x, y), solid = t.HasUnactuatedTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]; if (solid) continue;
                if (rim) { t.ClearTile(); t.LiquidAmount = 0; t.HasTile = true; t.TileType = TileID.Stone; } else { t.LiquidType = LiquidID.Water; t.LiquidAmount = 255; }
            }
            WorldGen.RangeFrame(r.X - 3, r.Y - 3, r.Right + 3, r.Bottom + 3);
        }

        static Setup Mech(bool twins, bool own = false)
        {
            int c = Math.Clamp(Main.spawnTileX, Half + 100, Main.maxTilesX - Half - 100), high = (int)Main.worldSurface; for (int x = c - Half; x < c + Half; x++) { int y = 60; while (y < high && !Grid.Solid(x, y)) y++; high = Math.Min(high, y); }
            int row = Math.Max(high - 30, (int)(Main.worldSurface * 0.45)), kind = twins ? NPCID.Spazmatism : NPCID.SkeletronPrime, all = 1;
            int last = 1; bool Foe(NPC q) => own ? Own.Is(q) : q.type == kind || twins && q.type == NPCID.Retinazer;
            int Left() { int n = own ? Own.Left() : 0; if (!own) foreach (NPC q in Main.ActiveNPCs) if (q.type == kind || twins && q.type == NPCID.Retinazer) n += q.life; if (n > 0) last = n; return last; }
            // Outrun by more than its sight it would give up and fly away: it comes back into reach instead.
            void Keep() { var me = Buddy.Me.Center; foreach (NPC q in Main.ActiveNPCs) if (Foe(q) && (q.realLife < 0 || q.realLife == q.whoAmI)) { if (Race.Count > 1 && Race.Where(r => r.End == 0).MinBy(r => Vector2.Distance(r.Body.Center, q.Center)) is { } close) me = close.Body.Center; Vector2 d = q.Center - me; if (d.Length() > 3200f) q.Center = me + Vector2.Normalize(d) * 1800f; } }
            void Come() { var p = Buddy.Me; if (own) { Own.Come(p); return; } foreach (int k in twins ? new[] { (int)NPCID.Retinazer, NPCID.Spazmatism } : new[] { (int)NPCID.SkeletronPrime }) NPC.NewNPC(p.GetSource_Misc("TerraBot"), (int)p.Center.X + (k == NPCID.Retinazer ? -900 : 900), (int)p.Center.Y - 500, k, 0, 0f, 0f, 0f, 0f, p.whoAmI); }
            return new Setup
            {
                Call = Come, There = () => { bool b = false; foreach (NPC q in Main.ActiveNPCs) b |= Foe(q); if (b) all = Math.Max(1, Left()); return b; },
                Area = new Rectangle(c - Half - 30, Math.Max(10, row - 110), 2 * Half + 60, 150), At = Feet(c, row),
                Bag = () =>
                {
                    if (own) { Own.Fill(Buddy.Me, (t, n) => Give(t, n), person); return; } if (Netted && !person && Brain.Found != null) { Life(400); Brain.Found.Fill(Buddy.Me); return; } if (Netted) { Taught(Buddy.Me); return; }
                    Life(400); var p = Buddy.Me; Arms arms = Weapons[person || Weapons[Weapon].Same ? Weapon : 0]; if (arms.Head == ItemID.AdamantiteHeadgear) { p.statManaMax = 200; p.statMana = 200; } int[] set = { arms.Head, ItemID.AdamantiteBreastplate, ItemID.AdamantiteLeggings, ItemID.LightningBoots, ItemID.CloudinaBottle, ItemID.CobaltShield }; for (int i = 0; i < set.Length; i++) p.armor[i].SetDefaults(set[i]); p.miscEquips[4].SetDefaults(ItemID.AmethystHook); if (Place is 2 or 4) p.miscEquips[2].SetDefaults(ItemID.Minecart);
                    foreach (var (t, n) in arms.Bag) Give(t, n); if (person) Give(twins ? ItemID.MechanicalEye : ItemID.MechanicalSkull); Give(ItemID.GreaterHealingPotion, 10); Give(ItemID.IronskinPotion, 2); Give(ItemID.SwiftnessPotion, 2);
                },
                Start = () =>
                {
                    Switch(); NPC.downedMechBoss2 = NPC.downedMechBoss3 = false; Main.dayTime = false; Main.time = 0; var p = Buddy.Me;
                    if (!person) { Come(); if (Netted && Team > 1) foreach (NPC q in Main.ActiveNPCs) if (Foe(q)) q.life = q.lifeMax *= Team; all = Math.Max(1, Left()); }
                },
                Bot = () => { Buddy.Bot.Start(new ColumnGoal(c, 100000)); Buddy.Bot.Job = Netted && Brain.Found != null ? new Bosses.Scout(Brain.Found, Brain.Pick, c, row, 100, 3, 9) : Netted ? new Bosses.NetFight(Brain.Pick, c, row, 100, 3, 9) : new Bosses.MechFight(twins, own) { Arena = c }; }, Part = () => { if (Clock < 240) all = Math.Max(all, Left()); return Math.Clamp(1f - Left() / (float)all, 0f, 1f); }, Won = () => own ? Own.Won : twins ? NPC.downedMechBoss2 : NPC.downedMechBoss3,
                Fill = () => Arena(c, row), Each = Keep
            };
        }
        /// <summary>The gear it knows from practice.</summary>
        static void Taught(Player p)
        {
            Life(400); bool hallow = Brain.Gear >= 2, wings = Brain.Gear % 2 == 0; int[] set = { hallow ? ItemID.HallowedHelmet : ItemID.AdamantiteMask, hallow ? ItemID.HallowedPlateMail : ItemID.AdamantiteBreastplate, hallow ? ItemID.HallowedGreaves : ItemID.AdamantiteLeggings, ItemID.HermesBoots, ItemID.CobaltShield, wings ? ItemID.AngelWings : 0 }; for (int i = 0; i < set.Length; i++) p.armor[i].SetDefaults(set[i]);
            var w = Brain.Arms[Brain.Mixed ? (p.whoAmI - Buddy.Slot + Brain.Arm) % Brain.Arms.Length : Brain.Arm]; Give(w.Item); Give(w.Ammo, 3996); Give(ItemID.GreaterHealingPotion, 10);
        }
        /// <summary>Floors so close that a plain jump reaches the next one (it goes six and a half blocks).</summary>
        public static int Floors = 7, Gap = 5; public const int Half = 300;
        /// <summary>Every one of them 600 blocks long, seven floors, closed off by nothing. What differs is what stands in it.</summary>
        public static readonly (string Name, string What)[] Arenas =
        {
            ("Platforms", "seven bare floors"),
            ("Healing", "heart statues on timers, campfires, heart lanterns, honey, Bast statues"),
            ("Railroad", "two minecart lines from end to end, cart included (right click the rail)"),
            ("Speedway", "asphalt on the ground floor: run twice as fast"),
            ("Everything", "healing, railroad and speedway in one"),
        };
        public static int Place { get; private set; } static readonly List<Point> timers = new();
        static int floorsWas, gapWas;
        static bool Set(int x, int y, int type, int style = 0) { WorldGen.PlaceObject(x, y, type, true, style); return Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type; }
        static void Arena(int c, int row)
        {
            // Room all round first: hills and trees that reach into it go, and come back afterwards.
            int top = row - (Floors - 1) * Gap, l = c - Half, r = c + Half; bool heal = Place is 1 or 4, rail = Place is 2 or 4, fast = Place is 3 or 4; timers.Clear();
            for (int x = l - 8; x <= r + 8; x++) for (int y = Math.Max(20, top - 45); y <= row + 4; y++) Main.tile[x, y].ClearEverything();
            for (int k = 0; k < Floors; k++) for (int x = l; x <= r; x++) { Tile t = Main.tile[x, row - k * Gap]; t.HasTile = true; t.TileType = k == 0 && fast ? TileID.Asphalt : k == 0 && (Mine || Netted) ? TileID.GrayBrick : TileID.Platforms; }
            if (heal) for (int x = l + 20; x <= r - 20; x += 50)
            {
                // A basin of honey set into the ground floor: walk through it and the buff lasts half a minute.
                for (int i = -4; i <= 4; i++) { Tile u = Main.tile[x + 25 + i, row + 1]; u.HasTile = true; u.TileType = TileID.HoneyBlock; if (Math.Abs(i) < 4) { Tile t = Main.tile[x + 25 + i, row]; t.ClearTile(); t.LiquidType = LiquidID.Honey; t.LiquidAmount = 255; } else { Tile t = Main.tile[x + 25 + i, row]; t.HasTile = true; t.TileType = TileID.HoneyBlock; } }
            }
            WorldGen.RangeFrame(l - 10, top - 47, r + 10, row + 6);
            if (heal) for (int x = l + 20; x <= r - 20; x += 50) foreach (int k in new[] { 0, 3 })
            {
                int y = row - k * Gap - 1; if (Set(x, y, TileID.Statues, 37) && Set(x + 3, y, TileID.Timers, 2)) { for (int i = -1; i <= 3; i++) { Tile w = Main.tile[x + i, y]; w.RedWire = true; } timers.Add(new Point(x + 3, y)); }
                Set(x + 10, y, TileID.Campfire); Set(x + 5, y - Gap + 2, TileID.HangingLanterns, 9); if (k == 3 && (x - l) % 200 == 20) Set(x + 14, y, TileID.CatBast);
            }
            if (rail) foreach (int k in new[] { 1, 4 })
            {
                int y = row - k * Gap - 1; for (int x = l + 1; x < r; x++) if (!Main.tile[x, y].HasTile) WorldGen.PlaceTile(x, y, TileID.MinecartTrack, true);
                foreach (int x in new[] { l, r }) for (int h = 0; h < 4; h++) { Tile t = Main.tile[x, y - h]; t.ClearTile(); t.HasTile = true; t.TileType = TileID.StoneSlab; WorldGen.SquareTileFrame(x, y - h); }
            }
        }
        /// <summary>The statues work from the first second on.</summary>
        static void Switch() { foreach (var t in timers) if (Main.tile[t.X, t.Y].TileType == TileID.Timers && Main.tile[t.X, t.Y].TileFrameY == 0) Wiring.HitSwitch(t.X, t.Y); }
        internal static string Stock(Rectangle r) { var n = new SortedDictionary<int, int>(); for (int x = r.X; x < r.Right; x++) for (int y = r.Y; y < r.Bottom; y++) if (Main.tile[x, y].HasTile) { int t = Main.tile[x, y].TileType; n[t] = n.GetValueOrDefault(t) + 1; } return string.Join(" ", n.Select(q => TileID.Search.GetName(q.Key) + ":" + q.Value)) + $" timers {timers.Count}" + (timers.Count == 0 ? "" : $" frame {Main.tile[timers[0].X, timers[0].Y].TileFrameX},{Main.tile[timers[0].X, timers[0].Y].TileFrameY} statue {Main.tile[timers[0].X - 3, timers[0].Y].TileFrameX},{Main.tile[timers[0].X - 3, timers[0].Y].TileFrameY} wires {string.Join("", Enumerable.Range(-5, 7).Select(i => Main.tile[timers[0].X + i, timers[0].Y].RedWire ? 1 : 0))}"); }
        internal static string Counted => setup == null ? "" : Stock(setup.Area);

        // ---- the course of it ----
        public static void Begin(int k, int weapon = 0, int place = 0, bool solo = false)
        {
            if (On || Main.netMode != NetmodeID.SinglePlayer) return; UI.Viewer.FreeCam = UI.Viewer.Follow = false; Buddy.Leave(); Main.LocalPlayer.GetModPlayer<BotPlayer>().Stop();
            Flag = Array.Empty<Point>(); What = Tests[k]; Weapon = weapon; Place = place; Solo = solo; dice = Seed > 0 ? new Random(Seed) : new Random(); setup = What.Make(); if (setup == null) { Main.NewText("No good place for that in this world.", 255, 160, 80); return; }
            if (Netted) { floorsWas = Floors; gapWas = Gap; Floors = 3; Gap = 9; Place = 0; }
            BotLog.Open(); land = new Land(setup.Area); Own.Save(); setup.Fill?.Invoke();
            Trail.Clear(); Result = ""; Bots = Yours = default; Try = solo ? 1 : 0; ground = false; Ready(solo);
        }

        /// <summary>A new body with the bag of this test, at the start.</summary>
        static void Ready(bool you)
        {
            person = you; Own.Fresh(); Clear(); Calm = false; if (you) { land.Back(); setup.Fill?.Invoke(); }
            Tape.End("stopped or started over"); if (!ground) { ground = true; Tape.Ground(What.Key, setup.Area); }
            var b = new Player { name = you ? "You" : "TerraBot", difficulty = PlayerDifficultyID.SoftCore, statLifeMax = 100, statLife = 100, hairColor = you ? new Color(200, 120, 60) : new Color(60, 160, 90), shirtColor = you ? new Color(150, 60, 50) : new Color(40, 120, 80), pantsColor = new Color(55, 65, 130) };
            for (int i = 0; i < b.inventory.Length; i++) b.inventory[i] ??= new Item();
            Buddy.Host(b); Buddy.As(setup.Bag); b.selectedItem = 0; b.statLife = b.statLifeMax; Put(b); flag = 0; Clock = 0; taken = 0; Count = 180; Now = you ? Phase.YouCount : Phase.BotCount; UI.Viewer.Follow = !you;
            Race.Clear(); watch = 0; if (!you && Team > 1) for (int k = 0; k < Team; k++)
            {
                Color c = Tints[k % Tints.Length]; if (k > 0)
                {
                    var m = new Player { name = $"Bot {k + 1}", difficulty = PlayerDifficultyID.SoftCore, statLifeMax = 100, statLife = 100 }; for (int i = 0; i < m.inventory.Length; i++) m.inventory[i] ??= new Item();
                    Buddy.Mate(Buddy.Slot + k, m); Buddy.As(setup.Bag, Buddy.Slot + k); m.selectedItem = 0; m.statLife = m.statLifeMax; Put(m); if (Netted) m.position.X += (k % 2 == 0 ? 1 : -1) * (k + 1) / 2 * 40;
                }
                Player q = Main.player[Buddy.Slot + k]; q.shirtColor = q.underShirtColor = q.hairColor = c; Race.Add(new Racer { Slot = Buddy.Slot + k, Name = $"Bot {k + 1}", Tint = c, Arm = Netted ? q.inventory[Math.Max(0, Pack.BowSlot(q))].Name : "" });
            }
            if (you) { Buddy.Bot.Mode = BotMode.PlayerControl; }
        }
        static void Put(Player b) { b.RemoveAllGrapplingHooks(); b.position = setup.At; b.velocity = Vector2.Zero; b.fallStart = (int)(b.position.Y / 16f); b.immune = true; b.immuneTime = 60; }

        /// <summary>How often the person has begun; starting over is allowed, and is written down.</summary>
        public static int Try { get; private set; }
        public static void YourTurn() { if (Now is Phase.Between or Phase.Done || Hands) { Try++; Ready(true); } }

        /// <summary>Some bosses give up or go mad away from home: for the fight one's place counts as theirs.</summary>
        /// <summary>In the boss fights only what was called comes.</summary>
        public static bool Quiet => On && (setup?.There != null || Moving && !Moves.Monsters);
        public override void PreUpdateNPCs() { if (!On || !Mine || !Buddy.On) return; Own.AtHome(Buddy.Me); if (Now == Phase.BotPlays || Now == Phase.YouPlay && !Calm) Own.Stay(Buddy.Me); }
        public override void PostUpdatePlayers()
        {
            if (!On) return; if (Main.gameMenu || !Buddy.On) { Quit(); return; } Player b = Buddy.Me; if (Hands) UI.FastForward.Speed = 1;
            if (Now is Phase.BotCount or Phase.YouCount)
            {
                Put(b); foreach (Racer r in Race) { Vector2 at = r.Body.position; Put(r.Body); if (Netted) r.Body.position.X = at.X; } if (--Count > 0) return; life = b.statLife; Buddy.As(setup.Start);
                if (Now == Phase.BotCount) { Now = Phase.BotPlays; Buddy.As(setup.Bot); foreach (Racer r in Race.Skip(1)) Buddy.As(setup.Bot, r.Slot); } else { Now = Phase.YouPlay; Calm = setup.There != null; } return;
            }
            // The network goes again by itself, with whatever it has learnt since.
            if (Now == Phase.Between && Netted && Brain.Again && ++rested > 150) { rested = 0; land.Back(); setup.Fill?.Invoke(); Ready(false); return; }
            if (Now == Phase.Between && Moving && Brain.Again && ++rested > 150)
            {
                // Somewhere else each time.
                rested = 0; var before = (setup, Flag); setup = Travel(); land.Back(); if (setup == null) (setup, Flag) = before; else { land = new Land(setup.Area); ground = false; UI.Viewer.Look(setup.At); } Trail.Clear(); Ready(false); return;
            }
            if (Now is not (Phase.BotPlays or Phase.YouPlay)) return;
            if (Now == Phase.BotPlays && Race.Count > 1) { if (Netted) Fight(); else Lap(); return; }
            if (Calm)
            {
                // Night stays night, nothing else comes, and nothing can go wrong yet.
                Main.dayTime = false; Main.time = 0; if (setup.There()) { Calm = false; Clock = 0; taken = 0; life = b.statLife; return; }
                if (b.dead) { Ready(true); return; } foreach (NPC n in Main.npc) if (n.active && !n.friendly && !n.CountsAsACritter && !n.townNPC) n.active = false; return;
            }
            setup.Each?.Invoke(); if (Clock < 240) setup.Part(); if (!Tape.Runs && !Hands) Tape.Begin(Hands, Try, $"{What.Name}{(Armed(Array.IndexOf(Tests, What)) ? ", " + Weapons[Hands || Weapons[Weapon].Same ? Weapon : 0].Name + ", " + Arenas[Place].Name : Mine ? ": " + Own.Title + ", " + Arenas[Place].Name : "")}{(Solo ? ", practice" : "")} | start {setup.At.X:0},{setup.At.Y:0} | flags {string.Join(" ", Flag.Select(q => q.X + "," + q.Y))}"); Tape.Tick(Clock); Clock++; if (b.statLife < life) taken += life - b.statLife; life = b.statLife; if (Now == Phase.BotPlays) Trail.Add(b.position);
            if (flag < Flag.Length) { Spot s = Runner.Where(b); if (Math.Abs(s.X - Flag[flag].X) <= 2 && Math.Abs(s.Y - Flag[flag].Y) <= 2) flag++; }
            bool won = setup.Won(), gone = Now == Phase.BotPlays && Buddy.Bot.Mode == BotMode.Off; if (Mine) { away = Own.There() ? 0 : away + 1; gone |= away > 240; } if (What.Key == "cross" && Clock > 60 && !setup.Area.Contains(b.Center.ToTileCoordinates())) gone = true; if (!won && !b.dead && !gone && Clock < What.Limit * 60) return;
            var score = new Score { Won = won, Dead = b.dead, Ticks = Clock, Taken = taken, Part = won ? 1f : setup.Part() };
            Tape.End(Say(score));
            if (Now == Phase.BotPlays) { Bots = score; Buddy.Bot.Stop(); BotLog.Write($"duel {What.Key}: bot {Say(score)}", true); Now = Phase.Between; if (Netted) Brain.Count(Brain.Label, won, score.Part); if (Moving) Moves.Count(Moves.Label, flag, won); rested = 0; Clear(); }
            else
            {
                Yours = score; if (Solo) { Result = won ? "YOU WIN" : b.dead ? "YOU DIED" : "TIME IS UP"; Buddy.Bot.Stop(); Now = Phase.Done; UI.Viewer.Follow = true; Clear(); return; }
                int w = Better(Yours, Bots); Result = w > 0 ? "YOU WIN" : w < 0 ? "THE BOT WINS" : "A TIE"; BotLog.Write($"duel {What.Key}: you {Say(score)}, {Result}", true); Buddy.Bot.Stop(); Now = Phase.Done; UI.Viewer.Follow = true; Clear();
                try { File.AppendAllText(Book, $"{DateTime.Now:yyyy-MM-dd HH:mm}|{What.Key}|{(w > 0 ? "you" : w < 0 ? "bot" : "tie")}|bot: {Say(Bots)}|you: {Say(Yours)}, try {Try}|{Mod.Version}|{(What.Key is "twins" or "prime" ? Weapons[Weapon].Name + ", " + Arenas[Place].Name : Mine ? Own.Title : "")}\n"); } catch (IOException) { } wins = null;
                if (w > 0) Flagged(score);
            }
        }

        /// <summary>Both had the same in the bag. Only then a win says something about how it was played.</summary>
        static bool Fair => Mine ? Own.Even : !Armed(Array.IndexOf(Tests, What)) || Weapons[Weapon].Same || Weapon == 0;
        static string Review => Path.Combine(Main.SavePath, "TerraBot-review.txt");
        /// <summary>The person was better with the same gear: written down for Claude, with the names of both recordings.</summary>
        static void Flagged(Score you)
        {
            if (!Fair) { BotLog.Write("not flagged: the two had different gear", true); return; }
            try { File.AppendAllText(Review, $"OPEN|{DateTime.Now:yyyy-MM-dd HH:mm}|{What.Key}|{(Mine ? Own.Title : What.Name)}|you: {Say(you)}, try {Try}|bot: {Say(Bots)}|{ModContent.GetInstance<TerraBot>().Version}|{Tape.Stamp}\n"); Result += "   (flagged for review)"; BotLog.Write("flagged for review: you did better with the same gear", true); }
            catch (IOException) { }
        }

        static int Better(Score a, Score b)
        {
            if (a.Won != b.Won) return a.Won ? 1 : -1; if (a.Won) return b.Ticks.CompareTo(a.Ticks);
            if (Math.Abs(a.Part - b.Part) > 0.005f) return a.Part.CompareTo(b.Part); return b.Taken.CompareTo(a.Taken);
        }
        public static string Time(int ticks) => $"{ticks / 3600}:{ticks / 60 % 60:00}.{ticks % 60 / 6}";
        public static string Say(Score s) => s.Won ? "done in " + Time(s.Ticks) : $"{100 * s.Part:0}% of the way{(s.Dead ? ", died after " : ", ")}{Time(s.Ticks)}";

        /// <summary>Monsters, shots and things that came with it.</summary>
        static void Clear()
        {
            foreach (NPC n in Main.npc) if (n.active && !n.townNPC && !n.CountsAsACritter) n.active = false; foreach (Projectile q in Main.projectile) if (q.active) q.active = false;
            for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active && !(land?.Lay.Contains(Main.item[i]) ?? false)) Main.item[i].active = false;
        }

        public static void Quit()
        {
            if (!On) return; if (Netted && floorsWas > 0) { Floors = floorsWas; Gap = gapWas; floorsWas = 0; } Tape.End("gave up"); Now = Phase.Off; Clear(); UI.Viewer.Follow = false; Buddy.Leave(); land?.Back(); land?.Rest(); Own.Restore(); land = null; setup = null; Flag = Array.Empty<Point>(); Trail.Clear(); Race.Clear();
        }
        public override void PreSaveAndQuit() => Quit();
        public override void OnWorldUnload() => Quit();
        /// <summary>The world isn't saved in the middle of it.</summary>
        public override void Load() => On_WorldGen.saveAndPlay += o => { if (!On) o(); };

        // ---- who won so far ----
        static string Book => Path.Combine(Main.SavePath, "TerraBot-duels.txt"); static Dictionary<string, (int You, int Bot, bool Master)> wins;
        public static (int You, int Bot, bool Master) Wins(string key)
        {
            if (wins == null)
            {
                wins = new(); try { if (File.Exists(Book)) foreach (var g in File.ReadAllLines(Book).Select(l => l.Split('|')).Where(a => a.Length > 2).GroupBy(a => a[1])) { var r = g.Select(a => a[2]).ToArray(); wins[g.Key] = (r.Count(x => x == "you"), r.Count(x => x == "bot"), r.Length > 2 && r.TakeLast(3).All(x => x == "bot")); } } catch (IOException) { }
            }
            return wins.TryGetValue(key, out var v) ? v : default;
        }

        /// <summary>The world as it was: blocks, walls, water, chests, time, bosses beaten, what the bot had noted down.</summary>
        sealed class Land
        {
            readonly Rectangle a; readonly TileTypeData[] type; readonly WallTypeData[] wall; readonly LiquidData[] wet; readonly TileWallWireStateData[] state; readonly List<(int i, Chest c, Item[] items)> chests = new(); public readonly HashSet<Item> Lay = new();
            readonly bool day, m1, m2, m3, any; readonly double time; readonly Bosses.WallBridge bridge; readonly List<Point> way; readonly bool camped, standing; readonly Point site; readonly int rooms; readonly Point[] forges;
            public Land(Rectangle r)
            {
                a = Rectangle.Intersect(r, new Rectangle(5, 5, Main.maxTilesX - 10, Main.maxTilesY - 10)); int n = a.Width * a.Height; type = new TileTypeData[n]; wall = new WallTypeData[n]; wet = new LiquidData[n]; state = new TileWallWireStateData[n]; int k = 0;
                for (int x = a.X; x < a.Right; x++) for (int y = a.Y; y < a.Bottom; y++, k++) { Tile t = Main.tile[x, y]; type[k] = t.Get<TileTypeData>(); wall[k] = t.Get<WallTypeData>(); wet[k] = t.Get<LiquidData>(); state[k] = t.Get<TileWallWireStateData>(); }
                for (int i = 0; i < Main.chest.Length; i++) if (Main.chest[i] is { } c && a.Contains(c.x, c.y)) chests.Add((i, c, c.item.Select(q => q?.Clone() ?? new Item()).ToArray()));
                foreach (Item it in Main.item) if (it.active) Lay.Add(it);
                day = Main.dayTime; time = Main.time; m1 = NPC.downedMechBoss1; m2 = NPC.downedMechBoss2; m3 = NPC.downedMechBoss3; any = NPC.downedMechBossAny;
                bridge = WorldNotes.Bridge; way = WorldNotes.Way.ToList(); camped = WorldNotes.Camped; site = Village.Site; standing = Village.Standing; rooms = Village.Rooms; forges = Molten.Forges.ToArray();
            }
            public void Back()
            {
                int k = 0; for (int i = 0; i < Main.chest.Length; i++) if (Main.chest[i] is { } c && a.Contains(c.x, c.y)) Main.chest[i] = null;
                for (int x = a.X; x < a.Right; x++) for (int y = a.Y; y < a.Bottom; y++, k++) { Tile t = Main.tile[x, y]; t.Get<TileTypeData>() = type[k]; t.Get<WallTypeData>() = wall[k]; t.Get<LiquidData>() = wet[k]; t.Get<TileWallWireStateData>() = state[k]; }
                // The looks of the ground are worked out by the game where somebody has been. What was copied from elsewhere has none yet, so they are all to be done again, a piece at a time as one gets there.
                Main.sectionManager?.SetTilesLoaded(a.X, a.Y, a.Right - 1, a.Bottom - 1);
                foreach (var (i, c, items) in chests) { for (int q = 0; q < items.Length && q < c.item.Length; q++) c.item[q] = items[q].Clone(); Main.chest[i] = c; }
                WorldNotes.Bridge = bridge; WorldNotes.Way = way.ToList(); WorldNotes.Camped = camped; Village.Site = site; Village.Standing = standing; Village.Rooms = rooms; Molten.Forges.Clear(); foreach (var f in forges) Molten.Forges.Add(f);
                Main.dayTime = day; Main.time = time;
            }
            public void Rest() { NPC.downedMechBoss1 = m1; NPC.downedMechBoss2 = m2; NPC.downedMechBoss3 = m3; NPC.downedMechBossAny = any; Main.dayTime = day; Main.time = time; }
            public long Sum() { long s = 0; for (int x = a.X; x < a.Right; x++) for (int y = a.Y; y < a.Bottom; y++) { Tile t = Main.tile[x, y]; s = s * 31 + (t.HasTile ? t.TileType + 1 : 0) + t.WallType * 7 + t.LiquidAmount; } return s; }
        }
        internal static long Sum => land?.Sum() ?? 0;
    }
}
