using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// Staying alive. Every tick it plays the next moments forward for a handful of moves and
    /// steps in when the path would run into something. Also picks weapon, target and lead.
    /// </summary>
    public class Fighter
    {
        /// <summary>Only in tests: look at every dodge, however busy the machine is. Otherwise the same game goes differently each time.</summary>
        public static bool Unhurried;
        /// <summary>How the different kinds get about.</summary>
        internal enum Way { Plain, Still, Slime, Bat, Worm, Segment, Crawl, Boulder }

        internal struct Threat
        {
            public Vector2 Pos, Vel; public int W, H, Damage; public bool Flies, Shot; public float Top; public bool Ghostly, Charging;
            public Way Way; public int Who, Ahead; public float Gap, Accel; public bool Twice;
        }

        internal static Threat Of(NPC n)
        {
            Threat e = Plain(n); e.Who = n.whoAmI; e.Ahead = -1;
            if (Tune.Models <= 0f) return e;
            switch (n.aiStyle)
            {
                case NPCAIStyleID.Worm:
                    // The game moves the parts of a worm by hand, their speed always reads zero.
                    e.Vel = n.position - n.oldPosition; e.Ghostly = true;
                    if (n.ai[1] > 0f && n.ai[1] < 200f && Main.npc[(int)n.ai[1]].active) { e.Way = Way.Segment; e.Ahead = (int)n.ai[1]; e.Gap = Vector2.Distance(n.Center, Main.npc[(int)n.ai[1]].Center); break; }
                    e.Way = Way.Worm; e.Vel = n.velocity;
                    (e.Top, e.Accel) = n.type switch { NPCID.BoneSerpentHead => (9f, 0.1f), NPCID.TombCrawlerHead => (7f, 0.1f), NPCID.GiantWormHead => (6f, 0.05f), NPCID.DiggerHead => (5.5f, 0.045f), NPCID.DevourerHead => (9f, 0.1f), NPCID.EaterofWorldsHead => (10f, 0.07f), NPCID.LeechHead => (10f, 0.3f), _ => (8f, 0.07f) };
                    break;
                case NPCAIStyleID.Bat:
                    e.Way = Way.Bat; e.Twice = n.type is NPCID.CaveBat or NPCID.JungleBat or NPCID.Hellbat or NPCID.Demon or NPCID.VoodooDemon or NPCID.GiantBat or NPCID.IlluminantBat or NPCID.IceBat;
                    break;
                case NPCAIStyleID.Caster: case NPCAIStyleID.Antlion: e.Way = Way.Still; break;
                case NPCAIStyleID.Slime: e.Way = Way.Slime; break;
                case NPCAIStyleID.Spider: e.Way = Way.Crawl; (e.Top, e.Accel) = n.type switch { NPCID.JungleCreeperWall => (3f, 0.12f), NPCID.DesertScorpionWall => (4f, 0.16f), _ => (2f, 0.08f) }; break;
            }
            return e;
        }
        static Threat Plain(NPC n) => new Threat { Pos = n.position, Vel = n.velocity, W = n.width, H = n.height, Damage = n.damage, Flies = n.noGravity, Ghostly = n.noTileCollide, Charging = n.boss && n.velocity.Length() > 4.5f, Top = Math.Clamp(n.velocity.Length() * 1.15f, n.noGravity ? 3f : 1.2f, 9f) };
        public static bool Rolls(Projectile q) => Tune.Trap > 0f && q.type is Terraria.ID.ProjectileID.Boulder or Terraria.ID.ProjectileID.MiniBoulder && q.aiStyle == 25;
        internal static Threat Of(Projectile q) => Rolls(q) ? new Threat { Pos = q.position, Vel = q.velocity, W = q.width, H = q.height, Damage = q.damage * 2, Way = Way.Boulder } : new Threat { Pos = q.position, Vel = q.velocity * (q.extraUpdates + 1), W = q.width, H = q.height, Damage = q.damage * 2, Shot = true };

        static int Look => (int)Tune.Look;
        readonly List<Threat> threats = new();
        readonly List<Threat> sim = new();
        int hold, heldDir, heldJump, jumpAge;
        public bool Dodging => hold > 0;
        public int Dodges;
        float nerve;
        bool boss;
        /// <summary>Shoot at everything on screen: more kills make room for new arrivals.</summary>
        public bool LongShots;
        /// <summary>No dodging until then.</summary>
        public int Brave;
        public NPC Nearest { get; private set; }
        /// <summary>How many enemies are close enough to matter.</summary>
        public int Crowd { get; private set; }
        /// <summary>Of those within sight, how many come straight through walls.</summary>
        public int Diggers { get; private set; }
        /// <summary>A boulder is loose around here.</summary>
        public bool Rolling { get; private set; }
        public float NearestDistance { get; private set; } = float.MaxValue;

        public void Look4Threats(Player p)
        {
            threats.Clear();
            boss = false; Diggers = 0;
            Nearest = null; NearestDistance = float.MaxValue; Crowd = 0;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.CountsAsACritter || n.townNPC) continue;
                float d = Vector2.Distance(n.Center, p.Center) - n.width * 0.5f;
                boss |= n.boss;
                if (d > (n.boss ? 1100f : LongShots ? 800f : 700f)) continue;
                if (d < 500f) Crowd++;
                if (n.noTileCollide || n.aiStyle == NPCAIStyleID.Worm) Diggers++;
                if (!n.dontTakeDamage && d < NearestDistance) { NearestDistance = d; Nearest = n; }
                // Something on the far side of a wall isn't coming through it, unless it is the kind that does.
                // Right next to it a corner of rock hides nothing: that one is about to come round it.
                bool open = n.noTileCollide || d < Tune.Close || Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height);
                if (d < (n.boss ? 620f : LongShots ? Math.Min(Tune.See, Tune.HuntSee) : Tune.See) && open)
                    if (Habits.Fear(n.type) is > 0 and int afraid) { var z = Of(n); for (int q = 0; q < afraid; q++) z = Hotter(z); threats.Add(z); } else threats.Add(Tune.Scald > 0f && !p.fireWalk && Fiery(n.type) && !p.HasBuff(Terraria.ID.BuffID.OnFire) ? Hotter(Of(n)) : Of(n));
            }
            Rolling = false; foreach (Projectile q in Main.ActiveProjectiles) if (Rolls(q) && Vector2.Distance(q.Center, p.Center) < 900f) Rolling = true;
            foreach (Projectile q in Main.ActiveProjectiles)
                if (q.hostile && q.damage > 0 && Vector2.Distance(q.Center, p.Center) < (Rolls(q) ? 900f : 420f))
                    threats.Add(Of(q));
        }

        /// <summary>Stuck in cobweb: it hardly moves, whatever keys are down.</summary>
        public static bool InWeb(Player p)
        {
            for (int x = (int)(p.position.X / 16f); x <= (int)((p.position.X + p.width) / 16f); x++)
                for (int y = (int)(p.position.Y / 16f); y <= (int)((p.position.Y + p.height) / 16f); y++)
                    if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Cobweb) return true;
            return false;
        }

        /// <summary>Overrides the movement in io if following it would get the player hit. Returns true if it did.</summary>
        public bool Dodge(Player p, in MoveStats stats, ref Inputs io, int heading)
        {
            AskedAt = Main.GameUpdateCount; Shy = Tune.Web > 0f && InWeb(p) ? "in a web" : threats.Count == 0 ? "sees nobody" : Main.GameUpdateCount < Brave ? "being brave" : LongShots && Prey(p) ? "prey" : "";
            if (Tune.Web > 0f && InWeb(p)) { hold = 0; return false; }   // no jumping about with both feet in it: shoot, and cut a way out
            if (threats.Count == 0 || !boss && Main.GameUpdateCount < Brave) { hold = 0; return false; }
            // What it knows by heart it plays out before it moves.
            if (Tune.Peek > 0f && !boss && !(LongShots && Tune.PeekPrey < 1f && Prey(p)) && Foresight.Knows(p, Tune.PeekNear)) return Foresee(p, stats, ref io, heading);
            // The network that taught itself: 1 lets it pick the way out once there is reason to dodge, 2 lets it steer whenever something is close.
            if (Tune.Pilot >= 2f && !boss && Pilot.Ready && Pilot.Knows(p, Tune.PilotNear)) return Fly(p, stats, ref io, heading);
            if (hold > 0)
            {
                hold--; jumpAge++;
                // Things changed since: better think again than run into it.
                if (Tune.Again > 0f && !boss && hold > 0 && hold % 3 == 0 && Risk(p, stats, heldDir, Math.Max(0, heldJump - jumpAge), heading) >= 0f && hurt > Tune.Again) { hold = 0; goto think; }
                io.Dir = heldDir; io.Jump = jumpAge < heldJump; io.Down = false;
                return true;
            }
        think:
            nerve = Math.Max(0f, nerve - Tune.Calm);
            float asPlanned = Risk(p, stats, io.Dir, io.Jump ? 12 : 0, heading);
            // A scratch isn't worth stopping for, and the longer it has been hopping about the braver it gets.
            if (boss || Meek(p)) nerve = 0f;   // no getting used to a boss, nor to anything in hardmode with a gold bow
            if (Tune.Judge > 0f && !boss && Judge.Ready ? hurt < Tune.Dodge * (Meek(p) ? 0.5f : 1f) + nerve * (p.statLife / (float)p.statLifeMax2) && outlook < (LongShots ? Math.Max(Tune.JudgeCare, Tune.HuntCare) : Tune.JudgeCare)
                : asPlanned < (boss ? 3f : Tune.Dodge) + nerve * (p.statLife / (float)p.statLifeMax2)) return false;

            if (Tune.Pilot == 1f && !boss && Pilot.Ready && Pilot.Knows(p, 1000f)) { flying = 0; return Fly(p, stats, ref io, heading, (int)Tune.Commit); }

            float best = asPlanned - (boss ? 1f : Tune.Gain); int bd = 0, bj = -1;
            bool ground = p.velocity.Y == 0f && p.releaseJump;
            for (int d = -1; d <= 1; d++)
                foreach (int j in ground ? Tune.Fine > 0f && !boss ? jumpsFine : jumpsGround : p.jump > 0 ? jumpsAir : jumpsNone)
                {
                    float r = Risk(p, stats, d, j, heading) + (boss || j == 0 ? 0f : Tune.Leap);
                    if (r < best) { best = r; bd = d; bj = j; }
                }
            // Against a charge, the right jump is often one that starts a moment from now.
            if (boss && ground)
                for (int d = -1; d <= 1; d++)
                    for (int wait = 6; wait <= 24; wait += 6)
                    {
                        float r = Risk(p, stats, d, 16, heading, wait) + 0.5f;
                        if (r < best) { best = r; bd = d; bj = 0; }
                    }
            // One move is rarely the whole answer: over it and then back, wait and then jump. Only the first part is done, then it looks again.
            float ask = boss ? 4f : Tune.PlanAt;
            if (Tune.Plans > 0f && best > ask)
            {
                long stop = Unhurried ? long.MaxValue : System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 400;   // at most 2.5 ms of it
                for (int d = -1; d <= 1 && best > ask; d++)
                    foreach (int j in ground ? jumpsGround : p.jump > 0 ? jumpsAir : jumpsNone)
                        for (int turn = 14; turn <= 34; turn += 20)
                            for (int e = -1; e <= 1; e++)
                                for (int h = 0; h <= 14; h += 14)
                                {
                                    if (e == d && h == 0 || System.Diagnostics.Stopwatch.GetTimestamp() > stop) continue;
                                    float r = Risk(p, stats, d, j, heading, 0, turn, e, h) + 0.7f;
                                    if (r < best) { best = r; bd = d; bj = j; }
                                }
            }
            // Only while it is being taught: something else now and then, or it never finds out what that would have done.
            if (Tune.Explore > 0f && Main.rand.NextFloat() < Tune.Explore) { bd = Main.rand.Next(-1, 2); bj = ground ? jumpsGround[Main.rand.Next(jumpsGround.Length)] : 0; }
            if (bj < 0) return false;
            Dodges++;
            nerve = Math.Min(40f, nerve + Tune.Nerve);
            hold = boss ? 5 : (int)Tune.Commit; heldDir = bd; heldJump = bj; jumpAge = 0;
            io.Dir = bd; io.Jump = bj > 0; io.Down = false;
            return true;
        }

        /// <summary>A weapon and armor for hardmode: a cobalt repeater does 35 a shot, and below 20 defense a Skeleton Archer needs three arrows.</summary>
        public static bool Worthy(Player p) => Gear.Shot(p) >= 33f && p.statDefense >= 20;
        public static bool Meek(Player p) => Tune.Meek > 0f && Main.hardMode && Main.wofNPCIndex < 0 && !Worthy(p);
        /// <summary>The one it is hunting is in reach: then it is about shooting, not about getting away.</summary>
        static bool Prey(Player p) { foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.VoodooDemon && Vector2.Distance(n.Center, p.Center) < 900f) return true; return false; }
        /// <summary>What it last thought carrying on would cost, and when it thought so.</summary>
        public float Belief; public uint BeliefAt, AskedAt; public string Shy = "";
        readonly Foresight fore = new(); int calmFor, foreFor, foreDir; bool foreJump; uint foreAt;
        /// <summary>Carries on when that costs nothing worth mentioning in the small copy of the game, and otherwise takes the way that costs least.</summary>
        bool Foresee(Player p, in MoveStats stats, ref Inputs io, int heading)
        {
            if (Main.GameUpdateCount - foreAt > 10) { calmFor = foreFor = 0; fore.Forget(); }
            foreAt = Main.GameUpdateCount; hold = 0;
            if (foreFor > 0) { foreFor--; io.Dir = foreDir; io.Jump = foreJump; io.Down = false; return true; }
            if (calmFor > 0) { calmFor--; return false; }
            int Buff(int id) { int z = p.FindBuffIndex(id); return z < 0 ? 0 : p.buffTime[z]; }
            fore.See(p, stats, Buff(BuffID.OnFire), Buff(BuffID.Burning));
            float carry = fore.Cost(io.Dir, io.Jump, (int)Tune.PeekFar, 2); Belief = carry; BeliefAt = Main.GameUpdateCount;
            if (carry <= (LongShots ? Tune.PeekHunt : Tune.PeekCare)) { calmFor = 3; fore.Forget(); return false; }
            if (heading == 0) { var legs = p.GetModPlayer<BotPlayer>().Legs; if (legs.Steps.Count > legs.Index) { int far = legs.Steps[Math.Min(legs.Steps.Count - 1, legs.Index + 10)].To.X - Runner.Where(p).X; heading = Math.Abs(far) < 3 ? 0 : Math.Sign(far); } }
            (foreDir, foreJump) = fore.Think(heading, (int)Tune.PeekFar, 1, Tune.PeekWay, 12, 6); foreFor = 5; Dodges++;
            io.Dir = foreDir; io.Jump = foreJump; io.Down = false; return true;
        }

        int flying, flyDir; bool flyJump;
        bool Fly(Player p, in MoveStats stats, ref Inputs io, int heading, int keep = 0)
        {
            if (flying <= 0)
            {
                // Which way the trip goes, a few steps ahead.
                var legs = p.GetModPlayer<BotPlayer>().Legs; if (heading == 0 && legs.Steps.Count > legs.Index) { int far = legs.Steps[Math.Min(legs.Steps.Count - 1, legs.Index + 10)].To.X - Runner.Where(p).X; heading = Math.Abs(far) < 3 ? 0 : Math.Sign(far); }
                (flyDir, flyJump) = Pilot.Steer(p, stats, heading); flying = 3; Dodges++;
            }
            flying--;
            // When it only picks the way out, it keeps at it for a bit.
            if (keep > 0) { hold = 2; heldDir = flyDir; heldJump = flyJump ? 99 : 0; jumpAge = 0; } else hold = 0;
            io.Dir = flyDir; io.Jump = flyJump; io.Down = false;
            return true;
        }

        /// <summary>Would its leading edge end up in a wall? Two points are enough for a prediction.</summary>
        static bool Hits(Vector2 pos, Vector2 vel, int w, int h)
        {
            int x = (int)((pos.X + vel.X + (vel.X > 0f ? w : 0)) / 16f), y = (int)((pos.Y + vel.Y + h * 0.5f) / 16f);
            return Grid.InBounds(x, y) && Grid.Solid(x, y);
        }

        /// <summary>The same rules the game moves these by, as far as they can be known from watching.</summary>
        static void Special(ref Threat e, Vector2 c, float floor, Vector2? ahead)
        {
            Vector2 mid = e.Pos + new Vector2(e.W, e.H) * 0.5f;
            switch (e.Way)
            {
                case Way.Still: return;
                case Way.Boulder:
                    if (e.Vel.Y <= 6f && e.Vel.X != 0f && Math.Abs(e.Vel.X) < 7f) e.Vel.X += 0.05f * Math.Sign(e.Vel.X);
                    e.Vel.Y = Math.Min(e.Vel.Y, 16f) + 0.3f; Vector2 full = e.Vel; e.Vel = Collision.TileCollision(e.Pos, full, e.W, e.H, true, true, 1);
                    if (e.Vel.Y != full.Y && full.Y > 5f) e.Vel.Y = -full.Y * 0.2f; if (e.Vel.X != full.X) { e.Damage = 0; e.Pos.Y -= 99999f; return; }   // broke
                    e.Pos += e.Vel; return;
                case Way.Segment:
                    if (ahead is Vector2 a) { Vector2 to = a - mid; float len = to.Length(); if (len > 0.1f) { e.Vel = to * ((len - e.Gap) / len); } }
                    e.Pos += e.Vel; return;
                case Way.Slime:
                    if (e.Vel.Y == 0f) { e.Vel.X *= 0.8f; }
                    else { e.Vel.Y = Math.Min(e.Vel.Y + 0.3f, 10f); if (Hits(e.Pos, e.Vel, e.W, e.H)) e.Vel.X = 0f; int fy = (int)((e.Pos.Y + e.H + e.Vel.Y) / 16f), fx = (int)(mid.X / 16f); if (e.Vel.Y > 0f && Grid.InBounds(fx, fy) && Grid.Support(fx, fy)) e.Vel.Y = 0f; }
                    e.Pos += e.Vel; return;
                case Way.Bat:
                    int dx = c.X < mid.X ? -1 : 1, dy = c.Y < mid.Y ? -1 : 1;
                    for (int k = e.Twice ? 2 : 1; k > 0; k--)
                    {
                        if (e.Vel.X * dx < 4f) { e.Vel.X += 0.1f * dx; if (e.Vel.X * dx < -4f) e.Vel.X += 0.1f * dx; else if (e.Vel.X * dx < 0f) e.Vel.X -= 0.05f * dx; if (e.Vel.X * dx > 4f) e.Vel.X = 4f * dx; }
                        if (e.Vel.Y * dy < 1.5f) { e.Vel.Y += 0.04f * dy; if (e.Vel.Y * dy < -1.5f) e.Vel.Y += 0.05f * dy; else if (e.Vel.Y * dy < 0f) e.Vel.Y -= 0.03f * dy; if (e.Vel.Y * dy > 1.5f) e.Vel.Y = 1.5f * dy; }
                    }
                    if (!e.Ghostly && Hits(e.Pos, new Vector2(e.Vel.X, 0f), e.W, e.H)) { e.Vel.X *= -0.5f; if (Math.Abs(e.Vel.X) < 2f) e.Vel.X = 2f * Math.Sign(e.Vel.X); }
                    if (!e.Ghostly) { int hy = (int)((e.Vel.Y > 0f ? e.Pos.Y + e.H + e.Vel.Y : e.Pos.Y + e.Vel.Y) / 16f), hx = (int)(mid.X / 16f); if (Grid.InBounds(hx, hy) && Grid.Solid(hx, hy)) { e.Vel.Y *= -0.5f; if (Math.Abs(e.Vel.Y) < 1f) e.Vel.Y = Math.Sign(e.Vel.Y); } }
                    e.Pos += e.Vel; return;
                case Way.Crawl:
                    Vector2 way = c - mid; way *= e.Top / Math.Max(1f, way.Length());
                    if (e.Vel.X < way.X) e.Vel.X += e.Vel.X < 0f && way.X > 0f ? e.Accel * 2f : e.Accel; else if (e.Vel.X > way.X) e.Vel.X -= e.Vel.X > 0f && way.X < 0f ? e.Accel * 2f : e.Accel;
                    if (e.Vel.Y < way.Y) e.Vel.Y += e.Vel.Y < 0f && way.Y > 0f ? e.Accel * 2f : e.Accel; else if (e.Vel.Y > way.Y) e.Vel.Y -= e.Vel.Y > 0f && way.Y < 0f ? e.Accel * 2f : e.Accel;
                    if (Hits(e.Pos, new Vector2(e.Vel.X, 0f), e.W, e.H)) e.Vel.X *= -0.5f;
                    int cy = (int)((e.Vel.Y > 0f ? e.Pos.Y + e.H + e.Vel.Y : e.Pos.Y + e.Vel.Y) / 16f), cx = (int)(mid.X / 16f); if (Grid.InBounds(cx, cy) && Grid.Solid(cx, cy)) e.Vel.Y *= -0.5f;
                    e.Pos += e.Vel; return;
                case Way.Worm:
                    bool dig = false; float top = e.Top, acc = e.Accel;
                    for (int x = (int)(e.Pos.X / 16f); x <= (int)((e.Pos.X + e.W) / 16f) && !dig; x++) for (int y = (int)(e.Pos.Y / 16f); y <= (int)((e.Pos.Y + e.H) / 16f) && !dig; y++) dig = Grid.InBounds(x, y) && (Grid.Solid(x, y) || Main.tile[x, y].LiquidAmount > 64);
                    ref Vector2 v = ref e.Vel; Vector2 want = c - mid;
                    if (!dig)
                    {
                        v.Y = Math.Min(top, v.Y + 0.11f);
                        if (Math.Abs(v.X) + Math.Abs(v.Y) < top * 0.4f) v.X += acc * 1.1f * (v.X < 0f ? -1 : 1);
                        else if (v.Y == top) v.X += acc * Math.Sign(want.X - v.X);
                        else if (v.Y > 4f) v.X += acc * 0.9f * (v.X < 0f ? 1 : -1);
                    }
                    else
                    {
                        float ax = Math.Abs(want.X), ay = Math.Abs(want.Y); want *= top / Math.Max(1f, want.Length());
                        if (v.X * want.X > 0f || v.Y * want.Y > 0f)
                        {
                            v.X += acc * Math.Sign(want.X - v.X); v.Y += acc * Math.Sign(want.Y - v.Y);
                            if (Math.Abs(want.Y) < top * 0.2f && v.X * want.X < 0f) v.Y += acc * 2f * (v.Y > 0f ? 1 : -1);
                            if (Math.Abs(want.X) < top * 0.2f && v.Y * want.Y < 0f) v.X += acc * 2f * (v.X > 0f ? 1 : -1);
                        }
                        else if (ax > ay) { v.X += acc * 1.1f * Math.Sign(want.X - v.X); if (Math.Abs(v.X) + Math.Abs(v.Y) < top * 0.5f) v.Y += acc * (v.Y > 0f ? 1 : -1); }
                        else { v.Y += acc * 1.1f * Math.Sign(want.Y - v.Y); if (Math.Abs(v.X) + Math.Abs(v.Y) < top * 0.5f) v.X += acc * (v.X > 0f ? 1 : -1); }
                    }
                    e.Pos += v; return;
            }
        }

        /// <summary>Middle of the part a worm segment hangs on, where it is by now. Heads first, so the chain pulls along.</summary>
        static Vector2? Ahead(List<Threat> all, in Threat e)
        {
            if (e.Way != Way.Segment) return null;
            foreach (Threat o in all) if (!o.Shot && o.Who == e.Ahead) return o.Pos + new Vector2(o.W, o.H) * 0.5f;
            return null;
        }

        /// <summary>One tick of what an enemy or a shot is going to do, with the player's middle at c.</summary>
        internal static void Advance(ref Threat e, Vector2 c, float floor, Vector2? ahead = null)
        {
            if (e.Way != Way.Plain && !e.Charging) { Special(ref e, c, floor, ahead); return; }
            if (!e.Shot && !e.Charging)   // a boss in mid-charge flies straight, it doesn't steer
            {
                Vector2 to = c - (e.Pos + new Vector2(e.W, e.H) * 0.5f);
                if (e.Flies)
                {
                    float len = Math.Max(1f, to.Length());
                    e.Vel += to / len * 0.09f;
                    float sp = e.Vel.Length();
                    if (sp > e.Top) e.Vel *= e.Top / sp;
                }
                else
                {
                    e.Vel.X = MathHelper.Clamp(e.Vel.X + Math.Sign(to.X) * 0.07f, -e.Top, e.Top);
                    if (e.Vel.Y != 0f) e.Vel.Y = Math.Min(e.Vel.Y + 0.3f, 10f);
                    if (e.Vel.Y > 0f && e.Pos.Y + e.H >= floor) e.Vel.Y = 0f;
                }
            }
            if (!e.Shot && !e.Ghostly && Hits(e.Pos, e.Vel, e.W, e.H)) { e.Vel.X = 0f; if (Hits(e.Pos, e.Vel, e.W, e.H)) e.Vel.Y = 0f; }
            e.Pos += e.Vel;
        }

        static readonly int[] jumpsGround = { 0, 5, 16 }, jumpsFine = { 0, 3, 6, 10, 16 }, jumpsAir = { 0, 14 }, jumpsNone = { 0 };

        float hurt, outlook;   // of the last look ahead: what hits, and what the judge thinks of the rest
        /// <summary>Those that set you on fire: the burning costs more than the bite.</summary>
        static bool Fiery(int t) => t is Terraria.ID.NPCID.Hellbat or Terraria.ID.NPCID.Lavabat or Terraria.ID.NPCID.LavaSlime or Terraria.ID.NPCID.FireImp or Terraria.ID.NPCID.BurningSphere or Terraria.ID.NPCID.MeteorHead;
        static Threat Hotter(Threat t) { t.Damage += (int)Tune.Scald; return t; }

        /// <summary>The next hit could be the last one.</summary>
        public bool Mortal(Player p)
        {
            foreach (Threat t in threats) if (Vector2.Distance(t.Pos, p.position) < 260f && t.Damage * 1.15f - p.statDefense * 0.5f >= p.statLife) return true;
            return false;
        }

        internal List<Threat> Seen => threats;

        float Risk(Player p, in MoveStats stats, int dir, int jump, int heading, int wait = 0, int turn = 999, int then = 0, int hop = 0)
        {
            Ghost g = Ghost.From(p, stats);
            sim.Clear(); sim.AddRange(threats);
            float risk = 0f, startY = p.position.Y; bool trapped = false;
            int safeUntil = p.immune ? p.immuneTime : 0;
            bool judge = Tune.Judge > 0f && !boss && Judge.Ready; int look = judge ? (int)Tune.JudgeAt : Look; float full = judge ? Look : look;
            for (int t = 0; t < look; t++)
            {
                if (t < turn) g.Step(dir, t >= wait && t < wait + jump); else g.Step(then, t < turn + hop);
                Vector2 c = g.Pos + new Vector2(10f, 21f);
                if (!trapped && t % 3 == 0)
                {
                    int fy = (int)((g.Bottom - 2f) / 16f), fl = (int)(g.Pos.X / 16f), fr = (int)((g.Pos.X + Ghost.W) / 16f);
                    if (Grid.InBounds(fl, fy) && (Grid.Hurts(fl, fy) || Grid.Hurts(fr, fy))) { trapped = true; risk += Tune.Thorns; }   // pressure plates, thorns
                }
                for (int i = 0; i < sim.Count; i++)
                {
                    Threat e = sim[i];
                    Advance(ref e, c, startY + Ghost.H, Ahead(sim, e));
                    sim[i] = e;
                    if (t >= safeUntil && e.Pos.X < g.Pos.X + Ghost.W + 3f && e.Pos.X + e.W > g.Pos.X - 3f && e.Pos.Y < g.Pos.Y + Ghost.H + 2f && e.Pos.Y + e.H > g.Pos.Y - 2f)
                    {
                        risk += Math.Max(2f, e.Damage - p.statDefense * 0.5f) * 100f / Math.Max(20f, p.statLife) * (boss ? 1.3f - t / full : 0.8f + Tune.Soon * (0.5f - t / full));
                        safeUntil = t + 40;
                    }
                }
            }
            if (!boss && risk > 95f) risk += Tune.Fatal;   // this one it does not walk away from
            hurt = risk;
            // What comes after that: ask what became of others who ended up like this.
            if (judge) { outlook = Judge.Of(p, g, sim, risk * p.statLife / 100f); risk += outlook * 100f * Tune.Judge; }
            // Don't dodge into something worse.
            float fell = (g.Pos.Y - startY) / 16f;
            if (fell > 12f || (g.Vel.Y > 7f)) risk += Tune.Plunge;
            int cx = (int)(g.Pos.X + 10f) / 16, cy = (int)(g.Bottom - 4f) / 16;
            // Still in the air at the end of it: what is down there? Look until there is ground.
            for (int k = 0; k < (g.Vel.Y == 0f ? 4 : 45); k++)
            {
                if (!Grid.InBounds(cx, cy + k) || k > 0 && Grid.Support(cx, cy + k) && Grid.Support(cx + 1, cy + k)) break;
                if (Grid.BadLiquid(cx, cy + k) || Grid.BadLiquid(cx + 1, cy + k)) { risk += Tune.Burn; break; }
            }
            if (Grid.HeadUnder((int)Math.Round((g.Pos.X - 6f) / 16f), cy)) risk += Tune.Head;
            return risk - (g.Pos.X - p.position.X) * heading * (boss ? 0.012f : Tune.Press);
        }

        /// <summary>Seconds of shooting until it is dead, if every shot lands. An Armored Skeleton with 340 life and 36 defense against a tungsten bow: a minute.</summary>
        public static float Long(Player p, NPC n)
        {
            int b = Pack.BowSlot(p), slot = b >= 0 ? b : Pack.MeleeSlot(p); if (slot < 0) return 999f; Item it = p.inventory[slot]; float shot = Math.Max(1f, (b >= 0 ? Gear.Shot(p) : p.GetWeaponDamage(it)) - n.defense * 0.5f); return n.life / shot * Math.Max(it.useTime, it.useAnimation) / 60f;
        }
        static bool Tedious(Player p, NPC n) => Tune.Bother > 0f && !n.boss && Long(p, n) > Tune.Bother;
        /// <summary>Nobody close who means harm.</summary>
        public static bool QuietFor(Player p) { foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0 && !n.CountsAsACritter && Vector2.DistanceSquared(n.Center, p.Center) < 260f * 260f) return false; return true; }
        public string Aimed => aimed?.TypeName ?? "";
        NPC foe, aimed; int foeLife, foeTicks;
        /// <summary>Worth stopping for: close, in plain sight, and getting hurt by what we throw at it.</summary>
        public bool Engaged(Player p)
        {
            if (Tune.Stand <= 0f || boss || Main.GameUpdateCount < Brave) return false;
            NPC near = null; float best = Tune.Stand;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.dontTakeDamage || n.CountsAsACritter || n.townNPC || n.realLife >= 0) continue;
                float d = Vector2.Distance(n.Center, p.Center) - n.width * 0.5f;
                if (d > 48f && Tedious(p, n)) continue;
                if (d < best && Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height) && (n.type != Terraria.ID.NPCID.VoodooDemon || HellRun.Shoot(n))) { best = d; near = n; }
            }
            if (near == null) { if (foeTicks > 0) foeTicks--; return false; }
            if (near != foe || near.life < foeLife) { foe = near; foeLife = near.life; if (near.life < near.lifeMax) foeTicks = Math.Min(foeTicks, 120); }
            // Not getting anywhere with this one: carry on with the trip for a while.
            if (++foeTicks > 60 * Tune.StandSeconds) { if (foeTicks > 60 * Tune.StandSeconds + 300) foeTicks = 0; return false; }
            return true;
        }

        /// <summary>Shoot or swing at the best target. Returns true if the hands are now busy with a weapon.</summary>
        int vainAt = -1, vainLife, vainTicks; readonly uint[] vain = new uint[Main.maxNPCs + 1];
        public bool Attack(Player p, ref Inputs io, bool handsNeeded)
        {
            if (Nearest == null) return false;
            float range = handsNeeded ? Tune.Hands : LongShots ? 760f : Tune.Range;
            int tries = 0;
            again:
            NPC target = null; float best = float.MaxValue;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.dontTakeDamage || n.CountsAsACritter || n.townNPC || tries > 0 && covered[n.whoAmI] == Main.GameUpdateCount) continue;
                float d = Vector2.Distance(n.Center, p.Center) - n.width * 0.5f;
                if (d > (n.boss ? 950f : range) || !Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height) && !(Tune.Peer > 0f && !handsNeeded && d < Tune.Peer && !n.boss && Gap(p, n))) continue;
                if (n.type == Terraria.ID.NPCID.VoodooDemon && !HellRun.Shoot(n)) continue;   // its doll must not fall into lava
                if (Tune.Pass > 0f && !LongShots && Outrun(p, n, d, io.Dir)) continue;
                if (handsNeeded && d > 60f && Tedious(p, n)) continue;   // there is work to do, and that one is slow to die
                if (handsNeeded && Main.GameUpdateCount < vain[n.whoAmI] && d > 60f) continue;   // couldn't hit that one, and there is work to do
                float score = d + n.life * Tune.Weak - (n.boss ? 0f : n.damage * Tune.Fierce + (n == aimed ? Tune.Stick : 0f));
                if (score < best) { best = score; target = n; }
            }
            // In sight, but the arrow drops and there is a floor or an edge in its way: the hands are better used, and so is the arrow.
            if (Tune.Clear > 0f && target != null && !target.boss && Pack.BowSlot(p) is int b && b >= 0 && Vector2.Distance(target.Center, p.Center) > 100f && !Reaches(p, Lead(p, target, p.inventory[b]), target, p.inventory[b].shootSpeed + 3f))
            {
                if (Tune.Sure >= 1f && ++tries < 4) { covered[target.whoAmI] = Main.GameUpdateCount; goto again; }
                aimed = null; return false;
            }
            aimed = target;
            if (target == null) return false;
            if (handsNeeded && !target.boss)
            {
                if (vainAt != target.whoAmI || target.life < vainLife) vainTicks = 0;
                vainAt = target.whoAmI; vainLife = target.life;
                if (++vainTicks > 60 * 4) { vain[target.whoAmI] = Main.GameUpdateCount + 60 * 20; vainTicks = 0; BotLog.Write($"can't hit that {target.TypeName}, back to work"); }
            }

            float gap = Vector2.Distance(target.Center, p.Center) - target.width * 0.5f;
            int melee = Pack.MeleeSlot(p), bow = Pack.BowSlot(p);
            float reach = melee < 0 ? 0f : p.inventory[melee].useStyle == ItemUseStyleID.Rapier ? 46f : 52f;
            // With a bow and arrows, stay out of arm's reach business: a swing locks it in place next to the enemy and hits for less.
            // Unless the sword is simply the better weapon: then whatever comes close gets that.
            if (bow >= 0 && !(Tune.Blade > 0f && melee >= 0 && Better(p, p.inventory[melee], p.inventory[bow], target, ref reach))) reach = Math.Min(reach, Tune.Swing);
            // Right on top of it counts as closer than nothing: still the bow, not whatever sword is in the bag.
            int slot = gap < reach && melee >= 0 && (Tune.Point <= 0f || bow < 0 || reach > 0f) ? melee : bow >= 0 ? bow : gap < reach + 40f ? melee : -1;
            if (slot < 0) return false;
            Item it = p.inventory[slot];
            bool ready = Pack.Hold(p, slot);
            io.Aim = slot == bow ? Lead(p, target, it) : target.Center;
            io.Use = ready && (it.autoReuse || p.releaseUseItem);
            return true;
        }

        /// <summary>Walks, and is being left behind or on another level: saves the arrow, and doesn't make it come closer.
        /// Whatever flies or shoots gets shot, and so do slimes while there is no gel for torches.</summary>
        static bool Outrun(Player p, NPC n, float d, int dir)
        {
            if (n.boss || n.noGravity || n.noTileCollide || d < 110f || dir == 0 || Math.Abs(p.velocity.X) < 1.5f || n.life < n.lifeMax) return false;
            if (n.aiStyle is not (NPCAIStyleID.Slime or NPCAIStyleID.Fighter) || NPCID.Sets.ProjectileNPC[n.type] || n.type is NPCID.GoblinArcher or NPCID.SkeletonArcher or NPCID.Salamander) return false;
            if (n.aiStyle == NPCAIStyleID.Slime && Pack.Count(p, i => i.type == ItemID.Gel) < 12) return false;
            float dx = n.Center.X - p.Center.X;
            return dx * dir < 0f && Math.Abs(n.velocity.X) <= Math.Abs(p.velocity.X) + 0.5f || Math.Abs(n.Center.Y - p.Center.Y) > 110f && dx * dir < 200f;
        }

        readonly uint[] covered = new uint[Main.maxNPCs + 1];
        /// <summary>The game's own line of sight says no as soon as an edge is near it, in a corner nearly always. What counts is whether the arrow gets there.</summary>
        static bool Gap(Player p, NPC n) => Pack.BowSlot(p) is int b && b >= 0 && Reaches(p, Lead(p, n, p.inventory[b]), n, p.inventory[b].shootSpeed + 3f);
        /// <summary>An arrow is ten pixels wide.</summary>
        internal static bool Bumps(Vector2 at) => Collision.SolidCollision(at - new Vector2(5f, 5f), 10, 10);
        internal static bool Free(Player p, NPC n, Item bow) => Reaches(p, Lead(p, n, bow), n, bow.shootSpeed + 3f);
        static bool Reaches(Player p, Vector2 aim, NPC n, float speed)
        {
            Vector2 v = aim - p.Center, at = p.Center; float len = v.Length(); if (len < 1f) return true; v *= speed / len;
            float far = Vector2.Distance(n.Center, p.Center) - n.width * 0.5f - 20f;
            for (int t = 1; t < 120; t++)
            {
                if (t > 15) v.Y += 0.1f;
                at += v; if (Vector2.Distance(at, p.Center) > far) return true;
                if (Tune.Sure >= 1f && Bumps(at)) return false;
                if (Grid.InBounds((int)(at.X / 16f), (int)(at.Y / 16f)) && Grid.Solid((int)(at.X / 16f), (int)(at.Y / 16f))) return false;
            }
            return true;
        }

        /// <summary>Damage per second after defense, up close: is the sword worth it? A longer blade reaches further.</summary>
        static bool Better(Player p, Item sword, Item bow, NPC n, ref float reach)
        {
            if (sword.pick > 0 || sword.axe > 0 || sword.noMelee || p.HasBuff(Terraria.ID.BuffID.Burning)) return false;
            int arrow = 0;
            for (int i = 54; i < 58 && arrow == 0; i++) if (p.inventory[i].ammo == bow.useAmmo) arrow = p.inventory[i].damage;
            for (int i = 0; i < 54 && arrow == 0; i++) if (p.inventory[i].ammo == bow.useAmmo) arrow = p.inventory[i].damage;
            float Rate(float damage, int every) => Math.Max(1f, damage - n.defense * 0.5f) * 60f / Math.Max(1, every);
            float cut = Rate(p.GetWeaponDamage(sword), sword.useAnimation), shot = Rate(p.GetWeaponDamage(bow) + arrow, bow.useTime);
            if (sword.useStyle == ItemUseStyleID.Swing) reach = Math.Max(40f, sword.width * sword.scale * p.GetAdjustedItemScale(sword) / Math.Max(0.01f, sword.scale) + 14f);
            // A swing hits everything in front, and knocks it back.
            int close = 0;
            foreach (NPC o in Main.ActiveNPCs) if (!o.friendly && o.damage > 0 && !o.dontTakeDamage && Vector2.Distance(o.Center, p.Center) - o.width * 0.5f < reach) close++;
            return cut * Math.Max(1, close) > shot * 1.15f;
        }

        /// <summary>Where to point so the arrow and the target arrive together. Arrows fly flat for 15 ticks, then drop.</summary>
        internal static Vector2 Lead(Player p, NPC n, Item bow)
        {
            float speed = bow.shootSpeed + 3f;
            Vector2 aim = n.Center;
            if (Tune.Aim > 0f && !n.boss && n.aiStyle != NPCAIStyleID.Worm)
            {
                // Play it forward the way it moves, until an arrow would have caught up with it.
                Threat e = Of(n);
                for (int t = 1; t <= 70; t++)
                {
                    Advance(ref e, p.Center, p.Bottom.Y);
                    aim = e.Pos + new Vector2(e.W, e.H) * 0.5f;
                    if (Vector2.Distance(aim, p.Center) <= speed * t) { float f = Math.Max(0f, t - 15f); return aim - new Vector2(0f, 0.05f * f * f); }
                }
                aim = n.Center;
            }
            for (int i = 0; i < 3; i++)
            {
                float t = Vector2.Distance(aim, p.Center) / speed;
                float fall = Math.Max(0f, t - 15f);
                aim = n.Center + new Vector2(n.velocity.X * t, n.noGravity ? n.velocity.Y * t : 0f) - new Vector2(0f, 0.05f * fall * fall);
            }
            return aim;
        }
    }
}
