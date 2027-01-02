using System; using System.Collections.Generic; using Microsoft.Xna.Framework; using Terraria;
namespace TerraBot.Core
{
    /// <summary>
    /// Branden's idea (2 January): before going somewhere, tally up who is there. What a hit costs through the armor, how long each takes to die from the bow in the bag, and what that leaves of the life it has right now.
    /// Only what is on the screen counts.
    /// </summary>
    public static class Toll
    {
        /// <summary>Life it costs to get past this one: a hit on meeting it, and one more for every two and a half seconds it takes to kill, eight seconds at most (then it has run away or is dead).</summary>
        public static float Of(Player p, NPC n) => Math.Max(1f, n.damage - p.statDefense * 0.5f) * (0.6f + Math.Min(8f, Fighter.Long(p, n)) / 2.5f);
        static bool Counts(Player p, NPC n) => !n.friendly && n.damage > 0 && !n.boss && !n.dontTakeDamage && !n.CountsAsACritter && (n.realLife < 0 || n.realLife == n.whoAmI) && Math.Abs(n.Center.X - p.Center.X) < 960f && Math.Abs(n.Center.Y - p.Center.Y) < 540f;
        /// <summary>For the planner: where they are, whether walls stop them, and what a step next to each is worth in ticks.</summary>
        public static List<(Point At, bool Ghost, float Price)> List(Player p)
        {
            var l = new List<(Point, bool, float)>(); if (Tune.Tally <= 0f) return l;
            foreach (NPC n in Main.ActiveNPCs) if (Counts(p, n)) { float part = Math.Min(1.5f, Of(p, n) / Math.Max(20f, p.statLife)); if (part > 0.12f) l.Add((new Point((int)(n.Center.X / 16f), (int)(n.Center.Y / 16f)), n.noTileCollide, Tune.Tally * part / 16f)); }
            return l;
        }
        /// <summary>What a step to there costs because of them.</summary>
        public static float At(List<(Point At, bool Ghost, float Price)> l, Spot s)
        {
            float c = 0f; foreach (var f in l) { int dx = Math.Abs(f.At.X - s.X), dy = Math.Abs(f.At.Y - (s.Y - 1)); if (dx <= 8 && dy <= 6 && (f.Ghost || Open(f.At.X, f.At.Y, s.X, s.Y - 1))) c += f.Price; } return c;
        }
        static bool Open(int x, int y, int a, int b) { int n = Math.Max(Math.Abs(a - x), Math.Abs(b - y)); for (int k = 1; k < n; k++) { int c = x + (a - x) * k / n, d = y + (b - y) * k / n; if (!Grid.InBounds(c, d) || Grid.Solid(c, d) && !Grid.Platform(c, d)) return false; } return true; }
        /// <summary>All of them together within forty tiles, in life.</summary>
        public static float Near(Player p) { float t = 0f; foreach (NPC n in Main.ActiveNPCs) if (Counts(p, n) && Vector2.DistanceSquared(n.Center, p.Center) < 640f * 640f) t += Of(p, n); return t; }
    }
}
