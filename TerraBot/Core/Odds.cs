using System; using System.Collections.Generic; using Microsoft.Xna.Framework; using Terraria;
namespace TerraBot.Core
{
    /// <summary>
    /// Branden's wish (2 January): before it fights, a sum. Seconds to kill = life / (damage of bow and arrow - half the armor) x swing time. A hit = damage - half of its own armor.
    /// What it costs = hits until the thing is dead (Toll.Of); odds = that for everybody close, against the life it has now. Small: kill it first. Too much: get away. In between: go on as before.
    /// </summary>
    public class Odds
    {
        public enum Say { Carry, Fight, Leave }
        public Say Now { get; private set; } public int Away { get; private set; } public float Cost { get; private set; }
        /// <summary>What it really cost against what Toll says: 278 meetings in one game, 41 life against 108 on average, and in the right order (said under 15: 2, 150 to 300: 77, over 300: 148).</summary>
        const float True = 0.4f;
        int until; public static int Fights, Leaves;
        static bool Counts(Player p, NPC n, float r) => !n.friendly && n.damage > 0 && !n.boss && !n.dontTakeDamage && !n.CountsAsACritter && !n.townNPC && (n.realLife < 0 || n.realLife == n.whoAmI) && Vector2.Distance(n.Center, p.Center) < r && (n.noTileCollide || Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height));
        public void Tick(Player p)
        {
            Meet(p); if (Tune.Odds <= 0f || !Main.hardMode) { Now = Say.Carry; Away = 0; return; }
            int t = (int)Main.GameUpdateCount; if (t % 6 != 0) return; float c = 0f, pull = 0f; bool any = false, boss = false;
            foreach (NPC n in Main.ActiveNPCs) { boss |= n.boss; if (!Counts(p, n, 480f)) continue; any = true; float k = Toll.Of(p, n) * True; c += k; pull += k * Math.Sign(p.Center.X - n.Center.X); }
            Cost = c; if (!any || boss) { if (t > until) { Now = Say.Carry; Away = 0; } return; }
            float part = c / Math.Max(1f, p.statLife); Say s = part > Tune.Odds ? Say.Leave : part < Tune.Odds * 0.4f ? Say.Fight : Say.Carry;
            if (Now == Say.Leave && s != Say.Leave && t < until) return;   // not back and forth
            if (s == Say.Leave) { int d = pull >= 0f ? 1 : -1; if (Now != Say.Leave || t > until) { if (!Free(p, d) && Free(p, -d)) d = -d; Away = d; until = t + 90; Leaves++; if (Leaves < 60 || Leaves % 20 == 0) BotLog.Write($"odds {part:0.0}: {c:0} life it would cost, it has {p.statLife}, leaves {(d < 0 ? "left" : "right")}"); } }
            else { Away = 0; if (s == Say.Fight && Now != Say.Fight) Fights++; }
            Now = s;
        }
        /// <summary>Six steps that way without a wall it can't get over, and no lava.</summary>
        static bool Free(Player p, int d)
        {
            Spot s = Runner.Where(p); for (int k = 1; k <= 6; k++) { int x = s.X + d * k + (d > 0 ? 1 : 0), open = 0; for (int y = s.Y; y > s.Y - 7 && open < 3; y--) open = !Grid.InBounds(x, y) ? 0 : Grid.Solid(x, y) && !Grid.Platform(x, y) ? 0 : open + 1; if (open < 3) return false; for (int y = s.Y - 1; y < s.Y + 5; y++) if (Grid.BadLiquid(x, y)) return false; } return true;
        }
        // ---- does the sum hold? every meeting written down: what it said, what it was ----
        sealed class One { public int Type, Life, From, Seen; public float Said, Took, Secs; } readonly Dictionary<int, One> met = new();
        void Meet(Player p)
        {
            if (!Main.hardMode || Tune.OddsLog <= 0f) return; int t = (int)Main.GameUpdateCount; if (t % 5 != 0) return;
            foreach (NPC n in Main.ActiveNPCs) if (Counts(p, n, 480f)) { if (!met.TryGetValue(n.whoAmI, out var o) || o.Type != n.type) met[n.whoAmI] = o = new One { Type = n.type, From = t, Said = Toll.Of(p, n) * True, Secs = Fighter.Long(p, n) }; o.Seen = t; o.Life = n.life; }
            foreach (int k in new List<int>(met.Keys)) { var o = met[k]; var n = Main.npc[k]; bool dead = !n.active || n.type != o.Type; if (!dead && !p.dead && t - o.Seen < 180) continue; BotLog.Write($"met {Lang.GetNPCNameValue(o.Type)}: said {o.Said:0}, took {o.Took:0}, kill {o.Secs:0.0}s, {(o.Seen - o.From) / 60f:0.0}s, {(p.dead ? "died" : dead ? "killed" : "left")}"); met.Remove(k); }
        }
        public void Died() { foreach (var o in met.Values) BotLog.Write($"met {Lang.GetNPCNameValue(o.Type)}: said {o.Said:0}, took {o.Took:0}, kill {o.Secs:0.0}s, {(o.Seen - o.From) / 60f:0.0}s, died"); met.Clear(); }
        public void Hit(int who, int damage) { if (who >= 0 && met.TryGetValue(who, out var o)) o.Took += damage; }
    }
}
