using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// Straight down to hell behind its own bombs, the way the record runs do it: never near the floor, always the next one on its way while the last
    /// one goes off. They hover on a carpet. This hangs on a rope, and a rope can be made longer from anywhere along it.
    /// </summary>
    public class Shaft
    {
        enum Part { Walk, Up, Beam, Hang, Drop, Ride, Back, Loot, Over }
        Part part; int ticks, since, col, row, ropeX, stuck, deepest, dry, backs, sweep, thrown, startY; bool bombLast; uint nextUse;
        public string Doing { get; private set; } = "";
        public bool Finished => part == Part.Over;
        /// <summary>On the rope, or about to be: no dodging about now.</summary>
        public bool Riding => part is Part.Drop or Part.Ride;
        public int Column => ropeX;
        const int Keep = 13; int was, liveWas; public static bool Trace = Environment.GetEnvironmentVariable("TB_SHAFT") != null;

        public static int Bombs(Player p) => Pack.Count(p, i => i.type == ItemID.Bomb);
        public static int Ropes(Player p) => Pack.Count(p, i => i.type == ItemID.Rope);
        public static bool Ready(Player p) => Tune.Shaft > 0f && Bombs(p) >= 25 && Ropes(p) >= Math.Min(500, Bombs(p) * 3 + 60) && Pack.FillerCount(p) >= 14 && Gear.Wood(p) + Pack.Count(p, i => i.createTile == TileID.Platforms) >= 4;

        readonly int hand = 1;
        public Shaft() { }
        /// <summary>From down here: straight to the pillar, with the rope on that side.</summary>
        Shaft(Spot at, int side) { hand = side; ticks = 1; col = at.X; row = startY = deepest = at.Y; part = Part.Up; BotLog.Write($"shaft: once more from row {at.Y}, rope at {at.X + 4 * side}", true); }
        /// <summary>Knocked off, or landed on something, with bombs left: a new rope from here, where there is the headroom for it. Its own shaft has that.</summary>
        public static Shaft Again(Player p, Spot here)
        {
            if (Tune.Shaft < 1f || Tune.Relay <= 0f || p.velocity.Y != 0f || p.wet || p.statLife < p.statLifeMax2 * 0.5f || Bombs(p) < 12 || Ropes(p) < 50 || Pack.FillerCount(p) < 14 || here.Y > Main.UnderworldLayer - 80 || here.Y < Main.worldSurface + 15) return null;
            foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.type == ProjectileID.Bomb) return null;
            foreach (int side in new[] { 1, -1 })
            {
                bool ok = true;
                for (int i = 0; i <= 5 && ok; i++) for (int h = 0; h <= 12 && ok; h++) { int x = here.X + i * side, y = here.Y - h; ok = Grid.InBounds(x, y) && !Grid.Blocks(x, y) && Main.tile[x, y].LiquidAmount == 0 && !Rope(x, y); }
                for (int h = 1; h <= 12 && ok; h++) ok = Main.tile[here.X + 4 * side, here.Y + h].LiquidAmount == 0;
                if (ok) return new Shaft(here, side);
            }
            return null;
        }

        void Go(Part n) { part = n; since = 0; }
        void End(string why) { Go(Part.Over); BotLog.Write($"shaft: {why}, row {startY} to {deepest} in {ticks / 60}s, {thrown} bombs, {Bombs(Main.LocalPlayer)} bombs and {Ropes(Main.LocalPlayer)} rope left", true); }

        /// <summary>Open sky, dry ground, nobody's house, near that column.</summary>
        static int Place(int near)
        {
            int pick = -1; float least = float.MaxValue;
            for (int k = 0; k < 90; k++) foreach (int x in new[] { near + k, near - k })
            {
                int y = Grid.SurfaceY(x); bool ok = Grid.InBounds(x, y);
                for (int i = -3; i <= 9 && ok; i++)
                {
                    int s = Grid.SurfaceY(x + i); ok = Math.Abs(s - y) <= 4 && (i < 2 || i > 6 || y - s <= 2) && !Village.Home(x + i, s) && !Village.Home(x + i, s - 3);
                    for (int h = 1; h <= 15 && ok; h++) ok = !Main.tile[x + i, y - 4 - h].HasTile;
                    for (int h = -4; h <= 25 && ok; h++) ok = Main.tile[x + i, y + h].LiquidAmount == 0;
                }
                if (!ok) continue; if (Tune.Low <= 0f) return x;
                // Up a mountain is work twice: the climb, and then all of it to blast through again.
                float cost = k * 5.4f + ((int)Main.worldSurface - y) * Tune.Low; if (cost < least) { least = cost; pick = x; }
            }
            return pick;
        }
        static bool Rope(int x, int y) => Main.tile[x, y].HasTile && Main.tileRope[Main.tile[x, y].TileType];

        public Inputs Tick(Player p, in MoveStats stats, Runner legs, int column)
        {
            var io = new Inputs(); ticks++; since++; Spot here = Runner.Where(p); legs.Stats = stats;
            if (ticks == 1) { int side = column < Main.maxTilesX / 2 ? -1 : 1; col = Place(Village.Site != default ? side < 0 ? Village.Site.X - 24 : Village.Site.X + Village.Rooms * Village.Step + 12 : Main.spawnTileX + side * 30); if (col < 0) { End("no place for one"); return io; } BotLog.Write($"shaft: a rope and bombs down from column {col}, {Bombs(p)} bombs, {Ropes(p)} rope", true); }
            switch (part)
            {
                case Part.Walk:
                    Doing = "walking to where the shaft goes";
                    if (p.velocity.Y == 0f && Math.Abs(here.X - col) <= 2) { row = here.Y; startY = deepest = row; legs.Forget(); Go(Part.Up); return io; }
                    if (since > 60 * 150) { End("could not get there"); return io; }
                    if (legs.Want is not SpotGoal g || g.Target.X != col || legs.Finished) legs.Begin(new SpotGoal(col, Grid.SurfaceY(col) - 1, 2));
                    return legs.Tick(p);
                case Part.Up:
                    Doing = "a pillar to throw from";
                    if (p.velocity.Y == 0f && here.Y <= row - 10) { col = here.X; row = here.Y; legs.Forget(); Go(Part.Beam); return io; }
                    if (since > 60 * 40) { End("could not get up"); return io; }
                    if (legs.Want is not SpotGoal u || u.Target.Y != row - 10 || legs.Finished) legs.Begin(new SpotGoal(here.X, row - 10, 0));
                    return legs.Tick(p);
                case Part.Beam:
                {
                    Doing = "hanging up the rope"; ropeX = col + 4 * hand;
                    if (since > 60 * 20) { End("could not hang the rope"); return io; }
                    if (Math.Abs(p.position.X - Steer.ColumnX(col)) > 5f) { io.Dir = Steer.To(p.position.X, p.velocity.X, Steer.ColumnX(col), stats.Slow); return io; }
                    int plat = Pack.Slot(p, i => i.createTile == TileID.Platforms); if (plat < 0) { Gear.Make(p, r => r.createItem.createTile == TileID.Platforms && Gear.IsWood(r.requiredItem[0]), true); return io; }
                    for (int x = col; x != ropeX + hand; x += hand) if (!Grid.Support(x, row + 1)) { Use(p, plat, x, row + 1, ref io); return io; }
                    if (Bottom() < row + 5) { Use(p, Pack.Slot(p, i => i.type == ItemID.Rope), ropeX, Rope(ropeX, row + 2) ? row + 2 : row + 2, ref io); return io; }
                    Go(Part.Hang); return io;
                }
                case Part.Hang:
                {
                    float to = ropeX * 16f - 2f; io.Dir = Steer.To(p.position.X, p.velocity.X, to, stats.Slow);
                    if (since > 60 * 10) { End("could not get onto the rope"); return io; }
                    if (Math.Abs(p.position.X - to) < 3f && Math.Abs(p.velocity.X) < 0.4f) { io.Dir = 0; Go(Part.Drop); }
                    return io;
                }
                case Part.Drop:
                    Doing = "onto the rope";
                    if (p.pulley) { Go(Part.Ride); return io; }
                    if (here.Y <= row + 1) io.Down = true; else io.Up = true;
                    if (since > 60 * 4) End("missed the rope");
                    return io;
                case Part.Ride: return Ride(p, here);
                case Part.Back:
                {
                    // Knocked off with bombs left: a few blocks under the feet and the rope is in reach again.
                    Doing = "back onto the rope"; int end = Bottom();
                    if (p.pulley) { legs.Forget(); backs++; Go(Part.Ride); return io; }
                    if (since > 60 * 15 || p.wet) { legs.Forget(); End("could not get back onto the rope"); return io; }
                    foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.type is ProjectileID.Bomb && Vector2.Distance(q.Center, p.Center) < 150f) { io.Dir = q.Center.X > p.Center.X ? -1 : 1; io.Jump = p.velocity.Y == 0f; return io; }
                    if (here.Y - 3 <= end && Math.Abs(p.Center.X - ropeX * 16f - 8f) < 14f) { legs.Forget(); io.Up = true; io.Dir = Steer.To(p.position.X, p.velocity.X, ropeX * 16f - 2f, stats.Slow); io.Jump = since % 40 < 14; return io; }
                    if (legs.Want is not SpotGoal b || b.Target.Y != end + 2 || legs.Finished) legs.Begin(new SpotGoal(ropeX, end + 2, 1));
                    return legs.Tick(p);
                }
                case Part.Loot:
                    Doing = "picking up what the bombs dug";
                    if (since > 60 * 9 || p.wet) { End("at the bottom"); return io; }
                    io.Dir = since / 70 % 2 == 0 ? 1 : -1; if (Math.Abs(p.velocity.X) < 0.1f && since % 70 > 10) io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0;
                    return io;
            }
            return io;
        }

        static bool Wall(int x, int y) => Main.tile[x, y].HasTile && Main.tileSolid[Main.tile[x, y].TileType] && !Main.tileSolidTop[Main.tile[x, y].TileType];
        int cut;
        int Bottom() { int y = Math.Max(row + 1, cut); while (Rope(ropeX, y + 1)) y++; return y; }

        void Use(Player p, int slot, int x, int y, ref Inputs io) { if (slot >= 0 && Pack.Hold(p, slot)) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; } }

        int roof = -1, roofs, roofTicks; uint dryAt;
        /// <summary>
        /// Water running down onto its head: hanging there costs the breath, and then the rope. Five blocks right above the hands, and it runs past on both sides.
        /// The way is down, so the rope above isn't needed any more. In a pool that doesn't help: up, out of it.
        /// </summary>
        bool Roof(Player p, Spot here, ref Inputs io)
        {
            if (Tune.Roof <= 0f) return false;
            if (roof < 0)
            {
                if (Main.GameUpdateCount < dryAt || !Grid.HeadUnder(p) || p.breath > p.breathMax * 0.7f) return false;
                if (Grid.Wet(ropeX - 3, here.Y - 2) && Grid.Wet(ropeX + 3, here.Y - 2)) { if (p.breath < p.breathMax * 0.45f) { io.Up = true; return true; } return false; }
                if (roofs >= 6 || Pack.FillerCount(p) < 12) return false;
                roof = (int)((p.position.Y - 16f) / 16f) - 1; roofs++; roofTicks = 0;
            }
            if (++roofTicks > 60 * 6) { roof = -1; return false; }
            // Not right above a bomb about to go off.
            foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.type is ProjectileID.Bomb && Math.Abs(q.Center.Y - p.Center.Y) < 16f * 6.5f && q.timeLeft < 70) { io.Up = true; return true; }
            if (p.itemAnimation > 0 && p.HeldItem.type is ItemID.Bomb or ItemID.Rope) return true;
            foreach (int k in new[] { 1, -1, 2, -2, 0 })
            {
                int x = ropeX + k; if (Grid.Blocks(x, roof)) continue;
                if (Main.tile[x, roof].HasTile) { Use(p, Pack.BestPick(p), x, roof, ref io); return true; }
                Use(p, Pack.FillerSlot(p), x, roof, ref io); return true;
            }
            BotLog.Write($"shaft: a roof against the water at {roof}, breath {p.breath}"); cut = roof + 1; roof = -1; dryAt = Main.GameUpdateCount + 150; return false;
        }

        Inputs Ride(Player p, Spot here)
        {
            var io = new Inputs { Aim = new Vector2(ropeX * 16 + 8, p.Center.Y + 2000f) }; Doing = "down the rope behind the bombs";   // the arm moves a tick later: always aimed
            if (!p.pulley)
            {
                // Knocked off, by a bat say. Grab it again.
                io.Up = true; io.Dir = Steer.To(p.position.X, p.velocity.X, ropeX * 16f - 2f, 0.2f); if (Math.Abs(p.position.X - ropeX * 16f + 2f) < 5f) io.Dir = 0;
                if (++stuck > (p.velocity.Y == 0f ? 30 : 150)) { if (p.velocity.Y == 0f && !p.wet && backs < 6 && Bombs(p) >= 8 && Ropes(p) >= 20 && here.Y - Bottom() < 25) { stuck = 0; Go(Part.Back); } else End(p.velocity.Y == 0f ? "off the rope" : "lost the rope"); }
                return io;
            }
            stuck = 0;
            if (Roof(p, here, ref io)) return io;
            // The floor, as far as can be seen. Lava or water before that is where this ends.
            int floor = here.Y + 45, bottom = Bottom(); bool lava = false, seen = false;
            for (int y = here.Y + 1; y < here.Y + 45 && !seen; y++)
            {
                if (Grid.BadLiquid(ropeX - 1, y) || Grid.BadLiquid(ropeX, y) || Grid.BadLiquid(ropeX + 1, y)) { floor = y; seen = lava = true; }
                else if (Wall(ropeX, y)) { floor = y; seen = true; }
            }
            // Something sticking out from the side that the bombs drop past.
            Point ledge = default; for (int y = here.Y - 3; y < floor - 1 && ledge == default; y++) for (int x = ropeX - 1; x <= ropeX + 1; x += 2) if (Wall(x, y)) { ledge = new Point(x, y); break; }
            int live = 0, closest = 999; bool danger = false;
            foreach (Projectile q in Main.ActiveProjectiles)
                if (q.owner == p.whoAmI && q.type is ProjectileID.Bomb) { live++; int by = (int)(q.Center.Y / 16f); if (q.timeLeft < 80) closest = Math.Min(closest, by); if (Math.Abs(q.Center.Y - p.Center.Y) < 16f * 6.5f && Math.Abs(q.Center.X - p.Center.X) < 16f * 7f && q.timeLeft < 70) danger = true; }
            if (floor != was || live != liveWas) { if (Trace) BotLog.Write($"shaft: floor {floor} me {here.Y} rope {bottom} live {live} closest {closest} bombs {Bombs(p)} hold {p.HeldItem.Name}/{p.itemAnimation} {string.Join(" ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(Main.projectile, q => q.active && q.owner == p.whoAmI && q.type == ProjectileID.Bomb), q => $"[{(q.Center.X / 16f - ropeX):0.0},{q.Center.Y / 16f:0.0} t{q.timeLeft}]"))}"); was = floor; liveWas = live; }
            if (here.Y > deepest) { deepest = here.Y; dry = 0; } else dry++;
            bool low = floor >= Main.UnderworldLayer - 45, last = low || lava || Bombs(p) == 0 && live == 0 || Ropes(p) == 0;
            if (dry > 60 * 14) { last = true; }
            if (dry > 60 * 45) { io.Jump = p.releaseJump; End("stuck on the rope"); return io; }
            // Nothing left to lower itself with. A drop that costs little, or else the planner finds a way from here.
            if (last && live == 0 && !lava && (bottom - 1 - (int)((p.position.Y - 16f) / 16f) <= 1 && Ropes(p) == 0 || dry > 60 * 20))
            {
                if (seen && floor - here.Y <= 24 + Math.Max(0, (p.statLife - 60) / 20)) { io.Jump = p.releaseJump; io.Dir = 0; Go(Part.Loot); return io; }
                if (dry > 60 * 25) { io.Jump = p.releaseJump; End("out of rope, too far to drop"); return io; }
            }
            if (lava && live == 0 && floor - here.Y < 14) { End("lava below"); return io; }
            // How far down it may hang right now: well above the floor while anything is about to go off there.
            int keep = last && live == 0 ? 0 : Keep, lowest = Math.Min(floor - 1 - keep, closest - 7); if (ledge != default && ledge.Y > here.Y) lowest = Math.Min(lowest, ledge.Y - 1);
            int hands = (int)((p.position.Y - 16f) / 16f); float room = Math.Min((lowest - here.Y) * 16f, (bottom - 1 - hands) * 16f);
            if (danger) io.Up = true;
            else if (room > 10f && p.velocity.Y < room / 4.5f) io.Down = true;
            else if (room < -20f) io.Up = true;
            if (last && live == 0 && seen && floor - here.Y <= 3) { io.Down = true; io.Up = false; if (bottom - hands <= 1 || floor - here.Y <= 1) { if (!p.pulley || p.velocity.Y == 0f) { io.Jump = p.releaseJump; Go(Part.Loot); } } return io; }
            if (Main.GameUpdateCount < nextUse || p.itemAnimation > 0 && !((p.HeldItem.type == ItemID.Rope || p.HeldItem.pick > 0) && !bombLast)) return io;
            if (ledge != default && Math.Abs(ledge.Y - here.Y + 1) <= 4) { Use(p, Pack.BestPick(p), ledge.X, ledge.Y, ref io); return io; }
            // Something about to bump into it: shoot that first. Knocked off the rope is how it ends up next to its own bombs.
            foreach (NPC n in Main.ActiveNPCs) if (!n.friendly && n.damage > 0 && !n.dontTakeDamage && Vector2.Distance(n.Center, p.Center) < 330f && Collision.CanHitLine(p.position, p.width, p.height, n.position, n.width, n.height)) { p.GetModPlayer<BotPlayer>().Fighter.Attack(p, ref io, false); if (io.Use) return io; break; }
            int want = keep == 0 ? floor - 2 : floor - 6;   // some to spare below the hands: whatever knocks it off, there is rope to grab on the way down
            bool more = bottom < Math.Min(want, here.Y + 40) && Ropes(p) > 0;
            bool bomb = !last && seen && live < 7 && Bombs(p) > 0 && floor - here.Y >= 6;
            if (more && (live > 0 || !bomb || floor - here.Y > 30)) { bombLast = false; Use(p, Pack.Slot(p, i => i.type == ItemID.Rope), ropeX, hands, ref io); return io; }
            if (bomb && Pack.Hold(p, Pack.Slot(p, i => i.type == ItemID.Bomb))) { io.Aim = new Vector2(ropeX * 16 + 8, p.Center.Y + 2000f); io.Use = p.releaseUseItem; if (io.Use) { thrown++; bombLast = true; nextUse = Main.GameUpdateCount + 4; } }
            return io;
        }
    }
}
