using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>Out of reach of what is about to go off there.</summary>
    public class ClearGoal : Goal
    {
        readonly int x, y, far;
        public ClearGoal(int x, int y, int far) { this.x = x; this.y = y; this.far = far; }
        float Off(Spot s) => Math.Max(Math.Abs(s.X - x), y - s.Y);   // below doesn't count: it falls and rolls after whoever goes down
        public override bool Done(Spot s) => Off(s) >= far;
        public override float Estimate(Spot s) => Math.Max(0f, far - Off(s)) * 5.4f;
        public override int Heading(Spot s) => s.X >= x ? 1 : -1;
    }

    /// <summary>
    /// Right after the Wall, still in hell: hellstone breaks under dynamite now. Ore, a Hellforge out of the ruins, bars, and at the anvil it carries
    /// the Molten Pickaxe, the first one that cuts cobalt and palladium. Every bar takes a piece of obsidian, which hell has none of: it needs some in the bag.
    /// It goes only for what has been on screen.
    /// </summary>
    public class Molten : IJob
    {
        const int SightX = 58, SightY = 32, PickBars = 20, Far = 12;
        enum Phase { Ore, Away, Fuse, Gather, Drain, Quench, Chip, Forge, Bars, Anvil, Make, Pack }
        Phase phase; int ticks, since, had, tries, cooldown, floor, row, walk; Point aim; bool died, going; int before, drained, stuck; Spot blew; Point lava; readonly HashSet<Point> wont = new();
        PickUp rest; readonly HashSet<Point> skip = new();
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "looking for hellstone";
        public bool AllowShelter => phase is Phase.Ore or Phase.Forge;

        /// <summary>Hellforges that have been on screen.</summary>
        public static readonly HashSet<Point> Forges = new();
        /// <summary>Called now and then in hell, whatever it is busy with.</summary>
        public static void Look(Player p)
        {
            Spot h = Runner.Where(p); if (h.Y + SightY < Main.UnderworldLayer) return;
            for (int x = h.X - SightX; x < h.X + SightX; x++) for (int y = h.Y - SightY; y < h.Y + SightY; y++)
                if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Hellforge && Main.tile[x, y].TileFrameX % 54 == 18 && Main.tile[x, y].TileFrameY % 36 == 18) Forges.Add(new Point(x, y));
        }

        static int Rock(Spot s) { int n = 0; for (int x = s.X - 8; x <= s.X + 8; x++) for (int y = s.Y - 8; y <= s.Y + 8; y++) if (Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Hellstone) n++; return n; }
        static int Ore(Player p) => Pack.Count(p, i => i.type == ItemID.Hellstone);
        static int Bars(Player p) => Pack.Count(p, i => i.type == ItemID.HellstoneBar);
        static int Obsidian(Player p) => Pack.Count(p, i => i.type == ItemID.Obsidian);
        static bool Has(Player p) => Pack.Slot(p, i => i.type == ItemID.MoltenPickaxe) >= 0;
        static int Stick(Player p) { int d = Pack.Slot(p, i => i.type == ItemID.Dynamite); return d >= 0 ? d : Pack.Slot(p, i => i.type == ItemID.Bomb); }
        static int Water(Player p) => Pack.Count(p, i => i.type == ItemID.WaterBucket);
        static bool Glass(Player p) => Obsidian(p) + Bars(p) >= PickBars;
        static bool Enough(Player p) => (Glass(p) || Water(p) == 0) && Ore(p) / 3 + Bars(p) >= PickBars;
        /// <summary>Is there any point in starting?</summary>
        public static bool Worth(Player p) => !Has(p) && Obsidian(p) + Bars(p) + Water(p) * 3 >= PickBars && (Stick(p) >= 0 || Enough(p)) && Pack.Slot(p, i => i.createTile == TileID.Anvils) >= 0;

        void End(string why, Player p) { Finished = true; BotLog.Write($"molten: {why}, {ticks / 60}s, {Ore(p)} hellstone, {Bars(p)} bars, me at {Runner.Where(p)}, life {p.statLife}", true); Legs.Forget(); }
        void Go(Phase f) { phase = f; since = 0; tries = 0; going = false; Legs.Forget(); }

        static bool Stands(int x, int y)
        {
            if (!Grid.InBounds(x, y) || !Grid.Support(x, y + 1) && !Grid.Support(x + 1, y + 1)) return false;
            for (int i = 0; i < 2; i++) for (int h = 0; h < 3; h++) if (Grid.Blocks(x + i, y - h) || Main.tile[x + i, y - h].LiquidAmount > 0) return false;
            return true;
        }

        static bool IsGlass(int x, int y) => Grid.InBounds(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Obsidian;
        int Glassy(Player p) { int n = 0; for (int x = blew.X - 14; x <= blew.X + 14; x++) for (int y = blew.Y - 12; y <= blew.Y + 16; y++) if (IsGlass(x, y)) n++; return n; }
        Point Chunk(Player p) => Closest(p, IsGlass);
        /// <summary>Open air right over lava, for the bucket: it doesn't empty into lava itself.</summary>
        static bool Pours(int x, int y) => Grid.InBounds(x, y) && !Main.tile[x, y].HasTile && Main.tile[x, y].LiquidAmount == 0 && Molt(x, y + 1) && Main.tile[x, y + 1].LiquidAmount > 60;
        Point Pour(Player p) => Closest(p, Pours);
        Point Closest(Player p, Func<int, int, bool> what)
        {
            Point best = default; float near = 1e9f;
            for (int x = blew.X - 13; x <= blew.X + 13; x++) for (int y = blew.Y - 10; y <= blew.Y + 14; y++)
            {
                if (!what(x, y) || wont.Contains(new Point(x, y))) continue;
                float d = Vector2.Distance(p.Center, new Vector2(x * 16 + 8, y * 16 + 8)); if (d < near) { near = d; best = new Point(x, y); }
            }
            return best;
        }

        static bool Molt(int x, int y) => Grid.InBounds(x, y) && Main.tile[x, y].LiquidAmount > 0 && Main.tile[x, y].LiquidType == LiquidID.Lava && !Grid.Blocks(x, y);
        /// <summary>The next bit of lava to fill: near ore that lies in it, with something to put the block against, the closest first.</summary>
        Point Pool(Player p)
        {
            var c = new HashSet<Point>(); foreach (Item q in Main.ActiveItems) if (q.type == ItemID.Hellstone && q.lavaWet && Math.Abs(q.Center.X / 16 - blew.X) < 14 && Math.Abs(q.Center.Y / 16 - blew.Y) < 16)
                for (int i = -2; i <= 2; i++) for (int j = -3; j <= 1; j++) if (Molt((int)(q.Center.X / 16) + i, (int)(q.Center.Y / 16) + j)) c.Add(new Point((int)(q.Center.X / 16) + i, (int)(q.Center.Y / 16) + j));
            Point best = default; float near = 1e9f;
            foreach (Point t in c)
            {
                if (wont.Contains(t)) continue;
                if (!Grid.Blocks(t.X - 1, t.Y) && !Grid.Blocks(t.X + 1, t.Y) && !Grid.Blocks(t.X, t.Y + 1) && !Grid.Blocks(t.X, t.Y - 1)) continue;
                float d = Vector2.Distance(p.Center, new Vector2(t.X * 16 + 8, t.Y * 16 + 8)); if (d < near) { near = d; best = t; }
            }
            return best;
        }

        /// <summary>Or a place to dig to: ash and stone, nothing burning next to it, and rock underfoot so that a stick stays.</summary>
        static bool Digs(int x, int y)
        {
            for (int i = -1; i <= 2; i++) for (int h = -1; h <= 3; h++)
            {
                if (!Grid.InBounds(x + i, y - h)) return false; Tile t = Main.tile[x + i, y - h]; if (t.LiquidAmount > 0) return false;
                if (i is 0 or 1 && h is >= 0 and < 3 && Grid.Blocks(x + i, y - h) && t.TileType is not (TileID.Ash or TileID.Stone or TileID.Dirt)) return false;
            }
            return Grid.Support(x, y + 1) && Grid.Support(x + 1, y + 1);
        }

        /// <summary>A way out from here that is just walking and small jumps. In a house with a hole in the floor a stick comes along down.</summary>
        static bool Flee(int x, int y)
        {
            foreach (int d in new[] { 1, -1 })
            {
                int h = y, k = 1; for (; k <= Far + 1; k++) { int n = 99; foreach (int o in new[] { 0, -1, 1, -2, 2, -3, 3 }) if (Stands(x + d * k, h + o)) { n = h + o; break; } if (n == 99) break; h = n; }
                if (k > Far + 1 && h <= y + 6) return true;
            }
            return false;
        }

        /// <summary>Where to stand so that a stick at the feet takes the most hellstone, for the way there.</summary>
        Point? Best(Player p, int reach)
        {
            bool glass = !Glass(p); Spot h = Runner.Where(p); int w = SightX * 2, t = SightY * 2, x0 = h.X - SightX, y0 = h.Y - SightY; var sum = new int[w + 1, t + 1]; bool any = false;
            for (int x = 0; x < w; x++) for (int y = 0; y < t; y++)
            {
                int c = Grid.InBounds(x0 + x, y0 + y) && Main.tile[x0 + x, y0 + y].HasTile && (Main.tile[x0 + x, y0 + y].TileType == TileID.Hellstone || glass && Main.tile[x0 + x, y0 + y].TileType == TileID.Obsidian) ? 1 : 0; any |= c > 0;
                sum[x + 1, y + 1] = c + sum[x, y + 1] + sum[x + 1, y] - sum[x, y];
            }
            if (!any) return null;
            float best = 0f; Point? at = null;
            for (int x = 0; x < w; x++) for (int y = 0; y < t; y++)
            {
                int l = Math.Max(0, x - reach + 1), r = Math.Min(w, x + reach), a = Math.Max(0, y - reach + 1), b = Math.Min(t, y + reach), n = sum[r, b] - sum[l, b] - sum[r, a] + sum[l, a];
                if (n < 5 || skip.Contains(new Point((x0 + x) / 4, (y0 + y) / 4)) || Tune.Molten < 2f && !Stands(x0 + x, y0 + y) || Tune.Molten >= 2f && !Digs(x0 + x, y0 + y)) continue;
                float s = Math.Min(n, 45) - (Math.Abs(x0 + x - h.X) + Math.Abs(y0 + y - h.Y) * 1.5f) * 0.3f + 40f;
                if (s > best && (!Stands(x0 + x, y0 + y) || Flee(x0 + x, y0 + y))) { best = s; at = new Point(x0 + x, y0 + y); }
            }
            return at;
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            ticks++; since++; if (cooldown > 0) cooldown--; Legs.Stats = stats; Legs.Synchronous = sync; Spot here = Runner.Where(p); var io = new Inputs();
            if (p.dead) { died = true; return io; }
            if (died)
            {
                // With a bed down here dying costs ten seconds. The bag stays, only coins are lost.
                died = false; if (here.Y < Main.UnderworldLayer - 60) { End("died, and hell is far away now", p); return io; }
                rest = null; BotLog.Write($"back up at {here}, {Ore(p)} hellstone", true); if (phase != Phase.Pack) Go(Bars(p) >= PickBars ? Phase.Anvil : Phase.Ore);
            }
            if (Has(p) && phase != Phase.Pack) { BotLog.Write($"got the Molten Pickaxe after {ticks / 60}s", true); Go(Phase.Pack); }
            if (ticks > 60 * 900) { End("taking too long", p); return io; }
            switch (phase)
            {
                case Phase.Ore:
                    if (Enough(p)) { Go(Phase.Forge); break; }
                    int stick = Stick(p); if (stick < 0) { if (Ore(p) / 3 + Bars(p) >= PickBars) Go(Phase.Forge); else End("nothing left to blast with", p); break; }
                    Doing = "going to blast hellstone";
                    if (!going && Best(p, p.inventory[stick].type == ItemID.Dynamite ? 6 : 4) is Point b) { aim = b; since = 0; going = true; Legs.Begin(new SpotGoal(b.X, b.Y, 1)); BotLog.Map($"hellstone: from {here} to {b}", b.X, b.Y, 16, 9); }
                    if (going)
                    {
                        if (Math.Abs(here.X - aim.X) <= 1 && Math.Abs(here.Y - aim.Y) <= 1 && p.velocity.Y == 0f)
                        {
                            int now = Pack.Count(p, Stash.Explosive);
                            if (had > 0 && now < had) { had = 0; aim = new Point(here.X, here.Y); before = Rock(here); BotLog.Write($"a stick for the hellstone at {here}, {now} left, {before} around"); blew = here; Go(Phase.Away); Legs.Begin(new ClearGoal(here.X, here.Y, Far)); break; }
                            had = now; if (p.itemAnimation == 0 && Pack.Hold(p, stick)) { io.Aim = p.Bottom + new Vector2(0f, 24f); io.Use = true; } if (since > 60 * 60) { skip.Add(new Point(aim.X / 4, aim.Y / 4)); going = false; Legs.Forget(); } return io;
                        }
                        if (Legs.Finished || since > 60 * 75) { skip.Add(new Point(aim.X / 4, aim.Y / 4)); going = false; Legs.Forget(); BotLog.Write($"can't get to {aim}, {since / 60}s"); if (++tries > 12) End("can't get to any hellstone", p); break; }
                        return Legs.Tick(p);
                    }
                    // Nothing on screen: along the bridge, the way there was more to see.
                    Doing = "looking for hellstone"; if (Legs.Finished || Legs.Want is not CaveGoal) { if (walk == 0) walk = WorldNotes.Bridge is { } wb && Math.Abs(wb.From - here.X) > 60 ? Math.Sign(wb.From - here.X) : here.X < Main.maxTilesX / 2 ? 1 : -1; if (++tries > 8) { End("no hellstone anywhere", p); break; } if (tries == 5) walk = -walk; Legs.Begin(new CaveGoal(here.X + walk * 40, here.Y)); }
                    if (ticks % 45 == 0) { Legs.Forget(); tries--; }
                    return Legs.Tick(p);
                case Phase.Away:
                    Doing = "away from the dynamite"; Projectile lit = null; foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.type is ProjectileID.Dynamite or ProjectileID.Bomb) lit = q;
                    if (lit == null && since > 20 || since > 60 * 7) { Go(Phase.Gather); break; }
                    if (lit == null) return Legs.Tick(p);
                    int sx = (int)(lit.Center.X / 16f), sy = (int)(lit.Center.Y / 16f);
                    if (new ClearGoal(sx, sy, Far - 1).Done(here) && p.velocity.Y == 0f) { Legs.Forget(); return io; }
                    if (Legs.Want is not ClearGoal || Legs.Finished || Math.Abs(sx - aim.X) + Math.Abs(sy - aim.Y) > 3) { aim = new Point(sx, sy); Legs.Begin(new ClearGoal(sx, sy, Far)); }
                    return Legs.Tick(p);
                case Phase.Gather:
                    Doing = "picking up hellstone"; rest ??= new PickUp(); io = rest.Tick(p, stats, sync);
                    if (rest.Finished || since > 60 * 50) { int lie = 0, wet = 0; string where = ""; foreach (Item q in Main.ActiveItems) if (q.type == ItemID.Hellstone && Math.Abs(q.Center.X / 16 - blew.X) < 30 && Math.Abs(q.Center.Y / 16 - blew.Y) < 45) { lie += q.stack; if (q.lavaWet) wet += q.stack; where = $"{(int)(q.Center.X / 16) - blew.X},{(int)(q.Center.Y / 16) - blew.Y}"; } BotLog.Map($"now {Ore(p)} hellstone in {since / 60}s; {before} were around, {Rock(blew)} are, {lie} lie there still, {wet} in lava, one at {where}", blew.X, blew.Y, 14, 9); rest = null; bool again = wet >= 4 && drained < 3 && Pool(p) != default && Tune.Molten >= 2f && Pack.FillerCount(p) >= 30; if (!again) drained = 0; bool pour = Tune.Molten >= 2f && !Glass(p) && Water(p) > 0 && Pour(p) != default; if (pour) stuck = 0; Go(pour ? Phase.Quench : again ? Phase.Drain : Phase.Ore); }
                    return io;
                case Phase.Quench:
                    // Water over the lava in the crater: obsidian, just what the bars need, and less lava over the ore.
                    Doing = "pouring water on the lava"; if (cooldown > 0) return io;
                    if (Water(p) == 0 || Glassy(p) >= PickBars - Obsidian(p) - Bars(p) + 2 || since > 60 * 60) { BotLog.Map($"poured, {Glassy(p)} obsidian around, {Water(p)} buckets left", blew.X, blew.Y, 14, 9); Go(Phase.Chip); break; }
                    if (lava == default || !Pours(lava.X, lava.Y) || wont.Contains(lava)) { lava = Pour(p); if (lava == default) { if (++stuck > 40) { stuck = 0; Go(Phase.Chip); } return io; } }
                    if (new ReachGoal(lava).Done(here) && p.velocity.Y == 0f)
                    {
                        Legs.Forget(); going = false; int had0 = Water(p); if (had > 0 && had0 < had) { had = 0; stuck = 0; cooldown = 45; lava = default; return io; }
                        had = had0; if (++stuck > 90) { stuck = 0; wont.Add(lava); lava = default; return io; }
                        if (Pack.Hold(p, Pack.Slot(p, i => i.type == ItemID.WaterBucket))) { io.Aim = new Vector2(lava.X * 16 + 8, lava.Y * 16 + 8); io.Use = p.itemAnimation == 0 && p.releaseUseItem; } return io;
                    }
                    if (!going || Legs.Finished || Legs.Want is not ReachGoal) { going = true; Legs.Begin(new ReachGoal(lava)); }
                    return Legs.Tick(p);
                case Phase.Chip:
                    // With a good pickaxe by hand, or else the next stick takes it.
                    Doing = "digging out obsidian"; int pk = Pack.BestPick(p);
                    if (Glass(p) || pk < 0 || p.inventory[pk].pick < 55 || since > 60 * 60 || ++stuck > 0 && Chunk(p) == default) { stuck = 0; lava = default; Go(Phase.Gather); break; }
                    if (lava == default || !IsGlass(lava.X, lava.Y) || wont.Contains(lava)) { lava = Chunk(p); going = false; tries = 0; }
                    if (new ReachGoal(lava).Done(here) && p.velocity.Y == 0f) { Legs.Forget(); going = false; if (++tries > 240) { wont.Add(lava); return io; } if (Pack.Hold(p, pk)) { io.Aim = new Vector2(lava.X * 16 + 8, lava.Y * 16 + 8); io.Use = true; } return io; }
                    if (!going || Legs.Finished || Legs.Want is not ReachGoal) { if (going && ++tries > 6) wont.Add(lava); going = true; Legs.Begin(new ReachGoal(lava)); }
                    return Legs.Tick(p);
                case Phase.Drain:
                    // Hellstone doesn't burn, it lies at the bottom. A block put into lava takes its place, and dug out again it leaves nothing.
                    Doing = "filling up the lava over the hellstone";
                    if (lava == default || !Molt(lava.X, lava.Y))
                    {
                        if (lava != default) stuck = 0; lava = Pool(p); if (lava == default) { drained++; BotLog.Write($"no lava left over the ore after {since / 60}s"); Go(Phase.Gather); break; }
                    }
                    if (since > 60 * 75 || stuck > 60 * 4) { drained = 9; BotLog.Map($"leaving the ore in the lava: aim was {lava}, me {here}, reach {new ReachGoal(lava).Done(here)}, legs {Legs.Finished} {Legs.Steps.Count}, since {since}, blocks {Pack.FillerCount(p)}, holding {p.HeldItem.Name}, stuck {stuck}", here.X, here.Y, 14, 10); lava = default; stuck = 0; Go(Phase.Gather); break; }
                    if (new ReachGoal(lava).Done(here) && p.velocity.Y == 0f) { Legs.Forget(); going = false; if (++stuck > 75) { stuck = 0; wont.Add(lava); lava = default; return io; } int f = Pack.FillerSlot(p); if (f < 0) { stuck = 9999; break; } if (Pack.Hold(p, f)) { io.Aim = new Vector2(lava.X * 16 + 8, lava.Y * 16 + 8); io.Use = true; } return io; }
                    if (!going || Legs.Finished || Legs.Want is not ReachGoal) { going = true; Legs.Begin(new ReachGoal(lava)); }
                    return Legs.Tick(p);
                case Phase.Forge:
                    Doing = "going to a Hellforge"; if (Bars(p) >= PickBars && Obsidian(p) == 0) { Go(Phase.Anvil); break; }
                    p.AdjTiles(); if (p.adjTile[TileID.Hellforge] && p.velocity.Y == 0f) { Go(Phase.Bars); break; }
                    if (Legs.Want is not ReachGoal || Legs.Finished || since > 60 * 90)
                    {
                        if (Legs.Want is ReachGoal) { Forges.Remove(aim); if (++tries > 6) { End("can't get to a Hellforge", p); break; } }
                        Point? f = null; float near = 1e9f; foreach (Point q in Forges) if (Main.tile[q.X, q.Y].HasTile && Main.tile[q.X, q.Y].TileType == TileID.Hellforge) { float d = Math.Abs(q.X - here.X) + 2f * Math.Abs(q.Y - here.Y); if (d < near) { near = d; f = q; } }
                        if (f == null) { End("no Hellforge seen", p); break; }
                        aim = f.Value; since = 0; Legs.Begin(new ReachGoal(aim)); BotLog.Map($"a Hellforge at {aim}, me {here}", aim.X, aim.Y, 16, 9);
                    }
                    return Legs.Tick(p);
                case Phase.Bars:
                    Doing = "smelting hellstone"; p.AdjTiles(); if (cooldown > 0) break; cooldown = 3; if (Stash.FreeSlots(p) == 0 && Bars(p) == 0) Stash.TossOne(p);
                    if (!Gear.Make(p, r => r.createItem.type == ItemID.HellstoneBar, true)) { BotLog.Write($"{Bars(p)} hellstone bars after {ticks / 60}s", true); if (Bars(p) < PickBars) End("not enough bars", p); else Go(Phase.Anvil); }
                    break;
                case Phase.Anvil:
                    Doing = "setting up the anvil"; p.AdjTiles(); if (p.adjTile[TileID.Anvils]) { Go(Phase.Make); break; }
                    if (p.velocity.Y == 0f && FlatGoal.Start(here) is int s)
                    {
                        int a = Pack.Slot(p, i => i.createTile == TileID.Anvils); if (a < 0) { End("no anvil", p); break; }
                        floor = s; row = here.Y; Legs.Forget(); if (since > 60 * 60) { End("the anvil won't stand", p); break; }
                        if (Pack.Hold(p, a)) { io.Aim = new Vector2((s + 5) * 16 + 8, here.Y * 16 + 8); io.Use = true; } return io;
                    }
                    if (Legs.Want is not FlatGoal || Legs.Finished) { if (++tries > 6) { End("nowhere flat", p); break; } Legs.Begin(new FlatGoal()); }
                    return Legs.Tick(p);
                case Phase.Make:
                    p.AdjTiles(); if (cooldown > 0) break; cooldown = 12;
                    if (!Gear.Make(p, r => r.createItem.type == ItemID.MoltenPickaxe) && since > 90) End("can't make the pickaxe", p);
                    break;
                case Phase.Pack:
                    // The rest of the bars: armor first, then the bow. Then the anvil back into the bag.
                    Doing = "forging molten armor"; p.AdjTiles(); if (cooldown > 0) break; cooldown = 12; if (Gear.CraftNext(p)) break;
                    Doing = "packing up"; for (int x = floor - 1; x <= floor + 8; x++) for (int y = row - 1; y <= row; y++) if (floor > 0 && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Anvils && since < 60 * 20) { cooldown = 0; if (Pack.Hold(p, Pack.BestPick(p))) { io.Aim = new Vector2(x * 16 + 8, y * 16 + 8); io.Use = true; } return io; }
                    if (since > 60 * 3) End("done", p); break;
            }
            return io;
        }
    }
}
