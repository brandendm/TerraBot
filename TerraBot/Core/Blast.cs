using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>What a bomb really takes, by the game's own rule (Projectile.ExplodeTiles): every block nearer than 4 (dynamite 7) to the upper left corner of the bomb. Not a square, and not the reach of an arm.</summary>
    public static class Blast
    {
        public static int Radius(int item) => item is ItemID.Dynamite or ItemID.StickyDynamite ? 7 : 4;
        /// <summary>Where the corner of one lies that is dropped at the feet of somebody standing there: bombs are 22 across, they stay on the floor.</summary>
        static Vector2 Corner(Spot s) => new(s.X + 1f - 11f / 16f, s.Y + 1f - 22f / 16f);
        public struct Look { public int Ore, Lava, Floor; }

        /// <summary>Ore it takes, lava that would come down on it, and whether the floor goes from under one's way back.</summary>
        public static Look At(Spot s, int radius, Func<int, bool> want)
        {
            var o = new Look(); Vector2 c = Corner(s); for (int x = (int)c.X - radius - 1; x <= c.X + radius + 2; x++) for (int y = (int)c.Y - radius - 2; y <= c.Y + radius + 1; y++)
            {
                if (!Grid.InBounds(x, y)) continue; float d = (float)Math.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)); Tile t = Main.tile[x, y];
                if (d < radius) { if (t.HasTile && want(t.TileType)) o.Ore++; }
                // Whatever lies on the rim, level with the knees or higher, runs into the hole.
                if (d < radius + 1.5f && y <= s.Y && t.LiquidAmount > 0 && t.LiquidType == LiquidID.Lava) { int up = 0; while (up < 6 && Main.tile[x, y - up - 1].LiquidAmount > 0) up++; o.Lava += 1 + up; }
            }
            return o;
        }
        static bool Firm(int x, int y) => Grid.InBounds(x, y) && Grid.Solid(x, y + 1) && Grid.Solid(x + 1, y + 1) && !Grid.Platform(x, y + 1) && !Grid.Platform(x + 1, y + 1);
        static bool Fits(int x, int y) { for (int i = 0; i < 2; i++) for (int h = 0; h < 3; h++) if (Grid.BadLiquid(x + i, y - h) || Grid.Blocks(x + i, y - h) && Main.tile[x + i, y - h].TileType is TileID.Hellstone) return false; return true; }

        /// <summary>The place around this ore where a stick takes the most and no lava comes down; null if there is none worth it. Digging one's way there costs, standing free is best.</summary>
        public static (Spot At, int Ore, int Item)? Best(Point vein, Spot here, Func<int, bool> want, bool bomb, bool stick, HashSet<Point> not)
        {
            (Spot, int, int)? best = null; float top = 0f; foreach (int item in new[] { bomb ? ItemID.Bomb : 0, stick ? ItemID.Dynamite : 0 })
            {
                if (item == 0) continue; int r = Radius(item); for (int x = vein.X - r - 1; x <= vein.X + r + 1; x++) for (int y = vein.Y - r - 1; y <= vein.Y + r + 1; y++)
                {
                    if (!Firm(x, y) || !Fits(x, y) || not.Contains(new Point(x, y))) continue; var s = new Spot(x, y); var l = At(s, r, want); if (l.Ore < 2 || l.Lava > 0) continue; int walls = 0; for (int i = 0; i < 2; i++) for (int h = 0; h < 3; h++) if (Grid.Blocks(x + i, y - h)) walls++;
                    // Three pieces to a bar. A stick of dynamite is worth about two and a half bombs.
                    float v = l.Ore / (item == ItemID.Dynamite ? 2.5f : 1f) - walls * 0.35f - (Math.Abs(x - here.X) + Math.Abs(y - here.Y) * 1.6f) * 0.06f; if (best == null || v > top) { top = v; best = (s, l.Ore, item); }
                }
            }
            return best;
        }
    }
}
