using Microsoft.Xna.Framework;
using System;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Jumps to a later point of the run, to watch or test it without the hour before. Takes away what it carries and gives what the test games had on average at that step (Typical.cs, measured, not guessed), and the bridge where it usually stands.
    /// This is a gift, not play: such a run is no full run, has no clock and counts for nothing. It changes the world and the character for good.
    /// </summary>
    public static class Practice
    {
        public static readonly (string Name, Action Jump)[] Points =
        {
            ("Caves done: houses and shopping", () => { Trips.PastTheWall(); var rest = Bot.Later.Where(j => j is not (Caver or Ahead or Bosses.EyeFight)).ToArray(); Become("caves"); Home(); Begin(rest); }),
            ("Shopping done: bed, obsidian, down to hell", () => { Trips.Far(true); Become("shopped"); Home(); Begin(new Nest((int)Tune.Bunk), new Glaze((int)Tune.Glaze), new HellRun()); }),
            ("Bridge built: demon hunt and the Wall", () => { Trips.Far(true); Become("bridge"); Bridge("bridge"); var room = Lodge.Gift(WorldNotes.Bridge); { var b = WorldNotes.Bridge; int x = b.To - 45 * Math.Sign(b.To - b.From); Put(x, b.DeckAt(x)); } Main.dayTime = true; Main.time = 45000;   // where it stands when the bridge is done, and not in his room; two and a half minutes until dark: time for the bed first
                Carry(ItemID.StoneBlock, 150); Carry(ItemID.WoodWall, Carpenter.WallsWanted + 8); Begin(HellRun.With(room)); }),
            ("Wall dead, in hell: Molten Pickaxe", () => { Trips.Far(true); Become("won"); Bridge("fight"); Hardmode(); Carry(ItemID.Pwnhammer); if (!Carpenter.HasBed(P)) { Carry(ItemID.Bed); Carry(ItemID.WoodWall, 60); } Begin(Coffers.Onward().ToArray()); }),
            ("Pickaxe made: altars and the worm", () => { Trips.Far(true); Become("pickaxe"); Hardmode(); Home(); Carry(ItemID.MoltenPickaxe); Carry(ItemID.Pwnhammer); Begin(new IJob[] { new Quest(ItemID.MechanicalWorm) }.Concat(Coffers.Destroyer()).ToArray()); }),
            ("Worm made: chests, dynamite, the Destroyer", () => { Trips.Far(true); Become("worm"); Hardmode(); Home(); Carry(ItemID.MechanicalWorm); Carry(ItemID.MoltenPickaxe); Begin(Coffers.Destroyer()); }),
            ("Everything ready: the Destroyer tonight", Tonight),
        };

        static Player P => Buddy.Me;
        static BotPlayer Bot => P.GetModPlayer<BotPlayer>();
        static int[] Nums(string s) => s.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
        static string[] Row(string step) => (Typical.Lines.FirstOrDefault(l => l.StartsWith("far/" + step + "|")) ?? Typical.Lines.FirstOrDefault(l => l.StartsWith("wall/" + step + "|")))?.Split('|');

        /// <summary>Everything it carries and wears goes, and what it has at this step on average comes instead.</summary>
        internal static void Become(string step)
        {
            var r = Row(step); if (r == null) { BotLog.Write($"practice: no averages for {step} yet, keeps what it has", true); return; }
            for (int i = 0; i < P.inventory.Length; i++) P.inventory[i].TurnToAir(); for (int i = 0; i < P.armor.Length; i++) P.armor[i].TurnToAir(); for (int i = 0; i < P.miscEquips.Length; i++) P.miscEquips[i].TurnToAir();
            if (Main.mouseItem != null) Main.mouseItem.TurnToAir(); for (int i = 0; i < P.buffType.Length; i++) P.buffType[i] = P.buffTime[i] = 0;
            P.statLifeMax = int.Parse(r[2]); P.ConsumedLifeCrystals = Math.Clamp((P.statLifeMax - 100) / 20, 0, 15); P.statManaMax = int.Parse(r[3]); P.statLife = P.statLifeMax; P.dead = false;
            foreach (int a in Nums(r[5])) { var it = new Item(a); P.armor[it.headSlot >= 0 ? 0 : it.bodySlot >= 0 ? 1 : 2] = it; }
            int at = 3; foreach (int a in Nums(r[6])) if (at < 8) P.armor[at++] = new Item(a);
            if (r[7] != "0") P.miscEquips[4] = new Item(int.Parse(r[7]));
            foreach (string q in r[9].Split(',', StringSplitOptions.RemoveEmptyEntries)) { var k = q.Split(':'); Carry(int.Parse(k[0]), int.Parse(k[1])); }
            long c = long.Parse(r[4]); if (c >= 1000000) Carry(ItemID.PlatinumCoin, (int)(c / 1000000)); Carry(ItemID.GoldCoin, (int)(c / 10000 % 100)); Carry(ItemID.SilverCoin, (int)(c / 100 % 100));
            BotLog.Write($"practice: has what {r[1]} test games had at \"{step}\", life {P.statLifeMax}", true);
        }

        /// <summary>At least so many of it in the bag.</summary>
        static void Carry(int type, int count = 1)
        {
            int lack = count - Pack.Count(P, i => i.type == type); if (lack <= 0) return;
            while (lack > 0) { var it = new Item(type); it.stack = Math.Min(lack, it.maxStack); lack -= it.stack; if (Stash.FreeSlots(P) == 0) Stash.TossOne(P); P.GetItem(P.whoAmI, it, GetItemSettings.NPCEntityToPlayerInventorySettings); }
        }

        /// <summary>The bridge as it usually stands: where it starts, which way it goes, how long and how deep. It stands on it afterwards.</summary>
        static void Bridge(string step)
        {
            var r = Row(step) ?? Row("bridge"); int[] b = r == null || r[8] == "" ? new[] { 0, Main.dungeonX > Main.spawnTileX ? -1 : 1, 520, 60 } : Nums(r[8]);
            int dir = b[1], len = Math.Min(b[2], Bosses.WallBridge.Most), from = Math.Clamp(Main.spawnTileX + b[0], 420, Main.maxTilesX - 420), row = Main.UnderworldLayer + b[3];
            if (dir > 0 && from + len > Main.maxTilesX - 300) from = Main.maxTilesX - 300 - len; if (dir < 0 && from - len < 300) from = 300 + len;
            var notes = new int[len + 3]; notes[0] = from; notes[1] = dir; for (int i = 0; i <= len; i++) notes[i + 2] = row;
            for (int i = -6; i <= len; i++)
            {
                int x = from + dir * i;
                for (int y = row - 14; y < row; y++) { var t = Main.tile[x, y]; if (t.HasTile && Main.tileContainer[t.TileType]) continue; t.ClearTile(); t.LiquidAmount = 0; }
                var d = Main.tile[x, row]; d.ClearTile(); d.LiquidAmount = 0; d.HasTile = true; d.TileType = TileID.Stone;
            }
            int lo = Math.Min(from, from + dir * len) - 8, hi = Math.Max(from, from + dir * len) + 8; WorldGen.RangeFrame(lo, row - 16, hi, row + 3);
            WorldNotes.Bridge = Bosses.WallBridge.Unpack(notes); Put(from + dir * 12, row);
            BotLog.Write($"practice: a bridge of {len} from {from}, way {dir}, row {row}", true);
        }

        static void Put(int x, int floor) { P.RemoveAllGrapplingHooks(); P.position = new Vector2(x * 16, floor * 16 - 42); P.velocity = default; P.fallStart = (int)(P.position.Y / 16f); }
        static void Home() { P.RemoveAllGrapplingHooks(); P.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 44); P.velocity = default; P.fallStart = (int)(P.position.Y / 16f); }
        static void Hardmode() { if (!Main.hardMode) WorldGen.StartHardmode(); }

        static void Tonight()
        {
            Trips.Far(true); Become("boxing"); Hardmode(); Home(); Carry(ItemID.MechanicalWorm); if (Pack.Count(P, i => i.type == ItemID.Dynamite) < 60) Carry(ItemID.Dynamite, 75); Carry(ItemID.Chest, 3); if (Pack.FillerCount(P) < 140) Carry(ItemID.DirtBlock, 160);
            if (Main.dayTime && Main.time < 43200 || !Main.dayTime && Main.time > 3600) { Main.dayTime = true; Main.time = 43200; }   // three minutes until dark
            Begin(new Bosses.DestroyerFight());
        }

        static void Begin(params IJob[] jobs)
        {
            Bot.Start(new ColumnGoal(Runner.Where(P).X, 100000)); Bot.Gear = null;
            foreach (var j in jobs) Bot.Later.Enqueue(j);
            BotLog.Write("practice: jumped ahead, with gifts. Not a real run.", true);
        }
    }
}
