using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Three small rooms in a row near spawn, for the Guide, the Merchant and the Demolitionist. Each is 10 by 6 with its frame,
    /// has a workbench for a table, a chair and a torch, and platforms in the roof for a way in.
    /// Built as one open hall first: floor, back walls, furniture, roof, and only then the walls in between.
    /// </summary>
    public class Village : IJob
    {
        public const int Step = 9, High = 4, Want = 5;
        /// <summary>Five where the ground allows: the Guide, the Merchant, and the Nurse and the Dryad, who both move in ahead of the Demolitionist.</summary>
        int failed; public int Limit = Want;
        /// <summary>Put right what is wrong with the houses there are, instead of building others.</summary>
        public bool Repair;
        /// <summary>Been here before, and ran out of torches.</summary>
        public bool Second;
        int nearest = int.MaxValue;
        Point oldSite; int oldRooms; bool oldStanding;
        /// <summary>One room right here, on the bridge through hell. Flip has the chair to the left.</summary>
        public Point? Here; public bool Flip;
        public static int Rooms = Want; static int Wide => Rooms * Step + 1;
        /// <summary>Part of the finished houses, or the ground they stand on. Not to be dug up.</summary>
        /// <summary>Shut in by its own shelter blocks in one of the rooms: digging is allowed for a little while.</summary>
        public static void LetOut() { if (Main.GameUpdateCount > letOut) BotLog.Write("locked in at home, digging out", true); letOut = Main.GameUpdateCount + 60 * 12; }
        static uint letOut;
        public static bool Home(int x, int y) => Standing && Main.GameUpdateCount >= letOut && x >= Site.X && x < Site.X + Wide && y >= Site.Y - High - 1 && y <= Site.Y + 1;
        /// <summary>A townsperson is standing there, and nothing can be built on top of them. They hardly move at night.</summary>
        public static bool SomeoneAt(int x, int y)
        {
            if (!Home(x, y)) return false;
            var cell = new Rectangle(x * 16, y * 16, 16, 16);
            foreach (NPC n in Main.npc) if (n.active && n.townNPC && n.Hitbox.Intersects(cell)) return true;
            return false;
        }
        public static string Town() { var l = new List<string>(); foreach (NPC n in Main.ActiveNPCs) if (n.townNPC) l.Add(n.TypeName + (n.homeless ? " (homeless)" : "")); return string.Join(", ", l); }
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public bool Done { get; private set; }
        public string Doing { get; private set; } = "looking for a place to build";
        /// <summary>Left end, and the row of the floor itself.</summary>
        public static Point Site; public static bool Standing;

        enum Do { Stock, Dig, Block, Wall, Platform, Bench, Chair, Torch }
        readonly record struct Op(Do What, int X, int Y);
        List<Op> plan; int ticks, opTicks, at, passes, restocks, crafted, wood; Op last;
        readonly Dictionary<Op, int> tries = new();

        static bool Air(int x, int y) => !Main.tile[x, y].HasTile || Main.tileCut[Main.tile[x, y].TileType];
        static bool Has(int x, int y, int type) => Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type;

        /// <summary>Things still to be put up, of one kind.</summary>
        int Left(Do w) { int n = 0; foreach (Op o in plan) if (o.What == w && !Met(o)) n++; return n; }
        static int Held(Player p, Do w) { int s = Slot(p, w); if (s < 0) return 0; int t = p.inventory[s].createTile, u = p.inventory[s].createWall; return Pack.Count(p, i => u > 0 ? i.createWall == u : i.createTile == t); }
        public string Now => plan == null || at >= plan.Count ? "nothing" : $"{plan[at].What} {plan[at].X - Site.X},{Site.Y - plan[at].Y} for {opTicks}, pass {passes}, restocks {restocks}";
        static readonly Do[] Made = { Do.Bench, Do.Wall, Do.Platform, Do.Chair, Do.Torch };
        bool stocked;

        /// <summary>The hall has been cleared from end to end. From then on the inner walls may stand.</summary>
        bool open; int away, gaveUp, stuckX, stuck, proper;
        bool Met(Op o) => o.What switch
        {
            Do.Stock => stocked,
            Do.Dig => Air(o.X, o.Y) || Frame(o.X, o.Y) && (Grid.Solid(o.X, o.Y) || Grid.Platform(o.X, o.Y)) || Has(o.X, o.Y, TileID.WorkBenches) || Has(o.X, o.Y, TileID.Chairs) || Has(o.X, o.Y, TileID.Torches),
            // Nothing stands on a slope.
            // A pile of rubble down in the foundations is no reason to stand there for a quarter of a minute.
            Do.Block => o.Y > Site.Y && Main.tile[o.X, o.Y].HasTile || Grid.Solid(o.X, o.Y) && !Grid.Platform(o.X, o.Y) && (o.Y != Site.Y || Main.tile[o.X, o.Y].Slope == 0 && !Main.tile[o.X, o.Y].IsHalfBlock),
            Do.Wall => Main.wallHouse[Main.tile[o.X, o.Y].WallType],   // the dirt a hill is lined with doesn't count
            Do.Platform => Has(o.X, o.Y, TileID.Platforms),
            Do.Bench => Has(o.X, o.Y, TileID.WorkBenches),
            Do.Chair => Has(o.X, o.Y, TileID.Chairs),
            _ => Has(o.X, o.Y, TileID.Torches)
        };

        static bool Placeable(Op o)
        {
            if (Main.tile[o.X, o.Y].WallType != 0) return WorldGen.NearFriendlyWall(o.X, o.Y);
            bool By(int x, int y) => Main.tile[x, y].HasTile || Main.tile[x, y].WallType > 0;
            return By(o.X - 1, o.Y) || By(o.X + 1, o.Y) || By(o.X, o.Y - 1) || By(o.X, o.Y + 1);
        }

        /// <summary>Part of the outer or inner walls or the roof: whatever solid is there may stay.</summary>
        bool Frame(int x, int y) => y == Site.Y - High - 1 || x == Site.X || x == Site.X + Wide - 1 || open && (x - Site.X) % Step == 0;

        /// <summary>The levellest dry stretch close to spawn, without trees in the way.</summary>
        static bool Choose(Player p, out Point site)
        {
            site = default; float best = float.MaxValue;
            // The walk there counts as well: a flat spot 1100 blocks away once cost four minutes and all the dirt it had brought.
            int me = (int)(p.Center.X / 16f), home = Main.spawnTileX; if (Tune.Nearby <= 0f) me = home;
            for (int x = Math.Max(50, Math.Min(home, me) - 380); x < Math.Min(Main.maxTilesX - 50, Math.Max(home, me) + 380) - Wide; x += 1)
            {
                var tops = new int[Wide]; bool ok = true; int trees = 0, sand = 0, hollow = 0;
                for (int k = 0; k < Wide && ok; k++)
                {
                    tops[k] = Grid.SurfaceY(x + k);
                    ok = Grid.InBounds(x + k, tops[k]) && !Grid.Wet(x + k, tops[k] - 1);
                    if (ok && Main.tile[x + k, tops[k] - 1].HasTile && Main.tile[x + k, tops[k] - 1].TileType is TileID.Trees or TileID.Cactus) trees++;
                    // Real ground, not somebody's bridge or runway in the sky.
                    if (ok) for (int d = 1; d <= 4; d++) if (!Grid.Solid(x + k, tops[k] + d)) { hollow++; break; }
                    if (ok && Main.tile[x + k, tops[k]].TileType is TileID.Sand or TileID.Ebonsand or TileID.Crimsand) sand++;
                }
                if (!ok || hollow > Wide / 5) continue;
                var sorted = (int[])tops.Clone(); Array.Sort(sorted); int f = sorted[Wide / 2], work = 0, worst = 0;
                int pit = 0; foreach (int t in tops) { pit = Math.Max(pit, t - f); if (t > f) work += 3 * (t - f); work += Math.Abs(t - f); worst = Math.Max(worst, Math.Abs(t - f)); }
                if (worst > 12 || pit > 3 || Math.Abs(f - Main.spawnTileY) > (Math.Abs(x - home) < 380 ? 45 : 70)) continue;   // and not on a floating island
                for (int k = 0; k < Wide && ok; k++) for (int h = 1; h <= High + 1 && ok; h++) { Tile t = Main.tile[x + k, f - h]; ok = !(t.HasTile && !Main.tileAxe[t.TileType] && (Main.tileContainer[t.TileType] || t.TileType == TileID.Sunflower)) && t.LiquidAmount == 0; }
                if (!ok) continue;
                int lined = 0; for (int k = 1; k < Wide - 1; k++) for (int h = 1; h <= High; h++) { int w = Main.tile[x + k, f - h].WallType; if (w > 0 && !Main.wallHouse[w]) lined++; }
                float score = sand * 2.5f + lined * 0.5f + work * 1.5f + trees * 25f + Math.Abs(x + Wide / 2 - home) * 0.12f + (Tune.Nearby > 0f ? Math.Abs(x + Wide / 2 - me) * 0.12f : 0f);
                if (score < best && !Evil(x, f)) { best = score; site = new Point(x, f); }
            }
            return best < 60f + 65f * Rooms + (Tune.Nearby > 0f ? Math.Abs(home - me) * 0.12f : 0f);
        }

        /// <summary>The way the record runs do it: roof and inner walls out of platforms. Not on the bridge, where grenades fly.</summary>
        bool Light => Tune.Planks > 0f && Here == null;
        bool leftward;
        /// <summary>For the practice starts only: the room as the bot would have built it, there at once.</summary>
        internal static void Gift(Point site, bool flip)
        {
            var (s, r, st) = (Site, Rooms, Standing); (Site, Rooms, Standing) = (site, 1, false);
            try
            {
                var v = new Village { Here = site, Flip = flip }; v.Draw();
                for (int round = 0; round < 2; round++) foreach (Op o in v.plan)
                {
                    if (v.Met(o)) continue; var t = Main.tile[o.X, o.Y];
                    switch (o.What)
                    {
                        case Do.Dig: t.ClearTile(); t.LiquidAmount = 0; break;
                        case Do.Block: t.ClearTile(); t.LiquidAmount = 0; t.HasTile = true; t.TileType = TileID.Stone; break;
                        case Do.Wall: t.WallType = WallID.Wood; break;
                        case Do.Platform: t.ClearTile(); WorldGen.PlaceTile(o.X, o.Y, TileID.Platforms, true, true); break;
                        case Do.Bench: WorldGen.PlaceTile(o.X, o.Y, TileID.WorkBenches, true); break;
                        case Do.Chair: WorldGen.PlaceTile(o.X, o.Y, TileID.Chairs, true); break;
                        case Do.Torch: WorldGen.PlaceTile(o.X, o.Y, TileID.Torches, true); break;
                    }
                }
                WorldGen.RangeFrame(site.X - 1, site.Y - High - 2, site.X + Step + 1, site.Y + 1); int left = 0; foreach (Op o in v.plan) if (o.What != Do.Stock && !v.Met(o)) left++; BotLog.Write($"practice: a room for the Guide at {site}, {left} pieces missing", true);
            }
            finally { (Site, Rooms, Standing) = (s, r, st); }
        }
        void Draw()
        {
            int x0 = Site.X, f = Site.Y; plan = new List<Op>();
            // The floor and the deck next to it were blown up: a block needs something to hold on to, so from the nearest deck that stands, on whichever side.
            leftward = false;
            if (Here != null && Tune.Anew > 0f && !Grid.Solid(x0, f))
            {
                int l = 0, q = 0; for (int k = 1; k <= 20; k++) { if (l == 0 && Grid.Solid(x0 - k, f)) l = k; if (q == 0 && Grid.Solid(x0 + Wide - 1 + k, f)) q = k; }
                leftward = q > 0 && (l == 0 || q < l);
                if (leftward) for (int k = q - 1; k >= 1; k--) plan.Add(new(Do.Block, x0 + Wide - 1 + k, f)); else for (int k = l - 1; k >= 1; k--) plan.Add(new(Do.Block, x0 - k, f));
                BotLog.Write($"the floor is gone, from the deck {(leftward ? "right" : "left")} of it, {(leftward ? q : l) - 1} blocks to there");
            }
            for (int i = 0; i < Wide; i++) { int x = leftward ? x0 + Wide - 1 - i : x0 + i; for (int h = High + 1; h >= 1; h--) plan.Add(new(Do.Dig, x, f - h)); for (int y = Math.Min(f + 3, Math.Max(f, Grid.SurfaceY(x) - 1)); y >= f; y--) plan.Add(new(Do.Block, x, y)); }
            int b0 = Here != null ? Flip ? 1 : 7 : 2, c0 = Here != null ? Flip ? 4 : 5 : 6, t0 = Here != null ? Flip ? 7 : 2 : 7;   // his spot is between table and chair, close to the wall it is dug out from
            plan.Add(new(Do.Bench, x0 + b0, f - 1)); plan.Add(new(Do.Stock, x0 + b0, f - 1));
            for (int x = x0 + 1; x < x0 + Wide - 1; x++) for (int h = 1; h <= High; h++) plan.Add(new(Do.Wall, x, f - h));
            for (int r = Rooms - 1; r >= 0; r--)
            {
                int l = x0 + r * Step;
                if (r > 0) plan.Add(new(Do.Bench, l + 2, f - 1));
                plan.Add(new(Do.Chair, l + c0, f - 1)); plan.Add(new(Do.Torch, l + t0, f - 3));
            }
            for (int h = 1; h <= High + 1; h++) plan.Add(new(Do.Block, x0, f - h));
            for (int x = x0 + 1; x < x0 + Wide - 1; x++) { int k = (x - x0) % Step; plan.Add(new(k is 4 or 5 || Light ? Do.Platform : Do.Block, x, f - High - 1)); }
            for (int r = 1; r <= Rooms; r++) for (int h = High; h >= 1; h--) plan.Add(new(Light && r < Rooms ? Do.Platform : Do.Block, x0 + r * Step, f - h));
            plan.Add(new(Do.Block, x0 + Rooms * Step, f - High - 1));
        }

        /// <summary>The same question a player asks with the housing button.</summary>
        static bool Livable(int room)
        {
            int x = Site.X + room * Step + 4, y = Site.Y - 2;
            // A hole in the wall between two of them makes one big room, and only one moves into that.
            return WorldGen.StartRoomCheck(x, y) && WorldGen.RoomNeeds(NPCID.Guide) && WorldGen.roomX2 - WorldGen.roomX1 < Step + 4;
        }
        /// <summary>Townspeople with a room of their own.</summary>
        public static int Settled() { int n = 0; foreach (NPC q in Main.ActiveNPCs) if (q.townNPC && !q.homeless && q.type != NPCID.OldMan && q.type != NPCID.TravellingMerchant) n++; return n; }
        /// <summary>How much each room is liked, the way the game scores it. Nobody moves into one with 0 or less.</summary>
        public static string Scores()
        {
            var l = new List<string>(); if (Site == default) return "none";
            for (int r = 0; r < Rooms; r++) if (!Livable(r)) l.Add("not livable"); else { WorldGen.ScoreRoom(-1, NPCID.Demolitionist); l.Add($"{WorldGen.hiScore}"); }
            return string.Join("/", l);
        }
        /// <summary>Is there a room somebody new would take?</summary>
        public static bool Vacancy() { if (Site != default) for (int r = 0; r < Rooms; r++) if (Livable(r)) { WorldGen.ScoreRoom(-1, NPCID.Demolitionist); if (WorldGen.hiScore > 0) return true; } return false; }
        /// <summary>Corruption or crimson this close, and nobody ever moves in.</summary>
        static bool Evil(int x, int f)
        {
            int n = 0;
            for (int i = x - 46; i < x + Wide + 46; i++) for (int j = f - 50; j < f + 46; j++)
            {
                if (!Grid.InBounds(i, j) || !Main.tile[i, j].HasTile) continue;
                int t = Main.tile[i, j].TileType;
                if ((TileID.Sets.Corrupt[t] || TileID.Sets.Crimson[t]) && ++n > 40) return true;
            }
            return false;
        }
        public static int Count() { int n = 0; if (Site != default) for (int r = 0; r < Rooms; r++) if (Livable(r)) n++; return n; }

        static int Slot(Player p, Do w) => w switch
        {
            // Out of dirt with wood to spare: a plank floor is a floor.
            Do.Block => Pack.FillerSlot(p) is int b && b >= 0 ? b : Gear.Wood(p) > 60 ? Pack.Slot(p, Gear.IsWood) : -1,
            Do.Wall => Pack.Slot(p, i => i.createWall > 0),
            Do.Platform => Pack.Slot(p, i => i.createTile == TileID.Platforms),
            Do.Bench => Pack.Slot(p, i => i.createTile == TileID.WorkBenches),
            Do.Chair => Pack.Slot(p, i => i.createTile == TileID.Chairs),
            Do.Torch => Pack.Slot(p, i => i.createTile == TileID.Torches),
            _ => Pack.BestPick(p)
        };

        static bool Stone(Player p) => Tune.Stony > 0f && Gear.Wood(p) < 45;
        /// <summary>Make whatever the next bit of work takes. False when there is nothing to make it from.</summary>
        static bool Supply(Player p, Do w)
        {
            p.AdjTiles();
            return w switch
            {
                Do.Wall when Stone(p) && Gear.Make(p, r => r.createItem.type == ItemID.StoneWall, true) => true,
                Do.Platform when Stone(p) && Gear.Make(p, r => r.createItem.type == ItemID.StonePlatform, true) => true,
                Do.Wall => Gear.Make(p, r => r.createItem.createWall > 0 && r.requiredItem.Count == 1 && r.requiredItem[0].type is ItemID.Wood or ItemID.BorealWood or ItemID.RichMahogany or ItemID.Ebonwood or ItemID.Shadewood or ItemID.PalmWood && r.requiredItem[0].stack == 1, true),
                Do.Platform => Gear.Make(p, r => r.createItem.createTile == TileID.Platforms && Gear.IsWood(r.requiredItem[0]), true),
                Do.Bench => Gear.Make(p, r => r.createItem.createTile == TileID.WorkBenches && Gear.IsWood(r.requiredItem[0]), true),
                Do.Chair => Gear.Make(p, r => r.createItem.createTile == TileID.Chairs && Gear.IsWood(r.requiredItem[0]), true),
                Do.Torch => Gear.Make(p, r => r.createItem.type == ItemID.Torch, true),
                _ => false
            };
        }

        /// <summary>Not enough of something: fetch dirt and try once more, before anything else.</summary>
        void Retry(Player p, int dirt)
        {
            if (Here != null || Repair || Second) return;
            var bot = p.GetModPlayer<BotPlayer>(); var rest = bot.Later.ToArray(); bot.Later.Clear();
            bot.Later.Enqueue(new DirtRun(dirt)); bot.Later.Enqueue(new Village { Second = true }); foreach (var j in rest) bot.Later.Enqueue(j);
        }

        Inputs End(string why, bool ok)
        {
            Finished = true; int now = Count();
            if (now == 0 && oldStanding && oldSite != default) { BotLog.Write($"village: {why}, nothing came of the new houses, back to the old ones", true); Site = oldSite; Rooms = oldRooms; Done = Standing = true; return default; }
            Done = Standing = ok; BotLog.Write($"village: {why}, {Count()} of {Rooms} rooms livable, scores {Scores()}, {ticks / 60}s", true); return default; }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs();
            ticks++;
            Legs.Stats = stats; Legs.Synchronous = sync;
            Spot here = Runner.Where(p);
            if (plan == null && Repair && Site != default) { oldSite = Site; oldRooms = Rooms; oldStanding = Standing; Standing = false; BotLog.Write($"putting the houses at {Site} right, {Count()} of {Rooms} are livable", true); Draw(); open = true; }
            else if (plan == null && Here is Point spot) { Rooms = 1; Site = spot; Standing = false; Draw(); }
            else if (plan == null)
            {
                oldSite = Site; oldRooms = Rooms; oldStanding = Standing && Count() > 0;
                bool found = false; for (Rooms = Limit; Rooms >= Math.Min(3, Limit) && !found; Rooms--) { found = Choose(p, out Site); if (found) break; }
                if (!found) return End("no level ground near spawn", false);
                BotLog.Write($"building {Rooms} rooms at {Site}", true);
                Draw();
            }
            if (ticks > 60 * 60 * 10) { BotLog.Map("village out of time", Site.X + Wide / 2, Site.Y - 3, Wide / 2 + 3, 8); return End("out of time", Count() >= 2); }

            while (at < plan.Count && (Met(plan[at]) || tries.GetValueOrDefault(plan[at]) >= 2)) at++;
            if (at >= plan.Count)
            {
                if (Count() == Rooms) return End("finished", true);
                if (++passes < 4) { at = 0; tries.Clear(); return io; }
                BotLog.Write("village missing: " + string.Join(", ", plan.FindAll(q => !Met(q)).ConvertAll(q => $"{q.What} {q.X - Site.X},{Site.Y - q.Y} ({(Main.tile[q.X, q.Y].HasTile ? TileID.Search.GetName(Main.tile[q.X, q.Y].TileType) : "empty")})")), true);
                BotLog.Map("village not livable, " + WorldGen.roomCheckFailureReason, Site.X + Wide / 2, Site.Y - 3, Wide / 2 + 3, 8);
                return End("built, but not all of it is livable", Count() > 0);
            }
            Op o = plan[at];
            // The game only swaps a natural wall for ours next to a gap or one of ours, so work inwards from wherever that is.
            if (o.What == Do.Wall && !Placeable(o))
            {
                int other = plan.FindIndex(at, q => q.What == Do.Wall && !Met(q) && tries.GetValueOrDefault(q) < 2 && Placeable(q));
                if (other < 0) { tries[o] = 2; return io; }
                (plan[at], plan[other]) = (plan[other], plan[at]); o = plan[at];
            }
            if (Runner.Clock != null) { string key = "V " + o.What + (o.What is Do.Block or Do.Dig ? o.Y > Site.Y ? " under" : o.Y == Site.Y ? " floor" : o.Y == Site.Y - High - 1 ? " roof" : " side" : ""); var v = Runner.Clock.GetValueOrDefault(key); Runner.Clock[key] = (v.n + (o != last ? 1 : 0), v.t + 1); }
            if (o != last && Runner.Clock != null && opTicks > 70) BotLog.Write($"SLOWOP {last.What} {last.X - Site.X},{last.Y - Site.Y} took {opTicks}, now at {here.X - Site.X},{here.Y - Site.Y} doing {Doing}");
            if (o != last) { last = o; opTicks = away = 0; nearest = int.MaxValue; }
            if (++opTicks > 60 * 14) { if (passes == 0 && gaveUp++ < 25) BotLog.Write($"village: gave up on {o.What} {o.X - Site.X},{Site.Y - o.Y} ({(Main.tile[o.X, o.Y].HasTile ? TileID.Search.GetName(Main.tile[o.X, o.Y].TileType) : "empty")}) from {here.X - Site.X},{Site.Y - here.Y} holding {p.HeldItem.Name}, reach {p.IsInTileInteractionRange(o.X, o.Y, Terraria.DataStructures.TileReachCheckSettings.Simple)}"); tries[o] = tries.GetValueOrDefault(o) + 1; opTicks = 0; at++;
                if (passes == 0 && ++failed >= 8) { BotLog.Map("village going nowhere", here.X, here.Y, 24, 10); return End("this place doesn't work", Count() > 0); }
                return io; }

            // Stand on the floor a step or two to the side of it. Above ground the hall is open, so walking is all it takes.
            bool digFree = o.What == Do.Dig && (passes == 0 || o.X <= Site.X || o.X >= Site.X + Wide - 1);
            // Bricked in on top of its own wall: take the block underfoot out again.
            if (opTicks > 60 * 5 && p.velocity.Y == 0f && here.Y < Site.Y - 1 && here.X >= Site.X && here.X + 1 < Site.X + Wide)
                for (int k = 0; k < 2; k++)
                    if (Main.tile[here.X + k, here.Y + 1].HasTile && Main.tileSolid[Main.tile[here.X + k, here.Y + 1].TileType] && !Main.tileSolidTop[Main.tile[here.X + k, here.Y + 1].TileType])
                    { Doing = "getting unstuck from the wall"; if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2((here.X + k) * 16 + 8, here.Y * 16 + 24); io.Use = true; } return io; }
            int row = Site.Y - 1, side = o.What == Do.Block && o.Y < Site.Y && (o.X - Site.X) % Step == 0 && o.Y > Site.Y - High - 1 ? (o.X == Site.X ? 1 : o.X == Site.X + Wide - 1 ? -1 : 1) : here.X <= o.X ? -1 : 1;
            int stand = side < 0 ? o.X - 3 : o.X + 2;
            if (stand <= Site.X && !digFree && !(o.What == Do.Block && o.Y == Site.Y)) stand = o.X + 2;
            if (stand < Site.X - 3) stand = o.X + 2;
            if (passes == 0 && (o.What == Do.Dig || o.What == Do.Block && o.Y >= Site.Y)) stand = leftward ? o.X + 2 : o.X - 3;   // from the side that is already level
            if (stand + 1 >= Site.X + Wide - 1 && side > 0 && o.X < Site.X + Wide - 1 && !digFree && !(o.What == Do.Block && o.Y == Site.Y)) stand = o.X - 3;
            bool near = Math.Abs(here.X - stand) <= 1 && Math.Abs(here.Y - row) <= 3
                // The floor grows from the left: anything ahead that can be reached goes down on the walk.
                || passes == 0 && o.What == Do.Block && o.Y >= Site.Y && (leftward ? here.X > o.X + 1 && here.X <= Site.X + Wide + 24 : here.X < o.X - 1 && here.X >= Site.X - (Here != null && Tune.Anew > 0f ? 24 : 5)) && Math.Abs(here.Y - row) <= 1 && p.velocity.Y == 0f && p.IsInTileInteractionRange(o.X, o.Y, Terraria.DataStructures.TileReachCheckSettings.Simple)
                || ticks < proper && p.velocity.Y == 0f && (o.X < here.X || o.X > here.X + 1) && p.IsInTileInteractionRange(o.X, o.Y, Terraria.DataStructures.TileReachCheckSettings.Simple);   // can't get closer, but close enough
            if (!near && !(o.X >= here.X - 3 && o.X <= here.X + 4 && (o.X < here.X || o.X > here.X + 1 || o.Y < here.Y - 2) && Math.Abs(here.Y - row) <= 1 && here.X > Site.X && here.X + 1 < Site.X + Wide - 1 && (o.What != Do.Block || o.Y == Site.Y - High - 1 || side * (here.X - o.X) >= 0)))
            {
                Doing = $"building houses ({100 * at / plan.Count}%)";
                if (here.X != stuckX) { stuckX = here.X; stuck = 0; } else if (++stuck > 60 * 3) { stuck = 0; proper = ticks + 60 * 8; }
                bool level = Math.Abs(here.Y - row) <= 3 && here.X >= Site.X - 5 && here.X <= Site.X + Wide + 3 && ticks > proper && !(Here != null && Tune.Anew > 0f && here.Y > row + 1);   // down in the crater: up to the deck with the planner
                if (!level) { int far = Math.Abs(here.X - stand); if (far > 60 && far < nearest - 8) { nearest = far; away = 0; } if (++away < 60 * 40) opTicks = 0; if (Legs.Want is not SpotGoal g || g.Target.X != stand) Legs.Begin(new SpotGoal(stand, row, 1));
                    // There, as far as the planner is concerned: the last step goes on foot, or it would arrive forever.
                    if (Legs.Finished) { if (Math.Abs(here.X - stand) > 3 || Math.Abs(here.Y - row) > 3) Legs.Forget(); proper = Math.Min(proper, ticks); io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(stand), stats.Slow); if (Math.Abs(p.velocity.X) < 0.1f) io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return io; }
                    return Legs.Tick(p); }
                io.Dir = Math.Sign(stand - here.X);
                if (Math.Abs(p.velocity.X) < 0.1f) io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0;
                return io;
            }
            Legs.Forget();
            if (here.Y > row && o.What is not Do.Dig && !(o.What == Do.Block && o.Y >= Site.Y))
            {
                Doing = "climbing back onto the floor"; io.Dir = opTicks / 90 % 2 == 0 ? -1 : 1; io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return io;
            }
            Doing = $"building houses ({100 * at / plan.Count}%), {o.What.ToString().ToLowerInvariant()}";
            io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(near ? stand : here.X), stats.Slow);
            if (o.What == Do.Stock)
            {
                // Everything that needs a bench gets made here, in one go.
                if (opTicks % 2 != 0) return io;
                foreach (Do w in Made) if (Held(p, w) < Left(w)) { if (Supply(p, w)) return io; if (opTicks > 120 && !p.adjTile[TileID.WorkBenches] && restocks < 4) { restocks++; tries.Clear(); at = 0; return io; } if (opTicks > 200) { BotLog.Map($"bench near {p.adjTile[TileID.WorkBenches]}, wall {Held(p, Do.Wall)}/{Left(Do.Wall)}", here.X, here.Y, 18, 6); BotLog.Write($"village: can't make enough {w}, {Gear.Wood(p)} wood left", true);
                    // No gel yet for the torches. Slimes turn up by themselves while it digs, so dig a while and come back to it.
                    if (w == Do.Torch) Retry(p, 260);
                    return End("ran out of material", false); } return io; }
                stocked = open = true; return io;
            }
            int slot = Slot(p, o.What);
            if (slot < 0)
            {
                if (o.What != Do.Block && restocks < 4) { restocks++; stocked = false; at = 0; return io; }
                if (opTicks % 6 == 0 && !Supply(p, o.What) && opTicks > 60) { BotLog.Write($"village: nothing to make a {o.What} from, {Gear.Wood(p)} wood", true); if (Count() == 0) Retry(p, 120); return End("ran out of material", Count() > 0); }
                return io;
            }
            if (Main.tile[o.X, o.Y].HasTile && Main.tileAxe[Main.tile[o.X, o.Y].TileType] && o.What is Do.Dig or Do.Block or Do.Platform) { int axe = Pack.Slot(p, i => i.axe > 0); if (axe >= 0) slot = axe; }
            if (o.What is Do.Block or Do.Platform && Main.tile[o.X, o.Y].HasTile && !Main.tileCut[Main.tile[o.X, o.Y].TileType]) { int axe = Pack.Slot(p, i => i.axe > 0); slot = Main.tileAxe[Main.tile[o.X, o.Y].TileType] && axe >= 0 ? axe : Pack.BestPick(p); }   // something else is in its place
            // Never build up a wall while standing in its way.
            if (o.What == Do.Block && o.Y >= Site.Y && p.position.X < o.X * 16 + 16 && p.position.X + p.width > o.X * 16 && p.Bottom.Y > o.Y * 16 + 1)
            {
                io.Dir = p.Center.X < (Site.X + Wide / 2) * 16 ? 1 : -1; io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0;   // up out of the hole it is filling
                if (p.velocity.Y >= 0f) return io;
            }
            if (o.What == Do.Block && o.Y < Site.Y && p.position.X < o.X * 16 + 18 && p.position.X + p.width > o.X * 16 - 2 && p.Bottom.Y > o.Y * 16 - 40 && (o.Y > Site.Y - High - 1 || p.position.Y < o.Y * 16 + 16)) { io.Dir = o.X * 16 + 8 > p.Center.X ? -1 : 1; if (o.X == Site.X) io.Dir = 1; if (o.X == Site.X + Wide - 1) io.Dir = -1; return io; }
            // A tree comes down in one go when it is cut at the foot, instead of piece by piece from the top.
            int cut = o.Y;
            if (Main.tile[o.X, o.Y].HasTile && Main.tileAxe[Main.tile[o.X, o.Y].TileType])
                while (Main.tile[o.X, cut + 1].HasTile && Main.tileAxe[Main.tile[o.X, cut + 1].TileType] && p.IsInTileInteractionRange(o.X, cut + 1, Terraria.DataStructures.TileReachCheckSettings.Simple)) cut++;
            if (Pack.Hold(p, slot)) { io.Aim = new Vector2(o.X * 16 + 8, cut * 16 + 8); io.Use = true; }
            return io;
        }
    }
}
