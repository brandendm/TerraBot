using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Writes down what it has at every step of a run and every ten minutes: life, bag, armor, money, where the bridge is. tools/census.py makes averages of it,
    /// and those are what the practice starts give out. Only the test rig turns it on: nothing played by a person ever goes into the averages.
    /// </summary>
    public static class Census
    {
        public static bool On;
        static readonly HashSet<string> had = new();
        public static void Reset() => had.Clear();

        public static void Tick(BotPlayer bot)
        {
            if (!On || bot.RunTicks % 30 != 0) return; Player p = bot.Player; if (p.dead) return;
            if (bot.RunTicks % 36000 == 0) Note(bot, "m" + bot.RunTicks / 3600);
            IJob j = bot.Job; bool Bag(int t) => p.HasItem(t);
            if (j is Caver && bot.Gear == null) Once(bot, "geared");
            if (j is Market && had.Contains("geared")) Once(bot, "caves");
            if (had.Contains("caves") && (j is Nest or Glaze or Butcher or HellRun { Scout: false })) Once(bot, "shopped");
            if (WorldNotes.Bridge is { Complete: true } && !Main.hardMode) Once(bot, "bridge");
            if (Main.wofNPCIndex >= 0) Once(bot, "fight");
            if (Main.hardMode) Once(bot, "won");
            if (Bag(ItemID.MoltenPickaxe)) Once(bot, "pickaxe");
            if (WorldGen.altarCount > 0) Once(bot, "altar");
            if (Bag(ItemID.CobaltRepeater) || Bag(ItemID.PalladiumRepeater)) Once(bot, "repeater");
            if (Bag(ItemID.MythrilAnvil) || Bag(ItemID.OrichalcumAnvil)) Once(bot, "anvil");
            if (Bag(ItemID.MechanicalWorm)) Once(bot, "worm");
            if (j is Bosses.DestroyerFight) Once(bot, "boxing");
            if (NPC.AnyNPCs(NPCID.TheDestroyer)) Once(bot, "destroyer");
            if (NPC.downedMechBoss1) Once(bot, "destroyed");
        }

        static void Once(BotPlayer bot, string name) { if (had.Add(name)) Note(bot, name); }

        static void Note(BotPlayer bot, string name)
        {
            Player p = bot.Player; var h = Runner.Where(p); var bag = new Dictionary<int, int>(); long coins = Market.Purse(p);
            for (int i = 0; i < 58; i++) { Item it = p.inventory[i]; if (!it.IsAir && !it.IsACoin) bag[it.type] = bag.GetValueOrDefault(it.type) + it.stack; }
            string Ids(IEnumerable<Item> l) => string.Join(",", l.Where(i => !i.IsAir).Select(i => i.type));
            string s = $"census {name}|far={(Tune.Beyond > 0f ? 1 : 0)}|t={bot.RunTicks / 60}|life={p.statLifeMax}|hp={p.statLife}|mana={p.statManaMax}|def={p.statDefense}|deaths={bot.Runner.Deaths}|coins={coins}|dx={h.X - Main.spawnTileX}|y={h.Y}|hell={h.Y - Main.UnderworldLayer}"
                + $"|day={(Main.dayTime ? 1 : 0)}|clock={(int)Main.time}|armor={Ids(p.armor.Take(3))}|wears={Ids(p.armor.Skip(3).Take(7))}|hook={(p.miscEquips[4].IsAir ? 0 : p.miscEquips[4].type)}|altars={Math.Max(0, WorldGen.altarCount)}|houses={(Village.Standing ? 1 : 0)}";
            if (WorldNotes.Bridge is { Length: > 30 } b) { int[] n = b.Notes(); int m = n.Length - 3; var f = n.Skip(2).Take(m).OrderBy(v => v).ToArray(); s += $"|bfrom={n[0] - Main.spawnTileX}|bdir={n[1]}|blen={m}|brow={f[f.Length / 2] - Main.UnderworldLayer}"; }
            s += $"|people={string.Join(",", Main.npc.Where(n => n.active && n.townNPC).Select(n => n.type))}|items={string.Join(",", bag.Select(q => q.Key + ":" + q.Value))}";
            BotLog.Write(s);
        }
    }
}
