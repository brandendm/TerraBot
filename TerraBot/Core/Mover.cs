using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// The network that learned to get from A to B with whatever it carries (brain/move.c, brain/movelearn.py). Here it holds the keys of the real body, fifteen times a second.
    /// Look() must say the same as look() in move.c, number for number. With a pickaxe in the bag it digs, with blocks it builds under its feet. It doesn't fight.
    /// </summary>
    public sealed class Mover : IRaw
    {
        const int W = 220, H = 150, PX = 27, PY = 23, Seen = 46 + PX * PY, H1 = 320, H2 = 160, Out = 24, Far = 65535;
        public const int Size = Seen * H1 + H1 + H1 * H2 + H2 + H2 * Out + Out; readonly float[] Net = Moves.Pick;
        public Runner Legs { get; } = new(); public bool Finished { get; private set; } public bool There { get; private set; } public string Doing => "the movement network"; public bool AllowShelter => false;
        int gx, gy; readonly Queue<Point> next = new(); int x0, y0; readonly ushort[] d = new ushort[W * H]; readonly byte[] ground = new byte[W * H];
        readonly float[] see = new float[Seen], a = new float[H1], b = new float[H2], o = new float[Out]; readonly Random dice; int tick, way, up, hook, dash = 0, hand, pick, swing; bool was, climbs; int face = 1; float top; int dashing; uint mapped;
        public float[] LastLook => see; public Point Corner => new(x0, y0);

        /// <summary>x, y: the upper left tile of the place where the body (two wide, three high) shall stand.</summary>
        public Mover(int x, int y, int seed = 1) { gx = x; gy = y; dice = new Random(seed); }
        /// <summary>And from there on to the next place.</summary>
        public void Then(int x, int y) => next.Enqueue(new Point(x, y));

        /// <summary>One number a tile: 0 air, 1 solid, 2 platform, 3 half block or floor slope, 4 lava, 5 water, 6 ceiling slope, 7 web, 8 soft ground, 9 can't or mustn't be dug, 10 hurts and is solid (spikes, rolling cactus), 11 hurts (thorns).</summary>
        public static byte Kind(int x, int y, int pick = 40)
        {
            Tile q = Main.tile[x, y]; if (q.HasTile && !q.IsActuated && (TileID.Sets.TouchDamageImmediate[q.TileType] > 0 || q.TileType == TileID.RollingCactus)) return (byte)(Main.tileSolid[q.TileType] ? 10 : 11);
            if (q.HasTile && !q.IsActuated && Main.tileSolid[q.TileType]) { if (TileID.Sets.Platforms[q.TileType]) return 2; if (!Main.tileSolidTop[q.TileType]) return (byte)(q.IsHalfBlock || q.Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeDownRight ? 3 : q.Slope != SlopeType.Solid ? 6 : Grid.DigTicks(x, y, pick, 10) < 0 ? 9 : Grid.PickDamage(q.TileType, x, y, pick) > pick ? 8 : 1); }
            if (q.HasTile && q.TileType == TileID.Cobweb) return 7; return (byte)(q.LiquidAmount > 0 && q.LiquidType == LiquidID.Lava ? 4 : q.LiquidAmount > 64 ? 5 : 0);
        }
        /// <summary>Drawn once, for a short stretch: only what is round it is looked at again.</summary>
        public bool Once; bool ready;
        /// <summary>What has to be read from the player, on the game's own thread. Draw may then run on another.</summary>
        public void Ready(Player p) { Tools(p); top = p.position.Y; ready = true; }
        public Mover Draw(Player p) { Map(p); return this; }
        void Tools(Player p) { int b = Pack.BestPick(p); pick = b < 0 ? 0 : p.inventory[b].pick; swing = b < 0 ? 0 : Math.Max(4, (int)(p.inventory[b].useTime * p.pickSpeed)); climbs = Zip.Reach(p.miscEquips[4]) > 0f || p.wingsLogic > 0; }
        int At(int x, int y) => x < 1 || y < 1 || x >= W - 1 || y >= H - 1 ? 1 : ground[y * W + x];
        bool Room(int x, int y) { for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { int t = At(x + i, y + j); if (t is 1 or 6 or 4 or 8 or 9 or 10 || t == 3 && j < 2) return false; } return true; }

        /// <summary>The ground round the trip, and how far every place in it is from the goal through the air.</summary>
        public void Map(Player p)
        {
            int px = (int)(p.position.X / 16f), py = (int)(p.position.Y / 16f); x0 = Math.Clamp((px + gx) / 2 - W / 2, 42, Main.maxTilesX - W - 42); y0 = Math.Clamp((py + gy) / 2 - H / 2, 42, Main.maxTilesY - H - 42); Fill(p);
        }
        /// <summary>What digging a tile takes in steps of a walk, five ticks each; -1 never.</summary>
        int Work(int x, int y, int t)
        {
            if (t is not (1 or 3 or 6 or 8 or 9)) return t is 4 or 10 ? -1 : 0; if (pick <= 0 || t == 9 || At(x, y - 1) == 4 || At(x - 1, y) == 4 || At(x + 1, y) == 4) return -1; return ((99 / (t == 8 ? pick * 2 : pick) + 1) * swing + 4) / 5;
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
            for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++) if (ground[y * W + x] >= 10) for (int j = Math.Max(0, y - 3); j <= y + 1; j++) for (int i = Math.Max(0, x - 2); i <= x + 1 && i < W; i++) hot[j * W + i] = true;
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
        static readonly float[] Worth = { 0f, 1f, .4f, .8f, -1f, -.2f, 1f, -.4f, .9f, 1.3f, -.7f, -.6f };
        int harm;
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
            n = 46; int px = (int)MathF.Floor(X / 16f) - PX / 2, py = (int)MathF.Floor(Y / 16f) - PY / 2 - 1; for (int j = 0; j < PY; j++) for (int i = 0; i < PX; i++) see[n++] = Worth[At(px + i, py + j)];
        }
        int Near(float x, float y, out int bx, out int by)
        {
            int cx = (int)MathF.Floor(x / 16f), cy = (int)MathF.Floor((y + 41f) / 16f) - 2, bd = Far; bx = cx; by = cy;
            for (int i = 0; i < 2; i++) for (int j = 0; j > -2; j--) { int u = cx + i, v = cy + j; if (u > 0 && v > 0 && u < W - 2 && v < H - 3 && d[v * W + u] < bd) { bd = d[v * W + u]; bx = u; by = v; } } return bd;
        }
        static int Layer(float[] w, int at, float[] x, int n, float[] y, int m, bool cut)
        {
            int bias = at + n * m, wide = System.Numerics.Vector<float>.Count; for (int j = 0; j < m; j++) { var s = System.Numerics.Vector<float>.Zero; int k = 0, r = at + j * n; for (; k + wide <= n; k += wide) s += new System.Numerics.Vector<float>(w, r + k) * new System.Numerics.Vector<float>(x, k); float q = System.Numerics.Vector.Dot(s, System.Numerics.Vector<float>.One); for (; k < n; k++) q += w[r + k] * x[k]; q += w[bias + j]; y[j] = cut && q < 0f ? 0f : q; } return bias + m;
        }
        int Draw(int from, int count) { float max = float.MinValue, sum = 0f; for (int i = 0; i < count; i++) max = Math.Max(max, o[from + i]); for (int i = 0; i < count; i++) sum += MathF.Exp(o[from + i] - max); float r = (float)dice.NextDouble() * sum; for (int i = 0; i < count; i++) { r -= MathF.Exp(o[from + i] - max); if (r <= 0f) return i; } return 0; }
        static bool Firm(int t) => t is 1 or 3 or 6 or 8 or 9;
        int Real(int x, int y) => Kind(x, y, pick > 0 ? pick : 40);
        /// <summary>1 to 4: digs what is in the way to the left, right, above, below; 5: a block under the feet. The same tile as in practice.</summary>
        void Hands(Player p, ref Inputs io)
        {
            harm = 0; if (hand == 0) return; float x = p.position.X, y = p.position.Y; int l = (int)MathF.Floor(x / 16f), r = (int)MathF.Floor((x + 19.9f) / 16f), t = (int)MathF.Floor(y / 16f), b = (int)MathF.Floor((y + 41.9f) / 16f); Point? at = null;
            if (hand == 5)
            {
                int c = (int)MathF.Floor((x + 10f) / 16f), q = (int)MathF.Ceiling((y + 41.99f) / 16f); if (Real(c, q) is not (0 or 5 or 7)) return; bool by = false; for (int k = 0; k < 4; k++) { int s = Real(c + DX[k], q + DY[k]); by |= Firm(s) || s == 2; } if (!by) return;
                int slot = Pack.FillerSlot(p); if (slot < 0 || !Pack.Hold(p, slot)) return; at = new Point(c, q);
            }
            else
            {
                if (hand < 3) { for (int k = 1; k <= 2 && at == null; k++) for (int j = t; j <= b; j++) { int c = hand == 1 ? l - k : r + k; if (Firm(Real(c, j))) { at = new Point(c, j); break; } } }
                else for (int k = 1; k <= (hand == 3 ? 3 : 2) && at == null; k++) for (int c = l; c <= r; c++) { int j = hand == 3 ? t - k : b + k; if (Firm(Real(c, j))) { at = new Point(c, j); break; } }
                if (at is not Point g || Real(g.X, g.Y) == 9) return; int slot = Pack.BestPick(p); if (slot < 0 || !Pack.Hold(p, slot)) return; int id = p.hitTile.TryFinding(g.X, g.Y, 1); if (id >= 0) harm = p.hitTile.data[id].damage;
            }
            io.Use = true; io.Aim = new Vector2(at.Value.X * 16 + 8, at.Value.Y * 16 + 8);
        }
        static readonly float[] Angle = { 0, 25, 50, 70, 90, -25, -50, -70, -90 };

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (p.dead) { Finished = true; return default; } if (mapped == 0) { Map(p); top = p.position.Y; } else if (!Once && Main.GameUpdateCount - mapped > 180) Fill(p);
            float ex = p.position.X + 10f - (gx * 16 + 16), ey = p.position.Y + 42f - (gy + 3) * 16; if (Math.Abs(ex) < 24f && Math.Abs(ey) < 26f) { if (next.Count == 0) { Finished = There = true; return default; } (gx, gy) = next.Dequeue(); Map(p); }
            bool first = tick % 4 == 0; if (tick++ % 4 == 0)
            {
                // What is on the screen right round it is looked at anew each time: lava runs, blocks go. New lava in there means finding the way again.
                { int cx = (int)(p.Center.X / 16f) - x0, cy = (int)(p.Center.Y / 16f) - y0; bool ran = false; for (int j = Math.Max(1, cy - PY / 2 - 1); j <= Math.Min(H - 2, cy + PY / 2 + 1); j++) for (int i = Math.Max(1, cx - PX / 2 - 1); i <= Math.Min(W - 2, cx + PX / 2 + 1); i++) { byte k = Kind(i + x0, j + y0, pick > 0 ? pick : 40); ran |= k == 4 && ground[j * W + i] != 4; ground[j * W + i] = k; } if (ran && !Once && Main.GameUpdateCount - mapped > 20) Fill(p); }
                Look(p); int at = Layer(Net, 0, see, Seen, a, H1, true); at = Layer(Net, at, a, H1, b, H2, true); Layer(Net, at, b, H2, o, Out, false); if (see[3] == 0f) for (int i = 7; i < 16; i++) o[i] = -1e9f; if (see[8] == 0f) o[17] = -1e9f; if (see[42] == 0f) for (int i = 19; i < 23; i++) o[i] = -1e9f; if (see[44] == 0f) o[23] = -1e9f;
                way = Draw(0, 3); up = Draw(3, 3); hook = Draw(6, 10); dash = Draw(16, 2); hand = Draw(18, 6); if (way != 1) face = way - 1; if (dash == 1 && p.dashDelay == 0 && dashing == 0 && p.grappling[0] < 0) dashing = 4;
            }
            var io = new Inputs { Dir = way - 1, Jump = up == 1, Down = up == 2 }; was = io.Jump;
            Hands(p, ref io); if (first && hook > 0) { float w = Angle[hook - 1] * MathF.PI / 180f; io.Hook = true; io.Use = false; io.Aim = p.Center + new Vector2(MathF.Sin(w), -MathF.Cos(w)) * 200f; }
            // A dash is the same key twice: let go, press, let go, press.
            if (dashing > 0) { io.Dir = (dashing & 1) == 1 ? face : 0; dashing--; }
            return io;
        }
    }
}
