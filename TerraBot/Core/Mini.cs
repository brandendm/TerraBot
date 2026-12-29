using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core
{
    /// <summary>
    /// A small copy of the parts of the game that a fight underground needs: the same order and the same arithmetic as the real thing, a thousand times faster.
    /// The bot plays out what it could do in it before it does it. mini/ in the repository holds the same thing in C, and the test that both agree with the game.
    /// </summary>
    public sealed class Mini
    {
        public struct V2 { public float x, y; public V2(float a, float b) { x = a; y = b; } }
        public struct Mob
        {
            public V2 p, v, old; public bool cx, cy, stair; public int dir, dirY, w, h, life, lifeMax, type, damage, defense, wet, lavaCool; public float ai0, ai1, ai2, ai3, resist, wasX, top; public int who; public bool wide;
        }
        public struct Shot { public V2 p, v; public int type, w, h, damage; public bool on; public float age; }
        public struct Body { public V2 p, v; public int jump, jumpHeight, wet; public bool release, stair; public float maxRun, accRun, accel, slow, jumpSpeed; }

        const int WATER = 16, LAVA = 32, HOT = 64, PLATE = 128, PW = 20, PH = 42; public const int MOBS = 10, SHOTS = 32, ARROW = 1, DRIFT = 2, WALKER = 3, CHARGER = 4, EYE = 5, CRAWLER = 6, BALL = 25, SICKLE = 44, BOULDER = 99;
        const int SLIME = 1, MOTHER = 16, IMP = 24, LAVASLIME = 59, HELLBAT = 60, DEMON = 62, BABY = 21;

        // The land around, shared by every try.
        public sealed class Land { public ushort[] t = new ushort[0]; public int x0, y0, w, h; }
        Land m; public Body b; public int life, max, def, immune, lavaCool, fire, burn, use, useTime, tickNo, arrow, fallY, rested, regen; public bool dead, sprung; public float arrowSpeed, arrowKnock; uint r;
        public readonly Mob[] q = new Mob[MOBS]; public readonly Shot[] s = new Shot[SHOTS]; public int mobs, shots;
        /// <summary>The ones it does not know by heart: they go by the rougher rules of the old way of dodging. lead is where the part ahead of a worm's part is in the list.</summary>
        internal readonly Fighter.Threat[] wild = new Fighter.Threat[WILD]; readonly int[] lead = new int[WILD]; internal int wilds; public const int WILD = 44;
        internal void Wild(in Fighter.Threat e) { if (wilds < WILD) wild[wilds++] = e; }
        internal void Chain() { for (int i = 0; i < wilds; i++) { lead[i] = -1; if (wild[i].Way == Fighter.Way.Segment) for (int k = 0; k < wilds; k++) if (wild[k].Who == wild[i].Ahead) { lead[i] = k; break; } } }
        void Roam()
        {
            var c = new Microsoft.Xna.Framework.Vector2(b.p.x + PW / 2, b.p.y + PH / 2);
            for (int i = 0; i < wilds; i++)
            {
                Microsoft.Xna.Framework.Vector2? ahead = lead[i] < 0 ? null : wild[lead[i]].Pos + new Microsoft.Xna.Framework.Vector2(wild[lead[i]].W, wild[lead[i]].H) * 0.5f;
                Fighter.Advance(ref wild[i], c, b.p.y + PH, ahead); ref var e = ref wild[i];
                if (immune <= 0 && e.Damage > 0 && Touch(b.p, PW, PH, new V2(e.Pos.X - 1, e.Pos.Y - 1), e.W + 2, e.H + 2)) { Hurt(e.Damage); int k = e.Pos.X + e.W / 2 < b.p.x + PW / 2 ? 1 : -1; b.v.x = 4.5f * k; b.v.y = -3.5f; }
            }
        }

        public Mini(Land land) { m = land; }
        public void Copy(Mini o, uint seed)
        {
            m = o.m; b = o.b; life = o.life; max = o.max; def = o.def; immune = o.immune; lavaCool = o.lavaCool; fire = o.fire; burn = o.burn; rested = o.rested; regen = o.regen; use = o.use; useTime = o.useTime; tickNo = 0; sprung = o.sprung; arrow = o.arrow; fallY = o.fallY; dead = false; arrowSpeed = o.arrowSpeed; arrowKnock = o.arrowKnock; r = seed;
            wilds = o.wilds; Array.Copy(o.wild, wild, wilds); Array.Copy(o.lead, lead, wilds); mobs = o.mobs; shots = o.shots; Array.Copy(o.q, q, mobs); Array.Copy(o.s, s, shots);
        }

        int Rnd(int n) { r = r * 1664525u + 1013904223u; return (int)(r >> 8) % n; }
        float Unit() => Rnd(1 << 20) / 1048576f;
        int Code(int x, int y) { x -= m.x0; y -= m.y0; return (uint)x < (uint)m.w && (uint)y < (uint)m.h ? m.t[y * m.w + x] : 1; }
        int T(int x, int y) => Code(x, y) & 15;
        static bool Plat(int k) => k >= 7;
        static bool Open(int k) => k == 0 || k >= 7;
        static int Slope(int c) => c >= 8 ? c - 7 : c >= 3 && c <= 6 ? c - 2 : 0;

        int WetIn(V2 p, int W, int H)
        {
            int w = 10 > W ? W : 10, h = H / 2; float x = p.x + W / 2 - w / 2, y = p.y + H / 2 - h / 2;
            int a = (int)(p.x / 16f) - 1, bb = (int)((p.x + W) / 16f) + 2, c = (int)(p.y / 16f) - 1, d = (int)((p.y + H) / 16f) + 2;
            for (int i = a; i < bb; i++) for (int j = c; j < d; j++)
            {
                int k = Code(i, j), l = k >> 8; float ty = j * 16; int th = 16;
                if (l != 0) { float e = (256 - l) / 32f; ty += e * 2; th -= (int)(e * 2); }
                else { if (Slope(k & 15) == 0) continue; int u = Code(i, j - 1); if (u >> 8 == 0) continue; k = u; }
                if (x + w > i * 16 && x < i * 16 + 16 && y + h > ty && y < ty + th) return k & (WATER | LAVA);
            }
            return 0;
        }
        bool LavaIn(V2 p, int W, int H)
        {
            int a = (int)(p.x / 16f) - 1, bb = (int)((p.x + W) / 16f) + 2, c = (int)(p.y / 16f) - 1, d = (int)((p.y + H) / 16f) + 2;
            for (int i = a; i < bb; i++) for (int j = c; j < d; j++)
            {
                int k = Code(i, j), l = k >> 8; if (l == 0 || (k & LAVA) == 0) continue; float e = (256 - l) / 32f, ty = j * 16 + e * 2; int th = 16 - (int)(e * 2);
                if (p.x + W > i * 16 && p.x < i * 16 + 16 && p.y + H > ty && p.y < ty + th) return true;
            }
            return false;
        }
        bool HotTouch(V2 p, int W, int H)
        {
            int a = (int)((p.x - 1) / 16f), bb = (int)((p.x + W + 1) / 16f), c = (int)((p.y - 1) / 16f), d = (int)((p.y + H + 1) / 16f);
            for (int i = a; i <= bb; i++) for (int j = c; j <= d; j++) if ((Code(i, j) & HOT) != 0 && p.x + W + 0.5f > i * 16 && p.x - 0.5f < i * 16 + 16 && p.y + H + 0.5f > j * 16 && p.y - 0.5f < j * 16 + 16) return true;
            return false;
        }

        V2 Collide(V2 p, V2 v, int W, int H, bool fall, bool fall2, out bool up)
        {
            up = false; V2 o = v; float nx = p.x + v.x, ny = p.y + v.y, av = Math.Abs(v.x);
            int a = (int)(p.x / 16f) - 1, bb = (int)((p.x + W) / 16f) + 2, c = (int)(p.y / 16f) - 1, d = (int)((p.y + H) / 16f) + 2;
            int n1 = -1, n2 = -1, n3 = -1, n4 = -1; float n6 = (d + 3) * 16;
            for (int i = a; i < bb; i++) for (int j = c; j < d; j++)
            {
                int k = T(i, j); if (k == 0) continue;
                float tx = i * 16, ty = j * 16; int th = 16; if (k == 2) { ty += 8; th = 8; }
                if (!(nx + W > tx) || !(nx < tx + 16) || !(ny + H > ty) || !(ny < ty + th)) continue;
                int sl = Slope(k); bool f1 = false, f2 = false;
                if (sl > 2) { if (sl == 3 && p.y + av >= ty && p.x >= tx) f2 = true; if (sl == 4 && p.y + av >= ty && p.x + W <= tx + 16) f2 = true; }
                else if (sl > 0) { f1 = true; if (sl == 1 && p.y + H - av <= ty + th && p.x >= tx) f2 = true; if (sl == 2 && p.y + H - av <= ty + th && p.x + W <= tx + 16) f2 = true; }
                if (f2) continue;
                if (p.y + H <= ty)
                {
                    if ((!(Plat(k) && fall) || !(v.y <= 1f || fall2)) && n6 > ty) { n3 = i; n4 = j; if (th < 16) n4++; if (n3 != n1 && !f1) { o.y = ty - (p.y + H); n6 = ty; } }
                }
                else if (p.x + W <= tx && !Plat(k)) { int z = Slope(T(i - 1, j)); if (z != 2 && z != 4) { n1 = i; n2 = j; if (n2 != n4) o.x = tx - (p.x + W); if (n3 == n1) o.y = v.y; } }
                else if (p.x >= tx + 16 && !Plat(k)) { int z = Slope(T(i + 1, j)); if (z != 1 && z != 3) { n1 = i; n2 = j; if (n2 != n4) o.x = tx + 16 - p.x; if (n3 == n1) o.y = v.y; } }
                else if (p.y >= ty + th && !Plat(k)) { up = true; n3 = i; n4 = j; o.y = ty + th - p.y + 0.01f; if (n4 == n2) o.x = v.x; }
            }
            return o;
        }
        void WalkDown(in V2 p, ref V2 v, int W, int H, float g)
        {
            if (v.y != g) return;
            int a = (int)(p.x / 16f), bb = (int)((p.x + W) / 16f), c = (int)((p.y + H + 4) / 16f); float n = (c + 3) * 16; int bi = -1, bj = -1, want = v.x < 0 ? 2 : 1, px = (int)p.x, py = (int)p.y;
            for (int i = a; i <= bb; i++) for (int j = c; j <= c + 1; j++)
            {
                int k = T(i, j); if (k == 0) continue; int y = j * 16 + (k == 2 ? 8 : 0);
                if (!(i * 16 < px + W && px < i * 16 + 16 && j * 16 - 17 < py + H && py < j * 16 - 1) || !(y <= n)) continue;
                if (n == y)
                {
                    if (Slope(k) == 0) continue;
                    if (bi != -1 && Slope(T(bi, bj)) != 0) { if (Slope(k) == want) { bi = i; bj = j; } } else { bi = i; bj = j; }
                }
                else { n = y; bi = i; bj = j; }
            }
            if (bi == -1) return;
            int sl = Slope(T(bi, bj)); float tx = bi * 16, ty = bj * 16;
            if (sl == 2 && p.y + H >= ty + (tx + 16 - (p.x + W)) && v.x < 0) v.y += Math.Abs(v.x);
            if (sl == 1 && p.y + H >= ty + (p.x - tx) && v.x > 0) v.y += Math.Abs(v.x);
        }
        bool SlopeHit(ref V2 P, ref V2 V, int W, int H, bool fall)
        {
            V2 p = P, v = V, o = p, u = v; bool a1 = false, a2 = false, a3 = false, a4 = false, stairFall = false; float y1 = p.y, y2 = p.y, av = Math.Abs(v.x);
            int a = (int)(p.x / 16f) - 1, bb = (int)((p.x + W) / 16f) + 2, c = (int)(p.y / 16f) - 1, d = (int)((p.y + H) / 16f) + 2;
            for (int i = a; i < bb; i++) for (int j = c; j < d; j++)
            {
                int k = T(i, j); if (k < 3 || k == 7) continue;
                float tx = i * 16, ty = j * 16, z, e; int sl = Slope(k); bool pl = Plat(k);
                if (!(p.x + W > tx) || !(p.x < tx + 16) || !(p.y + H > ty) || !(p.y < ty + 16)) continue;
                if (pl)
                {
                    if (v.y < 0) continue;
                    if (p.y + H < j * 16 || p.y + H - (1 + av) > j * 16 + 16) continue;
                    if ((sl == 1 && v.x >= 0 || sl == 2 && v.x <= 0) && (p.y + H) / 16f - 1f == j) continue;
                }
                bool f2 = fall && pl;
                if (sl >= 3)
                {
                    z = sl == 3 ? p.x - tx : tx + 16 - (p.x + W);
                    if (z >= 0) { if (p.y <= ty + 16 - z) { e = ty + 16 - p.y - z; if (p.y + e > y2) { o.y = p.y + e; y2 = o.y; if (u.y < 0.0101f) u.y = 0.0101f; if (sl == 3) a3 = true; else a4 = true; } } }
                    else if (p.y > ty) { e = ty + 16; if (o.y < e) { o.y = e; if (u.y < 0.0101f) u.y = 0.0101f; } }
                    continue;
                }
                z = sl == 1 ? p.x - tx : tx + 16 - (p.x + W);
                if (z >= 0)
                {
                    if (!(p.y + H >= ty + z)) continue;
                    e = ty - (p.y + H) + z; if (!(p.y + e < y1)) continue;
                    if (f2) { stairFall = true; continue; }
                    o.y = p.y + e; y1 = o.y; if (u.y > 0) u.y = 0; if (sl == 1) a1 = true; else a2 = true; continue;
                }
                if (pl && !(p.y + H - 4 - av <= ty)) { if (f2) stairFall = true; continue; }
                e = ty - H; if (!(o.y > e)) continue;
                if (f2) { stairFall = true; continue; }
                o.y = e; if (u.y > 0) u.y = 0;
            }
            var w = new V2(o.x - p.x, o.y - p.y); if (w.x == 0 && w.y == 0) { P = o; V = u; return stairFall; }
            V2 t = Collide(p, w, W, H, false, false, out _);
            if (t.y > w.y) { float e = w.y - t.y; o.y = p.y + t.y; if (a1) o.x = p.x - e; if (a2) o.x = p.x + e; u.x = u.y = 0; }
            else if (t.y < w.y) { float e = t.y - w.y; o.y = p.y + t.y; if (a3) o.x = p.x - e; if (a4) o.x = p.x + e; u.x = u.y = 0; }
            P = o; V = u; return stairFall;
        }
        void StepUp(ref V2 p, in V2 v, int W, int H)
        {
            int d = v.x < 0 ? -1 : v.x > 0 ? 1 : 0; float nx = p.x + v.x, ny = p.y;
            int x = (int)((nx + W / 2 + (W / 2 + 1) * d) / 16f), y = (int)((ny + H - 1) / 16f), hh = H / 16 + (H % 16 != 0 ? 1 : 0);
            for (int j = 2; j < hh + 1; j++) if (!Open(T(x, y - j))) return;
            if (!Open(T(x - d, y - hh))) return;
            int t1 = T(x, y - 1), t4 = T(x, y - hh - 1), t0 = T(x, y); float mid = p.x + W / 2;
            if (!(Open(t1) || Slope(t1) == 1 && mid > x * 16 || Slope(t1) == 2 && mid < x * 16 + 16 || t1 == 2 && Open(t4))) return;
            int sl = Slope(t0); bool top = sl == 1 || sl == 2;
            bool ok = t0 != 0 && (!top || sl == 1 && mid < x * 16 || sl == 2 && mid > x * 16 + 16) && (!top || p.y + H > y * 16) && !Plat(t0) || t1 == 2;
            if (!ok || !(x * 16 < nx + W) || !(x * 16 + 16 > nx)) return;
            float f = y * 16; if (t1 == 2) f -= 8; else if (t0 == 2) f += 8;
            if (!(f < ny + H)) return;
            if (ny + H - f <= 16.1) p.y = f - H;
        }
        void StepDown(ref V2 p, in V2 v, int W, int H)
        {
            float nx = p.x + v.x, ny = MathF.Floor((p.y + H) / 16f) * 16f - H; int a = (int)(nx / 16f), bb = (int)((nx + W) / 16f), c = (int)((ny + H + 4) / 16f), hh = H / 16 + (H % 16 != 0 ? 1 : 0); float best = (c + hh) * 16;
            for (int i = a; i <= bb; i++) for (int j = c; j <= c + 1; j++)
            {
                int k = T(i, j); if (k == 0) continue; int y = j * 16 + (k == 2 ? 8 : 0);
                if (i * 16 < p.x + W && p.x < i * 16 + 16 && j * 16 - 17 < p.y + H && p.y < j * 16 - 1 && y < best) best = y;
            }
            float e = best - (p.y + H); if (e > 7 && e < 17) p.y = best - H;
        }
        void BodyStep(int dir, bool jump, int knock)
        {
            V2 v = b.v; float G = 0.4f, top = 10.01f, js = b.jumpSpeed; int jh = b.jumpHeight;
            if (b.wet != 0) { G = 0.2f; top = 5; js = 6.01f; jh = 30; }
            if (dir < 0 && v.x > -b.maxRun) { if (v.x > b.slow) v.x -= b.slow; v.x -= b.accel; }
            else if (dir > 0 && v.x < b.maxRun) { if (v.x < -b.slow) v.x += b.slow; v.x += b.accel; }
            else if (dir < 0 && v.x > -b.accRun) { if (v.y == 0) { if (v.x > b.slow) v.x -= b.slow; v.x -= b.accel * 0.2f; } }
            else if (dir > 0 && v.x < b.accRun) { if (v.y == 0) { if (v.x < -b.slow) v.x += b.slow; v.x += b.accel * 0.2f; } }
            else { float z = v.y == 0 ? b.slow : b.slow * 0.5f; if (v.x > z) v.x -= z; else if (v.x < -z) v.x += z; else v.x = 0; }
            if (jump)
            {
                if (b.jump > 0) { if (v.y == 0) b.jump = 0; else { v.y = -js; b.jump--; } }
                else if (v.y == 0 && b.release) { v.y = -js; b.jump = jh; }
                b.release = false;
            }
            else { b.jump = 0; b.release = true; }
            v.y += G; if (v.y > top) v.y = top;
            if (knock != 0) { v.x = 4.5f * knock; v.y = 4.5f * -7f / 9f; }
            WalkDown(b.p, ref v, PW, PH, G);
            if (v.y == G) StepDown(ref b.p, v, PW, PH);
            if (v.y >= G) StepUp(ref b.p, v, PW, PH);
            int was = b.wet; b.wet = WetIn(b.p, PW, PH); if (was == 0 && b.wet != 0 && b.jump > b.jumpHeight / 5) b.jump = b.jumpHeight / 5;
            V2 o = v; v = Collide(b.p, v, PW, PH, false, false, out bool up); if (up) b.jump = 0;
            if (b.wet != 0) { b.p.x += v.x != o.x ? v.x : v.x * 0.5f; b.p.y += v.y != o.y ? v.y : v.y * 0.5f; } else { b.p.x += v.x; b.p.y += v.y; }
            b.stair = SlopeHit(ref b.p, ref v, PW, PH, b.stair); b.v = v;
        }

        static float Ax(float v, int d, float max, float acc, float far, float turn)
        {
            if (d < 0 && v > -max) { v -= acc; if (v > max) v -= far; else if (v > 0) v += turn; if (v < -max) v = -max; }
            else if (d > 0 && v < max) { v += acc; if (v < -max) v += far; else if (v < 0) v -= turn; if (v > max) v = max; }
            return v;
        }
        void MobMove(ref Mob n, bool fall)
        {
            if (n.v.x < 0.005 && n.v.x > -0.005) n.v.x = 0;
            WalkDown(n.p, ref n.v, n.w, n.h, 0.3f);
            int was = n.wet; n.wet = WetIn(n.p, n.w, n.h); if (was != 0 && n.wet == 0) n.v.x *= 0.5f;
            if (n.lavaCool > 0) n.lavaCool--; else if ((n.type == SLIME || n.type == MOTHER) && n.wet == LAVA && LavaIn(n.p, n.w, n.h)) { n.life -= 50; n.lavaCool = 30; }
            n.old = n.v; n.v = Collide(n.p, n.v, n.w, n.h, fall, fall, out bool up); if (up) n.v.y = 0.01f;
            n.cx = n.old.x != n.v.x; n.cy = n.old.y != n.v.y;
            if (n.wet != 0) { n.p.x += n.cx ? n.v.x : n.v.x * 0.5f; n.p.y += n.cy ? n.v.y : n.v.y * 0.5f; } else { n.p.x += n.v.x; n.p.y += n.v.y; }
            if (fall) n.stair = true;
            n.stair = SlopeHit(ref n.p, ref n.v, n.w, n.h, n.stair) || fall;
        }
        static void Bounce(ref Mob n)
        {
            if (n.cx) { n.v.x = n.old.x * -0.5f; if (n.dir == -1 && n.v.x > 0 && n.v.x < 2) n.v.x = 2; if (n.dir == 1 && n.v.x < 0 && n.v.x > -2) n.v.x = -2; }
            if (n.cy) { n.v.y = n.old.y * -0.5f; if (n.v.y > 0 && n.v.y < 1) n.v.y = 1; if (n.v.y < 0 && n.v.y > -1) n.v.y = -1; }
        }
        static void Face(ref Mob n, V2 p) { n.dir = (int)p.x + PW / 2 < n.p.x + n.w / 2 ? -1 : 1; n.dirY = (int)p.y + PH / 2 < n.p.y + n.h / 2 ? -1 : 1; }
        bool CanHit(V2 p, int W, int H, V2 o, int W2, int H2)
        {
            int x = ((int)p.x + W / 2) / 16, y = ((int)p.y + H / 2) / 16, u = ((int)o.x + W2 / 2) / 16, v = ((int)o.y + H2 / 2) / 16;
            do
            {
                if (x == u && y == v) return true;
                if (Math.Abs(x - u) > Math.Abs(y - v)) { x += x >= u ? -1 : 1; if (T(x, y - 1) == 1 && T(x, y + 1) == 1) return false; }
                else { y += y >= v ? -1 : 1; if (T(x - 1, y) == 1 && T(x + 1, y) == 1) return false; }
            } while (Open(T(x, y)));
            return false;
        }
        bool CanHitLine(V2 p, int W, int H, V2 o, int W2, int H2)
        {
            int x = (int)((p.x + W / 2) / 16), y = (int)((p.y + H / 2) / 16), u = (int)((o.x + W2 / 2) / 16), v = (int)((o.y + H2 / 2) / 16), nx = Math.Abs(x - u), ny = Math.Abs(y - v), sx = Math.Sign(u - x), sy = Math.Sign(v - y);
            float ax = 1, ay = 1, cx = 0, cy = 0; if (nx == 0 && ny == 0) return true; if (nx == 0 || ny == 0) { if (nx == 0) ax = 0; if (ny == 0) ay = 0; } else if (nx > ny) ax = nx / (float)ny; else ay = ny / (float)nx;
            int turn = y < v ? 2 : 1; bool end = false;
            for (int guard = 0; guard < 600 && !end; guard++)
            {
                if (turn == 2)
                {
                    cx += ax; int k = (int)cx; cx %= 1f;
                    for (int j = 0; j < k; j++) { if (!Open(T(x, y - 1)) || !Open(T(x, y + 1)) || !Open(T(x, y))) return false; if (nx == 0 && ny == 0) { end = true; break; } x += sx; nx--; if (nx == 0 && ny == 0 && k == 1) end = true; }
                    if (ny != 0) turn = 1;
                }
                else
                {
                    cy += ay; int k = (int)cy; cy %= 1f;
                    for (int j = 0; j < k; j++) { if (!Open(T(x - 1, y)) || !Open(T(x + 1, y)) || !Open(T(x, y))) return false; if (nx == 0 && ny == 0) { end = true; break; } y += sy; ny--; if (nx == 0 && ny == 0 && k == 1) end = true; }
                    if (nx != 0) turn = 2;
                }
                if (!Open(T(x, y))) return false;
            }
            return true;
        }
        bool Flyer(ref Mob n, V2 pl)
        {
            Bounce(ref n); Face(ref n, pl); bool demon = n.type != HELLBAT, shoot = false, turn = demon || n.wide;   // only the Hellbat turns slower
            n.v.x = Ax(n.v.x, n.dir, 4, 0.1f, 0.1f, 0.05f); n.v.y = Ax(n.v.y, n.dirY, 1.5f, 0.04f, 0.05f, 0.03f);
            if (n.wet != 0) { if (n.v.y > 0) n.v.y *= 0.95f; n.v.y -= 0.5f; if (n.v.y < -4) n.v.y = -4; Face(ref n, pl); }
            n.v.x = Ax(n.v.x, n.dir, 4, 0.1f, turn ? 0.1f : 0.07f, turn ? 0.05f : 0.03f); n.v.y = Ax(n.v.y, n.dirY, 1.5f, 0.04f, turn ? 0.05f : 0.03f, turn ? 0.03f : 0.02f);
            if (++n.ai1 > 200)
            {
                if (b.wet == 0 && CanHit(n.p, n.w, n.h, pl, PW, PH)) n.ai1 = 0;
                float a = demon ? 0.12f : 0.2f, c = demon ? 0.07f : 0.1f, X = demon ? 3 : 4, Y = demon ? 1.25f : 1.5f;
                if (n.ai1 > 1000) n.ai1 = 0;
                if (++n.ai2 > 0) { if (n.v.y < Y) n.v.y += c; } else if (n.v.y > -Y) n.v.y -= c;
                if (n.ai2 < -150 || n.ai2 > 150) { if (n.v.x < X) n.v.x += a; } else if (n.v.x > -X) n.v.x -= a;
                if (n.ai2 > 300) n.ai2 = -300;
            }
            if (demon)
            {
                n.ai0++;
                if (n.ai0 == 20 || n.ai0 == 40 || n.ai0 == 60 || n.ai0 == 80) shoot = CanHit(n.p, n.w, n.h, pl, PW, PH);
                else if (n.ai0 >= 300 + Rnd(300)) n.ai0 = 0;
            }
            MobMove(ref n, true); return shoot;
        }
        /// <summary>A Demon Eye: half of what a bat does, faster the smaller it is.</summary>
        void Eye(ref Mob n, V2 pl)
        {
            Bounce(ref n); Face(ref n, pl); n.v.x = Ax(n.v.x, n.dir, 4 * n.top, 0.1f, 0.1f, 0.05f); n.v.y = Ax(n.v.y, n.dirY, 1.5f * n.top, 0.04f, 0.05f, 0.03f);
            if (n.wet != 0) { if (n.v.y > 0) n.v.y *= 0.95f; n.v.y -= 0.5f; if (n.v.y < -4) n.v.y = -4; }
            MobMove(ref n, true);
        }
        /// <summary>A spider on a wall.</summary>
        void Crawl(ref Mob n, V2 pl)
        {
            float top = n.top, acc = top * 0.04f; int px = (int)((pl.x + PW / 2) / 8f) * 8, py = (int)((pl.y + PH / 2) / 8f) * 8, nx = (int)((n.p.x + n.w * 0.5f) / 8f) * 8, ny = (int)((n.p.y + n.h * 0.5f) / 8f) * 8;
            float x = px - nx, y = py - ny, d = Hyp(x, y); if (d == 0) { x = n.v.x; y = n.v.y; } else { x *= top / d; y *= top / d; }
            if (!CanHit(n.p, n.w, n.h, pl, PW, PH))
            {
                n.ai0++; n.v.y += n.ai0 > 0 ? 0.023f : -0.023f; n.v.x += n.ai0 < -100 || n.ai0 > 100 ? 0.023f : -0.023f; if (n.ai0 > 200) n.ai0 = -200;
                n.v.x += x * 0.007f; n.v.y += y * 0.007f; if (n.v.x > 1.5) n.v.x *= 0.9f; if (n.v.x < -1.5) n.v.x *= 0.9f; if (n.v.y > 1.5) n.v.y *= 0.9f; if (n.v.y < -1.5) n.v.y *= 0.9f;
                n.v.x = Math.Clamp(n.v.x, -3f, 3f); n.v.y = Math.Clamp(n.v.y, -3f, 3f);
            }
            else
            {
                if (n.v.x < x) { n.v.x += acc; if (n.v.x < 0 && x > 0) n.v.x += acc; } else if (n.v.x > x) { n.v.x -= acc; if (n.v.x > 0 && x < 0) n.v.x -= acc; }
                if (n.v.y < y) { n.v.y += acc; if (n.v.y < 0 && y > 0) n.v.y += acc; } else if (n.v.y > y) { n.v.y -= acc; if (n.v.y > 0 && y < 0) n.v.y -= acc; }
            }
            if (n.cx) { n.v.x = n.old.x * -0.5f; if (n.dir == -1 && n.v.x > 0 && n.v.x < 2) n.v.x = 2; if (n.dir == 1 && n.v.x < 0 && n.v.x > -2) n.v.x = -2; }
            if (n.cy) { n.v.y = n.old.y * -0.5f; if (n.v.y > 0 && n.v.y < 1.5) n.v.y = 2; if (n.v.y < 0 && n.v.y > -1.5) n.v.y = -2; }
            MobMove(ref n, true);
        }
        bool Solid(V2 p, int W, int H)
        {
            int a = (int)(p.x / 16f) - 1, bb = (int)((p.x + W) / 16f) + 2, c = (int)(p.y / 16f) - 1, d = (int)((p.y + H) / 16f) + 2;
            for (int i = a; i < bb; i++) for (int j = c; j < d; j++)
            {
                int k = T(i, j); if (Open(k)) continue; float ty = j * 16; int th = 16; if (k == 2) { ty += 8; th = 8; }
                if (p.x + W > i * 16 && p.x < i * 16 + 16 && p.y + H > ty && p.y < ty + th) return true;
            }
            return false;
        }
        static void Gravity(ref Mob n) { n.v.y += n.wet != 0 ? 0.2f : 0.3f; float t = n.wet != 0 ? 7 : 10; if (n.v.y > t) n.v.y = t; }
        void Slime(ref Mob n, V2 pl)
        {
            bool lava = n.type == LAVASLIME;
            if (n.ai2 > 1) n.ai2--;
            if (n.wet != 0)
            {
                if (n.cy) n.v.y = -2;
                if (n.v.y < 0 && n.ai3 == n.p.x) { n.dir = -n.dir; n.ai2 = 200; }
                if (n.v.y > 0) n.ai3 = n.p.x;
                if (n.v.y > 2) n.v.y *= 0.9f; else if (lava && n.dirY < 0) n.v.y -= 0.8f;
                n.v.y -= 0.5f; if (n.v.y < (lava ? -10 : -4)) n.v.y = lava ? -10 : -4;
                if (n.ai2 == 1) Face(ref n, pl);
            }
            if (n.ai2 == 0) { n.ai0 = -100; n.ai2 = 1; Face(ref n, pl); }
            if (n.v.y == 0)
            {
                if (n.cy && n.old.y != 0 && Solid(n.p, n.w, n.h)) n.p.x -= n.v.x + n.dir;
                if (n.ai3 == n.p.x) { n.dir = -n.dir; n.ai2 = 200; }
                n.ai3 = 0; n.v.x *= 0.8f; if (n.v.x > -0.1 && n.v.x < 0.1) n.v.x = 0;
                n.ai0 += 2; if (lava) n.ai0 += 2;
                int j = n.ai0 >= 0 ? 1 : 0; if (n.ai0 >= -1000 && n.ai0 <= -500) j = 2; if (n.ai0 >= -2000 && n.ai0 <= -1500) j = 3;
                if (j != 0)
                {
                    if (n.ai2 == 1) Face(ref n, pl);
                    if (j == 3) { n.v.y = lava ? -10 : -8; n.v.x += 3 * n.dir; if (lava) n.v.x += 0.5f * n.dir; n.ai0 = -200; n.ai3 = n.p.x; }
                    else { n.v.y = -6; n.v.x += (lava ? 4 : 2) * n.dir; n.ai0 = -120 + (j == 1 ? -1000 : -2000); }
                }
            }
            else if (n.dir == 1 && n.v.x < 3 || n.dir == -1 && n.v.x > -3)
            {
                if (n.cx && Math.Abs(n.v.x) == 0.2f) n.p.x -= 1.4f * n.dir;
                if (n.cy && n.old.y != 0 && Solid(n.p, n.w, n.h)) n.p.x -= n.v.x + n.dir;
                if (n.dir == -1 && n.v.x < 0.01 || n.dir == 1 && n.v.x > -0.01) n.v.x += 0.2f * n.dir; else n.v.x *= 0.93f;
            }
            Gravity(ref n); MobMove(ref n, false);
        }
        int Imp(ref Mob n, V2 pl)
        {
            int z = 0; Face(ref n, pl); n.v.x *= 0.93f; if (n.v.x > -0.1 && n.v.x < 0.1) n.v.x = 0;
            if (n.ai0 == 0) n.ai0 = 500;
            if (n.ai2 != 0 && n.ai3 != 0) { n.p.x = n.ai2 * 16 - n.w / 2 + 8; n.p.y = n.ai3 * 16 - n.h; n.v.x = n.v.y = 0; n.ai2 = n.ai3 = 0; }
            n.ai0++; if (n.ai0 == 100 || n.ai0 == 200 || n.ai0 == 300) n.ai1 = 30;
            if (n.ai0 >= 650) { n.ai0 = 1; z = 2; }
            if (n.ai1 > 0) { n.ai1--; if (n.ai1 == 25) z = 1; }
            Gravity(ref n); MobMove(ref n, false); return z;
        }

        /// <summary>What walks: zombies, skeletons, spiders on the ground, and the antlion chargers. Towards the player, over what is in the way.</summary>
        void Walker(ref Mob n, V2 pl)
        {
            bool below = pl.y + PH == n.p.y + n.h; if (below) n.dirY = -1;
            if (n.v.y == 0 && (n.v.x > 0 && n.dir < 0 || n.v.x < 0 && n.dir > 0) || n.p.x == n.wasX || n.ai3 >= 60) n.ai3++; else if (Math.Abs(n.v.x) > 0.9 && n.ai3 > 0) n.ai3--;
            if (n.ai3 > 600 || Touch(pl, PW, PH, n.p, n.w, n.h)) n.ai3 = 0;
            n.wasX = n.p.x;
            if (n.ai3 < 60) { Face(ref n, pl); if (n.dirY > 0 && pl.y + PH / 2 <= n.p.y + n.h) n.dirY = -1; }
            else if (n.v.x == 0) { if (n.v.y == 0 && ++n.ai0 >= 2) { n.dir = -n.dir; n.ai0 = 0; } } else n.ai0 = 0;
            float cx = n.p.x + n.w / 2;
            if (n.type == CHARGER)
            {
                float top = 2.5f, slow = 10f, a = Math.Abs(n.v.x), g = n.wet != 0 ? 0.2f : 0.3f; if (a > 2.75f) { top = 3.5f; slow = 90f; } else if (a > 2.25) { top = 3f; slow = 70f; }
                if (Math.Abs(n.v.y) < 0.5 && (n.v.x > 0 && n.dir < 0 || n.v.x < 0 && n.dir > 0)) { n.v.x *= 0.95f; n.v.y *= 0.95f; }
                if (Math.Abs(n.v.y) > g) slow *= 3f;
                if (n.v.x <= 0 && n.dir < 0) n.v.x = (n.v.x * slow - top) / (slow + 1f); else if (n.v.x >= 0 && n.dir > 0) n.v.x = (n.v.x * slow + top) / (slow + 1f);
                else if (Math.Abs(cx - pl.x - PW / 2) > 20f && Math.Abs(n.v.y) <= g) n.v.x = n.v.x * 0.99f + n.dir * 0.025f;
            }
            else if (n.v.x < -n.top || n.v.x > n.top) { if (n.v.y == 0) { n.v.x *= 0.8f; n.v.y *= 0.8f; } }
            else if (n.v.x < n.top && n.dir == 1) n.v.x = Math.Min(n.top, n.v.x + 0.07f);
            else if (n.v.x > -n.top && n.dir == -1) n.v.x = Math.Max(-n.top, n.v.x - 0.07f);
            bool floor = false;
            if (n.v.y == 0)
            {
                int y2 = (int)(n.p.y + n.h + 7f) / 16, y3 = (int)(n.p.y - 9f) / 16;
                for (int x = (int)(n.p.x + 8f) / 16; x <= (int)(n.p.x + n.w - 8f) / 16; x++) { if (T(x, y3) != 0) { floor = false; break; } if (T(x, y2) != 0) floor = true; }
            }
            if (n.v.y >= 0) StepUp(ref n.p, n.v, n.w, n.h);
            if (floor)
            {
                int x = (int)((n.p.x + n.w / 2 + (n.wide ? n.w / 2 + 16 : 15) * n.dir) / 16f), y = (int)((n.p.y + n.h - 15f) / 16f);
                if (n.v.x < 0 && n.dir == -1 || n.v.x > 0 && n.dir == 1)
                {
                    int t0 = T(x, y), sl = Slope(t0);
                    if (n.h >= 32 && T(x, y - 2) != 0) n.v.y = T(x, y - 3) != 0 ? -8 : -7;
                    else if (T(x, y - 1) != 0) n.v.y = -6;
                    else if (n.p.y + n.h - y * 16 > 20f && t0 != 0 && sl != 1 && sl != 2) n.v.y = -5;
                    else if (n.dirY < 0 && T(x, y + 1) == 0 && T(x + n.dir, y + 1) == 0) { n.v.y = -8; n.v.x *= 1.5f; }
                }
            }
            Gravity(ref n); MobMove(ref n, false);
        }

        static int Harm(float damage, int defense, float roll) { float d = MathF.Round(damage * roll, MidpointRounding.AwayFromZero) - defense * 0.5f; return d < 1 ? 1 : (int)d; }
        static void Strike(ref Mob n, int damage, float knock, int dir)
        {
            n.life -= damage; knock *= n.resist; if (knock <= 0) return;
            if (knock > 8) knock = 8 + (knock - 8) * 0.9f; bool fly = n.type == HELLBAT || n.type == DEMON || n.type == EYE || n.type == CRAWLER;
            if (damage * 10 > n.lifeMax)
            {
                if (dir < 0 && n.v.x > -knock) { if (n.v.x > 0) n.v.x -= knock; n.v.x -= knock; if (n.v.x < -knock) n.v.x = -knock; }
                else if (dir > 0 && n.v.x < knock) { if (n.v.x < 0) n.v.x += knock; n.v.x += knock; if (n.v.x > knock) n.v.x = knock; }
                float up = knock * (fly ? -0.5f : -0.75f); if (n.v.y > up) { n.v.y += up; if (n.v.y < up) n.v.y = up; }
            }
            else { n.v.y = -knock * (fly ? 0.5f : 0.75f) * n.resist; n.v.x = knock * dir * n.resist; }
        }
        static bool Touch(V2 a, int W, int H, V2 c, int W2, int H2) { int x = (int)a.x, y = (int)a.y, u = (int)c.x, v = (int)c.y; return x < u + W2 && u < x + W && y < v + H2 && v < y + H; }
        bool ShotMove(ref Shot z)
        {
            if (z.type == BALL || z.type == DRIFT) { z.p.x += z.v.x; z.p.y += z.v.y; return true; }
            if (z.type == BOULDER) return Roll(ref z);
            z.age++; int W = z.w, H = z.h;
            if (z.type == SICKLE) { if (z.age >= 30) { if (z.age < 100) { z.v.x *= 1.06f; z.v.y *= 1.06f; } else z.age = 200; } W -= 36; H -= 36; }
            else { if (z.age >= 15) { z.age = 15; z.v.y += 0.1f; } if (z.v.y > 16) z.v.y = 16; }
            var c = new V2(z.p.x + z.w * 0.5f - W * 0.5f, z.p.y + z.h * 0.5f - H * 0.5f); V2 was = z.v, v = Collide(c, was, W, H, true, true, out _);
            z.v = v; if (v.x != was.x || v.y != was.y) return z.on = false;
            float slow = WetIn(z.p, z.w, z.h) != 0 ? 0.5f : 1f; z.p.x += v.x * slow; z.p.y += v.y * slow; return true;
        }
        bool Rock(int x, int y) { int k = T(x, y); return k != 0 && !Plat(k); }
        /// <summary>A boulder, by the game's rules: it drops, bounces a little, picks a side to roll to, gathers speed, and breaks on the first wall.</summary>
        bool Roll(ref Shot z)
        {
            if (z.age != 0 && z.v.y <= 0 && z.v.x == 0)
            {
                int y = (int)(z.p.y / 16); float go = 0;
                for (int far = 8; far <= 40 && go == 0; far += far == 8 ? 16 : 16) { int l = (int)((z.p.x - far) / 16), o = (int)((z.p.x + z.w + far) / 16); if (Rock(l, y) || Rock(l, y + 1)) go = 0.5f; else if (Rock(o, y) || Rock(o, y + 1)) go = -0.5f; }
                z.v.x = go != 0 ? go : (int)((z.p.x + z.w / 2) / 16) % 2 == 0 ? 0.5f : -0.5f;
            }
            z.age = 1; if (z.v.y > 16) z.v.y = 16;
            if (z.v.y <= 6) { if (z.v.x > 0 && z.v.x < 7) z.v.x += 0.05f; if (z.v.x < 0 && z.v.x > -7) z.v.x -= 0.05f; }
            z.v.y += 0.3f; V2 was = z.v, v = Collide(z.p, was, z.w, z.h, true, true, out _); z.v = v;
            if (v.y != was.y && was.y > 5) z.v.y = -was.y * 0.2f;
            if (v.x != was.x) return z.on = false;
            z.p.x += v.x; z.p.y += v.y; return true;
        }
        bool Trap(V2 p)
        {
            for (int i = (int)(p.x / 16); i <= (int)((p.x + PW - 0.1f) / 16); i++) for (int j = (int)(p.y / 16); j <= (int)((p.y + PH - 0.1f) / 16); j++) if (Code(i, j) != 1 && (Code(i, j) & PLATE) != 0) return true;
            return false;
        }
        void Loose(in Shot z) { for (int i = 0; i < shots; i++) if (!s[i].on) { s[i] = z; return; } if (shots < SHOTS) s[shots++] = z; }
        static float Hyp(float x, float y) => MathF.Sqrt(x * x + y * y);

        void Shoot()
        {
            var c = new V2(b.p.x + PW / 2, b.p.y + PH / 2); bool found = false, ball = false; float bd = 1e9f; V2 at = c, go = default;
            for (int i = 0; i < mobs; i++) { ref Mob n = ref q[i]; if (n.life <= 0) continue; float d = Hyp(n.p.x + n.w / 2 - c.x, n.p.y + n.h / 2 - c.y) - n.w * 0.5f, z = d + n.life * 0.5f; if (d < 520 && z < bd && CanHitLine(b.p, PW, PH, n.p, n.w, n.h)) { bd = z; found = true; at = new V2(n.p.x + n.w / 2, n.p.y + n.h / 2); go = n.v; } }
            for (int i = 0; i < shots; i++) { ref Shot n = ref s[i]; if (!n.on || n.type != BALL) continue; float d = Hyp(n.p.x + 8 - c.x, n.p.y + 8 - c.y) - 8, z = d + 0.5f; if (d < 520 && z < bd && CanHitLine(b.p, PW, PH, n.p, 16, 16)) { bd = z; found = ball = true; at = new V2(n.p.x + 8, n.p.y + 8); go = n.v; } }
            if (!found) { use = 2; return; }   // nothing in sight: no need to look again right away
            V2 a = at; float sp = arrowSpeed;
            for (int k = 0; k < 3; k++) { float t = Hyp(a.x - c.x, a.y - c.y) / sp, u = t > 15 ? t - 15 : 0, e = ball ? t : t < 24 ? t : 24; a.x = at.x + go.x * e; a.y = at.y + go.y * e - 0.05f * u * u; }
            float dd = Hyp(a.x - c.x, a.y - c.y); if (dd < 1) dd = 1; float gap = Hyp(at.x - c.x, at.y - c.y);
            if (gap > 100) { V2 w = new V2((a.x - c.x) / dd * sp, (a.y - c.y) / dd * sp), z = c; for (int t = 1; t < 120; t++) { if (t > 15) w.y += 0.1f; z.x += w.x; z.y += w.y; if (Hyp(z.x - c.x, z.y - c.y) > gap - 32) break; if (!Open(T((int)(z.x / 16), (int)(z.y / 16)))) { use = 2; return; } } }
            Loose(new Shot { p = new V2(c.x - 5, c.y - 5), v = new V2((a.x - c.x) / dd * sp, (a.y - c.y) / dd * sp), type = ARROW, on = true, w = 10, h = 10, damage = arrow }); use = useTime;
        }
        void Lose(int d) { life -= d; if (life <= 0) dead = true; }
        void Hurt(int damage) { int d = Harm(damage, def, 0.85f + 0.3f * Unit()); Lose(d); immune = d == 1 ? 20 : 40; rested = 0; }
        /// <summary>
        /// Player.UpdateLifeRegen: life comes back slowly, sooner after a long time without a hit and when standing still. On fire it goes 1 at a time, on hot tiles 5 at a time.
        /// True when hot tiles slow it down this tick.
        /// </summary>
        bool Mend()
        {
            int rate = 0; bool hot = burn > 0; if (fire > 0) { fire--; rate -= 8; rested = 0; } if (hot) { burn--; rate -= 60; rested = 0; }
            if (rested < 3600) rested++; int k = rested < 1800 ? rested / 300 : rested < 2400 ? 6 : rested < 3000 ? 7 : rested < 3600 ? 8 : 9;
            rate += (int)(k * (b.v.x != 0 ? 0.5f : 1.25f) * (max / 400f * 0.85f + 0.15f) + 0.5f); regen += rate;
            while (regen >= 120) { regen -= 120; if (life < max) life++; }
            if (hot) while (regen <= -600) { regen += 600; Lose(5); }
            else while (regen <= -120) { regen += 120; Lose(1); }
            return hot;
        }

        public void Tick(int dir, bool jump)
        {
            if (immune > 0) immune--; if (use > 0) use--; int knock = 0; bool exact = Tune.Ember > 0f, hot = exact && Mend(); if (dead) return;
            if (immune <= 0) for (int i = 0; i < mobs; i++) { ref Mob n = ref q[i]; if (n.life > 0 && Touch(b.p, PW, PH, n.p, n.w, n.h)) { knock = n.p.x + n.w / 2 < b.p.x + PW / 2 ? 1 : -1; Hurt(n.damage); break; } }
            if (immune <= 0) for (int i = 0; i < shots; i++) { ref Shot z = ref s[i]; if (z.on && (z.type == BALL || z.type == DRIFT || z.type == BOULDER) && Touch(b.p, PW, PH, z.p, z.w, z.h)) { knock = z.p.x + z.w / 2 < b.p.x + PW / 2 ? 1 : -1; Hurt(z.damage); if (z.type == BALL && Rnd(3) == 0) fire = 420; break; } }
            float keep = b.maxRun, keep2 = b.accRun, keep3 = b.accel; if (hot) { b.maxRun *= 0.5f; b.accel *= 0.5f; } else if (!exact && burn > 0) { b.maxRun *= 0.5f; b.accRun *= 0.5f; }
            bool air = b.v.y != 0; BodyStep(dir, jump, knock); b.maxRun = keep; b.accRun = keep2; b.accel = keep3;
            if (b.v.y <= 0 || b.wet != 0) { if (air && b.v.y == 0 && b.wet == 0) { int fell = (int)(b.p.y / 16) - (int)(fallY / 16); if (fell > 25) { Lose((fell - 25) * 10); rested = 0; } } fallY = (int)b.p.y; }
            // Setting off a trap: not a hit yet, but it is worth going around.
            if (!sprung && Trap(b.p)) { sprung = true; if (!dead) life = Math.Max(1, life - (int)Tune.Trap); }
            if (lavaCool > 0) lavaCool--;
            if (LavaIn(b.p, PW, PH)) { if (lavaCool <= 0) { Lose(Harm(80, def, 1)); lavaCool = 40; rested = 0; } fire = 420; } else if (b.wet == WATER) fire = 0;
            if (HotTouch(b.p, PW, PH)) burn = 20;
            if (!exact && fire > 0 && fire-- % 15 == 0) Lose(1);
            if (!exact && burn > 0 && burn-- % 2 == 0) Lose(1);
            if (wilds > 0) Roam();
            if (use <= 0 && arrow > 0) Shoot();
            for (int i = 0; i < mobs; i++)
            {
                ref Mob n = ref q[i]; if (n.life <= 0) continue; var c = new V2(b.p.x + PW / 2, b.p.y + PH / 2);
                switch (n.type)
                {
                    case HELLBAT: case DEMON:
                        if (Flyer(ref n, b.p)) { float x = c.x - (n.p.x + n.w * 0.5f) + Rnd(201) - 100, y = c.y - (n.p.y + n.h * 0.5f) + Rnd(201) - 100, d = 0.2f / Hyp(x, y); Loose(new Shot { p = new V2(n.p.x + n.w * 0.5f - 21, n.p.y + n.h * 0.5f - 21), v = new V2(x * d, y * d), type = SICKLE, on = true, w = 43, h = 43, damage = 42 }); }
                        break;
                    case IMP:
                        if (Imp(ref n, b.p) == 1) { var o = new V2(n.p.x + n.w / 2 + n.dir * 8 - 8, n.p.y + 4); float x = c.x - o.x - 8, y = c.y - o.y - 8, d = 5 / Hyp(x, y); Loose(new Shot { p = o, v = new V2(x * d, y * d), type = BALL, on = true, w = 16, h = 16, damage = 30 }); }
                        break;
                    case WALKER: case CHARGER: Walker(ref n, b.p); break;
                    case EYE: Eye(ref n, b.p); break;
                    case CRAWLER: Crawl(ref n, b.p); break;
                    case DRIFT: n.p.x += n.v.x; n.p.y += n.v.y; break;
                    default: Slime(ref n, b.p); break;
                }
            }
            for (int i = 0; i < shots; i++)
            {
                ref Shot z = ref s[i]; if (!z.on || !ShotMove(ref z)) continue;
                if (Math.Abs(z.p.x - b.p.x) > 1200 || Math.Abs(z.p.y - b.p.y) > 900) { z.on = false; continue; }
                if (z.type == ARROW)
                {
                    for (int k = 0; k < shots && z.on; k++) if (s[k].on && s[k].type == BALL && Touch(z.p, 10, 10, s[k].p, 16, 16)) s[k].on = z.on = false;
                    for (int k = 0; k < mobs && z.on; k++)
                    {
                        ref Mob n = ref q[k]; if (n.life <= 0 || !Touch(z.p, 10, 10, n.p, n.w, n.h)) continue;
                        Strike(ref n, Harm(z.damage, n.defense, 0.85f + 0.3f * Unit()), arrowKnock, z.v.x < 0 ? -1 : 1); z.on = false; if (n.type == IMP) n.ai0 = 400;
                    }
                }
                else if (z.type == SICKLE && immune <= 0 && Touch(b.p, PW, PH, z.p, 43, 43)) { Hurt(z.damage); b.v.x = z.v.x < 0 ? -4.5f : 4.5f; b.v.y = -3.5f; }
            }
            tickNo++;
        }
        public bool Outside() { int cx = (int)b.p.x / 16 - m.x0, cy = (int)b.p.y / 16 - m.y0; return cx < 14 || cy < 14 || cx > m.w - 16 || cy > m.h - 16; }
        public int Alive() { int n = 0; for (int i = 0; i < mobs; i++) if (q[i].life > 0) n++; return n; }
    }

    /// <summary>Looks ahead with it: plays out every way to move for a moment and every way to go on, and does what turns out best.</summary>
    public sealed class Foresight
    {
        const int W = 170, H = 124; readonly Mini.Land land = new(); readonly Mini now, trial; int first = 1, second = 1, left; uint count; public float Best;
        public Foresight() { land.t = new ushort[W * H]; land.w = W; land.h = H; now = new Mini(land); trial = new Mini(land); }

        /// <summary>What a tile means for moving: the low four bits are its shape, then water, lava and heat, then how full it is.</summary>
        static ushort Code(int x, int y)
        {
            if (!Grid.InBounds(x, y)) return 1; Tile t = Main.tile[x, y]; int c = 0;
            if (t.HasTile && !t.IsActuated)
            {
                bool solid = Main.tileSolid[t.TileType], top = Main.tileSolidTop[t.TileType];
                if (solid && !top) c = t.IsHalfBlock ? 2 : (int)t.Slope > 0 ? 2 + (int)t.Slope : 1; else if (top && (solid || t.TileFrameY == 0)) c = (int)t.Slope is 1 or 2 ? 7 + (int)t.Slope : 7;
                if (TileID.Sets.TouchDamageHot[t.TileType]) c |= 64; if (Tune.Trap > 0f && t.TileType is TileID.PressurePlates or TileID.LandMine) c |= 128;
            }
            int l = t.LiquidAmount; if (l > 0) c |= (t.LiquidType == LiquidID.Lava ? 32 : 16) | Math.Min(l, 255) << 8;
            return (ushort)c;
        }

        /// <summary>Which of the kinds it can play out, DRIFT for one it only knows to keep going the way it goes.</summary>
        public static int Kind(NPC n) => n.type switch
        {
            NPCID.BlueSlime => 1, NPCID.MotherSlime => 16, NPCID.LavaSlime => 59, NPCID.Demon or NPCID.VoodooDemon => 62, NPCID.FireImp => 24,
            NPCID.Hellbat or NPCID.CaveBat or NPCID.JungleBat or NPCID.GiantBat or NPCID.IceBat or NPCID.SporeBat => 60,
            NPCID.DemonEye or NPCID.CataractEye or NPCID.SleepyEye or NPCID.DialatedEye or NPCID.GreenEye or NPCID.PurpleEye or NPCID.DemonEyeOwl or NPCID.DemonEyeSpaceship => Mini.EYE,
            NPCID.WallCreeperWall or NPCID.JungleCreeperWall or NPCID.DesertScorpionWall => Mini.CRAWLER,
            NPCID.WalkingAntlion or NPCID.GiantWalkingAntlion => Mini.CHARGER, _ when n.aiStyle is 2 or 40 => Mini.DRIFT, _ => Walks(n, out _) ? Mini.WALKER : Mini.DRIFT
        };
        /// <summary>The one that kept it from looking ahead last time it was asked.</summary>
        public static string Stranger = "";
        /// <summary>Is something close, and nothing close that it does not know?</summary>
        public static bool Knows(Player p, float within)
        {
            Stranger = "";
            bool close = false; Vector2 c = p.Center;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.CountsAsACritter) continue; float d = Math.Abs(n.Center.X - c.X) + Math.Abs(n.Center.Y - c.Y); if (d >= 1100f) continue;
                if (n.type != NPCID.BurningSphere && Kind(n) == Mini.DRIFT) { if (n.boss || Tune.PeekWild <= 0f && d < within * 1.3f) { Stranger = n.TypeName; return false; } close |= Tune.PeekWild > 0f && d < within; continue; }
                close |= d < within;
            }
            foreach (Projectile z in Main.ActiveProjectiles)
            {
                if (!z.hostile || z.damage <= 0) continue; float d = Math.Abs(z.Center.X - c.X) + Math.Abs(z.Center.Y - c.Y); if (d >= (Fighter.Rolls(z) ? 900f : within)) continue;
                if (z.type != ProjectileID.DemonSickle && !Fighter.Rolls(z) && Tune.PeekWild <= 0f) { Stranger = z.Name; return false; } close = true;
            }
            return close;
        }
        /// <summary>Does it walk, and how fast at most.</summary>
        public static bool Walks(NPC n, out float top)
        {
            top = 1f; if (n.aiStyle == 2) { top = 2f - n.scale; return true; } if (n.aiStyle == 40) { top = n.type == NPCID.JungleCreeperWall ? 3f : n.type == NPCID.DesertScorpionWall ? 4f : 2f; return true; } if (n.aiStyle != 3) return false; float small = 1f + (1f - n.scale);
            switch (n.type)
            {
                case NPCID.Zombie: case NPCID.ArmedZombie: break;
                case NPCID.BaldZombie: top = 0.95f; break;
                case NPCID.PincushionZombie: top = 1.1f; break; case NPCID.SlimedZombie: top = 0.9f; break; case NPCID.SwampZombie: top = 1.2f; break; case NPCID.TwiggyZombie: top = 0.8f; break; case NPCID.FemaleZombie: top = 0.87f; break;
                case NPCID.Skeleton: top = 1.5f; break;
                case NPCID.ZombieRaincoat: top = 1.05f; break;
                case NPCID.BloodZombie: top = 0.8f * (2.5f - Math.Min(1.5f, Vector2.Distance(Main.LocalPlayer.Center, n.Center) * 0.0025f)); break;
                case NPCID.UndeadViking: case NPCID.FaceMonster: top = 1.5f; return true;
                case NPCID.HeadacheSkeleton: top = 1.1f; break; case NPCID.MisassembledSkeleton: top = 0.9f; break; case NPCID.PantlessSkeleton: top = 1.2f; break;
                case NPCID.WallCreeper: top = 1.5f; return true;
                case NPCID.UndeadMiner: case NPCID.WalkingAntlion: case NPCID.GiantWalkingAntlion: return true;
                default: return false;
            }
            top *= small; return true;
        }

        /// <summary>For the test that checks it: where everything will be after so many ticks if the player stands still.</summary>
        public (int who, float x, float y)[] Guess(int ticks) { Mini f = trial; f.Copy(now, 77); f.arrow = 0; f.life = f.max = 99999; for (int t = 0; t < ticks; t++) { f.immune = 99; f.Tick(0, false); } var r = new (int, float, float)[f.mobs]; for (int i = 0; i < f.mobs; i++) r[i] = (f.q[i].who, f.q[i].p.x, f.q[i].p.y); return r; }

        public void See(Player p, in MoveStats st, int fire, int burn)
        {
            land.x0 = (int)(p.Center.X / 16f) - W / 2; land.y0 = (int)(p.Center.Y / 16f) - H / 2;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) land.t[y * W + x] = Code(land.x0 + x, land.y0 + y);
            Mini f = now; f.b = new Mini.Body { p = new(p.position.X, p.position.Y), v = new(p.velocity.X, p.velocity.Y), jump = p.jump, release = p.releaseJump, stair = p.stairFall, wet = p.wet ? p.lavaWet ? 32 : 16 : 0, maxRun = st.MaxRun, accRun = st.AccRun, accel = st.Accel, slow = st.Slow, jumpSpeed = Player.jumpSpeed, jumpHeight = Player.jumpHeight };
            f.life = p.statLife; f.max = p.statLifeMax2; f.def = (int)p.statDefense; f.immune = p.immune ? p.immuneTime : 0; f.lavaCool = p.hurtCooldowns[4]; f.fire = fire; f.burn = burn; f.rested = (int)p.lifeRegenTime; f.regen = p.lifeRegenCount; if (Tune.Ember > 0f && p.burned) { f.b.maxRun *= 2f; f.b.accel *= 2f; } f.fallY = p.fallStart * 16; f.dead = false; f.use = p.itemAnimation;
            int bow = Pack.BowSlot(p); f.arrow = 0;
            if (bow >= 0) { Item i = p.inventory[bow], a = p.ChooseAmmo(i); if (a != null) { f.arrow = p.GetWeaponDamage(i) + a.damage; f.useTime = i.useAnimation + 1; f.arrowSpeed = i.shootSpeed + a.shootSpeed; f.arrowKnock = i.knockBack + a.knockBack; } }
            f.mobs = f.shots = f.wilds = 0; Vector2 c = p.Center;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.friendly || n.damage <= 0 || n.CountsAsACritter || Math.Abs(n.Center.X - c.X) > 1150f || Math.Abs(n.Center.Y - c.Y) > 800f) continue;
                if (n.type == NPCID.BurningSphere) { if (f.shots < Mini.SHOTS) f.s[f.shots++] = new Mini.Shot { p = new(n.position.X, n.position.Y), v = new(n.velocity.X, n.velocity.Y), type = Mini.BALL, on = true, w = n.width, h = n.height, damage = n.damage }; continue; }
                int kind = Kind(n); if (kind == Mini.DRIFT && Tune.PeekWild > 0f) { if (Math.Abs(n.Center.X - c.X) + Math.Abs(n.Center.Y - c.Y) < 900f) f.Wild(Fighter.Of(n)); continue; }
                if (f.mobs >= Mini.MOBS) continue; Walks(n, out float top);
                f.q[f.mobs++] = new Mini.Mob { p = new(n.position.X, n.position.Y), v = new(n.velocity.X, n.velocity.Y), old = new(n.oldVelocity.X, n.oldVelocity.Y), cx = n.collideX, cy = n.collideY, stair = n.stairFall, dir = n.direction, dirY = n.directionY, w = n.width, h = n.height, life = n.life, lifeMax = n.lifeMax, type = kind, damage = n.damage, defense = n.defense, wet = n.wet ? n.lavaWet ? 32 : 16 : 0, ai0 = n.ai[0], ai1 = n.ai[1], ai2 = n.ai[2], ai3 = n.ai[3], resist = n.knockBackResist, who = n.whoAmI, wasX = n.oldPosition.X, top = top, wide = n.type is NPCID.CaveBat or NPCID.JungleBat or NPCID.GiantBat or NPCID.IceBat or NPCID.SporeBat or NPCID.WallCreeper or NPCID.JungleCreeper or NPCID.WalkingAntlion or NPCID.GiantWalkingAntlion };
            }
            f.Chain();
            foreach (Projectile z in Main.ActiveProjectiles)
            {
                if (f.shots >= Mini.SHOTS) break; if (Math.Abs(z.Center.X - c.X) > 1100f || Math.Abs(z.Center.Y - c.Y) > 800f) continue;
                if (z.hostile && z.damage > 0) f.s[f.shots++] = new Mini.Shot { p = new(z.position.X, z.position.Y), v = new(z.velocity.X, z.velocity.Y), type = z.type == ProjectileID.DemonSickle ? Mini.SICKLE : Fighter.Rolls(z) ? Mini.BOULDER : Mini.DRIFT, on = true, w = z.width, h = z.height, damage = z.damage * 2, age = z.ai[0] };
                else if (z.arrow && z.friendly) f.s[f.shots++] = new Mini.Shot { p = new(z.position.X, z.position.Y), v = new(z.velocity.X, z.velocity.Y), type = Mini.ARROW, on = true, w = z.width, h = z.height, damage = z.damage, age = z.ai[0] };
            }
        }

        float Try(Mini f, int a, int ta, int c, int span, uint seed, int heading, float way, float cut)
        {
            f.Copy(now, seed); int life = f.life; float x = f.b.p.x, per = 1f / Math.Max(1, life), most = heading != 0 ? way * span * 5f / 320f : 0f;
            for (int t = 0; t < span; t++)
            {
                int k = t < ta ? a : c; f.Tick(k % 3 - 1, k >= 3 && (t < ta || t % 40 < 20)); if (f.dead) return 3f + 2f * (span - t) / span;
                if ((life - f.life) * per - most >= cut) return cut + 1f;
                if (f.Outside()) break;
            }
            return (life - f.life) * per + (f.fire > 0 ? 0.05f : 0f) + f.Alive() * 0.02f - heading * way * (f.b.p.x - x) / 320f;
        }

        /// <summary>After See: the best way to move for the next few ticks. heading is where the trip goes, 0 for nowhere.</summary>
        public (int dir, bool jump) Think(int heading, int span, int dice, float way, int turn, int every)
        {
            count++; uint at = count; int f1 = first, l1 = Math.Max(0, left), s1 = second;
            (float cost, int a, int t, int e) Look(Mini f, int c, float best)
            {
                int a, t, e; if (c < 0) { a = f1; t = l1; e = s1; } else { a = c / 6; e = c % 6; t = turn; }
                float sum = 0f; for (int d = 0; d < dice && sum < best * dice; d++) sum += Try(f, a, t, e, span, 1234567u + at * 7919u + (uint)d * 104729u, heading, way, best * dice - sum);
                return (sum / dice + (a != 1 ? 0.001f : 0f), a, t, e);
            }
            // What it was doing anyway first: that is usually good, and everything worse is dropped early. The rest is shared between the cores there are to spare.
            var top = Look(trial, -1, 1e9f); int hands = Workers;
            if (hands <= 1) { for (int c = 0; c < 36; c++) { var z = Look(trial, c, top.cost); if (z.cost < top.cost) top = z; } }
            else
            {
                while (crew.Count < hands) crew.Add(new Mini(land)); var won = new (float cost, int a, int t, int e)[hands]; int next = -1; float bar = top.cost;
                System.Threading.Tasks.Parallel.For(0, hands, h => { var mine = (cost: 1e9f, a: 1, t: 0, e: 1); int from = 99; for (int c; (c = System.Threading.Interlocked.Increment(ref next)) < 36;) { var z = Look(crew[h], c, bar); if (z.cost < mine.cost) { mine = z; from = c; } } won[h] = mine; });
                foreach (var z in won) if (z.cost < top.cost || z.cost == top.cost && z.a * 6 + z.e < top.a * 6 + top.e) top = z;
            }
            float best = top.cost; int ba = top.a, bt = top.t, bc = top.e;
            Best = best; first = ba; second = bc; left = bt - every; int go = bt > 0 ? ba : bc; return (go % 3 - 1, go >= 3);
        }
        /// <summary>After See: the part of its life that carrying on like this would cost, the worst of a few tries.</summary>
        public float Cost(int dir, bool jump, int span, int dice)
        {
            count++; float worst = 0f; int k = dir + 1 + (jump ? 3 : 0);
            for (int d = 0; d < dice; d++)
            {
                Mini f = trial; f.Copy(now, 7654321u + count * 7919u + (uint)d * 104729u); int life = f.life;
                for (int t = 0; t < span && !f.dead && !f.Outside(); t++) f.Tick(k % 3 - 1, k >= 3 && t < 12);
                worst = Math.Max(worst, f.dead ? 3f : (life - f.life) / (float)Math.Max(1, life));
            }
            return worst;
        }
        /// <summary>How many cores may help. Leaves the game its own.</summary>
        public static int Workers = Math.Clamp(Environment.ProcessorCount / 2 - 1, 1, 6);
        readonly List<Mini> crew = new();
        public void Forget() { first = second = 1; left = 0; }
    }
}
