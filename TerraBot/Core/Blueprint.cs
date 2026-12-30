using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Something to fetch, and how much of it is missing.</summary>
    public class Errand { public Way Way; public int Missing; public string Name => Way.How == How.Altar ? "altars" : Way.How == How.Sticks ? "dynamite" : Lang.GetItemNameValue(Way.Item); }

    /// <summary>Works back from what is wanted, with what is in the bag, to what can be done now.</summary>
    public class Blueprint
    {
        public readonly List<Errand> Fetch = new(); public readonly List<(Recipe R, int Times)> Craft = new(); public readonly HashSet<int> Used = new(); public float Seconds;
        class State { public Dictionary<int, int> Bag; public List<Errand> Fetch = new(); public List<(Recipe, int)> Craft = new(); public HashSet<int> Stations = new(); public int Pick, Altars; public State Copy() => new() { Bag = new(Bag), Fetch = new(Fetch), Craft = new(Craft), Stations = new(Stations), Pick = Pick, Altars = Altars }; }
        static readonly Way Shop = new() { How = How.Sticks, Item = ItemID.Dynamite, At = new(Biome.Any, Layer.Surface), Each = 15f };
        int budget = 6000, sticks; bool hammer, rich;
        /// <summary>Looking for one to work at, not for one to take along.</summary>
        static readonly Way Forge = new() { How = How.Mine, Item = ItemID.Hellforge, Tiles = new[] { (int)TileID.Hellforge }, At = new(Biome.Any, Layer.Hell), Each = 90f };

        public static Blueprint For(Player p, int item, int count, int altars, IEnumerable<int> standing = null)
        {
            Book.Refresh(); var b = new Blueprint(); var s = new State { Bag = new(), Altars = altars };
            for (int i = 0; i < 58; i++) { Item it = p.inventory[i]; if (it.IsAir) continue; s.Bag[it.type] = s.Bag.GetValueOrDefault(it.type) + it.stack; s.Pick = Math.Max(s.Pick, it.pick); if (it.hammer >= 80) b.hammer = true; if (it.type is ItemID.Dynamite or ItemID.Bomb) b.sticks += it.stack; }
            if (standing != null) foreach (int t in standing) foreach (int m in Book.Makers(t).Take(1)) s.Bag[m] = s.Bag.GetValueOrDefault(m) + 1;   // put down, not gone
            b.rich = Market.Worth(p) >= 12000 && (NPC.AnyNPCs(NPCID.Demolitionist) || Main.hardMode);
            b.Seconds = b.Want(ref s, item, count, new());
            foreach (var g in s.Fetch.GroupBy(f => (f.Way.How, f.Way.Item, f.Way.At))) b.Fetch.Add(new Errand { Way = g.First().Way, Missing = g.Sum(f => f.Missing) });
            b.Craft.AddRange(s.Craft); foreach (var (r, _) in b.Craft) { b.Used.Add(r.createItem.type); foreach (var need in r.requiredItem) foreach (int a in Book.Alike(r, need.type)) b.Used.Add(a); foreach (int t in r.requiredTile) if (t >= 0) foreach (int e in Book.Same(t)) foreach (int m in Book.Makers(e)) b.Used.Add(m); }
            foreach (var f in b.Fetch) foreach (int t in f.Way.Tiles) foreach (var (i, l) in Book.Ways) if (l.Any(w => w.Tiles.Contains(t))) b.Used.Add(i);
            b.Used.Add(item); return b;
        }

        float Want(ref State s, int item, int n, HashSet<int> path)
        {
            int have = Math.Min(n, s.Bag.GetValueOrDefault(item)); if (have > 0) { s.Bag[item] -= have; n -= have; }
            if (n <= 0) return 0f; if (path.Count > 12 || path.Contains(item) || --budget < 0 || Book.Cost[item] >= Book.Never) return Book.Never;
            path.Add(item); float best = Book.Never; State won = null, at = s;
            if (Book.Ways.TryGetValue(item, out var ways)) foreach (var w in ways.Where(Book.Open).OrderBy(w => w.Each).Take(3))
            {
                State t = s.Copy(); float sec = 60f + w.Each * n;
                if (w.Altars > t.Altars) { if (!hammer) continue; t.Fetch.Insert(0, new Errand { Way = new Way { How = How.Altar, At = new(Biome.Evil, Layer.Under) }, Missing = w.Altars - t.Altars }); sec += 90f * (w.Altars - t.Altars); t.Altars = w.Altars; }
                if (w.Pick > t.Pick && !(Book.Blasts(w) && sticks >= 2 + n / 12))
                {
                    // Dynamite does it as well, if there is money for some.
                    if (Book.Blasts(w) && rich) { t.Fetch.Insert(0, new Errand { Way = Shop, Missing = 2 + n / 6 }); sec += 240f; } else sec += Better(ref t, w.Pick, path);
                }
                t.Fetch.Add(new Errand { Way = w, Missing = n }); if (sec < best) { best = sec; won = t; }
            }
            if (Book.Recipes.TryGetValue(item, out var recipes)) foreach (var r in recipes.OrderBy(q => Rough(q, at)).Take(4))
            {
                State t = s.Copy(); int times = (n + r.createItem.stack - 1) / r.createItem.stack; float sec = 3f;
                foreach (int st in r.requiredTile) if (st >= 0 && !t.Stations.Contains(st))
                {
                    // One that stands in hell will do, once it has seen it.
                    if (st == TileID.Hellforge && !t.Bag.Keys.Any(m => t.Bag[m] > 0 && Book.Same(st).Any(e => Book.Makers(e).Contains(m)))) { if (Molten.Forges.Count == 0) { t.Fetch.Add(new Errand { Way = Forge, Missing = 1 }); sec += 150f; } t.Stations.Add(st); continue; }
                    // At hand, or first that.
                    if (!Book.Same(st).Any(e => Book.Makers(e).Any(m => t.Bag.GetValueOrDefault(m) > 0)))
                    {
                        float top = Book.Never; State ts = null; foreach (int m in Book.Same(st).SelectMany(Book.Makers).OrderBy(m => Book.Cost[m]).Take(2)) { State u = t.Copy(); float x = Want(ref u, m, 1, path); if (x < top) { top = x; ts = u; } }
                        if (ts == null) { sec = Book.Never; break; } sec += top; t = ts;
                    }
                    t.Stations.Add(st);
                }
                if (sec < best) foreach (var need in r.requiredItem)
                {
                    int left = need.stack * times, main = need.type; float low = Book.Never;
                    foreach (int a in Book.Alike(r, need.type)) { int h = Math.Min(left, t.Bag.GetValueOrDefault(a)); if (h > 0) { t.Bag[a] -= h; left -= h; } if (Book.Cost[a] < low) { low = Book.Cost[a]; main = a; } }
                    if (left <= 0) continue;
                    // A group: the usual one, or the one whose parts are in the bag.
                    float top = Book.Never; State ts = null; foreach (int a in Book.Alike(r, need.type).OrderBy(a => Book.Cost[a]).Take(3)) { State u = t.Copy(); float x = Want(ref u, a, left, path); if (x < top) { top = x; ts = u; } }
                    if (ts == null) { sec = Book.Never; break; } sec += top; t = ts; if (sec >= best) break;
                }
                if (sec >= best) continue; int over = times * r.createItem.stack - n; if (over > 0) t.Bag[item] = t.Bag.GetValueOrDefault(item) + over;
                t.Craft.Add((r, times)); best = sec; won = t;
            }
            path.Remove(item); if (won == null) return Book.Never; s = won; return best;
        }

        /// <summary>How much of a recipe is missing, by price.</summary>
        static float Rough(Recipe r, State s)
        {
            float t = 0f; foreach (var need in r.requiredItem) { int have = 0; float low = Book.Never; foreach (int a in Book.Alike(r, need.type)) { have += s.Bag.GetValueOrDefault(a); low = Math.Min(low, Book.Cost[a]); } t += Math.Max(0, need.stack - have) * low; }
            return t;
        }

        float Better(ref State s, int power, HashSet<int> path)
        {
            float best = Book.Never; State won = null;
            foreach (int i in Book.Picks.Where(i => ContentSamples.ItemsByType[i].pick >= power).OrderBy(i => Book.Cost[i]).Take(4)) { State t = s.Copy(); float x = Want(ref t, i, 1, path); if (x < best) { best = x; won = t; } }
            if (won == null) return Book.Never; s = won; s.Pick = power; return best;
        }

        public override string ToString() => $"{Seconds:0}s: fetch {string.Join(", ", Fetch.Select(f => $"{f.Missing} {f.Name} ({f.Way.How} {f.Way.At.B} {f.Way.At.L})"))}; make {string.Join(", ", Craft.Select(c => $"{c.R.createItem.Name} x{c.Times}"))}";
    }
}
