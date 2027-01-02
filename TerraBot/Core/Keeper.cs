using System;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Looks after the bedroom in hell until the Molten Pickaxe is made. The bed only counts in a closed room, and the bot woke up, dug out through the wall and was back home at the next death:
    /// 37 of 2443 deaths between the Wall and the pickaxe ended in the bed (1 January). Now it leaves by the door, platforms, and mends the room when it is in hell and the bed doesn't work.
    /// </summary>
    public class Keeper
    {
        public Runner Legs { get; } = new(); public bool Busy { get; private set; } public string Doing { get; private set; } = "";
        int leaving, mending, tries; uint last, next, looked, stay; Camp stood; uint left; int again; public int Left, Mended;
        public void Forget() { Busy = false; leaving = mending = 0; Legs.Forget(); }
        public bool Tick(Player p, IJob job, in MoveStats stats, bool sync, ref Inputs io)
        {
            uint now = Main.GameUpdateCount; if (now > last + 30 && Busy) { leaving = 0; Legs.Forget(); } last = now;
            if (Tune.Keep <= 0f || !Main.hardMode || job is not Quest || (now % 30 == 0 || stood == null ? stood = Camp.Last is { Stands: true } q ? q : null : stood) is not { } camp || p.HasItem(ItemID.MoltenPickaxe) || p.dead) { if (Busy) Forget(); Camp.Kept = default; return false; }
            if (!camp.Slept && now % 60 == 0 && camp.Works(p)) camp.Adopt(); if (!camp.Slept) { Camp.Kept = default; return false; } Camp.Kept = now < stay ? default : camp.Box;
            Spot here = Runner.Where(p); Legs.Stats = stats; Legs.Synchronous = sync;
            bool clear = (here.X - camp.Site.X) * camp.Out >= 0 || !camp.Near(here);   // right outside, two tiles from the door
            if (mending == 0 && (camp.Within(here) || leaving > 0 && !clear) && now >= stay)
            {
                if (leaving == 0) { leaving = 1; Busy = true; if (Pack.Count(p, i => i.createTile == TileID.Platforms) < 3) Gear.Make(p, r => r.createItem.createTile == TileID.Platforms && Gear.IsWood(r.requiredItem[0]), true); }
                if (++leaving < 60 * 20) { Doing = "leaving the bedroom by the door"; if (!camp.Within(here) || camp.Open(p, stats, ref io)) { io.Dir = camp.Out; if (leaving % 60 > 45 && Math.Abs(p.velocity.X) < 0.1f) io.Jump = p.releaseJump; } return true; }
                Busy = false; leaving = 0; stay = now + 1800; BotLog.Write("can't get out of the bedroom by the door", true); return false;
            }
            if (leaving > 0) { if (leaving < 60 * 20) { Left++; BotLog.Write($"out of the bedroom by the door, {leaving / 60}s, the bed {(camp.Works(p) ? "still works" : "no longer works")}", true); } leaving = 0; Busy = false; looked = 0; again = now - left < 900 ? again + 1 : 0; left = now; if (again >= 2) { again = 0; stay = next = now + 3600; BotLog.Write("in and out of the bedroom, leaving it alone for a minute", true); } }
            if (mending == 0)
            {
                if (now < next || now < looked || here.Y < Main.UnderworldLayer || Math.Abs(here.X - camp.Site.X) > Tune.Keep || p.velocity.Y != 0f) return false;
                looked = now + 120; if (camp.Works(p)) return false;
                if (Pack.FillerCount(p) < 20 || tries >= 12) { next = now + 3600; return false; }
                tries++; mending = 1; Busy = true; camp.Mend(); BotLog.Write($"the bed in hell doesn't work ({WorldGen.roomCheckFailureReason}), mending the room, me at {here}, it at {camp.Site}", true);
            }
            if (++mending > 60 * 45 || camp.Finished) { bool ok = camp.Works(p); if (ok) Mended++; BotLog.Write($"the bed in hell {(ok ? "works again" : "still doesn't work")}, {mending / 60}s", true); next = now + (ok ? 0u : 60u * 180u); Forget(); return false; }
            if (camp.Near(here)) { Legs.Forget(); io = camp.Tick(p, stats); Doing = "mending the bedroom"; return true; }
            Doing = "back to the bedroom"; if (Legs.Want is not SpotGoal g || !g.Target.Equals(camp.Site) || Legs.Finished) Legs.Begin(new SpotGoal(camp.Site.X, camp.Site.Y, 3)); io = Legs.Tick(p); return true;
        }
    }
}
