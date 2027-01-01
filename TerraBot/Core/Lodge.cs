using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// A room for the Guide on the bridge, over lava. A Guide who dies in lava down there wakes the Wall of Flesh just like his doll does.
    /// He moves at night, once nobody is near him or the room. Then the floor is dug out from under him, from outside, on the side to run to.
    /// </summary>
    public class Lodge
    {
        public string Doing { get; private set; } = "";
        /// <summary>The wall on the side to run to, and which side that is.</summary>
        public int Edge { get; private set; }
        public int Way { get; private set; }
        public bool Stands { get; private set; }
        Point site; Village village; bool looked, asked, off; int ticks, leaving, wait, digging, askedAt, resting;
        const int Wide = Village.Step + 1;

        static NPC Guide() { foreach (NPC n in Main.ActiveNPCs) if (n.type == NPCID.Guide) return n; return null; }

        /// <summary>Level deck for the room, and nothing between the last columns of its floor and the lava.</summary>
        bool Find(Bosses.WallBridge b, bool all)
        {
            int dir = b.To > b.From ? 1 : -1; if (Find(b, b.From, dir)) return true;
            if (!all) return false;
            if (Find(b, b.To, -dir)) return true; if (Tune.Rooms <= 0f && Tune.Loose <= 0f && (Tune.Anew <= 0f || failed.Count == 0)) return false;
            // Nowhere perfect. A stick takes seven rows of rock along with the floor, and a step in the deck next to the room does no harm.
            level = roof = burns = 0; return Find(b, b.From, dir, true) || Find(b, b.To, -dir, true);
        }
        int level, roof, burns; readonly System.Collections.Generic.List<int> failed = new();
        bool Find(Bosses.WallBridge b, int bank, int way, bool loose = false)
        {
            Way = way; int mid = Main.maxTilesX / 2;
            for (int d = 4; d < Math.Min(130, b.Length - Wide - 14); d++)
            {
                int near = bank + d * Way, far = near + (Wide - 1) * Way, y = b.DeckAt(near); if ((mid - far) * Way < 20) return false;
                bool ok = true; foreach (int f in failed) ok &= Math.Abs(f - near) > 12; if (!ok) continue;
                for (int k = -2; k < Wide + 5 && ok; k++)
                {
                    int x = near + k * Way, deck = b.DeckAt(x); bool inside = k >= 0 && k < Wide;
                    ok = (deck == y || loose && !inside && Math.Abs(deck - y) <= 1) && Grid.Solid(x, deck) && !Grid.Hurts(x, deck); if (!ok) { level++; break; }
                    for (int h = 1; h <= Village.High + 2 && ok; h++) ok = !Grid.Blocks(x, deck - h); if (!ok) roof++;
                }
                if (!ok) continue;
                if (!loose) for (int k = 1; k <= 5 && ok; k++) ok = Bosses.WallFight.Shaft(far - k * Way, y);
                else { int open = 0; for (int k = 2; k <= 7; k++) if (Bosses.WallFight.Shaft(far - k * Way, y) || Bosses.WallFight.Shaft(far - k * Way, y + 6)) open++; ok = open >= 5; }
                if (!ok) burns++;
                if (!ok) continue;
                Edge = far; site = new Point(Math.Min(near, far), y); return true;
            }
            return false;
        }
        /// <summary>Not here, then. Three places before it gives up.</summary>
        void Elsewhere()
        {
            failed.Add(Way > 0 ? site.X : site.X + Wide - 1); village = null; Village1 = false; ticks = 0; looked = false;
            if (Tune.Rooms <= 0f && Tune.Anew <= 0f || failed.Count >= 3) off = true;
        }
        /// <summary>Shut in there itself: then it has to get out, room or no room.</summary>
        public bool Around(Player p) => Stands && p.Center.X > site.X * 16 && p.Center.X < (site.X + Wide) * 16 && p.Center.Y > (site.Y - Village.High - 1) * 16 && p.Center.Y < site.Y * 16;
        /// <summary>Part of the room. The route planner may not dig through it.</summary>
        public bool Part(int x, int y) => Stands && x >= site.X && x < site.X + Wide && y >= site.Y - Village.High - 1 && y <= site.Y;
        /// <summary>For the practice starts only: the room stands already, over lava, and is the Guide's. He moves in at night, as always.</summary>
        internal static Lodge Gift(Bosses.WallBridge b)
        {
            var l = new Lodge(); int dir = b.To > b.From ? 1 : -1;
            if (!l.Find(b, true)) { for (int k = 20; k < 36; k++) { int x = b.From + k * dir, y = b.DeckAt(x); for (int j = 1; j <= 30 && y + j < Main.maxTilesY - 12; j++) { var t = Main.tile[x, y + j]; t.ClearTile(); t.LiquidAmount = 0; if (j > 20) { t.LiquidType = LiquidID.Lava; t.LiquidAmount = 255; } } } l = new Lodge(); if (!l.Find(b, true)) { BotLog.Write("practice: no place for the Guide's room here", true); return null; } }
            Village.Gift(l.site, l.Way < 0); l.Stands = true; l.looked = true; l.from = b.From; if (Guide() == null) NPC.NewNPC(Terraria.Entity.GetSource_NaturalSpawn(), Main.spawnTileX * 16, Main.spawnTileY * 16, NPCID.Guide); l.Ask(); return l;
        }
        public bool On(Bosses.WallBridge b) => from == 0 || b.From == from;
        int from, repairs, trek;
        /// <summary>Holes that are meant to be there.</summary>
        public bool Dug(int x) => digging > 0 && x >= site.X - (sticks > 0 ? 8 : 0) && x < site.X + Wide + (sticks > 0 ? 8 : 0);
        int sticks, fuse, before;
        /// <summary>One to spare: a stick through a window in the wall takes the whole floor, wherever he stands.</summary>
        bool Stick(Player p) => Tune.Blast > 0f && sticks < 2 && Pack.Count(p, i => i.type == ItemID.Dynamite) > HellRun.Sticks;

        /// <summary>While the bridge is being built, as soon as there is a stretch of it to put the room on.</summary>
        static int Planks(Player p) => Tune.Stony > 0f && Pack.Count(p, i => i.type == ItemID.StoneBlock) >= 30 ? Pack.Slot(p, i => i.createTile == TileID.WorkBenches) >= 0 ? 6 : 16 : Tune.Rooms > 0f ? 24 : 34;
        /// <summary>No room yet, and it isn't to be had without more wood.</summary>
        public bool Short(Player p) => !off && !Stands && village == null && Gear.Wood(p) < Planks(p) + 10;
        public bool Build(Player p, Spot here, Bosses.WallBridge b, in MoveStats stats, bool sync, Runner legs, bool on, bool all, out Inputs io)
        {
            io = default; if (Tune.Lodge <= 0f || off || p.dead) return false;
            if (Stands) { Look(p); if (leaving <= 0) return false; return Leave(p, here, b, legs, out io); }
            if (village == null)
            {
                if (!on || b.Length < 40 || !all && b.Length % 10 != 0 || p.velocity.Y != 0f || Guide() == null) return false;
                if (Gear.Wood(p) < Planks(p) || Pack.FillerCount(p) < 40) { if (!looked) { looked = true; BotLog.Write($"no room for the Guide, {Gear.Wood(p)} wood"); } return false; }
                if (!Find(b, all)) { if (all) { off = true; BotLog.Write($"no place for a room for the Guide on this bridge: not level {level}, covered {roof}, no lava under it {burns}"); } return false; }
                from = b.From;
                village = new Village { Here = site, Flip = Way < 0 }; BotLog.Write($"a room for the Guide at {site}, over the lava", true);
            }
            if ((Tune.Rooms > 0f || Tune.Anew > 0f) && (Math.Abs(here.X - site.X) > 45 || Math.Abs(here.Y - site.Y) > 40))
                return Tune.Anew > 0f && on && Trek(p, b, legs, out io);   // died, or fell: the way back is the bridge's business. On the bridge: back to work, not on patrol
            if (++ticks > 60 * (Tune.Rooms > 0f ? 75 : 150)) { BotLog.Write("that room is taking too long, back to the bridge", true); Elsewhere(); b.Resume(); legs.Forget(); return false; }
            // The village at home keeps its own place.
            var (s, r, st) = (Village.Site, Village.Rooms, Village.Standing);
            bool livable;
            try { if (Village1) (Village.Site, Village.Rooms, Village.Standing) = (site, 1, false); io = village.Tick(p, stats, sync); Village1 = true; livable = village.Finished && Village.Count() == 1; }
            finally { (Village.Site, Village.Rooms, Village.Standing) = (s, r, st); }
            Doing = "building a room for the Guide"; trek = 0;
            if (ticks % 600 == 0) BotLog.Write($"room for the Guide, {ticks / 60}s: {village.Doing}, {village.Now}, me at {here.X - site.X},{site.Y - here.Y}, holding {p.HeldItem.Name}, aim {(io.Use && io.Aim is Vector2 to ? $"{(int)(to.X / 16) - site.X},{site.Y - (int)(to.Y / 16)}" : "none")}, dir {io.Dir}");
            if (!village.Finished) return true;
            if (!livable) { BotLog.Write("nobody could live in that room", true); Elsewhere(); b.Resume(); legs.Forget(); return false; }
            Stands = true; leaving = 60 * 25; Ask(); BotLog.Write($"the Guide's room is done in {ticks / 60}s", true);
            return true;
        }
        public bool Trekking => trek > 0 && (int)Main.GameUpdateCount - trekAt < 120; int trekAt;
        bool Trek(Player p, Bosses.WallBridge b, Runner legs, out Inputs io)
        {
            io = default; trekAt = (int)Main.GameUpdateCount; if (++trek > 60 * 60) { if (trek > 60 * 180) trek = 0; return false; }
            int to = Edge + 25 * Way; Doing = "going to see about the Guide's room";
            if (legs.Want is not SpotGoal tg || tg.Target.X != to || legs.Finished) legs.Begin(new SpotGoal(to, b.DeckAt(to) - 1, 3));
            io = legs.Tick(p); return true;
        }
        bool Village1; int whole = -1;
        /// <summary>Somebody took a piece out of it.</summary>
        void Look(Player p)
        {
            if (digging > 0 || Main.GameUpdateCount % 10 != 0) return; int n = 0;
            for (int x = site.X; x < site.X + Wide; x++) for (int y = site.Y - Village.High - 1; y <= site.Y; y++) if ((x == site.X || x == site.X + Wide - 1 || y == site.Y || y == site.Y - Village.High - 1) && Main.tile[x, y].HasTile) n++;
            if (whole >= 0 && n < whole) BotLog.Write($"a piece of the Guide's room is gone, {n} of {whole} left, me at {Runner.Where(p)} {p.GetModPlayer<BotPlayer>().Doing}, holding {p.HeldItem.Name}");
            whole = n;
        }

        /// <summary>What a player does in the housing menu: pick the Guide, click the room.</summary>
        void Ask()
        {
            NPC g = Guide(); if (g == null) return; askedAt = (int)Main.GameUpdateCount;
            if (Mine(g)) { asked = true; return; }
            int x = site.X + 4, y = site.Y - 2;
            if (WorldGen.MoveTownNPC(x, y, g.whoAmI)) WorldGen.moveRoom(x, y, g.whoAmI);
            asked = Mine(g); if (!asked) BotLog.Map($"room {WorldGen.roomCheckFailureReason} {WorldGen.canSpawn} {WorldGen.hiScore}, he is at {g.Center / 16f} homeless {g.homeless} home {g.homeTileX},{g.homeTileY}", site.X + 5, site.Y - 2, 10, 6); BotLog.Write(asked ? "the Guide will move in, at night" : "the Guide can't have that room", true);
        }
        bool Mine(NPC g) => !g.homeless && g.homeTileX > site.X && g.homeTileX < site.X + Wide && Math.Abs(g.homeTileY - site.Y) <= 1;
        bool In(NPC g) => g.Center.X > site.X * 16 + 16 && g.Center.X < (site.X + Wide - 1) * 16 && Math.Abs(g.Bottom.Y - site.Y * 16) < 24f;

        /// <summary>He is due to move in tonight, and he only does while nobody is within a screen of the room. So the hunt keeps away from it.</summary>
        public bool Shy { get { if (!Stands || off || Main.dayTime || digging > 0) return false; NPC g = Guide(); return g != null && Mine(g) && !In(g); } }
        /// <summary>He lives here and is at home.</summary>
        public bool Lives { get { if (!Stands || off) return false; NPC g = Guide(); return g != null && Mine(g) && In(g); } }
        public string State(Player p) { NPC g = Guide(); return !Stands ? "no room" : g == null ? "no Guide" : $"room {site.X}, his {Mine(g)}, in {In(g)}, he is at {(int)(g.Center.X / 16)},{(int)(g.Center.Y / 16)} home {g.homeTileX},{g.homeTileY}, me {(int)(p.Center.X / 16)}, {(Main.dayTime ? "day" : "night")}, off {off}"; }

        bool Leave(Player p, Spot here, Bosses.WallBridge b, Runner legs, out Inputs io)
        {
            io = default; leaving--; int x = Edge + 5 * Way; Doing = "leaving the Guide's room";
            if (leaving == 0 || (here.X - Edge) * Way >= 3 && p.velocity.Y == 0f && Math.Abs(here.Y + 1 - b.DeckAt(here.X)) <= 1) { leaving = 0; b.Resume(); legs.Forget(); return false; }
            // Out through the hatch in the roof. The planner would go through the wall.
            if (here.X >= site.X - 1 && here.X <= site.X + Wide && leaving > 60 * 5)
            {
                float hatch = Steer.ColumnX(site.X + 4); bool above = here.Y < site.Y - Village.High - 1;
                if (above) io.Dir = Way;
                else { io.Dir = Steer.To(p.position.X, p.velocity.X, hatch, 0.2f); io.Jump = p.velocity.Y == 0f ? Math.Abs(p.position.X - hatch) < 5f && p.releaseJump : p.jump > 0; }
                return true;
            }
            if (legs.Want is not SpotGoal g || g.Target.X != x || legs.Finished) legs.Begin(new SpotGoal(x, b.DeckAt(x) - 1, 1));
            io = legs.Tick(p); return true;
        }

        /// <summary>Would build, but there is no wood.</summary>
        public bool Bare => looked && village == null && !Stands && !off;
        public bool Evicting => fuse > 0 || digging > 0;
        /// <summary>He is in, and everything else is ready: out goes the floor.</summary>
        public bool Evict(Player p, Spot here, Bosses.WallBridge b, in MoveStats stats, Runner legs, out Inputs io)
        {
            io = default; if (!Stands || off) return false;
            NPC g = Guide(); if (g == null) { digging = 0; return false; }
            if (!Mine(g))
            {
                digging = 0; if ((int)Main.GameUpdateCount - askedAt < 60 * 30) return false;
                if (Math.Abs(here.X - Edge) > 60)
                {
                    // He has no room any more: there and see to it, instead of waiting until the patrol happens to come by.
                    return Tune.Anew > 0f && Trek(p, b, legs, out io);
                }
                trek = 0;
                Ask(); if (asked) return false;
                // Damaged, by whatever: put it right and ask again.
                if (++repairs > (Tune.Anew > 0f ? 9 : 3) || Gear.Wood(p) < (Tune.Stony > 0f ? 5 : 12)) { off = true; return false; }
                BotLog.Write("putting the Guide's room right", true); Stands = false; village = new Village { Here = site, Flip = Way < 0 }; Village1 = false; ticks = 0; whole = -1; return false;
            }
            if (fuse > 0)
            {
                // Lit. Down the runway, and wait for it.
                fuse--; Doing = "a stick for the Guide's floor"; legs.Forget(); int away = (here.X - Edge) * Way;
                if (away < 14) io.Dir = Way; else if (away > 20) io.Dir = -Way;
                // It can bounce back out of the window and roll along the deck after it. What counts is how far away the stick is, not the room.
                foreach (Projectile q in Main.ActiveProjectiles)
                    if (q.owner == p.whoAmI && q.type == ProjectileID.Dynamite && Vector2.Distance(q.Center, p.Center) < 16f * 13f) { int off = Math.Sign(p.Center.X - q.Center.X); io.Dir = off == 0 ? Way : off; if (io.Dir == -Way && away < 5) io.Dir = Way; if (Math.Abs(p.velocity.X) < 0.2f) io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0; }
                if (fuse == 0) BotLog.Write($"the stick went off, the Guide is {(In(g) ? "still in" : "falling")}", true);
                return true;
            }
            // By night he stands still, at the spot that is his. By day he walks about, and never over an edge.
            if (!In(g) && (digging = 0) == 0 || Main.dayTime && digging == 0 && !Stick(p) && Math.Abs(g.Center.X / 16f - Edge) > 5) return false;
            if (digging > 60 * 60) { off = true; BotLog.Map($"the Guide won't fall, he is at {g.Center / 16f}, home {g.homeTileX},{g.homeTileY}, me {here}", site.X + 5, site.Y - 2, 10, 6); return false; }
            int post = Way > 0 ? Edge + 1 : Edge - 2; Doing = "calling on the Guide";
            if (Math.Abs(here.X - post) > 12)
            {
                if (legs.Want is not SpotGoal sg || Math.Abs(sg.Target.X - post) > 8 || legs.Finished) legs.Begin(new SpotGoal(post + 4 * Way, b.DeckAt(post) - 1, 3));
                io = legs.Tick(p); return true;
            }
            legs.Forget();
            if ((p.statLife < p.statLifeMax2 * (Tune.Eager > 0f ? 0.9f : 0.97f) || p.potionDelay > (Tune.Eager > 0f ? 600 : 0)) && digging == 0 && ++resting < 60 * (p.statLife < p.statLifeMax2 * 0.9f ? 210 : 75)) return true;
            // Right up against the wall: the last bit of floor is only just in reach.
            bool open = !Grid.Blocks(Edge, site.Y - 1) && !Grid.Blocks(Edge, site.Y - 2) && !Grid.Blocks(Edge, site.Y - 3) && Grid.Solid(Edge, site.Y);
            float flush = open ? Way > 0 ? Edge * 16 : (Edge + 1) * 16 - p.width : Way > 0 ? (Edge + 1) * 16 : Edge * 16 - p.width;
            if (Math.Abs(p.position.X - flush) > 1.5f || p.velocity.Y != 0f)
            { io.Dir = Math.Sign(flush - p.position.X); if (Math.Abs(p.position.X - flush) < 14f && Math.Abs(p.velocity.X) > 1f) io.Dir = 0; io.Jump = p.velocity.Y != 0f && p.jump > 0; if (++wait < 60 * 6) return true; }
            wait = 0; if (digging++ == 0) BotLog.Write($"the Guide is in, at {(int)(g.Center.X / 16)}: digging out the floor from {here.X}", true);
            if (Stick(p))
            {
                Doing = "a window for a stick";
                for (int h = 3; h >= 2; h--) if (Grid.Blocks(Edge, site.Y - h)) { io.Aim = new Vector2(Edge * 16 + 8, (site.Y - h) * 16 + 8); io.Use = Pack.Hold(p, Pack.BestPick(p)); return true; }
                int slot = Pack.Slot(p, i => i.type == ItemID.Dynamite), had = Pack.Count(p, i => i.type == ItemID.Dynamite);
                if (before > 0 && had < before) { before = 0; sticks++; fuse = 60 * 6; BotLog.Write($"a stick for the Guide's floor, he is at {(int)(g.Center.X / 16)}, thrown from {here.X}", true); return true; }
                before = had; io.Aim = p.Center + new Vector2(-Way * 200f, -50f); io.Use = Pack.Hold(p, slot) && p.itemAnimation == 0; return true;
            }
            Doing = "digging out the Guide's floor";
            // Under his feet first, then whatever else can be reached.
            int under = (int)(g.Center.X / 16f), best = 0; float score = 99f;
            for (int k = 1; k <= 8; k++) { int x = Edge - k * Way; if (!Grid.Blocks(x, site.Y) || !p.IsInTileInteractionRange(x, site.Y, Terraria.DataStructures.TileReachCheckSettings.Simple)) continue; float c = Math.Abs(x - under); if (c < score) { score = c; best = x; } }
            // Just out of reach: out goes the wall as well, for one step closer.
            if (best == 0 && !open) for (int h = 3; h >= 1; h--) if (Grid.Blocks(Edge, site.Y - h)) { io.Aim = new Vector2(Edge * 16 + 8, (site.Y - h) * 16 + 8); io.Use = Pack.Hold(p, Pack.BestPick(p)); return true; }
            if (best != 0) { io.Aim = new Vector2(best * 16 + 8, site.Y * 16 + 8); io.Use = Pack.Hold(p, Pack.BestPick(p)); }
            return true;
        }
    }
}
