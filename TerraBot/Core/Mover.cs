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
    /// Look() must say the same as look() in move.c, number for number. It never digs, builds or fights.
    /// </summary>
    public sealed class Mover : IRaw
    {
        const int W = 220, H = 150, PX = 27, PY = 23, Seen = 46 + PX * PY, H1 = 320, H2 = 160, Out = 18, Far = 65535;
        public const int Size = Seen * H1 + H1 + H1 * H2 + H2 + H2 * Out + Out; readonly float[] Net = Moves.Pick;
        public Runner Legs { get; } = new(); public bool Finished { get; private set; } public bool There { get; private set; } public string Doing => "the movement network"; public bool AllowShelter => false;
        int gx, gy; readonly Queue<Point> next = new(); int x0, y0; readonly ushort[] d = new ushort[W * H]; readonly int[] queue = new int[W * H]; readonly byte[] ground = new byte[W * H];
        readonly float[] see = new float[Seen], a = new float[H1], b = new float[H2], o = new float[Out]; readonly Random dice; int tick, way, up, hook, dash = 0; bool was; int face = 1; float top; int dashing; uint mapped;
        public float[] LastLook => see; public Point Corner => new(x0, y0);

        /// <summary>x, y: the upper left tile of the place where the body (two wide, three high) shall stand.</summary>
        public Mover(int x, int y, int seed = 1) { gx = x; gy = y; dice = new Random(seed); }
        /// <summary>And from there on to the next place.</summary>
        public void Then(int x, int y) => next.Enqueue(new Point(x, y));

        /// <summary>One number a tile: 0 air, 1 solid, 2 platform, 3 half block or floor slope, 4 lava, 5 water, 6 ceiling slope, 7 web.</summary>
        public static byte Kind(int x, int y)
        {
            Tile q = Main.tile[x, y];
            if (q.HasTile && !q.IsActuated && Main.tileSolid[q.TileType]) { if (TileID.Sets.Platforms[q.TileType]) return 2; if (!Main.tileSolidTop[q.TileType]) return (byte)(q.IsHalfBlock || q.Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeDownRight ? 3 : q.Slope != SlopeType.Solid ? 6 : 1); }
            if (q.HasTile && q.TileType == TileID.Cobweb) return 7; return (byte)(q.LiquidAmount > 64 ? q.LiquidType == LiquidID.Lava ? 4 : 5 : 0);
        }
        int At(int x, int y) => x < 1 || y < 1 || x >= W - 1 || y >= H - 1 ? 1 : ground[y * W + x];
        bool Room(int x, int y) { for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { int t = At(x + i, y + j); if (t == 1 || t == 6 || t == 4 || t == 3 && j < 2) return false; } return true; }

        /// <summary>The ground round the trip, and how far every place in it is from the goal through the air.</summary>
        public void Map(Player p)
        {
            int px = (int)(p.position.X / 16f), py = (int)(p.position.Y / 16f); x0 = Math.Clamp((px + gx) / 2 - W / 2, 42, Main.maxTilesX - W - 42); y0 = Math.Clamp((py + gy) / 2 - H / 2, 42, Main.maxTilesY - H - 42); Fill();
        }
        void Fill()
        {
            mapped = Main.GameUpdateCount; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) ground[y * W + x] = Kind(x + x0, y + y0);
            Array.Fill(d, (ushort)Far); int s = 0, e = 0, g = (gy - y0) * W + gx - x0; if (gx - x0 < 1 || gy - y0 < 1 || gx - x0 >= W - 2 || gy - y0 >= H - 3) return; queue[e++] = g; d[g] = 0;
            while (s < e) { int c = queue[s++], x = c % W, y = c / W; for (int k = 0; k < 4; k++) { int nx = x + DX[k], ny = y + DY[k], n = ny * W + nx; if (nx < 1 || ny < 1 || nx >= W - 2 || ny >= H - 3 || d[n] != Far || !Room(nx, ny)) continue; d[n] = (ushort)(d[c] + 1); queue[e++] = n; } }
        }
        static readonly int[] DX = { 1, -1, 0, 0 }, DY = { 0, 0, 1, -1 };
        public int Way(int x, int y) { x -= x0; y -= y0; return x < 1 || y < 1 || x >= W - 2 || y >= H - 3 ? Far : d[y * W + x]; }
        static readonly float[] Worth = { 0f, 1f, .4f, .8f, -1f, -.2f, 1f, -.4f };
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
        static readonly float[] Angle = { 0, 25, 50, 70, 90, -25, -50, -70, -90 };

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            if (p.dead) { Finished = true; return default; } if (mapped == 0) { Map(p); top = p.position.Y; } else if (Main.GameUpdateCount - mapped > 180) Fill();
            float ex = p.position.X + 10f - (gx * 16 + 16), ey = p.position.Y + 42f - (gy + 3) * 16; if (Math.Abs(ex) < 24f && Math.Abs(ey) < 26f) { if (next.Count == 0) { Finished = There = true; return default; } (gx, gy) = next.Dequeue(); Map(p); }
            bool first = tick % 4 == 0; if (tick++ % 4 == 0)
            {
                Look(p); int at = Layer(Net, 0, see, Seen, a, H1, true); at = Layer(Net, at, a, H1, b, H2, true); Layer(Net, at, b, H2, o, Out, false); if (see[3] == 0f) for (int i = 7; i < 16; i++) o[i] = -1e9f; if (see[8] == 0f) o[17] = -1e9f;
                way = Draw(0, 3); up = Draw(3, 3); hook = Draw(6, 10); dash = Draw(16, 2); if (way != 1) face = way - 1; if (dash == 1 && p.dashDelay == 0 && dashing == 0 && p.grappling[0] < 0) dashing = 4;
            }
            var io = new Inputs { Dir = way - 1, Jump = up == 1, Down = up == 2 }; was = io.Jump;
            if (first && hook > 0) { float w = Angle[hook - 1] * MathF.PI / 180f; io.Hook = true; io.Aim = p.Center + new Vector2(MathF.Sin(w), -MathF.Cos(w)) * 200f; }
            // A dash is the same key twice: let go, press, let go, press.
            if (dashing > 0) { io.Dir = (dashing & 1) == 1 ? face : 0; dashing--; }
            return io;
        }
    }
}
