using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace TerraBot.Core
{
    /// <summary>
    /// What it has built in this world and the way to it, saved with the world. Without this a reload means a second village and a second bridge.
    /// Worlds from before there were notes: what is standing there is recognised by its shape.
    /// </summary>
    public class WorldNotes : ModSystem
    {
        /// <summary>The bridge being built or finished last. Null once it is given up on.</summary>
        public static Bosses.WallBridge Bridge;
        /// <summary>The way down to hell.</summary>
        public static List<Point> Way = new();
        public static bool Camped;

        public override void ClearWorld()
        {
            Bridge = null; Way = new(); Camped = false; Molten.Forges.Clear();
            Village.Site = default; Village.Standing = false; Village.Rooms = Village.Want;
        }

        public override void SaveWorldData(TagCompound tag)
        {
            if (Village.Standing) tag["village"] = new[] { Village.Site.X, Village.Site.Y, Village.Rooms };
            if (Bridge is { Length: > 30 } b) { tag["bridge"] = b.Notes(); tag["camped"] = Camped; }
            if (Molten.Forges.Count > 0) tag["forges"] = Molten.Forges.SelectMany(q => new[] { q.X, q.Y }).ToArray();
            if (Way.Count > 0) tag["way"] = Way.SelectMany(q => new[] { q.X, q.Y }).ToArray();
        }

        public override void LoadWorldData(TagCompound tag)
        {
            var v = tag.GetIntArray("village");
            if (v.Length == 3) { Village.Site = new Point(v[0], v[1]); Village.Rooms = v[2]; Village.Standing = true; }
            var b = tag.GetIntArray("bridge");
            if (b.Length > 33) { Bridge = Bosses.WallBridge.Unpack(b); Camped = tag.GetBool("camped"); }
            var f = tag.GetIntArray("forges"); for (int i = 0; i + 1 < f.Length; i += 2) Molten.Forges.Add(new Point(f[i], f[i + 1]));
            var w = tag.GetIntArray("way");
            for (int i = 0; i + 1 < w.Length; i += 2) Way.Add(new Point(w[i], w[i + 1]));
        }

        /// <summary>The bridge of an earlier session, if enough of it still stands.</summary>
        public static Bosses.WallBridge OldBridge()
        {
            if (Bridge != null)
            {
                int there = 0, lo = Math.Min(Bridge.From, Bridge.To), hi = Math.Max(Bridge.From, Bridge.To);
                for (int x = lo; x <= hi; x++) if (Grid.InBounds(x, Bridge.DeckAt(x)) && Grid.Support(x, Bridge.DeckAt(x))) there++;
                if (there > (hi - lo) * 0.85f) return Bridge;
                BotLog.Write($"the old bridge is in ruins, {there} of {hi - lo} left", true); Bridge = null;
            }
            return Bridge = Seek();
        }

        static bool Mine(int x, int y) => Grid.Solid(x, y) && Main.tile[x, y].TileType is TileID.Stone or TileID.Dirt or TileID.Mud or TileID.ClayBlock or TileID.Sand or TileID.Sandstone or TileID.HardenedSand or TileID.Ebonstone or TileID.Crimstone or TileID.SnowBlock or TileID.IceBlock or TileID.Granite or TileID.Marble or TileID.Silt && Grid.Solid(x, y);
        static bool Free(int x, int y) => !Grid.Blocks(x, y - 1) && !Grid.Blocks(x, y - 2) && !Grid.Blocks(x, y - 3);
        static bool Deck(int x, int y) => Grid.Support(x, y) && Free(x, y);

        /// <summary>A long level row of plain blocks in the open air of hell: nothing but a bridge looks like that.</summary>
        static Bosses.WallBridge Seek()
        {
            var seen = new HashSet<Point>(); int[] best = null; int from = 0;
            for (int y = Main.UnderworldLayer + 5; y < Main.maxTilesY - 60; y++)
                for (int x = 330; x < Main.maxTilesX - 330; x++)
                {
                    if (!Mine(x, y) || !Free(x, y) || Grid.Solid(x, y + 1) || seen.Contains(new Point(x, y))) continue;
                    // Along the top to the right, a step up or down at a time. Cut off where lava lies on it.
                    var row = new List<int>(); int cy = y, own = 0, ownAt = 0;
                    for (int cx = x; cx < Main.maxTilesX - 330 && row.Count <= Bosses.WallBridge.Most; cx++)
                    {
                        if (Deck(cx, cy)) { } else if (Deck(cx, cy - 1)) cy--; else if (Deck(cx, cy + 1)) cy++;
                        else if (!(Deck(cx + 1, cy) || Deck(cx + 2, cy))) break;
                        if (Grid.BadLiquid(cx, cy - 1)) break;
                        row.Add(cy); seen.Add(new Point(cx, cy));
                        if (Mine(cx, cy) && !Grid.Solid(cx, cy + 2)) { own++; ownAt = row.Count; }
                    }
                    if (ownAt < 100 || own < ownAt * 0.6f || best != null && ownAt <= best.Length) continue;
                    best = row.Take(Math.Min(ownAt, Bosses.WallBridge.Most + 1)).ToArray(); from = x;
                }
            if (best == null) return null;
            bool right = from + best.Length / 2 < Main.maxTilesX / 2;   // built toward the middle
            if (!right) Array.Reverse(best);
            BotLog.Write($"found an old bridge of {best.Length} tiles from {from} to {from + best.Length - 1}", true);
            return Bosses.WallBridge.Unpack(new[] { right ? from : from + best.Length - 1, right ? 1 : -1 }.Concat(best).ToArray());
        }

        /// <summary>Is the village still there? Then it doesn't need another one.</summary>
        public static bool HasVillage()
        {
            if (!Village.Standing) FindVillage();
            if (!Village.Standing) return false;
            int n = Village.Count();
            if (n > 0) return true;
            BotLog.Write("nothing left of the old village", true); Village.Standing = false; Village.Site = default; Village.Rooms = Village.Want;
            return false;
        }

        /// <summary>Workbenches in a row, one to a room.</summary>
        static void FindVillage()
        {
            bool Bench(int x, int y) => Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.WorkBenches && Main.tile[x, y].TileFrameX % 36 == 0;
            for (int x = Main.spawnTileX - 420; x < Main.spawnTileX + 420; x++)
                for (int y = Main.spawnTileY - 90; y < Main.spawnTileY + 90; y++)
                {
                    if (!Bench(x, y)) continue;
                    int n = 1; while (n < Village.Want && Bench(x + n * Village.Step, y)) n++;
                    if (n < 2) continue;
                    Village.Site = new Point(x - 2, y + 1); Village.Rooms = n; Village.Standing = true;
                    BotLog.Write($"found the old village at {Village.Site}, {n} rooms", true);
                    return;
                }
        }
    }
}
