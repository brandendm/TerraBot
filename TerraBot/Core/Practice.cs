using Microsoft.Xna.Framework;
using System;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Jumps to a later point of the run, to watch or test it without the hour before. Gives what a run usually has by then, never better.
    /// This is a gift, not play: such a run is no full run, has no clock and counts for nothing. It changes the world and the character for good.
    /// </summary>
    public static class Practice
    {
        public static readonly (string Name, Action Jump)[] Points =
        {
            ("Caves done: houses and shopping", Shopping),
            ("Shopping done: down to hell", Hell),
            ("Wall dead, in hell: Molten Pickaxe", AfterTheWall),
            ("Pickaxe made: altars and the worm", Altars),
            ("Worm made: box and the Destroyer", Destroyer),
        };

        static Player P => Main.LocalPlayer;
        static BotPlayer Bot => P.GetModPlayer<BotPlayer>();

        static void Give(int type, int count = 1)
        {
            int lack = count - Pack.Count(P, i => i.type == type); if (lack <= 0) return;
            if (Stash.FreeSlots(P) == 0) Stash.TossOne(P);
            P.GetItem(P.whoAmI, new Item(type, lack), GetItemSettings.NPCEntityToPlayerInventorySettings);
        }

        /// <summary>What it has on leaving the caves.</summary>
        static void Caves()
        {
            int[] set = { ItemID.SilverHelmet, ItemID.SilverChainmail, ItemID.SilverGreaves };
            for (int i = 0; i < 3; i++) { var it = new Item(set[i]); if (P.armor[i].defense < it.defense) P.armor[i] = it; }
            if (P.miscEquips[4].IsAir) P.miscEquips[4] = new Item(ItemID.GrapplingHook);
            if (P.statLifeMax < 200) { P.statLifeMax = 200; P.ConsumedLifeCrystals = 5; } P.statLife = P.statLifeMax2;
            Give(ItemID.PlatinumPickaxe); Give(ItemID.PlatinumBow); Give(ItemID.PlatinumAxe); Give(ItemID.MagicMirror); Give(ItemID.WoodenArrow, 900); Give(ItemID.StoneBlock, 300); Give(ItemID.Torch, 60); Give(ItemID.Wood, 150); Give(ItemID.HealingPotion, 6);
        }

        static void Begin(params IJob[] jobs)
        {
            Bot.Start(new ColumnGoal(Runner.Where(P).X, 100000)); Bot.Gear = null;
            foreach (var j in jobs) Bot.Later.Enqueue(j);
            BotLog.Write("practice: jumped ahead, with gifts. Not a real run.", true);
        }

        static void Hardmode() { if (!Main.hardMode) WorldGen.StartHardmode(); NPC.downedBoss1 = true; }

        static void Home() { P.position = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 44); P.velocity = default; P.fallStart = (int)(P.position.Y / 16f); }

        static void Shopping()
        {
            Trips.PastTheWall(); Caves(); Give(ItemID.GoldCoin, 10); Give(ItemID.Bomb, 3);
            var rest = Bot.Later.Where(j => j is not (Caver or Ahead or Bosses.EyeFight)).ToArray(); Begin(rest);
        }

        static void Hell()
        {
            Trips.Far(true); Caves(); Give(ItemID.Dynamite, 60); Give(ItemID.Obsidian, 24); Give(ItemID.Bed); Give(ItemID.WoodWall, 90); Begin(new HellRun());
        }

        static void AfterTheWall()
        {
            Trips.Far(true); Caves(); Hardmode(); Give(ItemID.Pwnhammer); Give(ItemID.Dynamite, 25); Give(ItemID.Obsidian, 24);
            if (Ledge() is Point at) { P.position = new Vector2(at.X * 16, at.Y * 16 - 42); P.velocity = default; P.fallStart = (int)(P.position.Y / 16f); }
            Begin(Coffers.Onward().ToArray());
        }

        static void Altars()
        {
            Trips.Far(true); Caves(); Hardmode(); Home(); Give(ItemID.MoltenPickaxe); Give(ItemID.Pwnhammer); Give(ItemID.Dynamite, 10);
            Begin(new IJob[] { new Quest(ItemID.MechanicalWorm) }.Concat(Coffers.Destroyer()).ToArray());
        }

        static void Destroyer()
        {
            Trips.Far(true); Caves(); Hardmode(); Home(); Give(ItemID.MoltenPickaxe); Give(ItemID.Pwnhammer); Give(ItemID.PalladiumRepeater); Give(ItemID.MechanicalWorm); Give(ItemID.Dynamite, 80); Give(ItemID.Chest, 3); Give(ItemID.DirtBlock, 160);
            if (Main.dayTime && Main.time < 43200) Main.time = 43200;   // three minutes until dark
            else if (!Main.dayTime && Main.time > 3600) { Main.dayTime = true; Main.time = 43200; }
            Begin(new Bosses.DestroyerFight());
        }

        /// <summary>Somewhere in hell with a floor, room to stand and no lava close by.</summary>
        static Point? Ledge()
        {
            for (int d = 0; d < Main.maxTilesX / 3; d++)
                foreach (int s in new[] { 1, -1 })
                {
                    int x = Main.maxTilesX / 2 + s * d;
                    for (int y = Main.UnderworldLayer + 25; y < Main.maxTilesY - 30; y++)
                    {
                        bool ok = true;
                        for (int i = -4; i <= 5 && ok; i++) { ok = Grid.Blocks(x + i, y) && Main.tile[x + i, y].TileType != TileID.Hellstone; for (int k = 1; k <= 6 && ok; k++) ok = !Grid.Blocks(x + i, y - k) && Main.tile[x + i, y - k].LiquidAmount == 0; }
                        if (ok) return new Point(x, y);
                    }
                }
            return null;
        }
    }
}
