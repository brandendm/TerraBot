using Microsoft.Xna.Framework;
using System;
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
        int ticks, tries, on, lastX, lastY, still; PickUp rest; readonly bool again;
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
            if (Has(p)) { BotLog.Write($"got the Pwnhammer after {ticks / 60}s", true); Legs.Forget(); rest = new PickUp(); return default; }
            int h = Hammer();
            if (h < 0) { if (ticks > 60 * 15) End("no Pwnhammer anywhere", p); return default; }
            if (p.dead) return default;
            // Its own sticks are still burning. Four first tries out of four ended in one of those.
            foreach (Projectile q in Main.ActiveProjectiles)
                if (q.owner == p.whoAmI && q.type is ProjectileID.Dynamite or ProjectileID.StickyDynamite or ProjectileID.BouncyDynamite)
                {
                    float off = p.Center.X - q.Center.X; Doing = "waiting for the last dynamite"; Legs.Forget();
                    if (Vector2.Distance(q.Center, p.Center) > 16f * 15f) continue;
                    var run = new Inputs { Dir = off == 0f ? 1 : Math.Sign(off) }; if (Math.Abs(p.velocity.X) < 0.2f) run.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return run;
                }
            foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.type == ProjectileID.Dynamite) return default;
            if (ticks > 60 * (again ? 600 : 300)) { End("can't get to the Pwnhammer", p); return default; }
            Item it = Main.item[h]; int x = (int)(it.Center.X / 16f), y = (int)(it.Center.Y / 16f); Doing = "going for the Pwnhammer";
            if (on++ % 600 == 0) BotLog.Map($"the Pwnhammer is at {x},{y}, v {it.velocity}, me {Runner.Where(p)}", x, y, 24, 12);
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
