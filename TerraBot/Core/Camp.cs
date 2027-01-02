using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>A longer flat strip, for the sawmill and the loom next to the bench.</summary>
    public class LongFlatGoal : Goal
    {
        public const int Length = 9;
        public static int? Start(Spot s)
        {
            for (int o = 3; o <= 5; o++) if (FlatGoal.Strip(s.X - o, s.Y) && FlatGoal.Strip(s.X - o + Length - FlatGoal.Width, s.Y)) return s.X - o;
            return null;
        }
        public override bool Done(Spot s) => Start(s).HasValue && !Village.Home(s.X, s.Y);
        public override float Estimate(Spot s) => 0f;
        public override int Heading(Spot s) => 1;
    }

    /// <summary>Makes a bed, and the walls and platforms for the camp it goes in: bench, sawmill, loom, silk, bed.</summary>
    public class Carpenter : IJob
    {
        public const int Webs = 35, Timber = 62;
        public const int WallsWanted = 40, PlanksWanted = 12;
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "making a bed";
        int ticks, floor = -1, row, cooldown;

        public static bool HasBed(Player p) => Pack.Slot(p, i => i.createTile == TileID.Beds) >= 0;
        static int Count(Player p, int type) => Pack.Count(p, i => i.type == type);
        static bool HasMill(Player p) => Pack.Slot(p, i => i.createTile == TileID.Sawmill) >= 0;
        static int Iron(Player p) => Math.Max(Count(p, ItemID.IronBar), Count(p, ItemID.LeadBar));
        /// <summary>Everything but the wood, which grows at home.</summary>
        public static bool Possible(Player p) => Tune.Bed > 0f && !HasBed(p) && HasMill(p) && Count(p, ItemID.Cobweb) + 7 * Count(p, ItemID.Silk) >= Webs;
        /// <summary>Things for the bed that would otherwise be thrown out or sold.</summary>
        public static bool Wants(Item i) => Tune.Bed > 0f && (i.type is ItemID.Cobweb or ItemID.Silk or ItemID.Chain || i.createTile is TileID.Sawmill or TileID.Loom or TileID.Beds || i.createWall > 0 && i.createWall == WallID.Wood);
        /// <summary>At the smithy, while bench and anvil stand: the sawmill takes three bars.</summary>
        public static bool Mill(Player p)
        {
            if (Tune.Bed <= 0f || HasBed(p) || HasMill(p) || Gear.Wood(p) < 10) return false;
            if (Count(p, ItemID.Chain) < 1) return Iron(p) >= 3 && Gear.Make(p, r => r.createItem.type == ItemID.Chain);
            return Iron(p) >= 2 && Gear.Make(p, r => r.createItem.type == ItemID.Sawmill);
        }

        Inputs End(string why) { Finished = true; BotLog.Write("bed: " + why, true); return default; }
        Point? Find(int type)
        {
            for (int x = floor - 1; x <= floor + LongFlatGoal.Length; x++) for (int y = row - 2; y <= row; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type) return new Point(x, y);
            return null;
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs();
            if (ticks == 0 && !Possible(p)) { Finished = true; if (Tune.Bed > 0f) BotLog.Write($"no bed: {Count(p, ItemID.Cobweb)} cobwebs, sawmill {HasMill(p)}", true); return io; }
            Legs.Stats = stats; Legs.Synchronous = sync;
            if (++ticks > 60 * 150) return End("taking too long");
            Spot here = Runner.Where(p);
            if (floor < 0 || here.Y != row || Math.Abs(here.X - floor - 4) > 4)
            {
                if (floor < 0 && p.velocity.Y == 0f && LongFlatGoal.Start(here) is int s) { floor = s; row = here.Y; return io; }
                if (floor < 0) { Doing = "looking for room for a sawmill"; if (Legs.Want is not LongFlatGoal || Legs.Finished) Legs.Begin(new LongFlatGoal()); }
                else if (Legs.Want is not SpotGoal || Legs.Finished) Legs.Begin(new SpotGoal(floor + 4, row, 2));
                return Legs.Tick(p);
            }
            Doing = "making a bed";
            io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(floor + 4), stats.Slow);
            if (cooldown > 0) { cooldown--; return io; }
            p.AdjTiles();
            if (HasBed(p) && Count(p, ItemID.WoodWall) >= WallsWanted && Pack.Count(p, i => i.createTile == TileID.Platforms) >= PlanksWanted) return End("done, it comes along to hell");
            bool Stand(int tile, int at, ref Inputs put)
            {
                if (Find(tile).HasValue) return true;
                int slot = Pack.Slot(p, i => i.createTile == tile);
                if (slot >= 0) { if (Pack.Hold(p, slot)) { put.Aim = new Vector2((floor + at) * 16 + 8, row * 16 + 8); put.Use = true; } }
                else if (Gear.Make(p, r => r.createItem.createTile == tile && (tile != TileID.WorkBenches || Gear.IsWood(r.requiredItem[0])))) cooldown = 6;
                return false;
            }
            if (!Stand(TileID.WorkBenches, 0, ref io) || !Stand(TileID.Sawmill, 3, ref io)) return io;
            cooldown = 6;
            if (!HasBed(p))
            {
                if (Count(p, ItemID.Silk) < 5) { cooldown = 0; if (!Stand(TileID.Loom, 6, ref io)) return io; cooldown = 6; if (!Gear.Make(p, r => r.createItem.type == ItemID.Silk)) return End("no silk"); return io; }
                if (!Gear.Make(p, r => r.createItem.createTile == TileID.Beds)) return End($"not enough wood, {Gear.Wood(p)}");
                return io;
            }
            if (Count(p, ItemID.WoodWall) < WallsWanted && Gear.Make(p, r => r.createItem.type == ItemID.WoodWall, true)) return io;
            if (Pack.Count(p, i => i.createTile == TileID.Platforms) < PlanksWanted && Gear.Make(p, r => r.createItem.createTile == TileID.Platforms && Gear.IsWood(r.requiredItem[0]), true)) return io;
            return End($"done with what there was, walls {Count(p, ItemID.WoodWall)}");
        }
    }

    /// <summary>
    /// A small closed room at the end of the bridge with a bed in it. Dying in hell then costs seconds, not the whole way down.
    /// The side facing the bridge is a stack of platforms: a wall to the game, a door to the bot.
    /// </summary>
    public class Camp
    {
        const int Wide = 12, High = 4;
        enum Do { Floor, Dig, Block, Wall, Plank, Bed }
        readonly record struct Op(Do What, int X, int Y);
        List<Op> plan; readonly Dictionary<Op, int> tries = new();
        int near, d, y, ticks, opTicks, clicks, passes; Op last;
        public bool Finished { get; private set; }
        public bool Slept { get; private set; }
        public string Doing { get; private set; } = "setting up camp";
        int X(int i) => near + i * d;
        /// <summary>The room it built last, for whoever comes back to it.</summary>
        public static Camp Last; public bool Stands => BedTile().HasValue;

        public static bool Ready(Player p) => Carpenter.HasBed(p) && Pack.Count(p, i => i.createWall > 0) >= Carpenter.WallsWanted && Pack.FillerCount(p) >= 45;

        /// <summary>The last flat bit at either end, partly past the end if that is open air.</summary>
        public static Camp Plan(Bosses.WallBridge b, Spot here)
        {
            int lo = Math.Min(b.From, b.To), hi = Math.Max(b.From, b.To), pick = Pack.BestPick(Buddy.Me);
            if (pick < 0) return null;
            int power = Buddy.Me.inventory[pick].pick;
            foreach (int side in Math.Abs(here.X - hi) < Math.Abs(here.X - lo) ? new[] { 1, -1 } : new[] { -1, 1 })
                for (int back = 4; back <= 34; back++)
                {
                    int start = side > 0 ? hi - back : lo + back, floor = b.DeckAt(start); bool ok = true;
                    for (int i = -2; i < Wide && ok; i++)
                    {
                        int x = start + i * side;
                        if (x >= lo && x <= hi && b.DeckAt(x) != floor) ok = false;
                        for (int h = i < 0 ? 1 : 0; h <= High + 2 && ok; h++)
                        {
                            Tile t = Main.tile[x, floor - h];
                            if (h > 0 && t.LiquidAmount > 0) ok = false;
                            if (h > 0 && Grid.Blocks(x, floor - h) && (i < 0 || Grid.DigTicks(x, floor - h, power, 15) < 0)) ok = false;
                            if (h > 0 && t.HasTile && (Main.tileContainer[t.TileType] || Main.tileFrameImportant[t.TileType] && !Main.tileCut[t.TileType])) ok = false;
                        }
                    }
                    if (ok) return new Camp(start, side, floor);
                }
            return null;
        }

        Camp(int near, int d, int y)
        {
            this.near = near; this.d = d; this.y = y; Last = this;
            plan = new();
            for (int i = 0; i < Wide; i++) { plan.Add(new(Do.Floor, X(i), y)); for (int h = High; h >= 1; h--) plan.Add(new(Do.Dig, X(i), y - h)); }
            for (int h = 1; h <= High + 1; h++) plan.Add(new(Do.Block, X(Wide - 1), y - h));
            for (int i = Wide - 2; i >= 0; i--) plan.Add(new(Do.Block, X(i), y - High - 1));
            for (int i = Wide - 2; i >= 1; i--) for (int h = 1; h <= High; h++) plan.Add(new(Do.Wall, X(i), y - h));
            plan.Add(new(Do.Block, X(0), y - High));
            for (int h = 1; h < High; h++) plan.Add(new(Do.Block, X(0), y - h));   // closed. It digs its way out and shuts it again when it comes back
            plan.Add(new(Do.Bed, X(7), y - 1));
        }

        bool Met(Op o)
        {
            Tile t = Main.tile[o.X, o.Y];
            return o.What switch
            {
                Do.Floor or Do.Block => Grid.Solid(o.X, o.Y) || Slept && Doorway(o) && Grid.Platform(o.X, o.Y),
                Do.Dig => !t.HasTile || t.TileType is TileID.Beds or TileID.Platforms or TileID.Torches || o.X == X(Wide - 1) || o.X == X(0),
                Do.Wall => Main.wallHouse[t.WallType],
                Do.Plank => Grid.Platform(o.X, o.Y),
                _ => BedTile().HasValue
            };
        }
        bool Doorway(Op o) => o.What == Do.Block && o.X == X(0) && o.Y > y - High;
        Point? BedTile()
        {
            for (int i = 1; i < Wide - 1; i++) for (int h = 1; h <= 2; h++) { int x = X(i), r = y - h; if (Main.tile[x, r].HasTile && Main.tile[x, r].TileType == TileID.Beds && Player.IsHoveringOverABottomSideOfABed(x, r)) return new Point(x, r); }
            return null;
        }
        public bool Inside(Spot s) { int i = (s.X - near) * d; return i >= -1 && i < Wide && s.Y < y && s.Y >= y - High; }

        /// <summary>Would dying lead here right now?</summary>
        public bool Works(Player p) { p.FindSpawn(); return p.SpawnX >= 0 && Player.CheckSpawn(p.SpawnX, p.SpawnY); }
        /// <summary>No path digs through this: the bedroom, while <see cref="Keeper"/> looks after it.</summary>
        public static Rectangle Kept;
        public Rectangle Box => new(Math.Min(X(0), X(Wide - 1)), y - High - 1, Wide, High + 2);
        /// <summary>It was slept in before this run of the game, or by another job: the bed works, so it is its bed.</summary>
        public void Adopt() => Slept = true;
        public int Mends { get; private set; }
        /// <summary>From outside, with a platform or a block in the doorway: the hole is too low to walk in through.</summary>
        public void Mend() { Mends++; Finished = false; tries.Clear(); ticks = clicks = passes = opTicks = 0; }
        public Spot Site => new(X(-2), y - 1);
        public int Side => d;
        /// <summary>Shut the wall towards the bridge. True once it is.</summary>
        public bool Shut(Player p, in MoveStats stats, ref Inputs io) => Door(p, stats, true, ref io);
        /// <summary>Dig through it. True once there is a way out.</summary>
        public bool Open(Player p, in MoveStats stats, ref Inputs io) => Door(p, stats, false, ref io);
        bool Door(Player p, in MoveStats stats, bool shut, ref Inputs io)
        {
            for (int h = shut ? 1 : High - 1; shut ? h < High : h >= 1; h += shut ? 1 : -1)
            {
                // Platforms in the way out: a room to the game, so the bed keeps working, and no obstacle on foot.
                bool planks = Pack.Slot(p, i => i.createTile == TileID.Platforms) >= 0;
                if (shut ? Grid.Solid(X(0), y - h) : Grid.Platform(X(0), y - h) || !Grid.Blocks(X(0), y - h) && !planks) continue;
                float to = Steer.ColumnX(X(3) - (d < 0 ? 1 : 0));
                if (Math.Abs(p.position.X - to) > 14f) { io.Dir = Steer.To(p.position.X, p.velocity.X, to, stats.Slow); return false; }
                if (Pack.Hold(p, Main.tile[X(0), y - h].HasTile ? Pack.BestPick(p) : shut ? Pack.FillerSlot(p) : Pack.Slot(p, i => i.createTile == TileID.Platforms))) { io.Aim = new Vector2(X(0) * 16 + 8, (y - h) * 16 + 8); io.Use = true; }
                return false;
            }
            return true;
        }
        /// <summary>Properly inside, not in the doorway.</summary>
        public bool Within(Spot s) { int i = (s.X - near) * d; return i >= (d > 0 ? 1 : 2) && i < Wide - 1 && s.Y < y && s.Y >= y - High; }
        public int Out => -d;
        public bool Near(Spot s) { int i = (s.X - near) * d; return i >= -6 && i < Wide && s.Y < y + 2 && s.Y >= y - High - 2; }
        public int Way(Spot s) => Math.Sign(X(2) - s.X);
        Inputs End(string why) { Finished = true; BotLog.Write($"camp: {why}, {ticks / 60}s", true); return default; }

        public Inputs Tick(Player p, in MoveStats stats)
        {
            var io = new Inputs();
            if (++ticks > 60 * 200) return End("taking too long");
            Spot here = Runner.Where(p);
            if (Slept && ticks % 20 == 1 && Works(p)) return End("the bedroom is whole again");
            Op o = default; bool any = false;
            foreach (Op q in plan) if (!Met(q) && tries.GetValueOrDefault(q) < 2) { o = q; any = true; break; }
            if (!any && plan.Exists(q => !Met(q)) && passes++ < 2) { tries.Clear(); return io; }
            float to;
            if (!any)
            {
                if (BedTile() is not Point bed) return End("no bed standing");
                Doing = "setting the spawn point";
                to = Steer.ColumnX(X(d > 0 ? 5 : 6));
                if (Math.Abs(p.position.X - to) > 12f) { io.Dir = Steer.To(p.position.X, p.velocity.X, to, stats.Slow); return io; }
                p.FindSpawn();
                if (p.SpawnX >= 0 && Math.Abs(p.SpawnX - bed.X) <= 4 && Math.Abs(p.SpawnY - y) <= 2) { Slept = true; return End($"bed is ready, spawn at {p.SpawnX},{p.SpawnY}"); }
                if (++clicks > 400) return End($"the bed doesn't work, room {WorldGen.StartRoomCheck(bed.X, bed.Y)} {WorldGen.roomCheckFailureReason}");
                io.Aim = new Vector2(bed.X * 16 + 8, bed.Y * 16 + 8); io.Interact = clicks % 40 == 20;
                return io;
            }
            if (o != last) { last = o; opTicks = 0; }
            if (++opTicks > 60 * 8) { tries[o] = tries.GetValueOrDefault(o) + 1; opTicks = 0; BotLog.Write($"camp: gave up on {o.What} {(o.X - near) * d},{y - o.Y}"); return io; }
            Doing = $"setting up camp, {o.What.ToString().ToLower()}";
            int col = (o.X - near) * d;
            int stand = o.What == Do.Floor || o.What == Do.Dig ? col - 3 : o.X == X(0) ? 3 : o.What == Do.Bed ? 4 : Math.Clamp(col, 2, Wide - 4);
            if (o.What == Do.Block && o.Y > y - High - 1 && col == Wide - 1) stand = Wide - 4;
            bool outside = Slept && Doorway(o) && !Within(here); if (outside) stand = -3;
            to = Steer.ColumnX(X(stand) - (d < 0 ? 1 : 0));
            if (Math.Abs(p.position.X - to) > 14f || p.velocity.Y != 0f)
            {
                io.Dir = Steer.To(p.position.X, p.velocity.X, to, stats.Slow);
                if (Math.Abs(p.velocity.X) < 0.1f && ticks % 30 > 20) io.Jump = p.releaseJump; else if (p.jump > 0) io.Jump = true;
                return io;
            }
            int slot = o.What switch
            {
                Do.Dig => Pack.BestPick(p),
                Do.Wall => Pack.Slot(p, i => i.createWall > 0),
                Do.Plank => Pack.Slot(p, i => i.createTile == TileID.Platforms),
                Do.Bed => Pack.Slot(p, i => i.createTile == TileID.Beds),
                _ => Main.tile[o.X, o.Y].HasTile && !Main.tileCut[Main.tile[o.X, o.Y].TileType] ? Pack.BestPick(p) : outside && Pack.Slot(p, i => i.createTile == TileID.Platforms) is int plank && plank >= 0 ? plank : Pack.FillerSlot(p)
            };
            if (slot < 0) return End($"out of {o.What.ToString().ToLower()}s");
            if (Pack.Hold(p, slot)) { io.Aim = new Vector2(o.X * 16 + 8, o.Y * 16 + 8); io.Use = true; }
            return io;
        }
    }
}
