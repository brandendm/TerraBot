using Microsoft.Xna.Framework;
using System;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Everything for the room with a bed in hell (Camp), before it goes down: the bed, worked out by the planner from cobwebs, wood and iron, and forty wooden walls.
    /// Waking up there after a death doubles the Molten Pickaxes, 43 of 72 against 22, and brings them after 13 minutes instead of 40.
    /// </summary>
    public class Nest : IJob
    {
        readonly int limit; int step, ticks; Quest now; readonly Runner idle = new(); public Nest(int seconds) => limit = seconds;
        public Runner Legs => now?.Legs ?? idle; public bool Finished { get; private set; } public string Doing => now == null ? "a bed for hell" : "a bed for hell: " + now.Doing;
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++; if (Main.hardMode) { Finished = true; return default; }
            if (now == null || now.Finished)
            {
                if (step == 0 && !Carpenter.HasBed(p)) now = new Quest(ItemID.Bed) { Limit = limit };
                else if (step <= 1 && Carpenter.HasBed(p) && Pack.Count(p, i => i.createWall > 0) < Carpenter.WallsWanted) now = new Quest(ItemID.WoodWall, Carpenter.WallsWanted) { Limit = 150 };
                else { Finished = true; BotLog.Write($"nest: bed {Carpenter.HasBed(p)}, {Pack.Count(p, i => i.createWall > 0)} walls, {ticks / 60}s", true); return default; }
                step++; return default;
            }
            return now.Tick(p, stats, sync);
        }
    }

    /// <summary>Takes the bed along again, so that the mirror and a death lead home.</summary>
    public class Unbed : IJob
    {
        public Runner Legs { get; } = new(); public bool Finished { get; private set; } public string Doing => "taking the bed along"; int ticks;
        static bool Down(Player p) => p.SpawnX >= 0 && p.SpawnY > Main.UnderworldLayer && Player.CheckSpawn(p.SpawnX, p.SpawnY);
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs(); Legs.Stats = stats; Legs.Synchronous = sync; if (p.dead) return io; Spot here = Runner.Where(p);
            if (ticks++ == 0) p.FindSpawn(); if (!Down(p) || ticks > 60 * 180) { Finished = true; BotLog.Write($"the bed: {(Down(p) ? "still there" : "no longer where it wakes up")}, {ticks / 60}s", true); return io; }
            Point bed = default; for (int x = p.SpawnX - 4; x <= p.SpawnX + 4; x++) for (int y = p.SpawnY - 4; y <= p.SpawnY + 1; y++) if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Beds) bed = new Point(x, y);
            if (bed == default) { Finished = true; return io; }
            if (new ReachGoal(bed).Done(here) && p.velocity.Y == 0f) { Legs.Forget(); if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(bed.X * 16 + 8, bed.Y * 16 + 8); io.Use = true; } return io; }
            if (Legs.Want is not ReachGoal rg || rg.At != bed || Legs.Finished) Legs.Begin(new ReachGoal(bed)); return Legs.Tick(p);
        }
    }
}
