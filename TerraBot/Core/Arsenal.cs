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
        /// <summary>The whole way on from the Wall.</summary>
        public static System.Collections.Generic.IEnumerable<IJob> Onward() { if (Tune.Bunk > 0f) yield return new Roost(); yield return new Quest(ItemID.MoltenPickaxe); if (Tune.Encore > 0f) yield return new Spoils(true); if (Tune.Stubborn > 1f) { yield return new Again(); yield break; } yield return new Unbed(); yield return new Quest(ItemID.MechanicalWorm); foreach (var j in Destroyer()) yield return j; if (Tune.Stubborn > 0f) yield return new Again(); }
        public static IJob[] Destroyer() => new IJob[] { new Quest(ItemID.Chest, 3), new Fund(75), Trips.WalkHome(), new DirtRun(140), new Market(12), new Bosses.DestroyerFight() };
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

    /// <summary>
    /// From the Molten Pickaxe on: whatever is missing next, and then this again, until the Destroyer is dead. It used to be a list, and at the end of it the bot stopped for good:
    /// fight lost, killed on the way there with the worm in the bag, or no hammer and so no altar.
    /// </summary>
    public class Again : IJob
    {
        readonly int round, quick, began; public Again(int round = 1, int quick = 0, int began = -1) { this.round = round; this.quick = quick; this.began = began; }
        public Runner Legs { get; } = new(); public bool Finished { get; private set; } public string Doing => "deciding what is missing";
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (p.dead) return default; Finished = true; var bot = p.GetModPlayer<BotPlayer>(); if (!Main.hardMode) return default;
            if (NPC.downedMechBoss1)
            {
                // The Destroyer is dead. It used to stop here, stand there and get killed over and over. Now: the repeater from the bars it left, then Skeletron Prime and the Twins, whichever still lives.
                if (Tune.Mechs <= 0f || NPC.downedMechBoss2 && NPC.downedMechBoss3 || round > 12) return default; bool prime = !NPC.downedMechBoss3;   // the planner knows no way to lenses yet, so Prime first
                 int call = prime ? ItemID.MechanicalSkull : ItemID.MechanicalEye;
                BotLog.Write($"after the Destroyer, round {round}: on to {(prime ? "Skeletron Prime" : "the Twins")}", true); if (Pack.Count(p, i => i.type == ItemID.HallowedRepeater) == 0 && Pack.Count(p, i => i.type == ItemID.HallowedBar) >= 12) bot.Later.Enqueue(new Quest(ItemID.HallowedRepeater)); if (Pack.Count(p, i => i.type == call) == 0) bot.Later.Enqueue(new Quest(call));
                bot.Later.Enqueue(Trips.WalkHome()); bot.Later.Enqueue(new Bosses.MechFight(!prime)); bot.Later.Enqueue(new Again(round + 1, 0, (int)bot.RunTicks)); return default;
            }
            // Rounds that end at once, one after the other: what is missing can't be had.
            int fast = began >= 0 && bot.RunTicks - began < 60 * 240 ? quick + 1 : 0; bool worm = Pack.Count(p, i => i.type == ItemID.MechanicalWorm) > 0, hammer = Spoils.Has(p);
            BotLog.Write($"on to the Destroyer, round {round}: worm {worm}, hammer {hammer}, {fast} quick ones", true); if (fast >= 6) return default;
            // No hammer, no altar, no worm: only that then, and the bed stays in hell as long as it has to go back there.
            if (!worm && !hammer) bot.Later.Enqueue(new Spoils(true));
            if (worm || hammer || Tune.Stubborn < 2f) { if (Tune.Stubborn > 1f) bot.Later.Enqueue(new Unbed()); if (!worm) bot.Later.Enqueue(new Quest(ItemID.MechanicalWorm)); foreach (var j in Coffers.Destroyer()) bot.Later.Enqueue(j); }
            bot.Later.Enqueue(new Again(round + 1, fast, (int)bot.RunTicks)); return default;
        }
    }

    /// <summary>Digs up ore to sell until there is money for this many sticks: the Destroyer takes 60 to 80.</summary>
    public class Fund : IJob
    {
        readonly int sticks; Quest dig; bool asked; readonly Runner idle = new();
        public Fund(int sticks) => this.sticks = sticks;
        public Runner Legs => dig?.Legs ?? idle; public bool Finished { get; private set; }
        public string Doing => dig == null ? "counting money" : "ore to sell for dynamite: " + dig.Doing;
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (p.dead && dig == null) return default;
            if (!asked)
            {
                asked = true; int have = Pack.Count(p, i => i.type == ItemID.Dynamite); int ore = WorldGen.SavedOreTiers.Mythril == TileID.Orichalcum ? ItemID.OrichalcumOre : ItemID.MythrilOre;
                long lack = (long)(sticks - have) * 2300 - Market.Worth(p); int n = (int)Math.Ceiling(lack / (new Item(ore).value / 5.0)); BotLog.Write($"{have} sticks, worth {Market.Worth(p) / 10000f:0.0} gold: {Math.Max(0, n)} more ore to sell", true);
                if (n > 0) dig = new Quest(ore, Pack.Count(p, i => i.type == ore) + Math.Min(n, 120)) ;
            }
            if (dig == null || dig.Finished) { Finished = true; return default; }
            return dig.Tick(p, stats, sync);
        }
    }
}
