using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Three chests at a workbench, for the sticks to land on under the box in the sky.</summary>
    public class Coffers : IJob
    {
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing => "making three chests";
        int ticks, cooldown; Point bench; bool made;
        static int Have(Player p) => Pack.Count(p, i => i.type == ItemID.Chest);
        /// <summary>What a Destroyer trip takes, one after the other, from wherever it stands.</summary>
        public static IJob[] Destroyer() => new IJob[] { Trips.WalkHome(), new Chop(45), new Coffers(), new DirtRun(140), new Market(12), new Bosses.DestroyerFight() };
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            var io = new Inputs(); Legs.Stats = stats; Legs.Synchronous = sync; Spot here = Runner.Where(p); if (p.dead) return io;
            if (cooldown > 0) { cooldown--; return io; }
            bool done = Have(p) >= 3 || made;
            if (done && (bench == default || !Main.tile[bench.X, bench.Y].HasTile) || ++ticks > 60 * 90) { Finished = true; BotLog.Write($"chests: {Have(p)}, wood {Gear.Wood(p)}, iron {Harvest.Metal(p)}, {ticks / 60}s", true); return io; }
            if (done) { if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(bench.X * 16 + 8, bench.Y * 16 + 8); io.Use = true; } return io; }
            if (p.velocity.Y != 0f || FlatGoal.Start(here) is not int s) { if (Legs.Want is not FlatGoal || Legs.Finished) Legs.Begin(new FlatGoal()); return Legs.Tick(p); }
            Legs.Forget(); p.AdjTiles();
            if (!p.adjTile[TileID.WorkBenches])
            {
                int w = Pack.Slot(p, i => i.createTile == TileID.WorkBenches); if (w < 0) { cooldown = 10; if (!Gear.Make(p, r => r.createItem.createTile == TileID.WorkBenches)) made = true; return io; }
                bench = new Point(s + 4, here.Y); if (Pack.Hold(p, w)) { io.Aim = new Vector2(bench.X * 16 + 8, bench.Y * 16 + 8); io.Use = true; } return io;
            }
            cooldown = 8; if (!Gear.Make(p, r => r.createItem.type == ItemID.Chest)) made = true; return io;
        }
    }
}
