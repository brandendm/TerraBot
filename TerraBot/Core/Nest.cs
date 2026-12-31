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
        /// <summary>The Guide's room over the lava takes some thirty of them.</summary>
        const int Walls = 88;
        readonly int limit; int step, ticks; Quest now; readonly Runner idle = new(); public Nest(int seconds) => limit = seconds;
        public Runner Legs => now?.Legs ?? idle; public bool Finished { get; private set; } public string Doing => now == null ? "a bed for hell" : "a bed for hell: " + now.Doing;
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++; if (Main.hardMode) { Finished = true; return default; }
            if (now == null || now.Finished)
            {
                if (step == 0 && !Carpenter.HasBed(p)) now = new Quest(ItemID.Bed) { Limit = limit };
                else if (step <= 1 && Carpenter.HasBed(p) && Pack.Count(p, i => i.createWall > 0) < Walls) now = new Quest(ItemID.WoodWall, Walls) { Limit = 150 };
                else { Finished = true; BotLog.Write($"nest: bed {Carpenter.HasBed(p)}, {Pack.Count(p, i => i.createWall > 0)} walls, {ticks / 60}s", true); return default; }
                step++; return default;
            }
            return now.Tick(p, stats, sync);
        }
    }

    /// <summary>After the Wall: the room with the bed at the end of the bridge, if it isn't there yet. From then on a death costs seconds.</summary>
    public class Roost : IJob
    {
        readonly Runner legs = new(); Quest ash; public Runner Legs => ash is { Finished: false } ? ash.Legs : legs; public bool Finished { get; private set; } public string Doing { get; private set; } = "a bedroom in hell"; int ticks, deaths, plans; Camp camp; bool dead, mending;
        void End(string why, Player p) { Finished = true; legs.Forget(); BotLog.Write($"roost: {why}, {ticks / 60}s, {deaths} deaths, {Pack.Count(p, i => i.createWall > 0)} walls, {Pack.FillerCount(p)} blocks, me at {Runner.Where(p)}", true); }
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            legs.Stats = stats; legs.Synchronous = sync; if (p.dead) { if (!dead) { dead = true; deaths++; legs.Forget(); } return default; } dead = false; Spot here = Runner.Where(p);
            if (ticks++ == 0) { p.FindSpawn(); if (p.SpawnY > Main.UnderworldLayer && Player.CheckSpawn(p.SpawnX, p.SpawnY)) { End("wakes up here already", p); return default; } }
            // It stands there with a hole in the wall, from the last trip home: that is quickly mended.
            if (camp == null && !Carpenter.HasBed(p) && Camp.Last is { Stands: true } old) { camp = old; mending = true; camp.Mend(); BotLog.Write($"the bedroom at {camp.Site} stands, to be mended", true); }
            if (mending) { if (camp.Works(p)) { WorldNotes.Camped = true; End("bed is ready, mended", p); return default; } if (camp.Finished) { if (++plans > 3) { End("can't mend it", p); return default; } camp.Mend(); } }
            if (!Carpenter.HasBed(p) && camp == null) { End("no bed", p); return default; } if (WorldNotes.Bridge == null) { End("no bridge", p); return default; }
            if (ticks > 60 * 600 || deaths > 3) { End("not worth more", p); return default; }
            if (camp == null || camp.Finished && !camp.Slept && !mending)
            {
                // The fight eats them up: ash, there is plenty all around.
                if (camp == null && Pack.FillerCount(p) < 60 && here.Y > Main.UnderworldLayer && ash is not { Finished: true }) ash ??= new Quest(ItemID.AshBlock, Pack.Count(p, i => i.type == ItemID.AshBlock) + 75 - Pack.FillerCount(p)) { Limit = 100 };
                if (ash is { Finished: false }) { Doing = "ash for the bedroom"; return ash.Tick(p, stats, sync); }
                if (camp == null && !Camp.Ready(p)) { End("walls or blocks are missing", p); return default; }
                if (++plans > 3 || (camp = Camp.Plan(WorldNotes.Bridge, here)) == null) { End("no room for it", p); return default; }
                BotLog.Write($"a bedroom at {camp.Site}, me {here}", true);
            }
            if (camp.Slept && !mending) { WorldNotes.Camped = true; End("bed is ready", p); return default; }
            if (camp.Near(here)) { legs.Forget(); var io = camp.Tick(p, stats); Doing = camp.Doing; return io; }
            Doing = "going to the camp site"; if (legs.Want is not SpotGoal cg || !cg.Target.Equals(camp.Site) || legs.Finished) legs.Begin(new SpotGoal(camp.Site.X, camp.Site.Y, 3)); return legs.Tick(p);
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
