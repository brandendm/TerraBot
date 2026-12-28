using System;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>What the bot is working towards, in words for whoever is watching. Only reads; it decides nothing.</summary>
    public static class Goals
    {
        /// <summary>One goal. Step is 0 when it isn't part of the full run.</summary>
        public readonly record struct Goal(int Step, string Title, string Progress);

        /// <summary>The full run, in order.</summary>
        public static readonly string[] Route =
        {
            "Get starter gear", "Build a village", "Get stronger in the caves", "Buy dynamite",
            "Build a bridge in hell", "Get the Guide Voodoo Doll", "Beat the Wall of Flesh"
        };

        /// <summary>
        /// Seconds each of them takes on average, in 192 test games of 0.17.0 that beat the Wall. Fixed numbers from night/averages.py:
        /// nothing that is played with the mod changes them, or somebody trying things out would spoil them.
        /// </summary>
        public static readonly int[] Average = { 79, 334, 1443, 357, 1008, 741, 165 };

        /// <summary>Seconds left for this goal by the average. Below zero when it is taking longer.</summary>
        public static int Left(BotPlayer bot, int step) => Average[step - 1] - bot.GoalTicks[step] / 60;

        /// <summary>Seconds left for the whole run: this goal, and the average for all that come after it.</summary>
        public static int LeftInAll(BotPlayer bot, int step)
        {
            int s = Math.Max(0, Left(bot, step));
            for (int k = step; k < Average.Length; k++) s += Average[k];
            return s;
        }

        public static string Clock(int s) => s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";

        public static Goal Now(BotPlayer bot)
        {
            Player p = bot.Player;
            Goal g = Of(bot, p);
            return bot.FullRun ? g : g with { Step = 0 };
        }

        /// <summary>The step after this one, or nothing.</summary>
        public static string Next(Goal g) => g.Step > 0 && g.Step < Route.Length ? Route[g.Step] : null;

        static Goal At(int step, string progress, string title = null) => new(step, title ?? Route[step - 1], progress);
        static int Sticks(Player p) => Pack.Count(p, i => i.type == ItemID.Dynamite);
        static string Coins(Player p) { long c = Market.Purse(p); return c >= 10000 ? $"{c / 10000} gold {c / 100 % 100} silver" : $"{c / 100} silver"; }

        static Goal Of(BotPlayer bot, Player p)
        {
            // Building, buying and walking serve whatever comes after them.
            IJob job = bot.Job;
            if (bot.Gear != null && job is null) return At(1, "Weapon, tools and armor");
            if (job is Walk or Chop or DirtRun or Carpenter or AwaitGuide or null)
                foreach (IJob later in bot.Later) if (later is not (Walk or Chop or DirtRun or Carpenter or PickUp or AwaitGuide)) return Before(job, later, p, bot);
            return Is(job, p, bot);
        }

        /// <summary>On the way to a job that hasn't started.</summary>
        static Goal Before(IJob now, IJob next, Player p, BotPlayer bot)
        {
            if (now == null && bot.FullRun) return At(1, "Weapon, tools and armor");
            string why = now switch
            {
                Chop => $"Chopping wood: {Gear.Wood(p)} so far",
                DirtRun => $"Digging up blocks: {Pack.FillerCount(p)} so far",
                Walk => "Walking home",
                AwaitGuide => "Waiting for the Guide to move back in",
                _ => null
            };
            Goal g = Is(next, p, bot);
            return why == null ? g : g with { Progress = why };
        }

        static Goal Is(IJob job, Player p, BotPlayer bot)
        {
            switch (job)
            {
                case Village: return At(2, "So the shopkeepers have somewhere to live");
                case Caver { Coins: > 0 } c: return At(4, $"Earning money first: {Coins(p)} of {c.Coins / 10000.0:0.#} gold");
                case Caver { Strong: true }:
                    return At(3, $"Life {p.statLifeMax} of {Caver.StrongLife}, defense {p.statDefense} of {Caver.StrongDefense}");
                case Caver: return At(3, $"Life {p.statLifeMax}, defense {p.statDefense}", "Loot the caves");
                case Market:
                    string who = NPC.AnyNPCs(NPCID.Demolitionist) ? "" : NPC.AnyNPCs(NPCID.Merchant) ? ", waiting for the Demolitionist" : ", waiting for the Merchant";
                    return At(4, $"{Sticks(p)} of {Market.Sticks} sticks, {Coins(p)}{who}");
                case PickUp: return new(0, "Pick up the loot", "");
                case Bosses.EyeFight: return new(0, "Beat the Eye of Cthulhu", Main.dayTime ? "Waiting for night" : "");
                case Bosses.WallBridge b: return At(5, $"{b.Length} tiles built");
                case HellRun h: return Hell(h, p);
                default: return new(0, bot.Doing, "");
            }
        }

        static Goal Hell(HellRun h, Player p)
        {
            if (h.Fight != null || Main.wofNPCIndex >= 0)
            {
                if (Main.wofNPCIndex < 0) return At(7, "Dropping the doll in the lava");
                NPC w = Main.npc[Main.wofNPCIndex];
                return At(7, $"Boss at {Math.Max(1, 100L * w.life / Math.Max(1, w.lifeMax))}% health, {Sticks(p)} dynamite left");
            }
            if (h.Building != null) return At(5, $"{h.Building.Length} of about 520 tiles");
            if (h.Bridge == null)
                return At(5, p.position.Y / 16f > Main.UnderworldLayer + 10 ? "Looking for a good spot"
                    : $"On the way down with {Pack.FillerCount(p)} of {HellRun.BlocksWanted} blocks");
            if (HellRun.HasDoll(p))
                return At(7, !NPC.AnyNPCs(NPCID.Guide) ? "Has the doll, but the Guide has to be alive" : $"Has the doll and {Sticks(p)} dynamite, getting ready");
            return At(6, p.position.Y / 16f > Main.UnderworldLayer + 10 ? "Waiting for the demon that carries it" : "Bridge is done, going back down to it");
        }
    }
}
