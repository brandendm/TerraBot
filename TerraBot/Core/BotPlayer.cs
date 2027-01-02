using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    public enum BotMode { Off, Running, PlayerControl }

    /// <summary>Runs the bot once per tick and presses its inputs.</summary>
    public class BotPlayer : ModPlayer
    {
        public BotMode Mode = BotMode.Off;
        public readonly Runner Runner = new();
        public readonly System.Collections.Generic.Queue<Goal> Plan = new();
        public int RunTicks;
        /// <summary>Ticks spent on each goal of the full run so far, for the countdown on the panel.</summary>
        public readonly int[] GoalTicks = new int[Goals.Route.Length + 1];
        MoveStats seen = MoveStats.Default;

        /// <summary>Doing the whole thing in order, not one trip from the menu.</summary>
        public bool FullRun;
        /// <summary>Somebody else's hands on the keys: the cockpit of the test rig.</summary>
        public Inputs? Hand;
        /// <summary>How the last run ended, for the panel.</summary>
        public string Outcome;

        public void Start(params Goal[] goals)
        {
            FullRun = false; Outcome = null;
            Plan.Clear();
            Later.Clear();
            foreach (Goal g in goals) Plan.Enqueue(g);
            RunTicks = 0; Array.Clear(GoalTicks, 0, GoalTicks.Length);
            Runner.Deaths = Runner.Replans = Runner.Stuck = 0;
            Shelter.Reset();
            Gear.ArmorFirst = false; Fighter.LongShots = false;
            Mode = BotMode.Running;
            BotLog.Write($"--- start, world '{Main.worldName}' seed {Main.ActiveWorldFileData?.SeedText} size {Main.maxTilesX}x{Main.maxTilesY} ---");
            Runner.Begin(Plan.Dequeue());
            Gear = Gear.Wanted(Player) ? new Gear() : null;
            Job = null;
        }

        public void Stop() { Mode = BotMode.Off; Gear = null; Job = null; Later.Clear(); Runner.Forget(); BotLog.Write("stopped", true); }

        public void ToggleControl()
        {
            if (Mode == BotMode.Running) { Mode = BotMode.PlayerControl; BotLog.Write("you have control", true); }
            else if (Mode == BotMode.PlayerControl) { Mode = BotMode.Running; Legs.Forget(); stillTicks = 0; Help.Back(this); BotLog.Write("bot has control", true); }
        }

        public override void OnEnterWorld() { BotLog.Open(); Mode = BotMode.Off; }

        public override void Kill(double damage, int hitDirection, bool pvp, Terraria.DataStructures.PlayerDeathReason source)
        {
            if (Mode == BotMode.Running && Player.whoAmI == Main.myPlayer) { if (!Duel.On) Deaths.Mine(Cause(source), Doing, RunTicks); Help.Died(this); Real.Event(this, "died", $"Died: {Cause(source)}, while {Doing}"); Runner.OnDeath(Player, Cause(source) + (Main.dayTime ? " (day)" : " (night)") + $", {Pack.Count(Player, i => i.ammo == Terraria.ID.AmmoID.Arrow)} arrows, max {Player.statLifeMax2}", Doing); Gear?.Legs.Forget(); Job?.Legs.Forget(); Shelter.Reset(); Burrow.Reset(); }
        }

        /// <summary>Which kind of block is hurting it, for the log.</summary>
        string Touched()
        {
            int x0 = (int)(Player.position.X / 16f) - 1, y0 = (int)(Player.position.Y / 16f) - 1;
            for (int x = x0; x <= x0 + 3; x++) for (int y = y0; y <= y0 + 5; y++)
                if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Terraria.ID.TileID.Sets.TouchDamageImmediate[Main.tile[x, y].TileType] > 0)
                    return $"{Terraria.ID.TileID.Search.GetName(Main.tile[x, y].TileType)} at ({x},{y})";
            return "something";
        }

        string Cause(Terraria.DataStructures.PlayerDeathReason s)
        {
            if (s.SourceNPCIndex >= 0) return Main.npc[s.SourceNPCIndex].TypeName;
            if (s.SourceProjectileType > 0) return Lang.GetProjectileName(s.SourceProjectileType).Value;
            return s.SourceOtherIndex switch { 0 => "fall", 1 => "drowning", 2 => "lava", 3 => "touching " + Touched(), 8 or 9 => "poison or burning", _ => "other " + s.SourceOtherIndex };
        }

        public override void PostUpdateRunSpeeds()
        {
            seen = new MoveStats
            {
                MaxRun = Player.maxRunSpeed, AccRun = Math.Max(Player.accRunSpeed, Player.maxRunSpeed),
                Accel = Player.runAcceleration, Slow = Player.runSlowdown
            };
        }

        public readonly Fighter Fighter = new();
        public readonly Surface Air = new();
        public readonly Shelter Shelter = new();
        public readonly Burrow Burrow = new();
        public Gear Gear;
        /// <summary>What it is busy with besides travelling: looting, a boss, building.</summary>
        public IJob Job;
        /// <summary>The bridge it is building right now, if any.</summary>
        public Bosses.WallBridge Bridge => Job as Bosses.WallBridge ?? (Job as HellRun)?.Building;
        /// <summary>The Wall of Flesh fight, if it is in one.</summary>
        public Bosses.WallFight Wall => Job as Bosses.WallFight ?? (Job as HellRun)?.Fight;
        /// <summary>Jobs that come after the travelling is done, in order.</summary>
        public readonly System.Collections.Generic.Queue<IJob> Later = new();
        public string Doing = "idle";
        /// <summary>Whichever job is doing the walking right now.</summary>
        /// <summary>Whatever it is doing: a life crystal close by is taken along.</summary>
        readonly Snatch snatch = new(); readonly Crate crate = new();
        readonly Glass glass = new(); readonly Pail pail = new();
        readonly Tomb tomb = new();
        readonly Keeper keeper = new();
        public Runner Legs => keeper.Busy ? keeper.Legs : tomb.Busy ? tomb.Legs : snatch.Busy ? snatch.Legs : crate.Busy ? crate.Legs : glass.Busy ? glass.Legs : pail.Busy ? pail.Legs : Gear?.Legs ?? Job?.Legs ?? Runner;
        bool wasInterrupted;

        /// <summary>
        /// Falling too far: stick a block to the wall just below and land on that before the drop gets deadly.
        /// </summary>
        /// <summary>This drop is going to cost half its life or more, and it has no bottle or carpet to land on softly.</summary>
        public bool Deadly()
        {
            Player p = Player; if (Tune.Line <= 0f || Mode != BotMode.Running || p.velocity.Y < 5f || p.wet || p.noFallDmg || p.grappling[0] >= 0 || Tune.Hurry > 0f && (Stash.Spring(p) || p.carpet)) return false;
            int foot = (int)((p.position.Y + p.height - 1f) / 16f), l = (int)((p.position.X + 1f) / 16f), r = (int)((p.position.X + p.width - 1f) / 16f), k = 1;
            for (; k < 120; k++) { bool hit = false; for (int x = l; x <= r; x++) { if (!Grid.InBounds(x, foot + k)) return false; if (Grid.Wet(x, foot + k) && !Grid.BadLiquid(x, foot + k)) return false; if (Tune.Knot > 0f && Main.tile[x, foot + k].HasTile && Main.tile[x, foot + k].TileType == Terraria.ID.TileID.Cobweb) return false; hit |= Grid.Support(x, foot + k); } if (hit) break; }   // cobweb stops any fall
            // On its way to a rope, as planned: that catches it.
            if (!Line.Busy && Legs.Current is PathStep on)
            {
                Spot at = Runner.Where(p); bool rope = false;
                for (int x = on.To.X; x <= on.To.X + 1; x++) for (int y = on.To.Y - 2; y <= on.To.Y + 1; y++) rope |= Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tileRope[Main.tile[x, y].TileType];
                // Or to a ledge it can come down on in one piece.
                rope |= Tune.Widow > 0f && on.Kind is Move.Jump or Move.Fall or Move.Drop && on.To.Y - (p.fallStart + 2) < 25 + p.extraFall && (Grid.Support(on.To.X, on.To.Y + 1) || Grid.Support(on.To.X + 1, on.To.Y + 1));
                if (rope && on.To.Y >= at.Y && on.To.Y - at.Y <= 24 && Math.Abs(on.To.X - at.X) <= 8) return false;
            }
            // Straight down it may be deadly, but it is not going straight down: play out the jump or the drop as planned, and see where it really lands, and how hard.
            if (Tune.Knot > 0f && !Line.Busy && Legs.Current is PathStep to)
            {
                Ghost g = Ghost.From(p, seen); float want = Steer.ColumnX(to.To.X);
                for (int t = 0; t < 130; t++)
                {
                    float off = want - g.Pos.X; g.Step(Math.Abs(off) > 60f ? Math.Sign(off) : Steer.To(g.Pos.X, g.Vel.X, want, seen.Slow), false);
                    if (Collision.LavaCollision(g.Pos, Ghost.W, Ghost.H)) break;
                    if (g.Vel.Y == 0f) { if (((int)(g.Pos.Y / 16f) - p.fallStart - 25 - p.extraFall) * 10 < Math.Max(30f, p.statLife * 0.5f)) return false; break; }
                }
            }
            int drop = (int)(p.position.Y / 16f) - p.fallStart + k; return (drop - 25 - p.extraFall) * 10 >= Math.Max(30f, p.statLife * 0.5f);
        }
        bool springing;
        bool Parachute(ref Inputs io)
        {
            Player p = Player;
            if (p.velocity.Y < Tune.FallV || p.wet || p.noFallDmg) return false;
            int fallen = (int)(p.position.Y / 16f) - p.fallStart, safe = 24 + p.extraFall;
            // The carpet: a moment on it right above the ground, and the fall starts over from there.
            if (Tune.Hurry > 0f && p.carpet && (p.canCarpet || p.carpetTime > 0) && p.jump == 0 && !p.AnyExtraJumpUsable())
            {
                int foot = (int)((p.position.Y + p.height - 1f) / 16f), a = (int)((p.position.X + 1f) / 16f), z = (int)((p.position.X + p.width - 1f) / 16f), near = Grid.Ground(a, z, foot, 5);
                if (near is 0 or 99 || fallen + near < safe) return false;
                io.Jump = true; return true;
            }
            if (Tune.Hurry > 0f && Stash.Spring(p))
            {
                int foot = (int)((p.position.Y + p.height - 1f) / 16f), a = (int)((p.position.X + 1f) / 16f), z = (int)((p.position.X + p.width - 1f) / 16f), near = Grid.Ground(a, z, foot, 6);
                if (near is 0 or 99 || fallen + near < safe) return false;
                io.Jump = p.releaseJump; springing = true; return true;
            }
            if (fallen < Tune.FallD) return false;
            int feet = (int)((p.position.Y + p.height - 1f) / 16f), l = (int)((p.position.X + 1f) / 16f), r = (int)((p.position.X + p.width - 1f) / 16f);
            for (int k = 1; k <= Math.Max(4, safe - fallen); k++)
                for (int x = l; x <= r; x++) if (Grid.Catches(x, feet + k) || Grid.Wet(x, feet + k)) return false;   // lands in time
            for (int y = feet + 2; y <= feet + 3; y++)
                for (int x = l; x <= r; x++)
                {
                    if (Main.tile[x, y].HasTile || !(Grid.Solid(x - 1, y) || Grid.Solid(x + 1, y) || Grid.Solid(x, y + 1) || Main.tile[x, y].WallType > 0)) continue;
                    int slot = Pack.FillerSlot(p);
                    if (slot < 0) return false;
                    if (Pack.Hold(p, slot)) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; }
                    return true;
                }
            // Open space: hug a wall so there is something to build on.
            io.Dir = Tune.Holes > 0f ? Haven(l, r, feet, p.velocity) : Grid.Solid(l - 2, feet + 4) || Grid.Solid(l - 3, feet + 5) ? -1 : 1;
            int s2 = Pack.FillerSlot(p);
            if (s2 >= 0) Pack.Hold(p, s2);
            return true;
        }

        /// <summary>Falling in the open: which way to the nearest wall or ledge that can be reached before falling past it. 0.2 columns a tick across, 0.62 down.</summary>
        static int Haven(int l, int r, int feet, Vector2 v)
        {
            int best = int.MaxValue, dir = v.X < -0.5f ? -1 : 1;
            foreach (int d in new[] { -1, 1 })
            {
                int turn = v.X * d < 0f ? (int)(Math.Abs(v.X) * 8f) : 0;   // ticks lost turning round
                for (int k = 1; k <= 24; k++)
                {
                    int x = d < 0 ? l - k : r + k, down = feet + 1 + (int)((turn + (k - 1) * 5) * 0.62f);
                    bool there = false;
                    for (int y = down; y <= down + 6 && !there; y++) there = Grid.InBounds(x, y) && Grid.Solid(x, y);
                    if (!there) continue;
                    int cost = turn + k * 5;
                    if (cost < best) { best = cost; dir = d; }
                    break;
                }
            }
            return dir;
        }

        Spot still; int stillTicks;
        /// <summary>
        /// Whatever the reason, a trip that goes nowhere for a minute and a half needs a push: forget the plan and pick something else to do.
        /// </summary>
        void Watchdog()
        {
            Spot now = Runner.Where(Player);
            bool busy = Shelter.Active || Gear != null || Job is Bosses.EyeFight || Bridge != null && !Doing.StartsWith("going back") || Wall != null || Player.dead || Doing.StartsWith("waiting");
            // To and fro on the same few steps for eight minutes, when it should be going somewhere.
            if (Tune.Lips > 0f)
            {
                if (busy || Doing.StartsWith("hunting") || Doing.StartsWith("getting ready") || Doing.StartsWith("healing") || Doing.StartsWith("building") || Doing.StartsWith("quarrying") || Math.Abs(now.X - pen.X) > 45 || Math.Abs(now.Y - pen.Y) > 45) { if (penned < 60 * 60 * 8 || Math.Abs(now.X - pen.X) > 45 || Math.Abs(now.Y - pen.Y) > 45) { pen = now; penned = 0; } }
                else if (++penned == 60 * 60 * 8) { BotLog.Map($"eight minutes around here while {Doing}, breaking out", now.X, now.Y, 24, 16); breakout = 60 * 40; Legs.Forget(); }
            }
            // Dithering in front of something that isn't coming: after a while, just go.
            if (stillTicks == 60 * 25 && Doing.StartsWith("dodging")) Fighter.Brave = (int)Main.GameUpdateCount + 300;
            if (busy || Math.Abs(now.X - still.X) + Math.Abs(now.Y - still.Y) > 10) { still = now; stillTicks = 0; return; }
            if (++stillTicks == 1) Help.Mark(Player); if (stillTicks == 60 * 40) Help.Stuck(this, now); if (stillTicks < 60 * 90) return;
            stillTicks = 0;
            Runner l = Legs;
            BotLog.Write($"stood around at {now} for 90 seconds while {Doing} (step {l.Current?.Kind} {l.Current?.From}->{l.Current?.To}, threat {Fighter.Nearest?.TypeName} at {Fighter.NearestDistance:0}), trying something else", true);
            l.Forget();
            (Job as Caver)?.GiveUp();
            (Job as HellRun)?.GiveUp();
            Fighter.Brave = (int)Main.GameUpdateCount + 600;
            // The second time in the same spot, talking to the planner again won't help.
            if (Math.Abs(now.X - stuckAt.X) + Math.Abs(now.Y - stuckAt.Y) < 6) shake = 60 * 6;
            stuckAt = now;
        }
        Spot stuckAt, pen; int shake, penned, breakout;
        /// <summary>Home with the mirror. Without one, dynamite: that opens a way, or has it wake up at home.</summary>
        bool Breakout(ref Inputs io)
        {
            if (breakout <= 0 || Player.dead) { if (Player.dead) { breakout = 0; penned = 0; } return false; }
            breakout--; Doing = "breaking out"; int mirror = Pack.Slot(Player, i => i.type is Terraria.ID.ItemID.MagicMirror or Terraria.ID.ItemID.IceMirror or Terraria.ID.ItemID.RecallPotion), it = mirror;
            bool athome = Math.Abs(Runner.Where(Player).X - Main.spawnTileX) < 90 && Runner.Where(Player).Y < Main.rockLayer;   // it would only wake up here again: one game did that 17 times
            if (it < 0 && !athome) it = Pack.Slot(Player, i => i.type == Terraria.ID.ItemID.Dynamite); if (it < 0 && !athome) it = Pack.Slot(Player, i => i.type == Terraria.ID.ItemID.Bomb);
            if (it < 0 || breakout == 0 || Math.Abs(Runner.Where(Player).X - pen.X) > 60 || Math.Abs(Runner.Where(Player).Y - pen.Y) > 60) { breakout = 0; penned = 0; if (it < 0) shake = 60 * 6; (Job as Caver)?.GiveUp(); (Job as HellRun)?.GiveUp(); Legs.Forget(); return false; }
            io = default;
            if ((mirror >= 0 ? breakout > 60 * 30 : breakout % 420 > 380) && Pack.Hold(Player, it)) { io.Aim = Player.Bottom + new Vector2(0, 8); io.Use = Player.itemAnimation == 0 && Player.releaseUseItem; }
            return true;
        }
        /// <summary>Wedged on some corner: wriggle, and dig away whatever touches it.</summary>
        bool Shake(ref Inputs io)
        {
            if (shake <= 0) return false;
            shake--;
            Doing = "wriggling free";
            int d = shake / 60 % 2 == 0 ? 1 : -1; Spot s = Runner.Where(Player);
            io = new Inputs { Dir = d, Jump = shake % 40 < 14, Down = shake % 60 > 45 };
            int pick = Pack.BestPick(Player);
            if (pick < 0) return true;
            foreach (int y in new[] { s.Y - 2, s.Y - 1, s.Y, s.Y - 3, s.Y + 1 })
                foreach (int x in d > 0 ? new[] { s.X + 2, s.X + 1 } : new[] { s.X - 1, s.X })
                    if (Grid.InBounds(x, y) && Grid.Blocks(x, y) && Grid.DigTicks(x, y, Player.inventory[pick].pick, 15) > 0)
                    { if (Pack.Hold(Player, pick)) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; } return true; }
            return true;
        }

        bool burning; int outDir;
        /// <summary>In lava nothing else matters: swim up and to the nearest dry footing.</summary>
        // The last two seconds, for the log when it ends up in lava.
        readonly string[] trail = new string[24]; int trailAt;
        void Trail()
        {
            if (Main.GameUpdateCount % 5 != 0) return;
            Spot s = Runner.Where(Player);
            trail[trailAt++ % trail.Length] = $"{s.X},{s.Y} v{Player.velocity.X:0.0},{Player.velocity.Y:0.0} {Doing}{(Player.controlJump ? " J" : "")}{(Player.controlDown ? " D" : "")}{(Player.controlLeft ? " <" : Player.controlRight ? " >" : "")}{(Player.immuneTime > 0 ? " hit" : "")}";
        }
        string LastSeconds()
        {
            string all = "", was = "";
            for (int i = 0; i < trail.Length; i++) { string t = trail[(trailAt + i) % trail.Length]; if (t == null || t == was) continue; all += " | " + t; was = t; }
            return all;
        }

        public readonly LifeLine Line = new();
        bool LeaveLava(ref Inputs io)
        {
            Player p = Player;
            Spot s = Runner.Where(p);
            if (!Grid.InLava(p)) { burning = false; return false; }
            if (!burning)
            {
                burning = true;
                float best = float.MaxValue; outDir = 0;
                for (int k = -30; k <= 30; k++)
                {
                    for (int y = s.Y + 1; y > s.Y - 14; y--)
                    {
                        int x = s.X + k;
                        if (!Grid.InBounds(x, y) || !Grid.Support(x, y) || Grid.Blocks(x, y - 1) || Grid.Blocks(x, y - 2) || Grid.BadLiquid(x, y - 1) || Grid.BadLiquid(x, y - 2)) continue;
                        float c = Math.Abs(k) + Math.Max(0, s.Y + 1 - y) * 1.2f;
                        if (c < best) { best = c; outDir = Math.Sign(k); }
                        break;
                    }
                }
                BotLog.Map($"in lava while {Doing}, step {Legs.Current?.Kind} {Legs.Current?.From}->{Legs.Current?.To}, v {p.velocity}", s.X, s.Y, 16, 12);
                BotLog.Write("before the lava:" + LastSeconds());
                BotLog.Write($"in lava at {s}, life {p.statLife}, swimming {(outDir < 0 ? "left" : outDir > 0 ? "right" : "up")}", true);
            }
            io = new Inputs { Dir = outDir, Jump = p.jump > 0 || p.releaseJump };
            return true;
        }

        int hotRow, hotTicks;
        /// <summary>When it last stood on something burning.</summary>
        static readonly int[] awayLeft = { -1, 1 }, awayRight = { 1, -1 };
        public uint LastHot;
        static bool Hot(int x, int y) => Grid.InBounds(x, y) && Grid.Solid(x, y) && Terraria.ID.TileID.Sets.TouchDamageHot[Main.tile[x, y].TileType];
        /// <summary>Standing on hellstone burns a life away in seconds. Hop, and put plain blocks between it and the feet.</summary>
        bool HotFeet(ref Inputs io)
        {
            if (!Hotfoot(ref io)) { if (hotDir != 0 && --hotCool <= 0) hotDir = 0; return false; }
            hotCool = 50;
            // One way and no other, or it shuffles about on the edge until it is cooked.
            if (Tune.Steady > 0f && io.Dir != 0 && !io.Use)
            {
                if (hotDir != 0 && hotKeep > 0 && io.Dir != hotDir && !Player.wet) { Spot h = Runner.Where(Player); if (!Grid.Blocks(h.X + (hotDir > 0 ? 2 : -1), h.Y - 1)) io.Dir = hotDir; }
                else if (io.Dir != hotDir) { hotDir = io.Dir; hotKeep = 200; }
                hotKeep--;
            }
            return true;
        }
        int hotDir, hotKeep, hotCool;

        /// <summary>Sand came down on its head: that kills in seconds, so out of there before anything else.</summary>
        bool Buried(ref Inputs io)
        {
            Player p = Player;
            if (Tune.Sand <= 0f || !p.HasBuff(Terraria.ID.BuffID.Suffocation)) return false;
            int pick = Pack.BestPick(p); if (pick < 0) return false;
            int l = (int)(p.position.X / 16f), r = (int)((p.position.X + p.width - 1f) / 16f), top = (int)(p.position.Y / 16f), feet = (int)((p.position.Y + p.height - 1f) / 16f);
            for (int y = top; y <= feet; y++)
                for (int x = l; x <= r; x++)
                    if (Grid.InBounds(x, y) && Grid.Blocks(x, y)) { if (Pack.Hold(p, pick)) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; } return true; }
            return false;
        }

        int hotWay; uint hotWayAt; bool hotHands;
        /// <summary>Any hot block its feet rest on: three columns when it stands across them, not two.</summary>
        static bool HotUnder(Player p)
        {
            int y = (int)((p.position.Y + p.height + 1f) / 16f);
            for (int x = (int)(p.position.X / 16f); x <= (int)((p.position.X + p.width - 0.01f) / 16f); x++) if (Hot(x, y)) return true;
            return false;
        }
        static bool Clutter(int x, int y) => Grid.InBounds(x, y) && Main.tile[x, y].HasTile && !Grid.Blocks(x, y) && !Main.tileCut[Main.tile[x, y].TileType];
        int breaths, crossed; float crossX;
        static float Burnt(float ticks) => (ticks * 1.3f + 20f) * 0.5f;   // 30 life a second, and a third of a second after
        bool Crossing(Player p)
        {
            if (Math.Abs(p.position.X - crossX) > 12f) { crossX = p.position.X; crossed = 0; }
            if (!HotUnder(p)) { crossed = 0; return false; }
            return ++crossed < 40 && Legs.HotStretch(out float until, out float on) && until < 12f && p.statLife > Burnt(on) + 5f;
        }
        /// <summary>Safe on cool ground, but with too little life for the next hot stretch: get it back first, as long as nothing is after it.</summary>
        bool Breathe(ref Inputs io)
        {
            Player p = Player;
            if (Main.GameUpdateCount - LastHot > 60 * 60) breaths = 0;
            if (Tune.Breather <= 0f || p.position.Y / 16f < Main.UnderworldLayer - 30 || p.velocity.Y != 0f || HotUnder(p) || breaths > 60 * 45 || Fighter.Dodging || Fighter.NearestDistance < 420f || Legs.Current == null) return false;
            if (!Legs.HotStretch(out float until, out float on) || until > 25f || p.statLife > Math.Min(p.statLifeMax2 * 0.9f, Burnt(on) + p.statLifeMax2 * Tune.Breather)) return false;
            breaths++; io.Dir = 0; return true;
        }
        int hopTo = -1, hopRow, hopTicks, hopStill, hopNot, hopAgain; uint hopAt, hopRest; float hopX, hopGiveUp; bool hopBuild, hopping, hopSwap; readonly System.Collections.Generic.HashSet<(int, int, int)> hopFailed = new();
        /// <summary>Exactly what the game looks at: every tile the body's outline touches, walls and ceiling as well. Flush against counts.</summary>
        public static bool Toasting(Player p)
        {
            int l = (int)p.position.X, t = (int)p.position.Y, r = (int)(p.position.X + p.width), b = (int)(p.position.Y + p.height);
            if (l % 16 == 0) l--; if (t % 16 == 0) t--; if (r % 16 == 0) r++; if (b % 16 == 0) b++;
            l /= 16; t /= 16; r /= 16; b /= 16;
            for (int x = l; x <= r; x++) if (Hot(x, t) || Hot(x, b)) return true;
            for (int y = t; y < b; y++) if (Hot(l, y) || Hot(r, y)) return true;
            return false;
        }
        /// <summary>
        /// On a hot floor there is one decision, and then no second thoughts: the cheapest way to somewhere cool, on foot, on top of a table, or on two blocks of its own.
        /// In the air hardly anything burns, so it goes there in long jumps where the ceiling allows.
        /// </summary>
        bool Hop(ref Inputs io)
        {
            Player p = Player; if (p.fireWalk || p.wet || p.dead) { hopping = false; return false; }
            bool ground = p.velocity.Y == 0f, hot = Toasting(p); Spot s = Runner.Where(p);
            if (hot) LastHot = Main.GameUpdateCount;
            if (!hopping)
            {
                if (hot && Main.GameUpdateCount < hopRest) return false;
                if (!hot) return Pave(ref io) || Tune.Cool > 0f && Breathe(ref io);
                if (Main.GameUpdateCount - hopAt > 600) hopAgain = 0; hopAt = Main.GameUpdateCount; hopAgain++; hopNot = 0; if (hopAgain == 1) hopFailed.Clear(); hopping = true; PickHop(p, s); if (!hopping) return false;
                // Three times off the same floor and back on it: then let the route have its way once, in one go, with the life for it.
                if (hopAgain > 3 && p.statLife > 55) { hopping = false; hopAgain = 0; hopRest = Main.GameUpdateCount + 240; return false; }
            }
            else if (ground && !hot) { hopping = false; return Pave(ref io) || Tune.Cool > 0f && Breathe(ref io); }
            else if (++hopTicks > (hopSwap ? 240 : 100) || hopStill > 40) { hopFailed.Add((hopTo, hopRow, hopSwap ? 2 : hopBuild ? 1 : 0)); if (hopFailed.Count > 12) hopFailed.Clear(); PickHop(p, s); if (!hopping) return false; }
            if (Math.Abs(p.position.X - hopX) > 2f) { hopX = p.position.X; hopStill = 0; } else if (!hopBuild || Math.Abs(p.position.X - Steer.ColumnX(hopTo)) > 6f) hopStill++;
            float to = Steer.ColumnX(hopTo), off = to - p.position.X; bool there = Math.Abs(off) < 4f;
            io.Dir = Math.Abs(off) > 60f ? Math.Sign(off) : Steer.To(p.position.X, p.velocity.X, to, seen.Slow);
            if (io.Dir == 0 && !there && Math.Abs(p.velocity.X) < 0.5f) io.Dir = Math.Sign(off);
            if (hopBuild && Math.Abs(off) < 14f)
            {
                int slot = Pack.FillerSlot(p);
                if (hopSwap)
                {
                    if (slot >= 0 && Pack.Hold(p, slot)) for (int x = hopTo; x <= hopTo + 1; x++) if (Hot(x, hopRow + 1)) { io.Aim = new Vector2(x * 16 + 8, hopRow * 16 + 24); io.Use = true; break; }
                    io.Jump = ground ? p.releaseJump : p.jump > 0 && p.position.Y > (hopRow - 5) * 16f; return true;
                }
                if (slot >= 0 && Pack.Hold(p, slot) && p.Bottom.Y <= hopRow * 16 + 1)
                    for (int x = hopTo; x <= hopTo + 1; x++) if (!Grid.Blocks(x, hopRow)) { io.Aim = new Vector2(x * 16 + 8, hopRow * 16 + 8); io.Use = true; break; }
                io.Jump = ground ? p.releaseJump : p.jump > 0; return true;
            }
            int dir = Math.Sign(off); bool wall = Math.Abs(off) > 6f && (Grid.Blocks(s.X + (dir > 0 ? 2 : -1), s.Y) || Grid.Blocks(s.X + (dir > 0 ? 2 : -1), s.Y - 1)), up = hopRow < s.Y && Math.Abs(off) < 70f;
            io.Jump = ground ? p.releaseJump && (wall || up || Math.Abs(off) > 50f && Headroom(s) >= 2) : p.jump > 0 && (wall || up || Math.Abs(off) > 40f);
            return true;
        }
        readonly System.Collections.Generic.Dictionary<Point, int> paved = new(); int paving;
        /// <summary>
        /// Hot tiles where the route goes: from cool ground it swaps them for plain blocks first, one after the other, before a foot is set on them.
        /// Swapping works under furniture and from a few blocks away.
        /// </summary>
        bool Pave(ref Inputs io)
        {
            Player p = Player; if (Tune.Pave <= 0f || p.velocity.Y != 0f || p.position.Y / 16f < Main.UnderworldLayer - 30 || Fighter.Dodging || Mode != BotMode.Running) return false;
            int slot = Pack.FillerSlot(p); if (slot < 0 || Pack.FillerCount(p) < 15) return false; Spot s = Runner.Where(p);
            for (int k = Legs.Index; k < Legs.Steps.Count && k < Legs.Index + 12; k++)
            {
                Spot t = Legs.Steps[k].To; if (Math.Abs(t.X - s.X) > 6 || Math.Abs(t.Y - s.Y) > 5) break;
                // The two under it, and the ones next to those: the body swings a little, and touching is enough.
                for (int q = 0; q < 4; q++)
                {
                    int w = q == 0 ? 0 : q == 1 ? 1 : q == 2 ? -1 : 2, x = t.X >= s.X ? t.X + w : t.X + 1 - w, y = t.Y + 1; if (!Hot(x, y) || !Swaps(p, x, y) || !p.IsInTileInteractionRange(x, y, Terraria.DataStructures.TileReachCheckSettings.Simple)) continue;
                    var at = new Point(x, y); int n = paved.GetValueOrDefault(at); if (n > 90) continue; paved[at] = n + 1; if (paved.Count > 400) paved.Clear();
                    if (Pack.Hold(p, slot)) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; } io.Dir = 0; io.Jump = false; paving++; return true;
                }
            }
            return false;
        }
        /// <summary>Free rows over its head, up to six.</summary>
        static int Headroom(Spot s) { int n = 0; while (n < 6 && !Grid.Blocks(s.X, s.Y - 3 - n) && !Grid.Blocks(s.X + 1, s.Y - 3 - n)) n++; return n; }
        /// <summary>Not hot, or something this pickaxe can swap.</summary>
        static bool Swaps(Player p, int x, int y) { if (!Hot(x, y)) return true; int pick = Pack.BestPick(p); return pick >= 0 && Grid.DigTicks(x, y, p.inventory[pick].pick, p.inventory[pick].useTime) >= 0; }
        static bool Room(int x, int y) { for (int k = 0; k < 2; k++) for (int h = 0; h < 3; h++) if (Grid.Blocks(x + k, y - h) || Grid.BadLiquid(x + k, y - h)) return false; return true; }
        static bool Cool(int x, int y) => (Grid.Support(x, y + 1) || Grid.Support(x + 1, y + 1)) && !Hot(x, y + 1) && !Hot(x + 1, y + 1) && Room(x, y);
        void PickHop(Player p, Spot s)
        {
            hopTicks = hopStill = 0; hopBuild = hopSwap = false; hopTo = s.X; hopRow = s.Y; float best = 1e9f; int head = Headroom(s), lead = 0, slot = Pack.FillerSlot(p);
            // Where the route goes anyway counts for something, and more with life to spare: turning back only burns twice. Third time round it has to be that way.
            for (int k = Legs.Index; k < Legs.Steps.Count && k < Legs.Index + 8; k++) lead += Math.Sign(Legs.Steps[k].To.X - s.X); lead = Math.Sign(lead);
            float bonus = hopAgain > 2 ? 60f : p.statLife > 90 ? 25f : 8f;
            for (int d = -1; d <= 1; d += 2)
            {
                int y = s.Y;
                for (int k = 0; k <= 45; k++)
                {
                    int x = s.X + d * k, front = d > 0 ? x + 1 : x;
                    if (k > 0)
                    {
                        int up = 0; while (up <= 4 && (Grid.Blocks(front, y - up) || Grid.Blocks(front, y - up - 1) || Grid.Blocks(front, y - up - 2))) up++;
                        if (up > 4 || up > 1 && head < 2) break; y -= up;
                        int down = 0; while (down < 22 && !Grid.Support(x, y + 1 + down) && !Grid.Support(x + 1, y + 1 + down) && !Grid.BadLiquid(x, y + 1 + down) && !Grid.BadLiquid(x + 1, y + 1 + down)) down++;
                        if (down >= 22 || Grid.BadLiquid(x, y + 1 + down) || Grid.BadLiquid(x + 1, y + 1 + down) || Grid.BadLiquid(x, y) || Grid.BadLiquid(x + 1, y)) break;
                        y += down;
                    }
                    float way = (head >= 2 ? 6f + 1.1f * k : 4f + 2.8f * k) - (d == lead && k > 0 ? bonus : 0f);
                    if (way < best && Cool(x, y) && !hopFailed.Contains((x, y, 0))) { best = way; hopTo = x; hopRow = y; hopBuild = false; }
                    for (int h = 1; h <= 5 && h <= head + 2; h++) if (way + 6f < best && Cool(x, y - h) && !hopFailed.Contains((x, y - h, 0))) { best = way + 6f; hopTo = x; hopRow = y - h; hopBuild = false; }
                    if (slot >= 0 && head >= 1 && way + 14f < best && !hopFailed.Contains((x, y, 1)) && !Main.tile[x, y].HasTile && !Main.tile[x + 1, y].HasTile && Room(x, y - 1)) { best = way + 14f; hopTo = x; hopRow = y; hopBuild = true; }
                    if (way > best + 30f) break;
                }
            }
            bool swaps = slot >= 0 && Tune.Pave > 0f && Swaps(p, s.X, s.Y + 1) && Swaps(p, s.X + 1, s.Y + 1);
            // Back here again already: whatever keeps leading over this spot, this time the spot itself gets fixed.
            if (swaps && (best > 34f || hopAgain > 2 && p.velocity.Y == 0f && best > 0f)) { hopBuild = true; hopSwap = true; hopTo = s.X; hopRow = s.Y; }
            // Ore the pickaxe can't break, and nowhere to go on foot: the route digs or builds its way out, burning or not.
            else if (best >= 1e9f && Tune.Pave > 0f) { hopping = false; hopRest = Main.GameUpdateCount + 150; }
            else if (best >= 1e9f) hopTo = s.X + (hopNot > s.X ? -12 : hopNot != 0 ? 12 : lead != 0 ? lead * 12 : 12);
        }
        bool Hotfoot(ref Inputs io)
        {
            Player p = Player;
            if (Tune.Leaps > 0f) return Hop(ref io);
            if (p.fireWalk || p.wet) { hotTicks = 0; return false; }
            Spot s = Runner.Where(p);
            if (p.velocity.Y == 0f && (Hot(s.X, s.Y + 1) || Hot(s.X + 1, s.Y + 1))) { if (hotRow != s.Y) { hotRow = s.Y; hotTicks = 60 * 7; } }
            if (hotTicks <= 0) { if (p.velocity.Y == 0f) hotRow = 0; return Tune.Cool > 0f && Breathe(ref io); }
            // The path leads over it and out the other side: go on, turning back only burns twice.
            if (Tune.Cool > 0f && Mode == BotMode.Running && !Fighter.Dodging && Crossing(p)) { LastHot = Main.GameUpdateCount; hotTicks = 0; hotRow = 0; hotWay = 0; return false; }
            // Cool under both feet: that's it, no wandering back over the hot blocks in search of somewhere better.
            if (Tune.Cool > 0f && p.velocity.Y == 0f && !HotUnder(p) && Grid.Support(s.X, s.Y + 1) | Grid.Support(s.X + 1, s.Y + 1)) { hotTicks = 0; hotRow = 0; hotWay = 0; return Breathe(ref io); }
            hotTicks--;
            LastHot = Main.GameUpdateCount;
            // Cool ground a few steps away is quicker than building, and the only way out when building doesn't work.
            int walk = 0, far = hotTicks < 60 * 7 - 100 ? 30 : 5;
            for (int k = 1; k <= far && walk == 0; k++)
                foreach (int d in Tune.HotFight > 0f && Fighter.Nearest is NPC foe && foe.Center.X > p.Center.X ? awayLeft : awayRight)
                {
                    bool ok = true;
                    for (int q = 1; q <= k && ok; q++) ok = !Grid.Blocks(s.X + (d > 0 ? q + 1 : -q), s.Y - 1) && !Grid.Blocks(s.X + (d > 0 ? q + 1 : -q), s.Y - 2) && !Grid.Blocks(s.X + (d > 0 ? q + 1 : -q), s.Y) && !Grid.BadLiquid(s.X + (d > 0 ? q + 1 : -q), s.Y + 1);
                    if (ok && !Hot(s.X + d * k, hotRow + 1) && !Hot(s.X + 1 + d * k, hotRow + 1) && Grid.Support(s.X + d * k, hotRow + 1)) { walk = d; break; }
                }
            hotHands = walk == 0;
            if (walk != 0) { if (Tune.Cool > 0f) { if (hotWay != 0 && walk != hotWay && Main.GameUpdateCount - hotWayAt < 90) walk = hotWay; else { hotWay = walk; hotWayAt = Main.GameUpdateCount; } } io.Dir = walk; return true; }
            int slot = Pack.FillerSlot(p);
            bool need = Hot(s.X, hotRow + 1) && !Grid.Blocks(s.X, hotRow) || Hot(s.X + 1, hotRow + 1) && !Grid.Blocks(s.X + 1, hotRow);
            if (slot < 0 || !need) { hotTicks = 0; return false; }
            // Furniture in the spot the block has to go: that comes off first.
            int full = Tune.Cool <= 0f ? -1 : Hot(s.X, hotRow + 1) && Clutter(s.X, hotRow) ? s.X : Hot(s.X + 1, hotRow + 1) && Clutter(s.X + 1, hotRow) ? s.X + 1 : -1;
            if (full >= 0) { int pick = Pack.BestPick(p); if (pick >= 0 && Pack.Hold(p, pick)) { io.Aim = new Vector2(full * 16 + 8, hotRow * 16 + 8); io.Use = true; } }
            else if (Pack.Hold(p, slot) && p.Bottom.Y <= hotRow * 16 + 1)
            {
                int x = Hot(s.X, hotRow + 1) && !Grid.Blocks(s.X, hotRow) ? s.X : s.X + 1;
                io.Aim = new Vector2(x * 16 + 8, hotRow * 16 + 8); io.Use = true;
            }
            // No room to hop: the ceiling goes first.
            else for (int x = s.X; x <= s.X + 1; x++)
                if (Grid.Blocks(x, hotRow - 3)) { if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(x * 16 + 8, (hotRow - 3) * 16 + 8); io.Use = true; } return true; }
            io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(s.X), seen.Slow);
            io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0;
            return true;
        }

        /// <summary>For tests: as if it never saw a pyramid.</summary>
        public void ForgetTomb() { tomb.Stop(); Tomb.Forget(); }
        bool Tombs(ref Inputs io)
        {
            // Not before it has a weapon and houses, and not from the middle of a build or a fight.
            bool may = Gear == null && Job is HellRun { Building: null } or Caver or Walk or Chop or DirtRun or Carpenter or Market && Wall == null && Main.wofNPCIndex < 0 && !snatch.Busy;
            bool was = tomb.Busy, has = may && tomb.Tick(Player, seen, Runner.Synchronous, ref io);
            if (!may) tomb.Stop(); if (was && !tomb.Busy) Legs.Rejoin(); if (!has) io = new Inputs();
            return has;
        }
        public static int Working, Taken; public static readonly System.Collections.Generic.Dictionary<string, int> Takers = new();
        bool Grab(ref Inputs io)
        {
            // The caves have their own way of picking what to go for; a boss or a doll doesn't wait.
            bool may = !Duel.On && Job is not Caver and not Bosses.EyeFight and not PickUp && Wall == null && Main.wofNPCIndex < 0 && Player.position.Y / 16f < Main.UnderworldLayer;
            bool was = snatch.Busy, has = may && snatch.Tick(Player, seen, Runner.Synchronous, ref io);
            if (!may) snatch.Stop();
            if (was && !snatch.Busy) Legs.Rejoin();
            if (!has) io = new Inputs();
            return has;
        }

        /// <summary>Obsidian on the way, once it is underground. Not in the middle of a bridge or a fight.</summary>
        string shiny; bool Shiny(ref Inputs io)
        {
            if (Tune.Obsidian <= 0f) return false;
            bool may = Gear == null && Job is Caver { Busy: false } or Glaze { Looking: true } or HellRun { Building: null } or Walk && Wall == null && Main.wofNPCIndex < 0 && Player.position.Y / 16f < Main.UnderworldLayer && !tomb.Busy && !snatch.Busy;
            bool was = glass.Busy || pail.Busy, has = may && !pail.Busy && glass.Tick(Player, seen, Runner.Synchronous, ref io); shiny = glass.Doing;
            if (!has) { io = new Inputs(); if (may && !glass.Busy && pail.Tick(Player, seen, Runner.Synchronous, ref io)) { has = true; shiny = pail.Doing; } }
            if (!may) { glass.Stop(); pail.Stop(); } if (was && !glass.Busy && !pail.Busy) Legs.Rejoin(); if (!has) io = new Inputs();
            return has;
        }

        public static int swings;
        int webSide; uint webAt;
        /// <summary>
        /// Hanging in cobweb with something after it: a bow does nothing about the web. A blade or a tool swung around cuts everything it sweeps through, and hits what is there.
        /// </summary>
        Inputs Unweb(Inputs io)
        {
            Player p = Player; if (Tune.Unweb <= 0f || p.dead || Line.Busy || Grid.InLava(p) || Fighter.Nearest is not NPC foe || Fighter.NearestDistance > 500f || !Fighter.InWeb(p)) return io;
            int slot = -1; float best = 0f;
            for (int i = 0; i < 50; i++) { Item it = p.inventory[i]; if (it.IsAir || it.noMelee || it.damage <= 0 || it.useStyle != Terraria.ID.ItemUseStyleID.Swing || it.useAmmo > 0) continue; float v = (it.damage + 6f) * (it.width + 20f) / Math.Max(8, it.useAnimation); if (v > best) { best = v; slot = i; } }
            if (slot < 0) return io;
            float off = foe.Center.X - p.Center.X; int away = off > 0f ? -1 : 1;
            if (Main.GameUpdateCount - webAt > 40) { webSide = io.Dir != 0 ? io.Dir : away; } webAt = Main.GameUpdateCount;
            io.Dir = Fighter.NearestDistance < 40f ? Math.Sign(off) : webSide; if (io.Dir == 0) io.Dir = webSide; io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; io.Down = false;
            if (Pack.Hold(p, slot)) { io.Aim = p.Center + new Vector2(io.Dir * 60f, 0f); io.Use = true; } else io.Use = false;
            return io;
        }
        readonly System.Collections.Generic.Dictionary<Point, int> plates = new(); public static int Disarmed;
        /// <summary>
        /// A pressure plate close by: one hit with the pickaxe from a distance and the trap behind it is harmless. On the ground it waits for that rather than step on it.
        /// </summary>
        Inputs Disarm(Inputs io)
        {
            Player p = Player; if (Tune.Disarm <= 0f || p.dead || Line.Busy || Grid.InLava(p) || p.itemAnimation > 0 && p.HeldItem.pick <= 0 || Main.GameUpdateCount % 2 != 0 && p.HeldItem.pick <= 0) return io;
            int cx = (int)(p.Center.X / 16f), cy = (int)(p.Center.Y / 16f), pick = -1; Point at = default; float best = 1e9f; Vector2 to = p.Center + p.velocity * 10f;
            for (int x = cx - 8; x <= cx + 8; x++) for (int y = cy - 7; y <= cy + 8; y++)
            {
                if (!Grid.InBounds(x, y) || !Main.tile[x, y].HasTile || Main.tile[x, y].TileType is not (Terraria.ID.TileID.PressurePlates or Terraria.ID.TileID.WeightedPressurePlate or Terraria.ID.TileID.Detonator)) continue;
                if (!p.IsInTileInteractionRange(x, y, Terraria.DataStructures.TileReachCheckSettings.Simple) || plates.GetValueOrDefault(new Point(x, y)) > 90) continue;
                float d = Vector2.Distance(to, new Vector2(x * 16 + 8, y * 16 + 8)); if (d < best) { best = d; at = new Point(x, y); }
            }
            if (best >= 1e9f || (pick = Pack.BestPick(p)) < 0) return io;
            if (plates.Count > 200) plates.Clear(); int n = plates[at] = plates.GetValueOrDefault(at) + 1; if (n == 1) Disarmed++;
            // Would it be on it before the pickaxe comes down? Then not a step further.
            if (p.velocity.Y == 0f && io.Dir != 0)
            {
                Ghost g = Ghost.From(p, seen); bool on = false;
                for (int t = 0; t < 22 && !on; t++) { g.Step(io.Dir, io.Jump && t < 15); on = at.X * 16 + 16 > g.Pos.X - 2 && at.X * 16 < g.Pos.X + 22 && at.Y * 16 + 16 > g.Pos.Y && at.Y * 16 < g.Pos.Y + 44; }
                if (on) { io.Dir = 0; io.Jump = false; }
            }
            if (Pack.Hold(p, pick)) { io.Aim = new Vector2(at.X * 16 + 8, at.Y * 16 + 8); io.Use = true; } else io.Use = false;
            return io;
        }

        /// <summary>
        /// The Wall falls, and the last sticks it threw are still burning. It used to wall itself in to heal or set up a workbench right next to them: one game in nine ended its trip there.
        /// Which way is out of reach of all of them by the time they go off, with floor to run on?
        /// </summary>
        bool Wicks(ref Inputs io)
        {
            if (Tune.Wicks <= 0f || !Main.hardMode || Job is not Spoils || Wall != null || Player.dead) return false;
            const float reach = 16f * 11f; Player p = Player; int n = 0; bool close = false; System.Span<float> cost = stackalloc float[3];
            foreach (Projectile q in Main.ActiveProjectiles)
            {
                if (q.owner != p.whoAmI || q.type is not (Terraria.ID.ProjectileID.Dynamite or Terraria.ID.ProjectileID.StickyDynamite or Terraria.ID.ProjectileID.BouncyDynamite)) continue;
                n++; int t = System.Math.Clamp(q.timeLeft, 1, 300); if (Vector2.Distance(q.Center, p.Center) < 16f * 16f) close = true;
                float qx = q.Center.X + q.velocity.X * System.Math.Min(t, 25);
                for (int d = -1; d <= 1; d++) { float x = p.Center.X + d * 2.6f * System.Math.Max(0, t - 8), off = System.Math.Max(System.Math.Abs(x - qx), System.Math.Abs(p.Center.Y - q.Center.Y) * 0.8f); if (off < reach) cost[d + 1] += (reach - off) * (off < 16f * 8f ? 3f : 1f) + 40f; }
            }
            if (n == 0 || !close) return false;
            Spot s = Runner.Where(p);
            for (int d = -1; d <= 1; d += 2)
            {
                int gap = 0; for (int k = 1; k <= 6; k++) { bool floor = false; for (int y = s.Y - 2; y <= s.Y + 5 && !floor; y++) { if (Grid.BadLiquid(s.X + d * k, y)) break; floor = Grid.Support(s.X + d * k, y); } if (!floor) gap++; }
                if (gap > 0) cost[d + 1] += 60f + 150f * gap;
            }
            cost[1] += 1f; int best = cost[0] < cost[1] ? cost[0] < cost[2] ? 0 : 2 : cost[2] < cost[1] ? 2 : 1;
            io = new Inputs { Dir = best - 1 }; if (io.Dir != 0 && System.Math.Abs(p.velocity.X) < 0.3f) io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0;
            Fighter.Attack(p, ref io, false); return true;
        }

        /// <summary>Order of business: don't die, get equipped, then travel.</summary>
        Inputs Think()
        {
            var io = new Inputs();
            if (Main.GameUpdateCount % 20 == 0) { Gear.PutOnArmor(Player); Stash.DropStones(Player); }
            if (Main.GameUpdateCount % 180 == 0 && Wall == null && Bridge == null && Fighter.NearestDistance > 200f) Stash.NeedRoom(Player);
            Stash.Drink(Player, Fighter); Stash.Hurry(Player, this);
            if (Gear == null && Main.GameUpdateCount % 60 == 0 && Fighter.NearestDistance > (Pack.Count(Player, i => i.ammo == Terraria.ID.AmmoID.Arrow) == 0 ? 200f : 400f) && Wall == null) Gear = Gear.ForArrows(Player);
            if (Job is IRaw play) { io = play.Tick(Player, seen, true); Doing = play.Doing; return io; }   // nobody helps it: what one sees is the network
            Fighter.Look4Threats(Player);

            if (Job is Spoils { Diving: true } diving && !Spoils.Has(Player)) { io = diving.Tick(Player, seen, Runner.Synchronous); Doing = diving.Doing; wasInterrupted = true; return io; }
            Trail();
            if (Line.Busy && Line.Tick(Player, seen, ref io)) { Doing = "on the lifeline"; wasInterrupted = true; return io; }
            if (Buried(ref io)) { Doing = "digging itself out"; wasInterrupted = true; return io; }
            if (Grid.InLava(Player) && Line.Start(Player, ref io)) { Doing = "on the lifeline"; wasInterrupted = true; return io; }
            if (LeaveLava(ref io)) { Doing = "getting out of lava"; wasInterrupted = true; return io; }
            if (HotFeet(ref io)) { if (Tune.HotFight > 0f && !io.Use && !(Tune.Cool > 0f && hotHands)) Fighter.Attack(Player, ref io, false); Doing = "off the hot floor"; wasInterrupted = true; return io; }
            if (Tune.Air > 0f && Air.Tick(Player, seen, ref io, Legs)) { Doing = Air.Doing; wasInterrupted = true; return io; }
            Runner legs = Legs;
            int heading = legs.Goal is ColumnGoal c ? Math.Sign(c.X * 16f - Player.position.X) : 0;

            // In its box over the Destroyer the walls do the dodging.
            if (Job is Bosses.DestroyerFight { Finished: false, Boxed: true } box) { io = box.Tick(Player, seen, Runner.Synchronous); Doing = box.Doing; wasInterrupted = false; return io; }
            if (Job is Bosses.DestroyerFight { Finished: false, Napping: true } bed) { io = bed.Tick(Player, seen, Runner.Synchronous); Doing = bed.Doing; wasInterrupted = false; return io; }
            // On its rope it hangs still or slides, and the only thing to do about monsters is to shoot them.
            if (Job is HellRun { Riding: true } diver)
            {
                io = diver.Tick(Player, seen, Runner.Synchronous); Doing = diver.Doing; wasInterrupted = false;
                return io;
            }
            if (Deadly() && Line.Start(Player, ref io, true)) { Doing = "on the lifeline"; wasInterrupted = true; return io; }
            if (Parachute(ref io)) { Doing = "catching a fall"; wasInterrupted = true; return io; }
            Watchdog();
            if (Help.Rescue(this, ref io)) { wasInterrupted = true; return io; }
            if (Breakout(ref io)) { wasInterrupted = true; return io; }
            if (Shake(ref io)) { wasInterrupted = true; return io; }
            if (Wicks(ref io)) { Doing = "away from its own dynamite"; wasInterrupted = true; return io; }
            bool mayHide = Gear != null || Job == null || Job.AllowShelter;
            if (!mayHide) Shelter.Reset();
            if (Tune.Dig > 0f && mayHide && Burrow.Tick(Player, Fighter, Shelter, seen, ref io)) { Doing = Burrow.Doing; wasInterrupted = true; return io; }
            if (mayHide && Shelter.Tick(Player, Fighter, seen, ref io)) { Doing = Shelter.Doing; wasInterrupted = true; return io; }

            if ((Tune.Evade > 0f || Fighter.Meek(Player)) && Wall == null && Bridge == null && Player.position.Y / 16f < Main.UnderworldLayer - 30 && (Fighter.Dodging || wasInterrupted && Doing.StartsWith("dodging")) && !tomb.Busy && !snatch.Busy)
            {
                var away = new Inputs();
                if (Legs.Away(Player, ref away)) { Doing = "swinging away"; swings++; if (!away.Hook) Fighter.Attack(Player, ref away, false); wasInterrupted = false; return away; }
            }
            if (Fighter.Dodging) Fighter.Dodge(Player, seen, ref io, heading);
            else
            {
                // A dodge moved us off the path; that is nobody's mistake, just plan again from here.
                if (wasInterrupted) { legs.Rejoin(); wasInterrupted = false; }
                if (Shelter.Active) Doing = "building a shelter";
                else if (Player.velocity.Y == 0f && !Player.wet && Job is not Bosses.EyeFight && Bridge == null && Wall == null && Fighter.Engaged(Player)) { Doing = "fighting " + (Fighter.Nearest?.TypeName ?? ""); wasInterrupted = true; }
                else if (Gear == null && keeper.Tick(Player, Job, seen, Runner.Synchronous, ref io)) Doing = keeper.Doing;
                else if (Tombs(ref io)) Doing = tomb.Doing;
                else if (Fetch(ref io)) Doing = crate.Doing;
                else if (Grab(ref io)) Doing = snatch.Doing;
                else if (Shiny(ref io)) Doing = shiny;
                else if (Gear != null)
                {
                    io = Gear.Tick(Player, seen, Runner.Synchronous);
                    Doing = Gear.Doing;
                    if (Gear.Finished) { Gear = null; Runner.Forget(); }
                }
                else if (Job != null)
                {
                    io = Job.Tick(Player, seen, Runner.Synchronous);
                    Doing = Job.Doing;
                    if (Job.Finished) { Job = null; Runner.Forget(); }
                }
                else { io = Runner.Tick(Player); Doing = Runner.Doing; }
                if (Wall == null && Grenadier.Throw(Player, ref io)) { return io; }
                if ((Tune.Evade > 0f || Fighter.Meek(Player)) && Legs.zip.Busy || Legs.rungs.Busy) return io;   // nothing breaks into a swing
                if (!Fighter.Dodge(Player, seen, ref io, heading)) { bool busy = io.Use || Tune.Body > 0f && Legs.Placing; if (busy && Tune.Poise > 1f && Bridge is { Length: >= 8 } && Bosses.WallBridge.Gunner(Player)) busy = false; if (busy) Working++; if (Fighter.Attack(Player, ref io, busy) && busy) { Taken++; if (Fighter.Nearest != null) { string who = Fighter.Aimed; Takers[who] = Takers.GetValueOrDefault(who) + 1; } } if (Main.GameUpdateCount % 18000 == 0) BotLog.Write($"hands: {Working} ticks of work, {Taken} of them spent shooting: {string.Join(", ", System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(Takers, t => t.Value), 9))}"); return io; }
            }
            wasInterrupted = true;
            Doing = "dodging " + (Fighter.Nearest?.TypeName ?? "");
            io.Use = false; io.Aim = null;
            bool shot = Fighter.Attack(Player, ref io, false); Cornered(shot, io);
            return io;
        }

        // ---- backed into a corner ----
        Vector2 cornerAt; int cornerLife, cornerFor, cornerTold;
        /// <summary>"Dodging" on the spot, without a shot, while its life goes down.</summary>
        void Cornered(bool shot, Inputs io)
        {
            if (shot || Vector2.Distance(cornerAt, Player.position) > 24f) { cornerAt = Player.position; cornerLife = Player.statLife; cornerFor = 0; return; }
            if (++cornerFor < 90 || Player.statLife >= cornerLife) return;
            if (Tune.Nook > 0f) { Fighter.Brave = (int)Main.GameUpdateCount + 240; cornerFor = 0; cornerLife = Player.statLife; }
            if (Main.GameUpdateCount > cornerTold + 1200) { cornerTold = (int)Main.GameUpdateCount; var n = Fighter.Nearest; int b = Pack.BowSlot(Player), m = Pack.MeleeSlot(Player); BotLog.Map($"cornered {cornerFor} ticks, life {cornerLife} to {Player.statLife}, {n?.TypeName} at {Fighter.NearestDistance:0} {(n == null ? "" : (n.Center - Player.Center).ToString())}, life {n?.life}, bow {(b < 0 ? "none" : Player.inventory[b].Name)}, arrows {Pack.Count(Player, i => i.ammo == Terraria.ID.AmmoID.Arrow)}, melee {(m < 0 ? "none" : Player.inventory[m].Name)}, in sight {n != null && Collision.CanHitLine(Player.position, Player.width, Player.height, n.position, n.width, n.height)}, clear {n != null && b >= 0 && Fighter.Free(Player, n, Player.inventory[b])}, move {io.Dir} {io.Jump}, sticks {Pack.Count(Player, i => i.type == Terraria.ID.ItemID.Dynamite)}, {Job?.Doing}", Runner.Where(Player).X, Runner.Where(Player).Y, 20, 9); }
        }

        /// <summary>Where it last pointed the mouse, for the recording of a challenge.</summary>
        public Vector2 Aimed; int realX, realY;
        bool borrowed;

        /// <summary>Give the real cursor back once the tick is over, so menus and buttons still work.</summary>
        /// <summary>Whatever it is at: no more of that for now.</summary>
        public void Drop() { Legs.Forget(); (Job as Caver)?.GiveUp(); (Job as HellRun)?.GiveUp(); Fighter.Brave = (int)Main.GameUpdateCount + 300; stillTicks = 0; }
        public override void PostUpdate()
        {
            if (Mode == BotMode.Running && !Duel.On) Clip.Sample(Player);
            if (borrowed) { Main.mouseX = realX; Main.mouseY = realY; borrowed = false; }
            if (Mode != BotMode.Running && Player.whoAmI == Main.myPlayer) Watch.Tick(Player);
        }

        public override void SetControls()
        {
            if (Mode != BotMode.Running || Player.whoAmI != Main.myPlayer) return;
            RunTicks++; Census.Tick(this);
            if (FullRun && RunTicks % 15 == 0) GoalTicks[Goals.Now(this).Step] += 15;
            Runner.Stats = seen;
            bool raw = Hand == null && Job is IRaw;   // a network's keys go in as they are
            raw |= Hand == null && Job is Spoils { Diving: true };
            Inputs io = Hand ?? (raw ? Think() : LavaGuard.Check(Player, seen, Unweb(Disarm(Think()))));

            Player.controlLeft = io.Dir < 0;
            Player.controlRight = io.Dir > 0;
            Player.controlUp = io.Up;
            Player.controlDown = io.Down;
            // Whatever took over from the hook, a dodge say, does not want to be tied to the ceiling.
            raw |= Wheel.Held == Main.GameUpdateCount; if (!raw && Player.grappling[0] >= 0 && !Line.Busy && !Legs.rungs.Busy && Legs.zip.Loose(Player)) { Legs.zip.Drop(); io.Jump = Player.releaseJump; }
            // A bottled jump is kept for landing: everything else that plans a jump counts on one press being one jump.
            if (!raw && io.Jump && !springing && Tune.Hurry > 0f && Player.velocity.Y != 0f && Player.jump == 0 && Player.releaseJump && !Player.wet && Player.grappling[0] < 0 && Stash.Spring(Player)) io.Jump = false;
            if (springing && Player.releaseJump && io.Jump) BotLog.Write($"soft landing after {(int)(Player.position.Y / 16f) - Player.fallStart} tiles");
            springing = false;
            Player.controlJump = io.Jump;
            Player.controlUseItem = io.Use;
            Player.controlUseTile = io.Interact;
            Player.controlHook = io.Hook; Player.controlMount = Player.controlThrow = false;
            Player.controlSmart = Player.controlTorch = false;
            Main.SmartCursorWanted_Mouse = false;
            Main.SmartCursorWanted_GamePad = false;
            Player.mouseInterface = false;
            Player.delayUseItem = false;
            if (io.Aim is Vector2 a)
            {
                Aimed = a;
                realX = Main.mouseX; realY = Main.mouseY; borrowed = true;
                Main.mouseX = (int)(a.X - Main.screenPosition.X);
                Main.mouseY = (int)(a.Y - Main.screenPosition.Y);
            }

            if (Tune.Molten > 0f && Main.GameUpdateCount % 60 == 0) Molten.Look(Player);
            if (Runner.Finished && Gear == null && Job == null)
            {
                if (Later.Count > 0) { Job = Later.Dequeue(); return; }
                if (Plan.Count > 0) Runner.Begin(Plan.Dequeue());
                else
                {
                    Mode = BotMode.Off;
                    if (FullRun) Outcome = Main.hardMode && NPC.downedMechBoss1 ? "Goal reached: the Destroyer is dead!" : Main.hardMode ? "Goal reached: Wall of Flesh beaten!" : "Run over: the Wall of Flesh was not beaten";
                    BotLog.Write($"finished in {TimeSpan.FromSeconds(RunTicks / 60.0):mm\\:ss}, deaths {Runner.Deaths}, replans {Runner.Replans}, stuck {Runner.Stuck}", true);
                }
            }
        }

        /// <summary>A chest up top, while nothing more pressing is on.</summary>
        bool Fetch(ref Inputs io)
        {
            bool may = !Duel.On && Job is Chop or DirtRun or Walk && !Duel.On && Wall == null && Main.wofNPCIndex < 0 && !snatch.Busy && !tomb.Busy && !glass.Busy && !pail.Busy && (Main.dayTime || Player.position.Y / 16f > Main.worldSurface);
            bool was = crate.Busy, has = may && crate.Tick(Player, seen, Runner.Synchronous, ref io); if (!may) crate.Stop(); if (was && !crate.Busy) Legs.Rejoin(); if (!has) io = new Inputs(); return has;
        }
    }
}
