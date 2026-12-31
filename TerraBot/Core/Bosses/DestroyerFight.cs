using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core.Bosses
{
    /// <summary>
    /// A small platform high above the ground. The Destroyer only steers while it touches something solid, or while it is more than
    /// 1000 pixels below; anywhere else it falls. Leaving the ground at its top speed of 16 it rises 53 blocks at most. So on a perch higher
    /// than that its head never arrives, and it hangs straight underneath, lengthwise, which is just how a piercing arrow wants it.
    /// </summary>
    internal sealed class Perch
    {
        /// <summary>Half the width of the platform, and how far it is from the pillar: the pillar is something to climb.</summary>
        public static int Half => (int)Tune.PerchHalf;
        int foot, row, top, edge, stalled, side = 1;
        /// <summary>For the bench: one that stands already.</summary>
        internal static Perch Made(int center, int row) => new() { Center = center, row = row, Ready = true };
        public int Elapsed { get; private set; }
        public bool Ready { get; private set; }
        public bool Failed { get; private set; }
        public int Center { get; private set; }
        public int Row => row;

        bool Stop(string why, bool good)
        {
            Ready = good; Failed = !good; if (!good) { var h = Runner.Where(Main.LocalPlayer); BotLog.Map("perch " + why, h.X, h.Y, 14, 9); BotLog.Write($"at {Main.LocalPlayer.position / 16} v {Main.LocalPlayer.velocity} holding {Main.LocalPlayer.HeldItem.Name}"); }
            BotLog.Write($"perch: {why}, {foot},{top} to {edge}, row {row}, {Elapsed / 60}s", true);
            return false;
        }

        /// <summary>Trees are in the way of a block just as much as blocks are.</summary>
        static bool Taken(int x, int y) => Main.tile[x, y].HasTile && !Main.tileCut[Main.tile[x, y].TileType];
        static int Ground(int x) { int y = 40; while (y < Main.worldSurface + 60 && !Grid.Solid(x, y)) y++; return y; }

        bool Plan(int x, int feet)
        {
            int rise = (int)Tune.Perch, gap = (int)Tune.PerchGap;
            for (int k = 0; k <= 40; k++)
            {
                int a = x + (k % 2 == 0 ? k / 2 : -(k + 1) / 2), g = Ground(a);
                if (Math.Abs(g - feet) > 12 || Grid.Wet(a, g - 1)) continue;
                foreach (int s in new[] { 1, -1 })
                {
                    int c = a + s * (gap + Half), high = g;
                    if (!Grid.InBounds(c - 90, 50) || !Grid.InBounds(c + 90, 50)) continue;
                    // Only as far as the screen goes.
                    for (int q = -45; q <= 45; q++) high = Math.Min(high, Ground(c + q));
                    int r = high - rise; bool open = r > 45;
                    for (int y = g - 1; y >= r - 4 && open; y--) for (int w = -1; w <= 1; w++) if (Taken(a + w, y)) open = false;
                    for (int q = 0; q <= gap + 2 * Half && open; q++) for (int y = r - 4; y <= r + 1; y++) if (Taken(a + s * q, y)) open = false;
                    if (!open) continue;
                    foot = a; side = s; top = g; row = r; Center = c; edge = a; return true;
                }
            }
            return false;
        }

        public Inputs Tick(Player p, in MoveStats stats)
        {
            var io = new Inputs(); Elapsed++;
            int x = (int)(p.Center.X / 16), feet = (int)Math.Round(p.Bottom.Y / 16);
            if (row == 0)
            {
                if (p.velocity.Y != 0f) return io;
                if (!Plan(x, feet)) { Stop("no room here", false); return io; }
                BotLog.Write($"perch: pillar at {foot} from {top}, platform around {Center}, row {row}");
            }
            if (++stalled > 60 * 15) { Stop("stuck", false); return io; }
            if (top > row && Math.Abs(x - foot) > 3 && feet > top - 6)
            { io.Dir = Math.Sign(foot - x); io.Jump = Math.Abs(p.velocity.X) < 0.3f ? p.velocity.Y == 0f ? p.releaseJump : p.jump > 0 : false; return io; }
            if (feet > top + 3) { Stop("fell off", false); return io; }
            while (top > row && Grid.Solid(foot, top - 1)) { top--; stalled = 0; }
            if (top > row)
            {
                io.Dir = Steer.To(p.Center.X, p.velocity.X, foot * 16 + 8, stats.Slow);
                if (Math.Abs(p.Center.X - foot * 16 - 8) > 7) { io.Jump = Math.Abs(p.velocity.X) < 0.1f && p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; return io; }
                io.Jump = p.velocity.Y == 0f && p.releaseJump;   // a short hop is enough
                io.Aim = new Vector2(foot * 16 + 8, top * 16 - 8);
                io.Use = Pack.Hold(p, Pack.FillerSlot(p)) && p.Bottom.Y <= (top - 1) * 16;
                return io;
            }
            int end = Center + side * Half;
            while (edge != end && Grid.Support(edge + side, row)) { edge += side; stalled = 0; }
            if (edge == end)
            {
                io.Dir = Steer.To(p.Center.X, p.velocity.X, Center * 16 + 8, stats.Slow);
                if (Math.Abs(p.Center.X - Center * 16 - 8) < 40 && p.velocity.Y == 0f) Stop("complete", true);
                return io;
            }
            int next = edge + side; bool wood = Math.Abs(next - Center) <= Half;
            io.Dir = Steer.To(p.Center.X, p.velocity.X, (edge - side) * 16 + 8, stats.Slow);
            if (Math.Abs(x - edge) > 3) return io;
            int slot = wood ? Pack.Slot(p, i => i.createTile == TileID.Platforms) : Pack.FillerSlot(p);
            if (wood && slot < 0) { if (!Gear.Make(p, r => r.createItem.createTile == TileID.Platforms)) Stop("no wood for the platform", false); return io; }
            io.Aim = new Vector2(next * 16 + 8, row * 16 + 8);
            io.Use = Pack.Hold(p, slot);
            return io;
        }
    }

    /// <summary>The first mechanical boss, with a repeater from a high platform.</summary>
    public sealed class DestroyerFight : IJob
    {
        public Runner Legs { get; } = new();
        public bool AllowShelter => false;
        public bool Finished { get; private set; }
        public bool Won { get; private set; }
        public string Doing { get; private set; } = "getting ready for the Destroyer";
        /// <summary>Health of the boss, or -1 while it isn't there.</summary>
        public int Life { get; private set; } = -1;

        SkyBox box; int moving; public bool Napping => !Boxed && box is { Napping: true };
        internal Perch perch = new();
        int deaths = -1, walk = 1, tries, seen, ticks, startLife, lastLife, lastHp, arrows0, hurt, report;
        /// <summary>In a closed box high up, over a hole one block wide in its floor. Chests on the ground right below catch the sticks, dynamite doesn't break them.</summary>
        public bool Boxed;
        /// <summary>Side of the platform with chests hanging below it, for the sticks to land on: dynamite doesn't break those. 0: none.</summary>
        internal int Shelf; internal (int Center, int Row, bool Ready) Deck => (perch.Center, perch.Row, perch.Ready);
        uint used; int thrown, left; bool swinging;
        Vector2 aim; int aimed, best;

        static int WormSlot(Player p) => Pack.Slot(p, i => i.type == ItemID.MechanicalWorm);

        Inputs End(string why)
        {
            Finished = true; Doing = "Destroyer: " + why; Legs.Forget();
            Player p = Main.LocalPlayer;
            BotLog.Write($"{Doing}, after {seen / 60}s, boss life {Math.Max(0, Life)}, damage taken {hurt}, sticks {thrown}, arrows used {arrows0 - Pack.Count(p, i => i.ammo == AmmoID.Arrow)}, life {p.statLife}/{p.statLifeMax2}", true);
            string by = ""; foreach (var kv in DestroyerHurt.From) by += $" {kv.Key} {kv.Value.n}x={kv.Value.sum}"; BotLog.Write("hurt by:" + by);
            return default;
        }

        internal void Killed() { if (Finished) return; Won = true; Life = 0; End("defeated"); }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Legs.Stats = stats; Legs.Synchronous = sync; ticks++;
            if (Finished) return default;
            int died = p.GetModPlayer<BotPlayer>().Runner.Deaths;
            if (deaths < 0) deaths = died;
            if (p.dead || died > deaths) return seen > 0 ? End("died") : End("died before it started");

            NPC head = null; foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.TheDestroyer) head = n;
            if (head == null)
            {
                if (seen > 0) return End("it left");
                if (used > 0) { Doing = "waiting for the Destroyer"; if (Main.GameUpdateCount - used > 900) return End("it never came"); return Stroll(p, stats); }
                if (WormSlot(p) < 0) return End("no Mechanical Worm");
                if (Tune.Bombard > 0f && !Boxed && (box != null || SkyBox.Affords(p)))
                {
                    if (Tune.Scout > 0f && box == null && !Scouted(p, stats, out Inputs step)) return step;
                    box ??= new SkyBox(); Doing = box.Napping ? "sleeping until dark" : "building a box in the sky";
                    if (moving > 0) { if (--moving > 0 && !Legs.Finished) return Legs.Tick(p); moving = 0; Legs.Forget(); box = new SkyBox(); return default; }
                    if (box.Failed) { if (++tries >= 5) return End("no box"); moving = 60 * 40; Legs.Begin(new ColumnGoal((int)(p.Center.X / 16f) + (tries % 2 == 1 ? 30 : -50) * tries)); return default; }
                    if (!box.Ready)
                    {
                        // The way to its foot is a way like any other: steps, holes, trees.
                        if (box.Row > 0 && !box.Begun && !box.Near(p) && walked++ < 60 * 30) { if (Legs.Want is not SpotGoal sg || !sg.Target.Equals(box.Foot) || Legs.Finished) Legs.Begin(new SpotGoal(box.Foot.X, box.Foot.Y, 1)); return Legs.Tick(p); }
                        walked = 0; return box.Tick(p, stats);
                    }
                    Boxed = true; perch = Perch.Made(box.Center, box.Row); return default;
                }
                if (!perch.Ready)
                {
                    Doing = "building a platform up high";
                    if (!perch.Failed) return perch.Tick(p, stats);
                    if (++tries >= 4) return End("no place for a platform");
                    perch = new Perch(); return default;
                }
                if (Main.dayTime) { Doing = "waiting for dark"; return Stroll(p, stats); }
                if (Main.time > 60 * 60 * 3) { Doing = "too late tonight, waiting for the next one"; return Stroll(p, stats); }
                Doing = "calling the Destroyer";
                if (p.itemAnimation > 0 || !p.releaseUseItem || !Pack.Hold(p, WormSlot(p))) return default;
                Stash.Toast(p);
                used = Main.GameUpdateCount;
                return new Inputs { Use = true, Aim = p.Center - new Vector2(0, 100) };
            }

            if (seen++ == 0) { DestroyerHurt.From.Clear(); startLife = head.life; lastLife = head.life; lastHp = p.statLife; arrows0 = Pack.Count(p, i => i.ammo == AmmoID.Arrow); BotLog.Write($"the Destroyer is here, {head.life} life, defense {p.statDefense}, life {p.statLife}, {arrows0} arrows", true); }
            Life = head.life;
            if (p.statLife < lastHp) hurt += lastHp - p.statLife; lastHp = p.statLife;
            Doing = $"fighting the Destroyer ({100L * head.life / head.lifeMax}%)";
            if (seen - report >= 600)
            {
                int probes = 0; foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.Probe) probes++;
                BotLog.Write($"destroyer {seen / 60}s life {head.life}, dps {(lastLife - head.life) * 60f / (seen - report):0}, player {p.statLife}, taken {hurt}, probes {probes}, best line {best}, head {(head.Center.Y - p.Center.Y) / 16f:0} below, at {(int)(p.Center.X / 16) - perch.Center},{(int)(p.Bottom.Y / 16) - perch.Row}");
                report = seen; lastLife = head.life;
            }
            if (Boxed)
            {
                float to = perch.Center * 16 + 8; int s0 = Pack.Slot(p, i => i.type == ItemID.Dynamite); var bx = new Inputs { Dir = Steer.To(p.Center.X, p.velocity.X, to, stats.Slow) };
                int have = Pack.Count(p, i => i.type == ItemID.Dynamite); if (have < left) thrown++; left = have;
                bool below = false; foreach (NPC n in Main.ActiveNPCs) if (n.realLife == head.whoAmI && Math.Abs(n.Center.X - p.Center.X) < 16 * 12) { below = true; break; }
                if (Math.Abs(p.Center.X - to) < 2.5f && Math.Abs(p.velocity.X) < 0.3f && s0 >= 0 && below && Pack.Hold(p, s0)) { bx.Dir = 0; bx.Aim = p.Center + new Vector2(0f, 200f); bx.Use = p.itemAnimation == 0 && p.releaseUseItem; }
                if (seen == 200) { int cx = (int)(p.Center.X / 16), cy = (int)(p.Center.Y / 16); BotLog.Map("the box", cx, cy + 17, 12, 24); foreach (Projectile q in Main.ActiveProjectiles) if (q.type == ProjectileID.Dynamite) BotLog.Write($"stick at {(q.Center - p.Center) / 16}, {q.timeLeft} left, v {q.velocity}"); }
                if (seen % 300 == 0) { float dx = 1e9f, dy = 0; int cnt = 0; foreach (NPC n in Main.ActiveNPCs) if (n.realLife == head.whoAmI || n == head) { cnt++; float q = Math.Abs(n.Center.X - p.Center.X); if (q < Math.Abs(dx)) { dx = n.Center.X - p.Center.X; dy = n.Center.Y - p.Center.Y; } } BotLog.Write($"box: off {p.Center.X - to:0.0} v {p.velocity}, {cnt} pieces, closest {dx / 16:0},{dy / 16:0}, head {(head.Center - p.Center) / 16}, thrown {thrown}, holding {p.HeldItem.Name}, anim {p.itemAnimation}, life {head.life}"); }
                return bx;
            }
            Inputs io = Stroll(p, stats);
            if (Tune.Bombard > 0f && Pack.Slot(p, i => i.type == ItemID.Dynamite) is int stick && stick >= 0)
            {
                // Every piece of it takes the full blast and they share one life. Over the edge, never onto the platform: that is where they would stay lying.
                float off = p.Center.X / 16f - perch.Center - 0.5f; int s = off >= 0 ? 1 : -1; bool under = false;
                foreach (NPC n in Main.ActiveNPCs) if (n.realLife == head.whoAmI && Math.Abs(n.Center.X - p.Center.X) < 16 * 25) { under = true; break; }
                if (under || swinging)
                {
                    if (Shelf != 0) s = Shelf; float to = perch.Center + 0.5f + s * (Perch.Half + (Shelf != 0 ? 0.9f : -1f)); io.Dir = Steer.To(p.Center.X, p.velocity.X, to * 16, stats.Slow);
                    if (Math.Abs(p.Center.X - to * 16) < (Shelf != 0 ? 5f : 14f) && p.velocity.Y == 0f && Math.Abs(p.velocity.X) < 1f)
                    {
                        int now = Pack.Count(p, i => i.type == ItemID.Dynamite); if (now < left) thrown++; left = now; swinging = p.itemAnimation > 0;
                        if (Pack.Hold(p, stick)) { io.Aim = p.Center + (Shelf != 0 ? new Vector2(s * 40f, 200f) : new Vector2(s * 90f, 130f)); io.Use = true; } return io;
                    }
                }
            }
            if (Shoot(p, out Vector2 at)) { io.Aim = at; io.Use = Pack.Hold(p, Pack.BowSlot(p)); }
            return io;
        }

        int scout, from, lowAt, lowRow; bool scouted;
        /// <summary>Walks up to some 350 blocks each way until there is ground so low that Wyverns stay away from the box; else back to the lowest it saw.</summary>
        bool Scouted(Player p, in MoveStats stats, out Inputs io)
        {
            io = default; if (scouted) return true; Spot here = Runner.Where(p); bool ground = p.velocity.Y == 0f; Doing = "looking for low ground"; int far = (int)Tune.Scout;
            if (scout == 0) { from = here.X; scout = 1; Legs.Forget(); }
            if (ground && ++looked % 20 == 0 && scout < 3 && SkyBox.Find(here.X, here.Y, 45, out int a, out _, out int r))
            {
                if (r > lowRow) { lowRow = r; lowAt = a; } if (r >= SkyBox.Calm) { scouted = true; Legs.Forget(); BotLog.Write($"low ground at {a}, box at row {r}, Wyverns stay above {SkyBox.Calm}, {looked / 60}s", true); return true; }
            }
            if (scout < 3 && (!Main.dayTime && Main.time > 60 * 60 || looked > 60 * 240)) { scout = 3; Legs.Forget(); }
            int to = scout == 3 ? (lowRow > 0 ? lowAt : from) : Math.Clamp(from + (scout == 1 ? far : -far), 400, Main.maxTilesX - 400);
            if (Math.Abs(here.X - to) <= 4 && ground || scout == 3 && ++back > 60 * 150) { if (scout == 3) { scouted = true; Legs.Forget(); BotLog.Write($"no low ground, box at row {lowRow}, {SkyBox.Calm} wanted, {looked / 60}s", true); return true; } scout++; Legs.Forget(); }
            if (Legs.Want is not ColumnGoal c || c.X != to || Legs.Finished) Legs.Begin(new ColumnGoal(to)); io = Legs.Tick(p); return false;
        }
        int looked, back, walked;

        /// <summary>Its lasers go for where we stand when they are fired, so never stand still.</summary>
        Inputs Stroll(Player p, in MoveStats stats)
        {
            if (Boxed) return new Inputs { Dir = Steer.To(p.Center.X, p.velocity.X, perch.Center * 16 + 8, stats.Slow) };
            float dx = p.Center.X / 16f - perch.Center - 0.5f;
            if (dx > Perch.Half - 6) walk = -1; else if (dx < 6 - Perch.Half) walk = 1;
            return new Inputs { Dir = walk };
        }

        readonly List<NPC> targets = new();
        /// <summary>The line that goes through the most of it. Only what is on screen counts.</summary>
        bool Shoot(Player p, out Vector2 at)
        {
            at = aim;
            int bow = Pack.BowSlot(p); if (bow < 0) return false;
            if (seen < aimed && best > 0) return true;
            targets.Clear(); Vector2 c = p.Center;
            foreach (NPC n in Main.ActiveNPCs)
                if (!n.friendly && n.damage > 0 && !n.dontTakeDamage && Math.Abs(n.Center.X - c.X) < 940 && Math.Abs(n.Center.Y - c.Y) < 520) targets.Add(n);
            best = 0; aimed = seen + 4;
            if (targets.Count == 0) return false;
            Item ammo = p.ChooseAmmo(p.inventory[bow]);
            float speed = p.inventory[bow].shootSpeed + (ammo?.shootSpeed ?? 1f); bool pierce = ammo != null && ammo.type is ItemID.JestersArrow or ItemID.UnholyArrow;
            if (ammo?.type == ItemID.JestersArrow) speed *= 2f;
            float top = 0f; int step = Math.Max(1, targets.Count / 30);
            for (int k = 0; k < targets.Count; k += targets[k].type == NPCID.Probe ? 1 : step)
            {
                NPC n = targets[k]; float dist = Vector2.Distance(n.Center, c);
                Vector2 spot = n.Center + Drift(n) * (dist / speed), dir = spot - c; float len = dir.Length(); if (len < 1f) continue; dir /= len;
                if (!Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height)) continue;
                float score = 0f; int hits = 0;
                foreach (NPC m in targets)
                {
                    Vector2 to = m.Center - c; float d = to.Length(); to += Drift(m) * (d / speed);
                    float along = Vector2.Dot(to, dir); if (along < 0f || along > 900f) continue;
                    float off = Math.Abs(to.X * dir.Y - to.Y * dir.X); if (off > m.width * 0.5f + 2f) continue;
                    hits++; score += m.type == NPCID.Probe ? d < 350f ? 4f : 1.5f : m.type == NPCID.TheDestroyer ? 1.4f : 1f;
                }
                if (!pierce) score = Math.Min(score, 4f) + 200f / (200f + dist);
                if (score > top) { top = score; aim = Arc(c, spot, speed, ammo?.type ?? 0); best = hits; }
            }
            at = aim; return top > 0f;
        }

        /// <summary>Segments are dragged, not driven: their own velocity is always zero.</summary>
        static Vector2 Drift(NPC n) => n.type is NPCID.TheDestroyerBody or NPCID.TheDestroyerTail ? n.position - n.oldPosition : n.velocity;

        static Vector2 Arc(Vector2 from, Vector2 to, float speed, int ammo)
        {
            if (ammo == ItemID.JestersArrow) return to;
            float t = Math.Max(0f, Vector2.Distance(from, to) / speed - 15f);
            return to - new Vector2(0f, 0.05f * t * t);
        }
    }

    /// <summary>What the damage came from, for the log.</summary>
    public sealed class DestroyerHurt : ModPlayer
    {
        public static readonly Dictionary<string, (int n, int sum)> From = new();
        public override void OnHurt(Player.HurtInfo info)
        {
            if (Player.whoAmI != Main.myPlayer || Player.GetModPlayer<BotPlayer>().Job is not DestroyerFight) return;
            var s = info.DamageSource; string k = s.SourceProjectileType > 0 ? Lang.GetProjectileName(s.SourceProjectileType).Value : s.SourceNPCIndex >= 0 ? Main.npc[s.SourceNPCIndex].TypeName : "other";
            var v = From.GetValueOrDefault(k); From[k] = (v.n + 1, v.sum + info.Damage);
        }
    }

    public sealed class DestroyerKill : GlobalNPC
    {
        public override void OnKill(NPC n)
        {
            if (n.type == NPCID.TheDestroyer && Main.netMode == NetmodeID.SinglePlayer && Main.LocalPlayer.GetModPlayer<BotPlayer>().Job is DestroyerFight fight) fight.Killed();
        }
    }
}
