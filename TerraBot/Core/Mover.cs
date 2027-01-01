using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// The network that learned to get from A to B with whatever it carries (brain/move.c, brain/movelearn.py). Here it holds the keys of the real body, fifteen times a second.
    /// Look() must say the same as look() in move.c, number for number. With a pickaxe in the bag it digs, with blocks it builds under its feet. It shoots by itself at whoever is nearest when its hands are free, and knows monsters by the way they move.
    /// </summary>
    public sealed class Mover : IRaw
    {
        const int W = 220, H = 150, PX = 27, PY = 23, Old = 46 + PX * PY, Foes = 5, Darts = 4, Mid = Old + 5 + Foes * 15 + Darts * 4, Seen = Mid + 32 + 14 + 25 + Foes * 3 + 7 + 11, Out = 24, Far = 65535;
        /// <summary>The two sizes there are: cells in the first and in the second layer.</summary>
        static readonly int[] Sizes = { 320, 512, 640 }; static int Total(int see, int h) => see * h + h + h * (h / 2) + h / 2 + h / 2 * Out + Out;
        /// <summary>A net as it comes from practice; one from before it saw all of this gets eyes that see nothing in the new places. Null if it is none of ours.</summary>
        public static float[] Wider(float[] o)
        {
            foreach (int h in Sizes) if (o.Length == Total(Seen, h)) return o; const int H = 320; int rest = Total(Seen, H) - Seen * H, n = (o.Length - rest) / H; if (n < Old || n > Seen || n * H + rest != o.Length) return null; var w = new float[Total(Seen, H)]; for (int j = 0; j < H; j++) Array.Copy(o, j * n, w, j * Seen, n); Array.Copy(o, H * n, w, H * Seen, o.Length - H * n); return w;
        }
        internal static int Cells(float[] o) { foreach (int h in Sizes) if (o.Length == Total(Seen, h)) return h; return 320; }
        readonly float[] Net = Moves.Pick; readonly int H1, H2;
        public Runner Legs { get; } = new(); public bool Finished { get; private set; } public bool There { get; private set; } public string Doing => "the movement network"; public bool AllowShelter => false;
        int gx, gy; readonly Queue<Point> next = new(); int x0, y0; readonly ushort[] d = new ushort[W * H]; readonly byte[] ground = new byte[W * H];
        readonly float[] see = new float[Seen], a, b, o = new float[Out]; readonly Random dice; int tick, way, up, hook, dash = 0, hand, pick, swing; bool was, climbs; int face = 1; float top; int dashing; uint mapped;
        public float[] LastLook => see; public Point Corner => new(x0, y0);

        /// <summary>x, y: the upper left tile of the place where the body (two wide, three high) shall stand.</summary>
        public Mover(int x, int y, int seed = 1) { gx = x; gy = y; dice = new Random(seed); every = 160 + Math.Abs(seed % 50); H1 = Cells(Net); H2 = H1 / 2; a = new float[H1]; b = new float[H2]; }
        /// <summary>And from there on to the next place.</summary>
        public void Then(int x, int y) => next.Enqueue(new Point(x, y));

        /// <summary>One number a tile: 0 air, 1 solid, 2 platform, 3 half block or floor slope, 4 lava, 5 water, 6 ceiling slope, 7 web, 8 soft ground, 9 can't or mustn't be dug, 10 hurts and is solid (spikes, rolling cactus), 11 hurts (thorns), 12 sand and whatever else falls, 13 rolling cactus.</summary>
        public static byte Kind(int x, int y, int pick = 40)
        {
            Tile q = Main.tile[x, y]; if (q.HasTile && !q.IsActuated && (TileID.Sets.TouchDamageImmediate[q.TileType] > 0 || q.TileType == TileID.RollingCactus)) return (byte)(q.TileType == TileID.RollingCactus ? 13 : Main.tileSolid[q.TileType] ? 10 : 11);
            if (q.HasTile && !q.IsActuated && Main.tileSolid[q.TileType]) { if (TileID.Sets.Platforms[q.TileType]) return 2; if (!Main.tileSolidTop[q.TileType]) return (byte)(q.IsHalfBlock || q.Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeDownRight ? 3 : q.Slope != SlopeType.Solid ? 6 : Grid.DigTicks(x, y, pick, 10) < 0 ? 9 : TileID.Sets.Falling[q.TileType] ? 12 : Grid.PickDamage(q.TileType, x, y, pick) > pick ? 8 : 1); }
            if (q.HasTile && q.TileType == TileID.Cobweb) return 7; return (byte)(q.LiquidAmount > 0 && q.LiquidType == LiquidID.Lava ? 4 : q.LiquidAmount > 64 ? 5 : 0);
        }
        /// <summary>Drawn once, for a short stretch: only what is round it is looked at again.</summary>
        public bool Once; bool ready;
        /// <summary>What has to be read from the player, on the game's own thread. Draw may then run on another.</summary>
        public void Ready(Player p) { Tools(p); top = p.position.Y; ready = true; }
        public Mover Draw(Player p) { Map(p); return this; }
        void Tools(Player p) { int b = Pack.BestPick(p); pick = b < 0 ? 0 : p.inventory[b].pick; swing = b < 0 ? 0 : Math.Max(4, (int)(p.inventory[b].useTime * p.pickSpeed)); climbs = Zip.Reach(p.miscEquips[4]) > 0f || p.wingsLogic > 0; }
        int At(int x, int y) => x < 1 || y < 1 || x >= W - 1 || y >= H - 1 ? 1 : ground[y * W + x];
        bool Room(int x, int y) { for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { int t = At(x + i, y + j); if (t is 1 or 6 or 4 or 8 or 9 or 10 or 12 or 13 || t == 3 && j < 2) return false; } return true; }

        /// <summary>The ground round the trip, and how far every place in it is from the goal through the air.</summary>
        public void Map(Player p)
        {
            int px = (int)(p.position.X / 16f), py = (int)(p.position.Y / 16f); x0 = Math.Clamp((px + gx) / 2 - W / 2, 42, Main.maxTilesX - W - 42); y0 = Math.Clamp((py + gy) / 2 - H / 2, 42, Main.maxTilesY - H - 42); Fill(p);
        }
        /// <summary>What digging a tile takes in steps of a walk, five ticks each; -1 never.</summary>
        int Work(int x, int y, int t)
        {
            if (t is not (1 or 3 or 6 or 8 or 9 or 12)) return t is 4 or 10 or 13 ? -1 : 0; if (pick <= 0 || t == 9 || At(x, y - 1) == 4 || At(x - 1, y) == 4 || At(x + 1, y) == 4) return -1; return ((99 / (t is 8 or 12 ? pick * 2 : pick) + 1) * swing + (t == 12 ? 15 : 0) + 4) / 5;
        }
        const int Ring = 512; static readonly int[] head = new int[Ring], after = new int[4 * W * H + 1], who = new int[4 * W * H + 1]; static readonly bool[] done = new bool[W * H], hot = new bool[W * H];
        void Fill(Player p)
        {
            if (!ready) Tools(p); ready = false; lock (head) Spread();
        }
        void Spread()
        {
            mapped = Main.GameUpdateCount; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) ground[y * W + x] = Kind(x + x0, y + y0, pick > 0 ? pick : 40);
            Array.Fill(d, (ushort)Far); int g = (gy - y0) * W + gx - x0; if (gx - x0 < 1 || gy - y0 < 1 || gx - x0 >= W - 2 || gy - y0 >= H - 3) return; Array.Fill(head, -1); Array.Clear(done); Array.Clear(hot);
            for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++) if (ground[y * W + x] == 4 && !(ground[(y - 1) * W + x] == 4 && ground[y * W + x - 1] == 4 && ground[y * W + x + 1] == 4)) for (int j = Math.Max(0, y - 6); j <= y + 1; j++) for (int i = Math.Max(0, x - 3); i <= x + 2 && i < W; i++) hot[j * W + i] = true;
            for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++) if (Hurts(ground[y * W + x])) for (int j = Math.Max(0, y - 3); j <= y + 1; j++) for (int i = Math.Max(0, x - 2); i <= x + 1 && i < W; i++) hot[j * W + i] = true;
            int e = 0, left = 1, high = climbs ? 0 : 3; d[g] = 0; who[0] = g; after[0] = -1; head[0] = e++;
            for (int now = 0; left > 0; now++) for (int c; (c = head[now % Ring]) >= 0;)
            {
                int n0 = who[c]; head[now % Ring] = after[c]; left--; if (done[n0] || d[n0] != now) continue; done[n0] = true; int x = n0 % W, y = n0 / W;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + DX[k], ny = y + DY[k], n = ny * W + nx; if (nx < 1 || ny < 1 || nx >= W - 2 || ny >= H - 3 || done[n]) continue; int cost = (hot[n] ? 9 : 1) + (k == 2 ? high : 0); bool no = false;
                    if (k < 2) { int u = k == 0 ? x : x + 1; for (int j = 0; j < 3; j++) { int t = At(u, y + j), w = t == 3 && j == 2 ? 0 : Work(u, y + j, t); if (w < 0) { no = true; break; } cost += w; } }
                    else { int v = k == 2 ? y : y + 2; for (int i = 0; i < 2; i++) { int t = At(x + i, v), w = t == 3 && k == 3 ? 0 : Work(x + i, v, t); if (w < 0) { no = true; break; } cost += w; } }
                    if (no || now + cost >= Far) continue; if (cost >= Ring) cost = Ring - 1; if (pick <= 0 && !Room(nx, ny)) continue; if (now + cost < d[n]) { d[n] = (ushort)(now + cost); int h = (now + cost) % Ring; who[e] = n; after[e] = head[h]; head[h] = e++; left++; }
                }
            }
        }
        static readonly int[] DX = { 1, -1, 0, 0 }, DY = { 0, 0, 1, -1 };
        public int Way(int x, int y) { x -= x0; y -= y0; return x < 1 || y < 1 || x >= W - 2 || y >= H - 3 ? Far : d[y * W + x]; }
        static readonly float[] Worth = { 0f, 1f, .4f, .8f, -1f, -.2f, 1f, -.4f, .9f, 1.3f, -.7f, -.6f, 1.15f, -.85f };
        int harm; /// <summary>Not all of several at the same moment.</summary>
        readonly int every;
        static bool Single(int t) => t >= 0 && ProjectileID.Sets.SingleGrappleHook[t];

        public void Look(Player p)
        {
            Array.Clear(see); int n = 0; float x = p.position.X - x0 * 16f, y = p.position.Y - y0 * 16f, X = x + 10f, Y = y + 21f; Item h = p.miscEquips[4]; bool has = Zip.Reach(h) > 0f; int cloud = 0, clouds = 0; foreach (ExtraJump j in ExtraJumpLoader.OrderedJumps) if (p.GetJumpState(j).Enabled) { cloud++; if (p.GetJumpState(j).Available) clouds++; }
            bool wet = p.wet, wings = p.wingsLogic > 0; float js = wet ? 5.01f : Player.jumpSpeed; int jh = wet ? 15 : Player.jumpHeight;
            see[n++] = Math.Max(3f, p.accRunSpeed) / 6f; see[n++] = js / 6f; see[n++] = jh / 20f; see[n++] = has ? Zip.Reach(h) / 400f : 0f; see[n++] = has ? h.shootSpeed / 15f : 0f; see[n++] = has ? Single(h.shoot) ? 1 / 3f : 1f : 0f; see[n++] = wings ? p.wingTimeMax / 100f : 0f; see[n++] = cloud / 2f; see[n++] = p.dashType == 1 ? 16.9f / 15f : p.dashType == 2 ? 14.5f / 15f : 0f; see[n++] = p.dashType == 1 ? 20 / 30f : p.dashType == 2 ? 1f : 0f; see[n++] = p.noFallDmg ? 1f : 0f;
            int k = 0; float hx = 0f, hy = 0f; Projectile shot = null; foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.aiStyle == 7) { if (q.ai[0] == 2f) { hx += q.Center.X; hy += q.Center.Y; k++; } else shot = q; }
            bool ground = p.velocity.Y == 0f && k == 0; if (p.position.Y < top || ground || k > 0 || wet) top = p.position.Y;
            see[n++] = p.velocity.X / 6f; see[n++] = p.velocity.Y / 8f; see[n++] = ground ? 1f : 0f; see[n++] = p.jump / 15f; see[n++] = wings ? p.wingTime / Math.Max(1f, p.wingTimeMax) : 0f; see[n++] = clouds; see[n++] = was ? 1f : 0f; see[n++] = Math.Max(0, p.dashDelay) / 30f; see[n++] = p.dashDelay < 0 ? 1f : 0f; see[n++] = (float)p.statLife / p.statLifeMax2; see[n++] = (p.position.Y - top) / 400f; see[n++] = face; see[n++] = wet ? 1f : 0f;
            see[n++] = shot != null && shot.ai[0] == 0f ? 1f : 0f; see[n++] = shot != null && shot.ai[0] == 1f ? 1f : 0f; if (shot != null) { see[n] = (shot.Center.X - p.Center.X) / 300f; see[n + 1] = (shot.Center.Y - p.Center.Y) / 300f; } n += 2; see[n++] = k; if (k > 0) { see[n] = (hx / k - p.Center.X) / 300f; see[n + 1] = (hy / k - p.Center.Y) / 300f; } n += 2;
            see[n++] = ((gx - x0) * 16 + 16 - X) / 1000f; see[n++] = ((gy - y0) * 16 + 27 - Y) / 1000f; see[n++] = X % 16f / 16f; see[n++] = (y + 42f) % 16f / 16f;
            int bd = Near(x, y, out int bx, out int by); see[n++] = bd == Far ? 2f : bd / 100f;
            for (int s = 1, w = 0; s <= 25 && bd != Far; s++) { for (int z = 0; z < 4; z++) { int q = z + s & 3, i = (by + DY[q]) * W + bx + DX[q]; if (d[i] < bd) { bd = d[i]; bx += DX[q]; by += DY[q]; break; } } if (s is 5 or 12 or 25) { see[n + w] = (bx * 16 + 16 - X) / 200f; see[n + w + 1] = (by * 16 + 27 - Y) / 200f; w += 2; } }
            if (pick > 0) { see[42] = (99 / pick + 1) * swing / 60f; see[43] = (99 / (pick * 2) + 1) * swing / 60f; } int fill = Math.Max(0, Pack.FillerCount(p)); see[44] = fill > 100 ? 2f : fill / 50f; see[45] = harm / 100f;
            n = 46; int px = (int)MathF.Floor(X / 16f) - PX / 2, py = (int)MathF.Floor(Y / 16f) - PY / 2 - 1; for (int j = 0; j < PY; j++) for (int i = 0; i < PX; i++) see[n++] = Worth[At(px + i, py + j)]; Look2(p); Plain(p, X, Y);
        }
        /// <summary>How it moves, as in brain/foes.h: 0 walks, 1 hops, 2 bat, 3 ghost through walls, 4 worm, 5 archer, 6 stands and throws.</summary>
        static int Way(NPC n) => n.aiStyle switch { 1 or 41 or 25 or 26 => 1, 14 or 2 or 5 or 17 => 2, 22 or 10 or 49 => 3, 6 => 4, 8 => 6, 3 => NPCID.Sets.ProjectileNPC[n.type] || n.type is NPCID.SkeletonArcher or NPCID.GoblinArcher or NPCID.Salamander ? 5 : 0, _ => n.noTileCollide ? 3 : n.noGravity ? 2 : 0 };
        static bool Hostile(NPC n) => n.active && !n.friendly && !n.CountsAsACritter && n.damage > 0 && n.type is not (NPCID.BurningSphere or NPCID.ChaosBall or NPCID.WaterSphere);
        readonly List<(float D, NPC N)> near = new(); readonly List<(float D, Vector2 C, Vector2 V)> coming = new();
        void Look2(Player p)
        {
            int n = Old; see[n++] = p.statLifeMax2 / 400f; see[n++] = p.statDefense / 50f; int bow = Pack.BowSlot(p); float gross = 0f; if (bow >= 0) { Item b = p.inventory[bow]; int arrow = 0; for (int i = 57; i >= 0 && arrow == 0; i--) if (p.inventory[i].ammo == b.useAmmo && b.useAmmo > 0) arrow = p.inventory[i].damage; gross = (p.GetWeaponDamage(b) + arrow) * 60f / Math.Max(4, b.useTime); } see[n++] = gross / 100f; see[n++] = Math.Min(1f, p.immuneTime / 40f); see[n++] = p.potionDelay > 0 ? 1f : 0f;
            near.Clear(); foreach (NPC q in Main.ActiveNPCs) if (Hostile(q) && Math.Abs(q.Center.X - p.Center.X) < 960f && Math.Abs(q.Center.Y - p.Center.Y) < 540f && (q.aiStyle != 6 || q.realLife < 0 || q.realLife == q.whoAmI)) near.Add((Vector2.Distance(q.Center, p.Center), q)); near.Sort((u, v) => u.D.CompareTo(v.D));
            for (int k = 0; k < Foes && k < near.Count; k++)
            {
                NPC f = near[k].N; int o1 = n + k * 15; float hit = Math.Max(1f, f.damage - p.statDefense * .5f) / (p.statLife + 1f); see[o1] = 1f; see[o1 + 1] = (f.Center.X - p.Center.X) / 300f; see[o1 + 2] = (f.Center.Y - p.Center.Y) / 300f; see[o1 + 3] = f.velocity.X / 6f; see[o1 + 4] = f.velocity.Y / 6f; see[o1 + 5 + Way(f)] = 1f; see[o1 + 12] = Math.Min(2f, hit); see[o1 + 13] = Math.Min(4f, f.life / 300f); see[o1 + 14] = f.width / 50f;
            }
            // What flies, rolls or falls towards it, the nearest four; of a column of falling sand the lowest grain.
            n += Foes * 15; coming.Clear(); void Dart(Vector2 c, Vector2 v) { if (Math.Abs(c.X - p.Center.X) < 900f) coming.Add((Vector2.DistanceSquared(c, p.Center), c, v)); }
            foreach (Projectile q in Main.ActiveProjectiles) if (q.hostile && q.damage > 0) { if (q.aiStyle == 10) { bool under = false; foreach (Projectile w in Main.ActiveProjectiles) if (w.aiStyle == 10 && Math.Abs(w.Center.X - q.Center.X) < 4f && w.Center.Y > q.Center.Y && w.Center.Y < q.Center.Y + 40f) { under = true; break; } if (under) continue; } Dart(q.Center, q.velocity); } foreach (NPC q in Main.ActiveNPCs) if (q.type is NPCID.BurningSphere or NPCID.ChaosBall or NPCID.WaterSphere) Dart(q.Center, q.velocity);
            coming.Sort((u, v) => u.D.CompareTo(v.D)); for (int k = 0; k < Darts && k < coming.Count; k++) { var (_, c, v) = coming[k]; see[n++] = (c.X - p.Center.X) / 300f; see[n++] = (c.Y - p.Center.Y) / 300f; see[n++] = v.X / 10f; see[n++] = v.Y / 10f; }
        }
        bool fresh = true; float ax, ay, bx, by; int best, idle; static float Off(float v) => Math.Clamp(v / 200f, -2f, 2f);
        static bool Hurts(int t) => t is 10 or 11 or 13; static bool Hard(int t) => t is 1 or 3 or 6 or 8 or 9 or 10 or 12 or 13;
        /// <summary>The same once more as plain numbers: how far to ground and to lava sixteen ways, how deep it goes, where the goal is nearer, when each monster will be here. As in move.c.</summary>
        void Plain(Player p, float X, float Y)
        {
            int n = Mid; for (int k = 0; k < 16; k++) { float ca = MathF.Cos(k * .3926991f), sa = MathF.Sin(k * .3926991f), g = 1f, h = 1f; for (int q = 1; q <= 30; q++) { int t = At((int)MathF.Floor(X / 16f + ca * q), (int)MathF.Floor(Y / 16f + sa * q)); if (t == 4 || Hurts(t)) { h = q / 30f; break; } if (Hard(t)) { g = q / 30f; break; } } see[n + k] = g; see[n + 16 + k] = h; } n += 32;
            float x0p = X - 10f, y0p = Y - 21f; int fy = (int)MathF.Floor((y0p + 41f) / 16f); for (int k = 0; k < 7; k++) { int x = (int)MathF.Floor(X / 16f) + (k - 3) * 2, q = 1; bool bad = false; for (; q < 40; q++) { int t = At(x, fy + q); if (t == 4 || Hurts(t)) { bad = true; break; } if (Hard(t) || t == 2) break; } see[n + k] = q / 40f; see[n + 7 + k] = bad ? 1f : 0f; } n += 14;
            int cx = (int)MathF.Floor(x0p / 16f), cy = (int)MathF.Floor((y0p + 41f) / 16f) - 2, here = Near(x0p, y0p, out _, out _); for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) { int x = cx + a * 4, y = cy + b * 3; float v = -2f; if (x > 0 && y > 0 && x < W - 2 && y < H - 3 && d[y * W + x] != Far && here != Far) v = Math.Clamp((here - d[y * W + x]) / 12f, -2f, 2f); see[n++] = v; }
            for (int k = 0; k < Foes; k++, n += 3) { if (k >= near.Count) continue; NPC f = near[k].N; Vector2 r = f.Center - p.Center, w = f.velocity - p.velocity; float t = Math.Clamp(-Vector2.Dot(r, w) / (w.LengthSquared() + .01f), 0f, 90f); see[n] = t / 60f; see[n + 1] = Math.Min(4f, (r + w * t).Length() / 100f); see[n + 2] = Collision.CanHitLine(p.Center, 1, 1, f.Center, 1, 1) ? 1f : 0f; }
            if (fresh) { fresh = false; ax = bx = p.position.X; ay = by = p.position.Y; best = here; idle = 0; } else { if (here < best) { best = here; idle = 0; } else idle += 4; ax += (p.position.X - ax) * .033f; ay += (p.position.Y - ay) * .033f; bx += (p.position.X - bx) * .0067f; by += (p.position.Y - by) * .0067f; }
            {
                int u0 = (int)MathF.Floor(X / 16f), v0 = (int)MathF.Floor(Y / 16f); bool calm = near.Count == 0; float far = 30f, qx = 0f, qy = 0f; for (int j = -15; j <= 15; j++) for (int i = -24; i <= 24; i++) if (At(u0 + i, v0 + j) == 13) { float s = MathF.Sqrt(i * i + j * j); if (s < far) { far = s; qx = i; qy = j; } }
                foreach (Projectile q in Main.ActiveProjectiles) if (q.type == ProjectileID.RollingCactus) { Vector2 r = (q.Center - p.Center) / 16f; if (r.Length() < far) { far = r.Length(); qx = r.X; qy = r.Y; } } if (far < 30f) { calm = false; see[n] = 1f - far / 30f; see[n + 1] = qx / 20f; see[n + 2] = qy / 20f; }
                int l = (int)MathF.Floor(x0p / 16f), t = (int)MathF.Floor(y0p / 16f); for (int k = 0; k < 3; k++) { float v = 0f; for (int q = 1; q <= 12 && v == 0f; q++) for (int i = l + k * 2 - 2; i <= l + k * 2 - 1; i++) if (At(i, t - q) == 12) { v = (13 - q) / 12f; break; } see[n + 3 + k] = v; calm &= v == 0f; } for (int k = 0; k < 16; k++) calm &= see[Mid + 16 + k] >= 1f; see[n + 6] = calm ? 1f : 0f; n += 7;
            }
            for (int k = 1; k <= 5; k++) see[n++] = Target(p, k) != null ? 1f : 0f; see[n++] = Math.Max(0, p.itemAnimation) / 20f; see[n++] = Math.Min(1f, idle / 600f); see[n++] = Off(p.position.X - ax); see[n++] = Off(p.position.Y - ay); see[n++] = Off(p.position.X - bx); see[n++] = Off(p.position.Y - by);
        }
        /// <summary>With free hands it shoots at whoever is nearest in a clear line, as in practice.</summary>
        void Shoot(Player p, ref Inputs io)
        {
            int slot = Pack.BowSlot(p); if (slot < 0) return; foreach (var (d, f) in near) if (d < 640f && f.active && Fighter.Free(p, f, p.inventory[slot])) { if (Thorny(p.Center, f.Center)) return; if (Pack.Hold(p, slot)) { io.Use = true; io.Aim = Fighter.Lead(p, f, p.inventory[slot]); } return; }
        }
        /// <summary>Would an arrow on that line end in a rolling cactus? It would come loose, and nothing in the caves is worse.</summary>
        bool Thorny(Vector2 from, Vector2 to) { Vector2 w = Vector2.Normalize(to - from) * 8f; for (int q = 1; q < 100; q++) { Vector2 s = from + w * q; int t = At((int)MathF.Floor(s.X / 16f) - x0, (int)MathF.Floor(s.Y / 16f) - y0); if (t == 13) return true; if (Hard(t)) return false; } return false; }
        int Near(float x, float y, out int bx, out int by)
        {
            int cx = (int)MathF.Floor(x / 16f), cy = (int)MathF.Floor((y + 41f) / 16f) - 2, bd = Far; bx = cx; by = cy;
            for (int i = 0; i < 2; i++) for (int j = 0; j > -2; j--) { int u = cx + i, v = cy + j; if (u > 0 && v > 0 && u < W - 2 && v < H - 3 && d[v * W + u] < bd) { bd = d[v * W + u]; bx = u; by = v; } } return bd;
        }
        internal static int Layer(float[] w, int at, float[] x, int n, float[] y, int m, bool cut)
        {
            int bias = at + n * m, wide = System.Numerics.Vector<float>.Count; for (int j = 0; j < m; j++) { var s = System.Numerics.Vector<float>.Zero; int k = 0, r = at + j * n; for (; k + wide <= n; k += wide) s += new System.Numerics.Vector<float>(w, r + k) * new System.Numerics.Vector<float>(x, k); float q = System.Numerics.Vector.Dot(s, System.Numerics.Vector<float>.One); for (; k < n; k++) q += w[r + k] * x[k]; q += w[bias + j]; y[j] = cut && q < 0f ? 0f : q; } return bias + m;
        }
        int Draw(int from, int count) { float max = float.MinValue, sum = 0f; for (int i = 0; i < count; i++) max = Math.Max(max, o[from + i]); for (int i = 0; i < count; i++) sum += MathF.Exp(o[from + i] - max); float r = (float)dice.NextDouble() * sum; for (int i = 0; i < count; i++) { r -= MathF.Exp(o[from + i] - max); if (r <= 0f) return i; } return 0; }
        static bool Firm(int t) => Hard(t); static bool Digs(int t) => t is 1 or 3 or 6 or 8 or 12;
        int Real(int x, int y) => Kind(x, y, pick > 0 ? pick : 40);
        /// <summary>1 to 4: digs what is in the way to the left, right, above, below; 5: a block under the feet. The same tile as in practice.</summary>
        void Hands(Player p, ref Inputs io)
        {
            harm = 0; if (hand == 0) { Shoot(p, ref io); return; } if (Target(p, hand) is not Point at) return; int slot = hand == 5 ? Pack.FillerSlot(p) : Pack.BestPick(p); if (slot < 0 || !Pack.Hold(p, slot)) return;
            if (hand < 5) { int id = p.hitTile.TryFinding(at.X, at.Y, 1); if (id >= 0) harm = p.hitTile.data[id].damage; }
            io.Use = true; io.Aim = new Vector2(at.X * 16 + 8, at.Y * 16 + 8);
        }
        /// <summary>The tile such a deed would be done to. None: then it may not be chosen. It used to stand for half a minute digging at thin air or at what no pick breaks.</summary>
        Point? Target(Player p, int what)
        {
            float x = p.position.X, y = p.position.Y; int l = (int)MathF.Floor(x / 16f), r = (int)MathF.Floor((x + 19.9f) / 16f), t = (int)MathF.Floor(y / 16f), b = (int)MathF.Floor((y + 41.9f) / 16f);
            if (what == 5)
            {
                if (Pack.FillerSlot(p) < 0) return null; int c = (int)MathF.Floor((x + 10f) / 16f), q = (int)MathF.Ceiling((y + 41.99f) / 16f); if (Real(c, q) is not (0 or 5 or 7)) return null; for (int k = 0; k < 4; k++) { int s = Real(c + DX[k], q + DY[k]); if (Firm(s) || s == 2) return new Point(c, q); } return null;
            }
            if (pick <= 0) return null; for (int j = t; j <= b; j++) for (int c = l; c <= r; c++) if (Real(c, j) == 12) return new Point(c, j);   // buried: first of all out of that
            if (what < 3) { for (int k = 1; k <= 2; k++) for (int j = t; j <= b; j++) { int c = what == 1 ? l - k : r + k; if (Digs(Real(c, j))) return new Point(c, j); } }
            else for (int k = 1; k <= (what == 3 ? 3 : 2); k++) for (int c = l; c <= r; c++) { int j = what == 3 ? t - k : b + k; if (Digs(Real(c, j))) return new Point(c, j); }
            return null;
        }
        static readonly float[] Angle = { 0, 25, 50, 70, 90, -25, -50, -70, -90 };

        /// <summary>For the rig: what it is told and what it wants, when it stands about.</summary>
        public string State(Player p)
        {
            float x = p.position.X - x0 * 16f, y = p.position.Y - y0 * 16f; int bd = Near(x, y, out _, out _); string P(int from, int n) { float max = float.MinValue, sum = 0f; for (int i = 0; i < n; i++) max = Math.Max(max, o[from + i]); for (int i = 0; i < n; i++) sum += MathF.Exp(o[from + i] - max); return string.Join(' ', System.Linq.Enumerable.Range(0, n).Select(i => $"{100f * MathF.Exp(o[from + i] - max) / sum:0}")); }
            var rows = new System.Text.StringBuilder(); int cx = (int)(x / 16f), cy = (int)(y / 16f); for (int j = -5; j < 8; j++) { rows.Append(" @@ "); for (int i = -12; i <= 13; i++) rows.Append(i is 0 or 1 && j is >= 0 and < 3 ? 'P' : ".#-=~w^%sXATSC"[At(cx + i, cy + j)]); }
            return $"way left {bd}, goal {gx - x0 - cx},{gy - y0 - cy}, next {see[35]:0.0} {see[36]:0.0} | {see[37]:0.0} {see[38]:0.0} | {see[39]:0.0} {see[40]:0.0}, blocks {see[44] * 50:0}, pick {pick}, v {p.velocity.X:0.0} {p.velocity.Y:0.0}, hooked {p.grappling[0] >= 0}, item {p.HeldItem.Name} {p.itemAnimation}, left none right {P(0, 3)}, none jump down {P(3, 3)}, hook {P(6, 10)}, hands {P(18, 6)}{rows}";
        }
        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (p.dead) { Finished = true; return default; } if (mapped == 0) { Map(p); top = p.position.Y; } else if (!Once && Main.GameUpdateCount - mapped > every) Fill(p);
            float ex = p.position.X + 10f - (gx * 16 + 16), ey = p.position.Y + 42f - (gy + 3) * 16; if (Math.Abs(ex) < 24f && Math.Abs(ey) < 26f) { if (next.Count == 0) { Finished = There = true; return default; } (gx, gy) = next.Dequeue(); Map(p); fresh = true; }
            bool first = tick % 4 == 0; if (tick++ % 4 == 0)
            {
                // What is on the screen right round it is looked at anew each time: lava runs, blocks go. New lava in there means finding the way again.
                { int cx = (int)(p.Center.X / 16f) - x0, cy = (int)(p.Center.Y / 16f) - y0; bool ran = false; for (int j = Math.Max(1, cy - PY / 2 - 1); j <= Math.Min(H - 2, cy + PY / 2 + 1); j++) for (int i = Math.Max(1, cx - PX / 2 - 1); i <= Math.Min(W - 2, cx + PX / 2 + 1); i++) { byte k = Kind(i + x0, j + y0, pick > 0 ? pick : 40); ran |= k == 4 && ground[j * W + i] != 4; ground[j * W + i] = k; } if (ran && !Once && Main.GameUpdateCount - mapped > 20) Fill(p); }
                Look(p); int at = Layer(Net, 0, see, Seen, a, H1, true); at = Layer(Net, at, a, H1, b, H2, true); Layer(Net, at, b, H2, o, Out, false); if (see[3] == 0f) for (int i = 7; i < 16; i++) o[i] = -1e9f; if (see[8] == 0f) o[17] = -1e9f; for (int i = 0; i < 5; i++) if (see[Seen - 11 + i] == 0f) o[19 + i] = -1e9f;
                way = Draw(0, 3); up = Draw(3, 3); hook = Draw(6, 10); dash = Draw(16, 2); hand = Draw(18, 6); if (way != 1) face = way - 1; if (dash == 1 && p.dashDelay == 0 && dashing == 0 && p.grappling[0] < 0) dashing = 4;
            }
            var io = new Inputs { Dir = way - 1, Jump = up == 1, Down = up == 2, Heal = p.statLife < p.statLifeMax2 * .4f && p.potionDelay == 0 }; was = io.Jump;
            Hands(p, ref io); if (first && hook > 0) { float w = Angle[hook - 1] * MathF.PI / 180f; io.Hook = true; io.Use = false; io.Aim = p.Center + new Vector2(MathF.Sin(w), -MathF.Cos(w)) * 200f; }
            // A dash is the same key twice: let go, press, let go, press.
            if (dashing > 0) { io.Dir = (dashing & 1) == 1 ? face : 0; dashing--; }
            return io;
        }
    }
}
