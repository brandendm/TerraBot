using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>Where it has been, and what kind of land it saw there.</summary>
    public class Atlas
    {
        const int Wide = 40; readonly Dictionary<(Place, int), (Spot At, int Much)> seen = new(); readonly HashSet<(Place, int)> dry = new(); readonly HashSet<int> walked = new();
        /// <summary>The last step went somewhere new.</summary>
        public bool New { get; private set; } int fresh;

        public static Layer LayerOf(int y) => y < Main.worldSurface ? Layer.Surface : y <= Main.rockLayer + 5 ? Layer.Under : y < Main.maxTilesY - 200 ? Layer.Cavern : Layer.Hell;

        public void Note(Player p, Spot here)
        {
            New = walked.Add(here.X / Wide); if (New) fresh = 3; else if (fresh > 0) { fresh--; New = true; }
            var m = Main.SceneMetrics; Layer l = LayerOf(here.Y);
            void See(Biome b, bool zone, int much) { if (!zone) return; var k = (new Place(b, l), here.X / Wide); if (!seen.TryGetValue(k, out var v) || much > v.Much) seen[k] = (here, much); }
            See(Biome.Evil, p.ZoneCorrupt || p.ZoneCrimson, Math.Max(m.EvilTileCount, m.BloodTileCount)); See(Biome.Hallow, p.ZoneHallow, m.HolyTileCount); See(Biome.Jungle, p.ZoneJungle, m.JungleTileCount); See(Biome.Snow, p.ZoneSnow, m.SnowTileCount);
            See(Biome.Desert, p.ZoneDesert || p.ZoneUndergroundDesert, m.SandTileCount); See(Biome.Dungeon, p.ZoneDungeon, m.DungeonTileCount); See(Biome.Ocean, p.ZoneBeach, 1);
        }

        public bool IsDry(Place at, int x) => dry.Contains((at, x / Wide));
        public void Dry(Place at, int x) { for (int d = -1; d <= 1; d++) dry.Add((at, x / Wide + d)); BotLog.Write($"nothing of {at} around {x}"); }
        /// <summary>The best spot of this kind it knows: near, and much of it.</summary>
        public bool Best(Place at, Spot here, out Spot to) => Pick(k => k == at, at, here, out to);
        /// <summary>The same land at another depth: what lies below or above is likely the same.</summary>
        public bool Above(Place at, Spot here, out Spot to) => Pick(k => k.B == at.B && k.L != at.L, at, here, out to);
        bool Pick(Func<Place, bool> which, Place at, Spot here, out Spot to)
        {
            to = default; float best = -1e9f; foreach (var ((k, b), v) in seen) { if (!which(k) || dry.Contains((at, b))) continue; float s = Math.Min(v.Much, 1500) * 0.15f - Math.Abs(v.At.X - here.X); if (s > best) { best = s; to = v.At; } } return best > -1e9f;
        }

        /// <summary>The nearest stretch it hasn't been to; -1 if there is none left.</summary>
        public int Edge(int x, ref int dir)
        {
            int left = x / Wide, right = left, lo = 440 / Wide, hi = (Main.maxTilesX - 440) / Wide; while (left > lo && walked.Contains(left)) left--; while (right < hi && walked.Contains(right)) right++;
            bool l = left > lo, r = right < hi; if (!l && !r) return -1;
            int dl = l ? x / Wide - left : 9999, dr = r ? right - x / Wide : 9999; if (Math.Abs(dl - dr) > 3 || dl == 9999 || dr == 9999) dir = dl < dr ? -1 : 1; return dir < 0 ? left * Wide : right * Wide;
        }
        public void Forget() { walked.Clear(); dry.Clear(); }
    }
}
