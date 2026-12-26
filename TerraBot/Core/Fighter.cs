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
        struct Threat
        {
            public Vector2 Pos, Vel; public int W, H, Damage; public bool Flies, Shot; public float Top; public bool Ghostly, Charging;
        }

        const int Look = 48;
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
        public float NearestDistance { get; private set; } = float.MaxValue;

        public void Look4Threats(Player p)
        {
            threats.Clear();
            boss = false;
            Nearest = null; NearestDistance = float.MaxValue; Crowd = 0;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.CountsAsACritter || n.townNPC) continue;
                float d = Vector2.Distance(n.Center, p.Center) - n.width * 0.5f;
                boss |= n.boss;
                if (d > (n.boss ? 1100f : LongShots ? 800f : 700f)) continue;
                if (d < 500f) Crowd++;
                if (!n.dontTakeDamage && d < NearestDistance) { NearestDistance = d; Nearest = n; }
                // Something on the far side of a wall isn't coming through it, unless it is the kind that does.
                bool open = n.noTileCollide || Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height);
                if (d < (n.boss ? 620f : 420f) && open)
                    threats.Add(new Threat { Pos = n.position, Vel = n.velocity, W = n.width, H = n.height, Damage = n.damage, Flies = n.noGravity, Ghostly = n.noTileCollide, Charging = n.boss && n.velocity.Length() > 4.5f, Top = Math.Clamp(n.velocity.Length() * 1.15f, n.noGravity ? 3f : 1.2f, 9f) });
            }
            foreach (Projectile q in Main.ActiveProjectiles)
                if (q.hostile && q.damage > 0 && Vector2.Distance(q.Center, p.Center) < 420f)
                    threats.Add(new Threat { Pos = q.position, Vel = q.velocity * (q.extraUpdates + 1), W = q.width, H = q.height, Damage = q.damage * 2, Shot = true });
        }

        /// <summary>Overrides the movement in io if following it would get the player hit. Returns true if it did.</summary>
        public bool Dodge(Player p, in MoveStats stats, ref Inputs io, int heading)
        {
            if (threats.Count == 0 || !boss && Main.GameUpdateCount < Brave) { hold = 0; return false; }
            if (hold > 0)
            {
                hold--; jumpAge++;
                io.Dir = heldDir; io.Jump = jumpAge < heldJump; io.Down = false;
                return true;
            }
            nerve = Math.Max(0f, nerve - 0.04f);
            float asPlanned = Risk(p, stats, io.Dir, io.Jump ? 12 : 0, heading);
            // A scratch isn't worth stopping for, and the longer it has been hopping about the braver it gets.
            if (boss) nerve = 0f;   // no getting used to a boss
            if (asPlanned < (boss ? 3f : Tune.Dodge) + nerve * (p.statLife / (float)p.statLifeMax2)) return false;

            float best = asPlanned - (boss ? 1f : 3f); int bd = 0, bj = -1;
            bool ground = p.velocity.Y == 0f && p.releaseJump;
            for (int d = -1; d <= 1; d++)
                foreach (int j in ground ? jumpsGround : p.jump > 0 ? jumpsAir : jumpsNone)
                {
                    float r = Risk(p, stats, d, j, heading);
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
            if (bj < 0) return false;
            Dodges++;
            nerve = Math.Min(40f, nerve + Tune.Nerve);
            hold = boss ? 5 : 9; heldDir = bd; heldJump = bj; jumpAge = 0;
            io.Dir = bd; io.Jump = bj > 0; io.Down = false;
            return true;
        }

        /// <summary>Would its leading edge end up in a wall? Two points are enough for a prediction.</summary>
        static bool Hits(Vector2 pos, Vector2 vel, int w, int h)
        {
            int x = (int)((pos.X + vel.X + (vel.X > 0f ? w : 0)) / 16f), y = (int)((pos.Y + vel.Y + h * 0.5f) / 16f);
            return Grid.InBounds(x, y) && Grid.Solid(x, y);
        }

        static readonly int[] jumpsGround = { 0, 5, 16 }, jumpsAir = { 0, 14 }, jumpsNone = { 0 };

        float Risk(Player p, in MoveStats stats, int dir, int jump, int heading, int wait = 0)
        {
            Ghost g = Ghost.From(p, stats);
            sim.Clear(); sim.AddRange(threats);
            float risk = 0f, startY = p.position.Y; bool trapped = false;
            int safeUntil = p.immune ? p.immuneTime : 0;
            for (int t = 0; t < Look; t++)
            {
                g.Step(dir, t >= wait && t < wait + jump);
                Vector2 c = g.Pos + new Vector2(10f, 21f);
                if (!trapped && t % 3 == 0)
                {
                    int fy = (int)((g.Bottom - 2f) / 16f), fl = (int)(g.Pos.X / 16f), fr = (int)((g.Pos.X + Ghost.W) / 16f);
                    if (Grid.InBounds(fl, fy) && (Grid.Hurts(fl, fy) || Grid.Hurts(fr, fy))) { trapped = true; risk += 45f; }   // pressure plates, thorns
                }
                for (int i = 0; i < sim.Count; i++)
                {
                    Threat e = sim[i];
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
                            if (e.Vel.Y > 0f && e.Pos.Y + e.H >= startY + Ghost.H) e.Vel.Y = 0f;
                        }
                    }
                    if (!e.Shot && !e.Ghostly && Hits(e.Pos, e.Vel, e.W, e.H)) { e.Vel.X = 0f; if (Hits(e.Pos, e.Vel, e.W, e.H)) e.Vel.Y = 0f; }
                    e.Pos += e.Vel;
                    sim[i] = e;
                    if (t >= safeUntil && e.Pos.X < g.Pos.X + Ghost.W + 3f && e.Pos.X + e.W > g.Pos.X - 3f && e.Pos.Y < g.Pos.Y + Ghost.H + 2f && e.Pos.Y + e.H > g.Pos.Y - 2f)
                    {
                        risk += Math.Max(2f, e.Damage - p.statDefense * 0.5f) * 100f / Math.Max(20f, p.statLife) * (1.3f - t / (float)Look);
                        safeUntil = t + 40;
                    }
                }
            }
            // Don't dodge into something worse.
            float fell = (g.Pos.Y - startY) / 16f;
            if (fell > 12f || (g.Vel.Y > 7f)) risk += 70f;
            int cx = (int)(g.Pos.X + 10f) / 16, cy = (int)(g.Bottom - 4f) / 16;
            // Still in the air at the end of it: what is down there? Look until there is ground.
            for (int k = 0; k < (g.Vel.Y == 0f ? 4 : 45); k++)
            {
                if (!Grid.InBounds(cx, cy + k) || k > 0 && Grid.Support(cx, cy + k) && Grid.Support(cx + 1, cy + k)) break;
                if (Grid.BadLiquid(cx, cy + k) || Grid.BadLiquid(cx + 1, cy + k)) { risk += 120f; break; }
            }
            if (Grid.HeadUnder((int)Math.Round((g.Pos.X - 6f) / 16f), cy)) risk += 8f;
            return risk - (g.Pos.X - p.position.X) * heading * 0.012f;
        }

        NPC foe; int foeLife, foeTicks;
        /// <summary>Worth stopping for: close, in plain sight, and getting hurt by what we throw at it.</summary>
        public bool Engaged(Player p)
        {
            if (Tune.Stand <= 0f || boss || Main.GameUpdateCount < Brave) return false;
            NPC near = null; float best = Tune.Stand;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.dontTakeDamage || n.CountsAsACritter || n.townNPC || n.realLife >= 0) continue;
                float d = Vector2.Distance(n.Center, p.Center) - n.width * 0.5f;
                if (d < best && Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height) && (n.type != Terraria.ID.NPCID.VoodooDemon || HellRun.Shoot(n))) { best = d; near = n; }
            }
            if (near == null) { if (foeTicks > 0) foeTicks--; return false; }
            if (near != foe || near.life < foeLife) { foe = near; foeLife = near.life; if (near.life < near.lifeMax) foeTicks = Math.Min(foeTicks, 120); }
            // Not getting anywhere with this one: carry on with the trip for a while.
            if (++foeTicks > 60 * Tune.StandSeconds) { if (foeTicks > 60 * Tune.StandSeconds + 300) foeTicks = 0; return false; }
            return true;
        }

        /// <summary>Shoot or swing at the best target. Returns true if the hands are now busy with a weapon.</summary>
        public bool Attack(Player p, ref Inputs io, bool handsNeeded)
        {
            if (Nearest == null) return false;
            float range = handsNeeded ? 190f : LongShots ? 760f : Tune.Range;
            NPC target = null; float best = float.MaxValue;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.dontTakeDamage || n.CountsAsACritter || n.townNPC) continue;
                float d = Vector2.Distance(n.Center, p.Center) - n.width * 0.5f;
                if (d > (n.boss ? 950f : range) || !Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height)) continue;
                if (n.type == Terraria.ID.NPCID.VoodooDemon && !HellRun.Shoot(n)) continue;   // its doll must not fall into lava
                float score = d + n.life * 0.5f;
                if (score < best) { best = score; target = n; }
            }
            if (target == null) return false;

            float gap = Vector2.Distance(target.Center, p.Center) - target.width * 0.5f;
            int melee = Pack.MeleeSlot(p), bow = Pack.BowSlot(p);
            float reach = melee < 0 ? 0f : p.inventory[melee].useStyle == ItemUseStyleID.Rapier ? 46f : 52f;
            // With a bow and arrows, stay out of arm's reach business: a swing locks it in place next to the enemy and hits for less.
            // Unless the sword is simply the better weapon: then whatever comes close gets that.
            if (bow >= 0 && !(Tune.Blade > 0f && melee >= 0 && Better(p, p.inventory[melee], p.inventory[bow], target, ref reach))) reach = Math.Min(reach, Tune.Swing);
            int slot = gap < reach && melee >= 0 ? melee : bow >= 0 ? bow : gap < reach + 40f ? melee : -1;
            if (slot < 0) return false;
            Item it = p.inventory[slot];
            bool ready = Pack.Hold(p, slot);
            io.Aim = slot == bow ? Lead(p, target, it) : target.Center;
            io.Use = ready && (it.autoReuse || p.releaseUseItem);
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
        static Vector2 Lead(Player p, NPC n, Item bow)
        {
            float speed = bow.shootSpeed + 3f;
            Vector2 aim = n.Center;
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
