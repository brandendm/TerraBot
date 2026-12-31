using Microsoft.Xna.Framework;
using System;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// The Wall of Flesh is dead, and what it dropped lies in a box of bricks somewhere over the lava. The Pwnhammer is in there every time:
    /// without it no altar breaks, and without broken altars there is no ore, no anvil and no mechanical boss. So that first, then whatever else is useful.
    /// </summary>
    public class Spoils : IJob
    {
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "looking for what the Wall dropped";
        int ticks, tries, on, lastX, lastY, still; PickUp rest; readonly bool again; Sunk sunk; int sinks, dived, asked, dives, waits, missed, later; bool blocked; Dive dive;
        /// <summary>On purpose into the lava: nobody pulls it out of there.</summary>
        public bool Diving => dive != null;
        /// <param name="again">Second go, once it is back in hell with a pickaxe: only if the hammer is still lying there.</param>
        public Spoils(bool again = false) => this.again = again;

        public static bool Has(Player p) => Pack.Slot(p, i => i.type == ItemID.Pwnhammer) >= 0;
        static int Hammer() { for (int i = 0; i < Main.maxItems; i++) if (Main.item[i].active && Main.item[i].type == ItemID.Pwnhammer) return i; return -1; }

        void End(string why, Player p) { Finished = true; BotLog.Write($"spoils: {why}, {ticks / 60}s, me at {Runner.Where(p)}, life {p.statLife}", true); Legs.Forget(); }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (ticks == 0 && again && Has(p)) { Finished = true; return default; }
            ticks++; Legs.Stats = stats; Legs.Synchronous = sync;
            if (rest != null)
            {
                var io = rest.Tick(p, stats, sync); Doing = rest.Doing; if (rest.Finished || ticks > 60 * (again ? 720 : 420)) End("done", p);
                return io;
            }
            if (Has(p)) { BotLog.Write($"got the Pwnhammer after {ticks / 60}s{(sunk != null ? $", by tunnel in {sunk.Ticks / 60}s" : "")}", true); sunk = null; dive = null; Legs.Forget(); rest = new PickUp(); return default; }
            int h = Hammer();
            if (h < 0) { if (ticks > 60 * 15) End("no Pwnhammer anywhere", p); return default; }
            if (p.dead) { sunk = null; dive = null; return default; }
            // Its own sticks are still burning. Four first tries out of four ended in one of those.
            foreach (Projectile q in Main.ActiveProjectiles)
                if (q.owner == p.whoAmI && q.type is ProjectileID.Dynamite or ProjectileID.StickyDynamite or ProjectileID.BouncyDynamite)
                {
                    float off = p.Center.X - q.Center.X; Doing = "waiting for the last dynamite"; Legs.Forget();
                    if (Vector2.Distance(q.Center, p.Center) > 16f * 15f) continue;
                    var run = new Inputs { Dir = off == 0f ? 1 : Math.Sign(off) }; if (Math.Abs(p.velocity.X) < 0.2f) run.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return run;
                }
            foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.type == ProjectileID.Dynamite) return default;
            if (ticks > 60 * ((again ? 600 : 300) + (dived > 0 ? 180 : 0)) && sunk == null) { End("can't get to the Pwnhammer", p); return default; }
            Item it = Main.item[h]; int x = (int)(it.Center.X / 16f), y = (int)(it.Center.Y / 16f); Doing = "going for the Pwnhammer";
            if (on++ % 600 == 0) BotLog.Map($"the Pwnhammer is at {x},{y}, v {it.velocity}, me {Runner.Where(p)}", x, y, 24, 12);
            // Under more than a couple of rows of lava there is no way for the legs: a tunnel through the rock then, to where it is within reach.
            if (Tune.Sunk > 0f)
            {
                Spot here = Runner.Where(p);
                if (sunk != null)
                {
                    Doing = "a tunnel to the Pwnhammer, under the lava"; var dig = sunk.Tick(p, Legs); if (!sunk.Failed && sunk.Ticks < 60 * 150) return dig;
                    BotLog.Map($"the tunnel failed after {sunk.Ticks / 60}s, hammer at {x},{y}, me {here}", here.X, here.Y, 24, 14); sunk = null; sinks++; Legs.Forget();
                }
                var lies = new Point(x, y);
                if (dive != null) { Doing = "diving for the Pwnhammer"; var down = dive.Tick(p, stats); if (!dive.Over) return down; dive = null; Legs.Forget(); }
                if (sinks < 5 && p.velocity.Y == 0f && ticks > asked && Math.Abs(here.X - x) < 75 && Math.Abs(here.Y - y) < 45 && Sunk.Over(x, y) >= (int)Tune.Sunk)
                {
                    var way = new Sunk(p, new Point(x, y)); asked = ticks + 300;
                    blocked = way.Failed; if (way.Failed) BotLog.Write($"no way through the rock to the Pwnhammer from {here}");
                    else { Legs.Forget(); sunk = way; dived++; BotLog.Map($"{Sunk.Over(x, y)} rows of lava over the Pwnhammer at {x},{y}, me {here}: a tunnel, {way.Say()}", x, y, 30, 20); return default; }
                }
                // No tunnel from here: then into it. In Classic the bag stays when it dies.
                if (Tune.Martyr > 0f && p.difficulty is (0 or 3) && dives < 4 && blocked && ticks > later && Math.Abs(here.X - x) < 75 && Math.Abs(here.Y - y) < 45 && Sunk.Over(x, y) >= (int)Tune.Sunk && Dive.Takes(p, lies) is int takes && takes < p.statLifeMax2 && Dive.From(lies) is Spot top)
                {
                    bool ready = Dive.Ready(p, lies); if (ready && !p.inventory.AsSpan(0, 50).ToArray().Any(i => i.IsAir)) Stash.TossOne(p);
                    if (ready && Dive.Has(p) >= Math.Min(p.statLifeMax2, takes + 70)) { dives++; Legs.Forget(); dive = new Dive(lies); BotLog.Map($"diving for the Pwnhammer at {x},{y} from {here}, {Sunk.Over(x, y)} rows of lava, takes {takes}, life {p.statLife}", x, y - 6, 24, 16); return default; }
                    if (ready && ++waits < 60 * 40) { Doing = "healing before it dives for the Pwnhammer"; Legs.Forget(); return default; }
                    if (Legs.Want is not SpotGoal sg || !sg.Target.Equals(top) || Legs.Finished) { if (Legs.Finished && Legs.Want is SpotGoal sh && sh.Target.Equals(top) && ++missed > 4) { missed = 0; later = ticks + 60 * 20; } Legs.Begin(new SpotGoal(top.X, top.Y, 2)); }
                    Doing = "going for the Pwnhammer, over the lava"; return Legs.Tick(p);
                }
            }
            // Bag full: it stands on it and nothing happens.
            if (Vector2.Distance(it.Center, p.Center) < 40f && p.velocity.Y == 0f && ++still > 40) { still = 0; Stash.TossOne(p); }
            if (Legs.Want is not SpotGoal || Math.Abs(lastX - x) > 2 || Math.Abs(lastY - y) > 2 || Legs.Finished)
            {
                lastX = x; lastY = y; if (Legs.Finished && Legs.Want is SpotGoal && ++tries > 25) { End("can't get to the Pwnhammer", p); return default; }
                Legs.Begin(new SpotGoal(x, y, 1));
            }
            return Legs.Tick(p);
        }
        public bool AllowShelter => true;
    }
}
