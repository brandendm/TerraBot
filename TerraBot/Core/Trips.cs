using System;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>The things the bot can be sent to do. The menu and the chat command both use these.</summary>
    public static class Trips
    {
        static BotPlayer Bot => Main.LocalPlayer.GetModPlayer<BotPlayer>();

        public static void Caverns() => Bot.Start(new SpotGoal(Runner.Where(Main.LocalPlayer).X + 40, (int)Main.rockLayer + 80, 3));
        public static void East() => Bot.Start(new ColumnGoal(Grid.Shore(1)));
        public static void West() => Bot.Start(new ColumnGoal(Grid.Shore(-1)));
        public static void Cross() => Bot.Start(new ColumnGoal(Grid.Shore(1)), new ColumnGoal(Grid.Shore(-1)));
        /// <summary>The spawn point itself, up top. A column goal would be happy in the caves underneath it.</summary>
        static Goal Spawn => new SpotGoal(Main.spawnTileX, Main.spawnTileY - 1, 4);
        public static void Home() => Bot.Start(Spawn);
        public static IJob WalkHome() => new Walk(() => Spawn, "heading home");

        /// <summary>Down into the caves for chests, life crystals and ore, until it is properly equipped.</summary>
        public static void Loot() { Bot.Start(new ColumnGoal(Runner.Where(Main.LocalPlayer).X, 100000)); Bot.Job = new Caver(); }

        /// <summary>The whole first act: gear up, loot the caves, come back up, wait for dark, fight.</summary>
        public static void Eye()
        {
            Bot.Start(Spawn);
            Bot.Later.Enqueue(new DirtRun());
            Bot.Later.Enqueue(new Bosses.EyeFight());
            Bot.Job = new Caver { Quick = true };
        }

        /// <summary>From wherever it stands to strong enough for the underworld: life, armor, and a bow out of the Eye's ore.</summary>
        public static void Strong() { Bot.Start(new ColumnGoal(Runner.Where(Main.LocalPlayer).X, 100000)); Bot.Job = Toughen; }
        static IJob Toughen => new Caver { Strong = true, MaxTicks = (int)(3600 * Tune.Cave) };

        /// <summary>Down to hell with blocks for the bridge, and a Guide Voodoo Doll.</summary>
        public static void Hell() { Bot.Start(new ColumnGoal(Runner.Where(Main.LocalPlayer).X, 100000)); Bot.Job = new HellRun(); }

        /// <summary>The first act, then the second: beat the Eye, take what it drops, get strong.</summary>
        public static void EyeAndOn()
        {
            if (NPC.downedBoss1) { BotLog.Write("the Eye is already beaten here, on to the next step", true); Strong(); return; }
            Eye(); Bot.Later.Enqueue(new PickUp()); Bot.Later.Enqueue(Toughen);
        }

        /// <summary>The run ends when the Wall is dead: the settings that make it fastest.</summary>
        public static void UpToTheWall() { Far(false); Everything(); }
        /// <summary>Goes on in hardmode: Molten Pickaxe, altars, Mechanical Worm, the Destroyer. It prepares longer before the Wall, so that part takes about a quarter of an hour more.</summary>
        public static void PastTheWall() { Far(true); Everything(); }
        /// <summary>What the test games past the Wall are played with, and the usual values to go back to.</summary>
        static float[] usual;
        internal static void Far(bool on)
        {
            usual ??= new[] { Tune.Beyond, Tune.Cash, Tune.Bunk, Tune.Bed, Tune.Bombard, Tune.Glaze, Tune.Obsidian, Tune.Pails, Tune.Pour };
            float[] v = on ? new[] { 1f, 100000f, 420f, 1f, 1f, 600f, 24f, 7f, 1f } : usual;
            Tune.Beyond = v[0]; Tune.Cash = v[1]; Tune.Bunk = v[2]; Tune.Bed = v[3]; Tune.Bombard = v[4]; Tune.Glaze = v[5]; Tune.Obsidian = v[6]; Tune.Pails = v[7]; Tune.Pour = v[8];
        }

        /// <summary>
        /// Everything it can do so far, in order. The houses go up first, so that people move in while it is underground.
        /// </summary>
        public static void Everything()
        {
            Bot.Start(new ColumnGoal(Runner.Where(Main.LocalPlayer).X, 100000));
            Bot.FullRun = true;
            var next = Bot.Later;
            if (!NPC.AnyNPCs(NPCID.Demolitionist) && !WorldNotes.HasVillage()) { next.Enqueue(new Chop(Tune.Planks > 0f ? 170 : 150)); next.Enqueue(new DirtRun(Tune.Planks > 0f ? 70 : 260)); next.Enqueue(new Village());
                // The Guide's room over the lava takes 34 wood, and there are no trees down there. One game in five had none left by then, and took a quarter of an hour longer.
                if (Tune.Timber > 0f) next.Enqueue(new Chop((int)Tune.Timber)); }
            if (!NPC.downedBoss1 && Tune.Eye > 0f)
            {
                next.Enqueue(new Caver { Quick = true });
                next.Enqueue(new Walk(() => Spawn, "heading home"));
                next.Enqueue(new Market(0));
                next.Enqueue(new DirtRun());
                next.Enqueue(new Bosses.EyeFight());
                next.Enqueue(new PickUp());
            }
            next.Enqueue(Toughen); next.Enqueue(new Ahead());
            next.Enqueue(new Walk(() => Spawn, "heading home") { Unless = Market.Stocked });
            next.Enqueue(new Chop(Carpenter.Timber) { Unless = () => !Carpenter.Possible(Main.LocalPlayer) });
            next.Enqueue(new Carpenter());
            next.Enqueue(new Market(12) { Unless = Market.Stocked });
            next.Enqueue(new Chop(60));   // arrows for the whole hunt
            if (Tune.Meat > 0f) next.Enqueue(new Butcher((int)Tune.Meat));
            if (Tune.Bunk > 0f) next.Enqueue(new Nest((int)Tune.Bunk));
            if (Tune.Glaze > 0f) next.Enqueue(new Glaze((int)Tune.Glaze));
            next.Enqueue(new HellRun());
        }

        /// <summary>Just the fight, right here.</summary>
        public static void EyeNow() => Bosses.EyeFight.Start(Main.LocalPlayer);

        /// <summary>Gearing up comes before every trip, so this is a trip that ends where it stands.</summary>
        public static void GearUp() => Bot.Start(new ColumnGoal(Runner.Where(Main.LocalPlayer).X, 60));

        public static void To(int x, int y)
            => Bot.Start(new SpotGoal(Math.Clamp(x, 60, Main.maxTilesX - 60), Math.Clamp(y, 60, Main.maxTilesY - 60), 3));
    }

    /// <summary>
    /// Strong enough, and nobody sells dynamite yet: he only moves in by day, after the Merchant and the Nurse. From the caves it's half the way to hell already,
    /// and the bridge and the Guide's room don't need dynamite. So those first, then home by mirror or potion.
    /// </summary>
    public class Ahead : IJob
    {
        public bool Finished { get; private set; }
        public Runner Legs { get; } = new();
        public string Doing => "deciding what's next";
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Finished = true; var bot = p.GetModPlayer<BotPlayer>(); int arrows = Pack.Count(p, i => i.ammo == Terraria.ID.AmmoID.Arrow);
            bool go = Tune.Ahead > 0f && !Main.hardMode && !NPC.AnyNPCs(Terraria.ID.NPCID.Demolitionist) && !Market.Stocked() && Walk.Mirror(p) >= 0 && WorldNotes.Bridge == null && arrows + Gear.Wood(p) * 5 >= 150 && Runner.Where(p).Y > Main.worldSurface;
            BotLog.Write($"ahead: {(go ? "straight on to hell" : "home first")}, Demolitionist {NPC.AnyNPCs(Terraria.ID.NPCID.Demolitionist)}, mirror {Walk.Mirror(p) >= 0}, {arrows} arrows, {Gear.Wood(p)} wood", true);
            if (go) { bot.Later.Clear(); if (Tune.Meat > 0f) bot.Later.Enqueue(new Butcher((int)Tune.Meat)); if (Tune.Bunk > 0f) bot.Later.Enqueue(new Nest((int)Tune.Bunk)); if (Tune.Glaze > 0f) bot.Later.Enqueue(new Glaze((int)Tune.Glaze)); bot.Later.Enqueue(new HellRun { Scout = true }); }
            return default;
        }
    }
}
