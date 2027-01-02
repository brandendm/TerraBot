using System;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>What the bot knows about tiles. Coordinates are tile coordinates.</summary>
    public static class Grid
    {
        public static bool InBounds(int x, int y) => x > 45 && y > 45 && x < Main.maxTilesX - 45 && y < Main.maxTilesY - 45;

        /// <summary>Blocks the body from every side.</summary>
        public static bool Solid(int x, int y)
        {
            Tile t = Main.tile[x, y];
            return t.HasTile && !t.IsActuated && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
        }

        /// <summary>Can be stood on but passed through from below (platforms and the like).</summary>
        public static bool Platform(int x, int y)
        {
            Tile t = Main.tile[x, y];
            return t.HasTile && !t.IsActuated && Main.tileSolidTop[t.TileType]
                && (TileID.Sets.Platforms[t.TileType] || t.TileFrameY == 0);
        }

        public static bool Through(int x, int y) => Platform(x, y) && TileID.Sets.Platforms[Main.tile[x, y].TileType];

        /// <summary>The last dry ground before the ocean. side -1 is the west coast, 1 the east.</summary>
        public static int Shore(int side)
        {
            int x = side < 0 ? 60 : Main.maxTilesX - 61, dry = 0;
            while (x > 60 - 1 && x < Main.maxTilesX - 60 && Math.Abs(x - Main.maxTilesX / 2) > 200)
            {
                int top = SurfaceY(x);
                bool wet = false;
                for (int k = 1; k <= 4; k++) wet |= Wet(x, top - k);
                dry = wet ? 0 : dry + 1;
                if (dry >= 12) return x;
                x -= side;
            }
            return x;
        }

        public static bool Support(int x, int y) => Solid(x, y) || Platform(x, y);

        /// <summary>Thin ice. It holds whoever walks on it and gives way under whoever falls on it, row after row, without slowing the fall.</summary>
        public static bool Thin(int x, int y) { Tile t = Main.tile[x, y]; return t.HasTile && !t.IsActuated && t.TileType == TileID.BreakableIce; }
        /// <summary>Would stop somebody falling fast.</summary>
        public static bool Catches(int x, int y) => Support(x, y) && !(Tune.Footing > 0f && Thin(x, y));
        /// <summary>
        /// Rows from the feet down to what it is going to land on, 99 if that is further than asked, 0 if water breaks the fall first.
        /// Water under one foot only is a puddle in a hole: the other foot hits the ground.
        /// </summary>
        public static int Ground(int l, int r, int foot, int most)
        {
            for (int k = 1; k <= most; k++)
            {
                bool hit = false, wet = false, dry = false;
                for (int x = l; x <= r; x++) { if (Catches(x, foot + k) || BadLiquid(x, foot + k)) hit = true; else if (Wet(x, foot + k)) wet = true; else dry = true; }
                if (Tune.Footing > 0f ? wet && !hit && !dry : wet) return 0;
                if (hit) return k;
            }
            return 99;
        }

        /// <summary>Has to be mined before the body can pass: solid tiles, and cobwebs, which trap you.</summary>
        public static bool Blocks(int x, int y)
        {
            Tile t = Main.tile[x, y];
            if (!t.HasTile || t.IsActuated) return false;
            return t.TileType == TileID.Cobweb || (Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]);
        }

        public static bool Lava(int x, int y)
        {
            Tile t = Main.tile[x, y];
            return t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava;
        }

        /// <summary>Shimmer drops you through the floor, so it is treated like lava.</summary>
        /// <summary>Lava that hurts right now. The game's own mark is off in a shallow puddle although it burns all the same: one stood in it until it was dead.</summary>
        public static bool InLava(Player p) => p.lavaWet || Tune.Puddle > 0f && !p.lavaImmune && Collision.LavaCollision(p.position, p.width, p.height);
        public static bool BadLiquid(int x, int y)
        {
            Tile t = Main.tile[x, y];
            return t.LiquidAmount > 0 && (t.LiquidType == LiquidID.Lava || t.LiquidType == LiquidID.Shimmer);
        }

        public static bool Wet(int x, int y) => Main.tile[x, y].LiquidAmount > 60;

        /// <summary>The game drowns you if there is any water at all in the row your head is in.</summary>
        public static bool Damp(int x, int y) => Main.tile[x, y].LiquidAmount > 0;   // a film of water at head height is enough to drown in
        /// <summary>The game's own answer, for where the body really is: on a slope or a half block it stands lower than the grid says.</summary>
        public static bool HeadUnder(Player p) => Collision.DrownCollision(p.position, p.width, p.height, p.gravDir);
        public static bool HeadUnder(int col, int feet) => Damp(col, feet - 2) || Damp(col + 1, feet - 2);

        /// <summary>Hurts to touch: spikes, thorns, hot tiles.</summary>
        public static bool Hurts(int x, int y)
        {
            Tile t = Main.tile[x, y];
            if (!t.HasTile || t.IsActuated) return false;
            switch (t.TileType)
            {
                case TileID.Spikes: case TileID.WoodenSpikes: case TileID.Meteorite:
                case TileID.Hellstone: case TileID.CorruptThorns: case TileID.JungleThorns:
                case TileID.CrimsonThorns: case TileID.Cactus: case TileID.RollingCactus:
                case TileID.PressurePlates: case TileID.LandMine:   // traps
                case TileID.WeightedPressurePlate: case TileID.ProjectilePressurePad: case TileID.Detonator: case TileID.GeyserTrap:
                    return true;
            }
            return false;
        }

        static bool Rolls(int type) => TileID.Sets.Boulders[type];
        static bool Falls(int type) => TileID.Sets.Falling[type];

        /// <summary>Ticks needed to mine a tile, or -1 if it can't or shouldn't be mined.</summary>
        public static int DigTicks(int x, int y, int pick, int useTime)
        {
            if (!InBounds(x, y) || pick <= 0 || Village.Home(x, y) || HellRun.Deck(x, y) || Camp.Kept.Contains(x, y)) return -1;
            Tile t = Main.tile[x, y];
            int type = t.TileType;
            if (type == TileID.Cobweb) return useTime;
            if (type != TileID.ClosedDoor && Main.tileFrameImportant[type] && !Main.tileSolid[type]) return -1;
            if (Main.tileContainer[type]) return -1;
            if (Main.tileDungeon[type] && !NPC.downedBoss3 && y > Main.worldSurface) return -1;   // behind it the Dungeon Guardian, one touch is death

            // Tiles held in place by a tree, chest or altar standing on them.
            if (!WorldGen.CanKillTile(x, y)) return -1;
            Tile up = Main.tile[x, y - 1];
            // Boulders roll the moment they, or what they rest on, are mined.
            if (Rolls(type) || up.HasTile && Rolls(up.TileType)) return -1;
            // Liquid sitting next to it would pour in.
            if (Lava(x, y - 1) || Lava(x - 1, y) || Lava(x + 1, y)) return -1;

            int dmg = PickDamage(type, x, y, pick);
            if (dmg <= 0) return -1;
            int ticks = (int)Math.Ceiling(100.0 / dmg) * useTime;

            // Sand above keeps falling into the hole.
            if (up.HasTile && Falls(up.TileType))
                for (int k = 1; k < 12 && Main.tile[x, y - k].HasTile && Falls(Main.tile[x, y - k].TileType); k++)
                    ticks += useTime;
            return ticks;
        }

        /// <summary>Same numbers as the game's own Player.GetPickaxeDamage, for the tiles that matter.</summary>
        public static int PickDamage(int type, int x, int y, int pick)
        {
            if (Main.tileNoFail[type]) return 100;
            if (type >= TileID.Count) return pick;
            if (TileID.Sets.CanBeDugByShovel[type] && pick >= 50) return 100;
            int need = 0;
            switch (type)
            {
                case TileID.Chlorophyte: need = 200; break;
                case TileID.Ebonstone: case TileID.Crimstone: case TileID.Pearlstone: case TileID.Hellstone: case TileID.Hellforge: need = 65; break;
                case TileID.Meteorite: need = 50; break;
                case TileID.Demonite: case TileID.Crimtane: need = y > Main.worldSurface ? 55 : 0; break;
                case TileID.Obsidian: need = 55; break;
                case TileID.LihzahrdBrick: case TileID.LihzahrdAltar: case TileID.Traps: need = 210; break;
                case TileID.Cobalt: case TileID.Palladium: need = 100; break;
                case TileID.Mythril: case TileID.Orichalcum: need = 110; break;
                case TileID.Adamantite: case TileID.Titanium: need = 150; break;
            }
            if (Main.tileDungeon[type] && y > Main.worldSurface) need = 100;
            if (pick < need) return 0;

            int dmg = pick;
            if (Main.tileDungeon[type]) dmg = pick / 2;
            switch (type)
            {
                case TileID.Ebonstone: case TileID.Crimstone: case TileID.Pearlstone: case TileID.Hellstone:
                case TileID.Cobalt: case TileID.Palladium: dmg = pick / 2; break;
                case TileID.Spikes: case TileID.WoodenSpikes: dmg = pick * 2; break;
                case TileID.LihzahrdBrick: case TileID.Adamantite: case TileID.Titanium: dmg = pick / 4; break;
                case TileID.Mythril: case TileID.Orichalcum: dmg = pick / 3; break;
                case TileID.Chlorophyte: dmg = pick / 5; break;
                case TileID.Dirt: case TileID.SnowBlock: case TileID.ClayBlock: case TileID.Sand: case TileID.Ash:
                case TileID.Mud: case TileID.Silt: case TileID.Slush: case TileID.HardenedSand: dmg = pick * 2; break;
            }
            return dmg;
        }

        /// <summary>First solid row below the sky in this column (trees and plants ignored).</summary>
        public static int SurfaceY(int x)
        {
            x = Math.Clamp(x, 46, Main.maxTilesX - 47);
            int limit = Main.maxTilesY - 50;
            int y = 60;
            while (y < limit)
            {
                if (Solid(x, y))
                {
                    // Ignore floating islands: they have open sky again underneath.
                    if (y > Main.worldSurface * 0.45 || Solid(x, y + 60)) return y;
                }
                y++;
            }
            return limit;
        }
    }
}
