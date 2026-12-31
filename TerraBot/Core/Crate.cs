using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>A chest in sight while it cuts wood or digs dirt up top: emptied at once if that is quick. Branden saw it walk past one next to the spawn point. In the caves the Caver looks after chests.</summary>
    public class Crate
    {
        public readonly Runner Legs = new(); public bool Busy { get; private set; } public string Doing => "getting a chest close by";
        readonly Dictionary<Point, (int n, uint until)> not = new(); Point target; bool weighed; int ticks, allowed, noWay, open; uint looked;

        public bool Tick(Player p, in MoveStats stats, bool sync, ref Inputs io)
        {
            if (Tune.Crate <= 0f || p.dead || Main.hardMode) { Stop(); return false; }
            Legs.Stats = stats; Legs.Synchronous = sync; Legs.AvoidNights = true; Spot here = Runner.Where(p); bool ground = p.velocity.Y == 0f;
            if (Busy && p.chest >= 0) { Caver.Empty(p); not[target] = (9, 0); BotLog.Write($"that chest took {ticks / 60} s", true); Stop(); return true; }
            if (!Busy)
            {
                if (!ground || p.wet || p.chest >= 0 || p.statLife < p.statLifeMax2 * 0.5f || Main.GameUpdateCount - looked < 40) return false;
                looked = Main.GameUpdateCount; if (!Look(here)) return false;
                Busy = true; weighed = false; ticks = noWay = open = 0; allowed = 60 * 20; Legs.Begin(new ReachGoal(target));
            }
            if (++ticks > allowed || Legs.Goal is AirGoal || Grid.HeadUnder(p) || Legs.Pacing >= 4) { GiveUp("took too long"); return false; }
            if (!Main.tile[target.X, target.Y].HasTile) { GiveUp("it is gone"); return false; }
            if (ground && new ReachGoal(target).Done(here))
            {
                io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(here.X), stats.Slow); io.Aim = new Vector2(target.X * 16 + 8, target.Y * 16 + 8); io.Interact = open++ % 12 == 0;
                if (open > 200) { GiveUp("it won't open"); return false; } return true;
            }
            if (Legs.Want is not ReachGoal || Legs.Finished) Legs.Begin(new ReachGoal(target)); io = Legs.Tick(p);
            if (!weighed && Legs.Current != null)
            {
                weighed = true; float need = Legs.Left(); if (!Legs.Reaches || need > 60f * Tune.Crate) { GiveUp($"would take {need / 60:0} s"); return false; }
                BotLog.Write($"a chest at {target}, {need / 60:0} s away: getting it", true); allowed = ticks + (int)(need * 2.2f) + 420;
            }
            noWay = Legs.Current == null && ground ? noWay + 1 : 0; if (noWay > 120) { GiveUp("no way to it"); return false; } return true;
        }
        void GiveUp(string why) { int n = not.TryGetValue(target, out var o) ? o.n + 1 : 1; not[target] = (n, Main.GameUpdateCount + (uint)(60 * 15 * n)); BotLog.Write($"leaving the chest at {target}: {why}"); Stop(); }
        public void Stop() { if (Busy) { Busy = false; Legs.Forget(); } }

        bool Look(Spot here)
        {
            float best = 1e9f; bool any = false;
            for (int x = here.X - 58; x < here.X + 58; x++) for (int y = here.Y - 32; y < here.Y + 32; y++)
            {
                if (!Grid.InBounds(x, y)) continue; Tile t = Main.tile[x, y]; if (!t.HasTile || !TileID.Sets.BasicChest[t.TileType] || t.TileFrameX % 36 != 0 || t.TileFrameY % 36 != 0) continue;
                Point at = new(x, y); if (Chest.IsLocked(x, y) || Caver.Rigged(t) || Buddy.Yours.Contains(at) || Grid.Wet(x, y) || not.TryGetValue(at, out var o) && (o.n >= 3 || Main.GameUpdateCount < o.until)) continue;
                float d = Math.Abs(x - here.X) + Math.Abs(y - here.Y) * 2f; if (d < best) { best = d; target = at; any = true; }
            }
            return any;
        }
    }
}
