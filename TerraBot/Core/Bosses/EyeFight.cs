using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core.Bosses
{
    // One attempt. Fighter supplies close dodges, projectile lead and servant control.
    public sealed class EyeFight : IJob
    {
        public Runner Legs { get; } = new();
        // Hiding is fine while waiting for night. Once it is building or fighting, it gets you cornered.
        public bool AllowShelter => waiting;
        bool waiting;
        public bool Finished { get; private set; }
        public bool Won { get; private set; }
        public string Doing { get; private set; } = "looking for the Eye";

        int deaths = -1, anchor = -1, direction = 1, seenSlot = -1, attempts;
        uint lastSeen, lastUse, lastReport, changeTick;
        bool transformed;
        EyeRunway runway = new();
        int builds, shift = -1;
        static int EyeSlot(Player p) => Pack.Slot(p, i => i.type == ItemID.SuspiciousLookingEye);

        public static EyeFight Start(Player p)
        {
            var bot = p.GetModPlayer<BotPlayer>();
            bot.Start(new ColumnGoal(Runner.Where(p).X, 100000));
            var fight = new EyeFight();
            bot.Job = fight;
            BotLog.Write($"Eye attempt: life {p.statLife}/{p.statLifeMax2}, defense {p.statDefense}, arrows {Pack.Count(p, i => i.ammo == AmmoID.Arrow)}", true);
            return fight;
        }

        Inputs End(string why)
        {
            Finished = true;
            Doing = "Eye: " + why;
            BotLog.Write(Doing, true);
            Legs.Forget();
            return default;
        }

        internal void Killed(NPC n)
        {
            if (Finished || n.whoAmI != seenSlot || n.type != NPCID.EyeofCthulhu) return;
            Won = true;
            End("defeated");
        }

        static NPC VisibleEye()
        {
            // What would be on screen with the camera on the player. The viewer's free camera must not blind the bot.
            Vector2 c = Main.LocalPlayer.Center;
            var screen = new Rectangle((int)c.X - 960, (int)c.Y - 540, 1920, 1080);
            foreach (var n in Main.ActiveNPCs)
                if (n.type == NPCID.EyeofCthulhu && screen.Intersects(n.Hitbox)) return n;
            return null;
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Legs.Stats = stats;
            Legs.Synchronous = sync;
            if (Finished) return default;
            waiting = false;
            // Deaths from earlier in the trip don't count against this fight.
            if (deaths < 0) deaths = p.GetModPlayer<BotPlayer>().Runner.Deaths;
            if (p.dead || p.GetModPlayer<BotPlayer>().Runner.Deaths > deaths)
            {
                if (attempts > 0) return End("player died");
                deaths = p.GetModPlayer<BotPlayer>().Runner.Deaths;
                runway = new EyeRunway();
                shift = -1;
            }
            uint now = Main.GameUpdateCount;
            NPC eye = VisibleEye();
            if (eye == null)
            {
                if (seenSlot >= 0)
                {
                    if (Main.dayTime || now - lastSeen > 900) return End("lost sight without a confirmed kill");
                    Doing = "waiting for the Eye to return";
                    return default;
                }
                if (attempts > 0 && now - lastUse < 600)
                {
                    Doing = "waiting for the Eye to appear";
                    return default;
                }
                int slot = EyeSlot(p);
                if (slot < 0 || attempts >= 3) return End(attempts == 0 ? "need a Suspicious Looking Eye" : "summon unconfirmed");
                if (Main.dayTime) { waiting = true; Doing = "waiting for dusk"; return default; }
                // Building and fighting take about 200 seconds. If the night is too far gone, take the next one.
                if (attempts == 0 && Main.time > 17000) { waiting = true; Doing = "too late tonight, waiting for the next one"; return default; }
                if (Main.time > 28800) return End("too close to dawn");
                if (Pack.BowSlot(p) < 0) return End("need a ranged weapon and ammunition");
                // Flaming arrows hit harder. 10 wooden arrows and a torch each, made by hand.
                if (Pack.Count(p, i => i.type == ItemID.FlamingArrow) < 300
                    && (Gear.Make(p, r => r.createItem.type == ItemID.FlamingArrow, true)
                        || Pack.Count(p, i => i.type == ItemID.WoodenArrow) >= 10 && Gear.Make(p, r => r.createItem.type == ItemID.Torch, true)))
                { Doing = "making flaming arrows"; return default; }
                if (shift >= 0)
                {
                    if (Legs.Want is not ColumnGoal sc || sc.X != shift) Legs.Begin(new ColumnGoal(shift, 1));
                    Doing = "moving to a better spot";
                    Inputs step = Legs.Tick(p);
                    if (!Legs.Finished) return step;
                    shift = -1;
                }
                if (runway.Prepare(p, stats, out var build)) { Doing = "building the Eye runway"; return build; }
                if (!runway.Ready && ++builds < 3 && Pack.Count(p, i => i.type == ItemID.DirtBlock) >= 170)
                {
                    // Knocked off or no room here: step aside and try again while there is dirt for it.
                    BotLog.Write("runway failed, trying again nearby", true);
                    runway = new EyeRunway();
                    shift = Runner.Where(p).X + (builds % 2 == 0 ? 12 : -12) * builds;
                    return default;
                }
                Doing = "summoning the Eye";
                if (p.itemAnimation > 0 || !p.releaseUseItem || !Pack.Hold(p, slot)) return default;
                // Move flaming arrows ahead of wooden arrows in the normal inventory.
                int fire = Pack.Slot(p, i => i.type == ItemID.FlamingArrow);
                int wood = Pack.Slot(p, i => i.type == ItemID.WoodenArrow);
                if (wood >= 0 && fire > wood && p.itemAnimation == 0)
                    Utils.Swap(ref p.inventory[wood], ref p.inventory[fire]);
                lastUse = now;
                attempts++;
                BotLog.Write($"using Suspicious Looking Eye, attempt {attempts}", true);
                return new Inputs { Use = true, Aim = p.Center - new Vector2(0, 120) };
            }

            int x = Runner.Where(p).X;
            if (anchor < 0)
            {
                anchor = x;
                direction = eye.Center.X > p.Center.X ? -1 : 1;
                BotLog.Write($"Eye appeared at {eye.life}/{eye.lifeMax}, fight centered on column {x}", true);
            }
            lastSeen = now;
            seenSlot = eye.whoAmI;
            // Classic and Expert change form at different health thresholds.
            bool low = eye.life <= eye.lifeMax * (Main.expertMode ? 0.65f : 0.5f);
            if (low && !transformed)
            {
                transformed = true;
                changeTick = now;
                if (runway.Ready) direction = x > runway.Center ? 1 : -1;
                BotLog.Write("Eye low: widen the run", true);
            }
            int radius = low ? 23 : 16;
            if (!runway.Ready && (x - anchor) * direction >= radius - 2) direction = -direction;
            if (now - lastReport >= 180)
            {
                BotLog.Write($"Eye hp {eye.life}/{eye.lifeMax}, player {p.statLife}, column {x}, direction {direction}, arrows {Pack.Count(p, i => i.ammo == AmmoID.Arrow)}");
                lastReport = now;
            }
            Doing = $"fighting the Eye ({eye.life}/{eye.lifeMax})";
            // While it hovers, give it a stationary target so the slow bow can land hits.
            // Resume the run when it dives. Fighter still checks every proposed input.
            Vector2 offset = eye.Center - p.Center;
            if (!runway.Ready && !low && offset.Y < -145 && Math.Abs(offset.X) < 290 && eye.velocity.Y < 3.5f
                && Math.Abs(x - anchor) <= radius && !p.wet && p.velocity.Y == 0)
            {
                Legs.Forget();
                return default;
            }
            if (runway.Ready && Math.Abs(p.Bottom.Y - runway.Row*16) < 130)
            {
                // Classic timing from the summon and visible health transition.
                // Fighter still evaluates every input against nearby threats.
                int dx = x - runway.Center;
                if (!low)
                {
                    int time = (int)((now - lastUse) % 1053);
                    // Build speed before each rush. Stop during the long hover to recover life.
                    if (time < 528 || time >= 980) return default;
                    int step = (time-528) % 151;
                    if (step < 20) direction = dx > 0 ? -1 : 1;
                    if (step > 123) return default;
                }
                else
                {
                    // Stage at the far end during the hover, then run through all three charges.
                    int age = (int)(now-changeTick);
                    int cycle = age < 300 ? 0 : (age-300)%593;
                    if (age < 300 || cycle >= 448)
                    {
                        direction = dx > 0 ? 1 : -1;
                        if (Math.Abs(dx) >= 41) return default;
                    }
                    else if (cycle < 23) direction = dx > 0 ? -1 : 1;
                    if (dx*direction >= 45) direction = -direction;
                    // Draw an upward rush toward the apex and land under its path.
                    int lead = (cycle < 150 ? 103 : cycle < 290 ? 234 : 365) - cycle;
                    if (age >= 300 && lead <= 26 && lead >= 8 && offset.Y > 25)
                        return new Inputs { Dir = direction, Jump = p.jump > 0 || (p.velocity.Y == 0 && p.releaseJump) };
                }
                if (!low && dx*direction >= 27) direction = -direction;
                return new Inputs { Dir = direction };
            }
            // Stay on dry ground. Turn before a pit, even when the nominal endpoint is farther out.
            int feet = (int)(p.Bottom.Y / 16f);
            if (p.velocity.Y == 0 && !Footing(x + direction * 4, feet)
                && Footing(x - direction * 4, feet)) direction = -direction;
            int goal = anchor + direction * radius;
            if (Legs.Want is not ColumnGoal c || c.X != goal || Legs.Finished)
                Legs.Begin(new ColumnGoal(goal, 1));
            Inputs io = Legs.Tick(p);
            // Keep hands free for Fighter. Jump over a low horizontal rush as it closes.
            io.Use = io.Interact = false;
            io.Aim = null;
            Vector2 delta = eye.Center - p.Center;
            float closing = (p.velocity.X - eye.velocity.X) * Math.Sign(delta.X);
            if (closing > 4 && Math.Abs(delta.X) / closing < 17 && Math.Abs(delta.Y) < 48
                && p.velocity.Y == 0 && p.releaseJump) io.Jump = true;
            if (p.jump > 0 && Math.Abs(delta.X) < 140) io.Jump = true;
            return io;
        }

        static bool Footing(int x, int feet)
        {
            for (int y = feet - 3; y <= feet + 5; y++)
            {
                if (!Grid.InBounds(x, y) || Grid.Wet(x, y) || Grid.Hurts(x, y)) return false;
                if (Grid.Support(x, y)) return true;
            }
            return false;
        }
    }

    public sealed class EyeKill : GlobalNPC
    {
        public override void OnKill(NPC npc)
        {
            if (npc.type == NPCID.EyeofCthulhu && Main.netMode == NetmodeID.SinglePlayer
                && Main.LocalPlayer.GetModPlayer<BotPlayer>().Job is EyeFight fight)
                fight.Killed(npc);
        }
    }

}
