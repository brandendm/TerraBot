using System;
using static System.MathF;

namespace TerraBot.Core
{
    /// <summary>
    /// The practice world of the movement network (brain/move.c and foes.h) inside the mod, number for number: ground, body, hook, monsters, rolling cactus and falling sand. One body each, a few microseconds a tick.
    /// Nothing in it touches the real world. Whoever changes move.c changes this too; the drill "sim" compares the two.
    /// </summary>
    public sealed class Sim
    {
        public const int CW = 220, CH = 150, FAR = 65535, PX = 27, PY = 23, FOES = 5, DARTS = 6, SEEN = 5, AIMS = 4, HAZ = 12, OLD = 46 + PX * PY, MID = OLD + 5 + SEEN * 15 + AIMS * 4, OBS = MID + 32 + 14 + 25 + SEEN * 3 + 7 + 11, EVERY = 4;
        public const int AIR = 0, SOLID = 1, PLAT = 2, HALF = 3, LAVA = 4, WATER = 5, TOP = 6, WEB = 7, SOFT = 8, IRON = 9, SPIKE = 10, THORN = 11, SAND = 12, CACT = 13;
        public const int ROLLER = 1, GRAINS = 2, PRICK = 3; const int WALK = 0, HOP = 1, BAT = 2, GHOST = 3, WORM = 4, ARCHER = 5, CASTER = 6;
        public struct Gear { public float run, acc, js, wup, hr, hs, hp, ds; public int jh, wings, hn, cloud, dd, pick, swing, blocks, life, def, dps, foes; public bool nofall; }
        public readonly record struct Kin(int Way, int W, int H, int Dmg, int Def, int Life, float Kb, float V, float A, bool Hard, int Npc);
        public static readonly Kin[] KIN =
        {
            new(WALK, 18, 40, 55, 28, 260, .4f, 2, .07f, true, 140), new(WALK, 18, 40, 40, 28, 260, .4f, 2, .07f, true, 77), new(WALK, 18, 40, 20, 8, 60, .5f, 1.5f, .07f, false, 21), new(WALK, 18, 40, 40, 30, 370, .4f, 3, .07f, true, 120),
            new(WALK, 32, 31, 65, 34, 270, .3f, 4, .07f, true, 532), new(WALK, 50, 31, 38, 16, 110, .4f, 5, .1f, false, 508), new(WALK, 50, 20, 30, 10, 80, .25f, 2, .07f, false, 164), new(HOP, 52, 26, 65, 26, 220, .3f, 6, 0, true, 174), new(HOP, 24, 18, 14, 4, 45, 1, 2.5f, 0, false, 1),
            new(BAT, 26, 20, 75, 30, 200, .75f, 4, .1f, true, 137), new(BAT, 26, 20, 45, 16, 100, .75f, 4, .1f, true, 93), new(BAT, 22, 18, 13, 2, 16, .8f, 4, .1f, false, 49), new(BAT, 24, 19, 35, 8, 46, .8f, 4, .1f, false, 60), new(GHOST, 24, 44, 65, 16, 160, .7f, 2.5f, .1f, true, 82),
            new(GHOST, 24, 62, 65, 18, 240, .7f, 2.2f, .1f, true, 182), new(WORM, 34, 34, 58, 18, 500, 0, 10, .2f, true, 510), new(WORM, 22, 22, 20, 4, 90, 0, 7, .1f, false, 10), new(ARCHER, 18, 40, 45, 14, 210, .55f, 1, .07f, true, 110), new(CASTER, 18, 40, 30, 16, 70, .5f, 0, 0, false, 24),
        };
        public struct Foe { public bool on, cx; public int kin, dir, t, stuck, cy; public float x, y, vx, vy, life, dmg, v; }
        public struct Dart { public bool on; public int t; public float x, y, vx, vy, dmg, g; }
        public struct Haz { public bool on; public int kind, n, t; public float x, y, vx, vy; }

        uint r; public int t, limit, gx, gy, d0, best, blocks, cool, life, kills, over; int jump, wing, clouds, face, delay, dug, harm, safe, heal, next, idle, smother, shot; bool was, ground, dashing; public float x, y, vx, vy, sx, sy; float hvx, hvy, fall, ax, ay, bx, by;
        public readonly int[] hs = new int[3]; public readonly float[] hx = new float[3], hy = new float[3]; public Gear g; public readonly Foe[] f = new Foe[FOES]; public readonly Dart[] q = new Dart[DARTS]; public readonly Haz[] z = new Haz[HAZ]; public readonly byte[] t0 = new byte[CW * CH]; ushort[] d;
        /// <summary>What ended it: lava, a monster and so on, for the page.</summary>
        public string End = ""; string hurt = ""; int hitby, lifeWas, wasNear;
        /// <summary>The marks it gets, exactly as in practice: coming nearer, time, wounds, standing about, how it ended.</summary>
        public float Near, Time, Pain, Lazy, Last; public float Score => Near + Time + Pain + Lazy + Last; public float Ouch;
        public bool Hooked => hs[0] != 0 || hs[1] != 0 || hs[2] != 0; public bool Flying => shot != 0; public int Face => face;
        /// <summary>Cacti come loose now and then, as by somebody's stray arrow.</summary>
        public bool Loosen;

        uint Rnd() { r ^= r << 13; r ^= r >> 17; r ^= r << 5; return r; }
        float U() => (Rnd() & 0xffffff) / 16777216f;
        int R(int a, int b) => a + (int)(U() * (b - a + 1));
        static int Fl(float v) => (int)Floor(v);
        int At(int i, int j) => i < 1 || j < 1 || i >= CW - 1 || j >= CH - 1 ? SOLID : t0[j * CW + i];
        static bool Hurts(int k) => k is SPIKE or THORN or CACT; static bool Full(int k) => k is SOLID or SOFT or IRON or SPIKE or SAND or CACT; static bool Hard(int k) => Full(k) || k is HALF or TOP; static bool Digs(int k) => k is SOLID or SOFT or SAND or HALF or TOP;

        // ---- the way to the goal, shared by everybody who goes there ----
        static int Work(in Gear g, int k) { if (!Hard(k)) return k == LAVA ? -1 : 0; if (g.pick == 0 || k is IRON or SPIKE or CACT) return -1; int p = k is SOFT or SAND ? g.pick * 2 : g.pick; return (99 / p + 1) * g.swing + (k == SAND ? 15 : 0); }
        static bool Room(byte[] t0, int x, int y) { for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { int k = Of(t0, x + i, y + j); if (Full(k) || k is TOP or LAVA || k == HALF && j < 2) return false; } return true; }
        static int Of(byte[] t0, int i, int j) => i < 1 || j < 1 || i >= CW - 1 || j >= CH - 1 ? SOLID : t0[j * CW + i];
        public static bool Stand(byte[] t0, int x, int y) { if (!Room(t0, x, y)) return false; int a = Of(t0, x, y + 3), b = Of(t0, x + 1, y + 3); return Full(a) || a is PLAT or HALF || Full(b) || b is PLAT or HALF; }
        static readonly int[] DX = { 1, -1, 0, 0 }, DY = { 0, 0, 1, -1 };
        public static ushort[] Flood(byte[] t0, int gx, int gy, in Gear g)
        {
            const int RING = 512; var d = new ushort[CW * CH]; Array.Fill(d, (ushort)FAR); var nxt = new int[4 * CW * CH + 1]; var who = new int[4 * CW * CH + 1]; var head = new int[RING]; Array.Fill(head, -1); var done = new bool[CW * CH]; var hot = new bool[CW * CH]; int e_ = 0, left = 1, up = g.hr == 0 && g.wings == 0 ? 3 : 0, s = gy * CW + gx; d[s] = 0; who[0] = s; nxt[0] = -1; head[0] = e_++;
            int Dig(int x, int y, int k) => Hard(k) && (Of(t0, x, y - 1) == LAVA || Of(t0, x - 1, y) == LAVA || Of(t0, x + 1, y) == LAVA) ? -1 : 0;
            for (int y = 1; y < CH - 1; y++) for (int x = 1; x < CW - 1; x++)
            {
                int k = t0[y * CW + x]; if (k == LAVA && !(t0[(y - 1) * CW + x] == LAVA && t0[y * CW + x - 1] == LAVA && t0[y * CW + x + 1] == LAVA)) for (int j = Math.Max(0, y - 6); j <= y + 1; j++) for (int i = Math.Max(0, x - 3); i <= x + 2 && i < CW; i++) hot[j * CW + i] = true;
                if (Hurts(k)) for (int j = Math.Max(0, y - 3); j <= y + 1; j++) for (int i = Math.Max(0, x - 2); i <= x + 1 && i < CW; i++) hot[j * CW + i] = true;
            }
            for (int at = 0; left > 0; at++) while (head[at % RING] is int e && e >= 0)
            {
                int c = who[e]; head[at % RING] = nxt[e]; left--; if (done[c] || d[c] != at) continue; done[c] = true; int x = c % CW, y = c / CW;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + DX[k], ny = y + DY[k], n = ny * CW + nx; if (nx < 1 || ny < 1 || nx >= CW - 2 || ny >= CH - 3 || done[n]) continue; int cost = hot[n] ? 9 : 1; bool no = false; if (k == 2) cost += up;
                    if (k < 2) { int X = k == 0 ? x : x + 1; for (int j = 0; j < 3; j++) { int q = Of(t0, X, y + j), w = q == HALF && j == 2 ? 0 : Dig(X, y + j, q) < 0 ? -1 : Work(g, q); if (w < 0) { no = true; break; } cost += (w + 4) / 5; } }
                    else { int Y = k == 2 ? y : y + 2; for (int i = 0; i < 2; i++) { int q = Of(t0, x + i, Y), w = q == HALF && k == 3 ? 0 : Dig(x + i, Y, q) < 0 ? -1 : Work(g, q); if (w < 0) { no = true; break; } cost += (w + 4) / 5; } }
                    if (no || at + cost >= FAR) continue; if (cost >= RING) cost = RING - 1; if (g.pick == 0 && !Room(t0, nx, ny)) continue; if (at + cost < d[n]) { d[n] = (ushort)(at + cost); int h = (at + cost) % RING; who[e_] = n; nxt[e_] = head[h]; head[h] = e_++; left++; }
                }
            }
            return d;
        }

        /// <summary>A new body at a start, with a goal and a map. Places in tiles of this piece of ground; the top left of somebody two wide and three high.</summary>
        public void Begin(byte[] land, ushort[] way, in Gear gear, int fromX, int fromY, int toX, int toY, uint seed)
        {
            Buffer.BlockCopy(land, 0, t0, 0, t0.Length); d = way; g = gear; gx = toX; gy = toY; x = fromX * 16 + 6; y = (fromY + 3) * 16 - 42; d0 = d[fromY * CW + fromX]; r = seed | 1;
            Array.Clear(z); Array.Clear(f); Array.Clear(q); Array.Clear(hs); smother = idle = 0; ax = bx = x; ay = by = y; best = d0; vx = vy = 0; t = jump = delay = over = 0; was = ground = dashing = false; life = g.life > 0 ? g.life : 200; safe = heal = kills = 0; next = R(0, 200); wing = g.wings; clouds = g.cloud; face = 1; shot = 0; blocks = g.blocks; cool = 0; dug = -1; harm = 0; fall = y; limit = 60 * (12 + d0 / 5); End = hurt = ""; Near = Time = Pain = Lazy = Last = Ouch = 0; hitby = 0;
        }

        // ---- the game's rules ----
        void Box(float X, float Y, float W, float H, ref float VX, ref float VY, bool down)
        {
            float vx = VX, vy = VY, rx = vx, ry = vy, nx = X + vx, ny = Y + vy; int a = -1, b = -1, c = -1, e = -1, x1 = Fl(X / 16) - 2, x2 = Fl((X + W) / 16) + 3, y1 = Fl(Y / 16) - 2, y2 = Fl((Y + H) / 16) + 3;
            for (int i = x1; i < x2; i++) for (int j = y1; j < y2; j++)
            {
                int k = At(i, j); if (!Hard(k) && k != PLAT) continue; float tx = i * 16, ty = j * 16, h = 16; if (k == HALF) { ty += 8; h = 8; } if (k == TOP) h = 8;
                if (!(nx + W > tx && nx < tx + 16 && ny + H > ty && ny < ty + h)) continue; bool top = k == PLAT;
                if (Y + H <= ty) { if (top && down) continue; c = i; e = j; if (h < 16) e++; if (c != a) ry = ty - (Y + H); }
                else if (top) continue;
                else if (X + W <= tx) { a = i; b = j; if (b != e) rx = tx - (X + W); if (c == a) ry = vy; }
                else if (X >= tx + 16) { a = i; b = j; if (b != e) rx = tx + 16 - X; if (c == a) ry = vy; }
                else if (Y >= ty + h) { c = i; e = j; ry = ty + h - Y + .01f; if (e == b) rx = vx; }
            }
            VX = rx; VY = ry;
        }
        bool Wall(int i, int j) => Hard(At(i, j));
        bool Sight(float x, float y, float X, float Y) { float dx = X - x, dy = Y - y, n = Max(Abs(dx), Abs(dy)) / 8 + 1; for (int i = 1; i < (int)n; i++) if (Hard(At(Fl((x + dx * i / n) / 16), Fl((y + dy * i / n) / 16)))) return false; return true; }
        bool Thorny(float x, float y, float X, float Y) { float dx = X - x, dy = Y - y, n = Sqrt(dx * dx + dy * dy) + .01f; dx /= n; dy /= n; for (int s = 1; s < 100; s++) { int k = At(Fl((x + dx * s * 8) / 16), Fl((y + dy * s * 8) / 16)); if (k == CACT) return true; if (Hard(k)) return false; } return false; }
        void Wound(float dmg, int dir, bool knock, string by) { if (safe > 0) return; int k = Math.Max(1, (int)(dmg * (.85f + .3f * U()) - g.def * .5f)); life -= k; hitby += k; safe = 40; hurt = by; if (knock && !Hooked) { vx = 4.5f * dir; vy = -3.5f; jump = 0; } }
        void Shot(ref Foe o, float speed, float grav) { ref readonly Kin k = ref KIN[o.kin]; float X = o.x + k.W / 2f, Y = o.y + k.H / 2f, dx = x + 10 - X, dy = y + 21 - Y, n = Sqrt(dx * dx + dy * dy) + .01f; dy -= grav * n / speed * n / speed * .5f; n = Sqrt(dx * dx + dy * dy) + .01f; for (int i = 0; i < DARTS; i++) if (!q[i].on) { q[i] = new Dart { on = true, x = X, y = Y, vx = dx / n * speed, vy = dy / n * speed, dmg = o.dmg * .8f, g = grav }; return; } }
        void Come()
        {
            for (int i = 0; i < FOES; i++) if (!f[i].on) for (int k = 0; k < 30; k++)
            {
                bool hard = g.foes >= 10; int kin = R(0, KIN.Length - 1); if (KIN[kin].Hard && !hard) continue; int dx = R(-60, 60), dy = R(-35, 35); if (Math.Abs(dx) < 28 && Math.Abs(dy) < 20) continue; int X = (int)(x / 16) + dx, Y = (int)(y / 16) + dy; if (X < 4 || Y < 4 || X >= CW - 6 || Y >= CH - 6) continue; int w = KIN[kin].Way;
                if (!(w is GHOST or WORM || At(X, Y) == AIR && At(X + 1, Y) == AIR && At(X, Y + 1) == AIR && At(X + 1, Y + 1) == AIR && At(X, Y + 2) == AIR && At(X + 1, Y + 2) == AIR)) continue;
                if (w is not (GHOST or WORM or BAT)) { int s = 0; while (s < 12 && !Wall(X, Y + 3 + s) && At(X, Y + 3 + s) != PLAT) s++; if (s == 12) continue; Y += s; if (At(X, Y + 2) != AIR) continue; }
                float v = .75f + .5f * U(); var o = new Foe { on = true, kin = kin, dir = 1, t = R(0, 60), x = X * 16, y = (Y + 3) * 16 - KIN[kin].H - .1f, v = KIN[kin].V * v }; o.life = KIN[kin].Life * (.75f + .5f * U()); o.dmg = KIN[kin].Dmg * (.75f + .5f * U()); f[i] = o; return;
            }
        }
        void Foes(bool shoot)
        {
            if (g.foes == 0) return; int cap = g.foes % 10, n = 0; for (int i = 0; i < FOES; i++) if (f[i].on) n++; if (--next <= 0) { if (n < cap) Come(); next = R(150, 700); }
            if (heal > 0) heal--; else if (life < g.life * .4f) { life = Math.Min(g.life, life + 100); heal = 3600; } if (t % 30 == 0 && life < g.life) life++;
            float px = x + 10, py = y + 21, near = 640; int aim = -1;
            for (int i = 0; i < FOES; i++)
            {
                ref Foe o = ref f[i]; if (!o.on) continue; ref readonly Kin k = ref KIN[o.kin]; int w = k.Way, W = k.W, H = k.H; float fx = o.x + W / 2f, fy = o.y + H / 2f, dx = px - fx, dy = py - fy, dist = Sqrt(dx * dx + dy * dy), a = k.A; if (dist > 1700) { o.on = false; continue; } int dir = dx < 0 ? -1 : 1, dv = dy < 0 ? -1 : 1; bool ground = o.cy == 1; o.t++;
                if (w is WALK or ARCHER or CASTER)
                {
                    bool stop = w == CASTER; if (w == ARCHER && dist < 700 && Sight(fx, fy, px, py)) { stop = true; o.vx *= .9f; if (o.t % 90 == 30) Shot(ref o, 11, .1f); } if (w == CASTER) { o.vx *= .9f; if (o.t % 110 == 60 && dist < 800) Shot(ref o, 6, 0); if (o.t > 650) { o.on = false; continue; } }
                    if (o.t % 60 == 0 || o.stuck == 0) o.dir = dir; if (!stop) { if (o.vx * o.dir > o.v) { if (ground) o.vx *= .8f; } else { o.vx += a * o.dir; if (o.vx * o.dir > o.v) o.vx = o.v * o.dir; } }
                    if (ground && !stop) { int X = Fl((o.x + W / 2 + (W / 2 + 15) * o.dir) / 16), Y = Fl((o.y + H - 15) / 16); if (Wall(X, Y - 2)) o.vy = Wall(X, Y - 3) ? -8 : -7; else if (Wall(X, Y - 1)) o.vy = -6; else if (Wall(X, Y) && o.cx) o.vy = -5; else if (dy < -20 && !Wall(X, Y + 1) && !Wall(X + o.dir, Y + 1)) { o.vy = -8; o.vx *= 1.5f; } if (o.cx) { if (++o.stuck > 90) { o.dir = -o.dir; o.stuck = -120; } } else if (o.stuck > 0) o.stuck = 0; } if (o.stuck < 0) o.stuck++;
                }
                else if (w == HOP) { if (ground) { o.vx *= .8f; if (o.t > 45) { o.t = R(0, 20); o.vx = o.v * dir; o.vy = -6 - 3 * U(); } } }
                else if (w == BAT) { if (o.cx) { o.vx *= -.5f; if (Abs(o.vx) < 2) o.vx = 2 * -o.dir; } if (o.cy != 0) o.vy = o.cy == 1 ? -1.2f : 1.2f; o.dir = dir; if (o.vx * dir < o.v) o.vx += dir * (o.vx * dir < 0 ? .27f : .2f); if (o.vy * dv < 1.5f) o.vy += dv * .08f; if (o.t % 400 > 330) { o.vy -= .15f * dv; o.vx -= .2f * dir; } }
                else if (w == GHOST) { if (o.vx * dir < o.v) o.vx += dir * a; if (o.vy * dv < o.v * .75f) o.vy += dv * a * .5f; }
                else if (!Wall(Fl(fx / 16), Fl(fy / 16))) { o.vy += .11f; if (o.vy > o.v) o.vy = o.v; if (Abs(o.vx) + Abs(o.vy) < o.v * .4f) o.vx += o.vx < 0 ? -a * 1.1f : a * 1.1f; }
                else { float s = o.v / (dist + .1f), tx = dx * s, ty = dy * s; o.vx += o.vx < tx ? a : -a; o.vy += o.vy < ty ? a : -a; }
                if (w is GHOST or WORM) { o.x += o.vx; o.y += o.vy; }
                else { if (w != BAT) { o.vy += .3f; if (o.vy > 10) o.vy = 10; } float vx = o.vx, vy = o.vy; Box(o.x, o.y, W, H, ref vx, ref vy, w != BAT && dy > 24); o.cx = vx != o.vx; o.cy = vy != o.vy ? o.vy > 0 ? 1 : 2 : 0; o.x += vx; o.y += vy; if (!o.cx || w != BAT) o.vx = vx; if (o.cy == 0 || w != BAT) o.vy = o.cy == 1 ? 0 : vy; }
                if (x < o.x + W && x + 20 > o.x && y < o.y + H && y + 42 > o.y) Wound(o.dmg, dir, true, "a monster");
                if (dist < near && Sight(px, py, fx, fy)) { near = dist; aim = i; }
            }
            for (int i = 0; i < DARTS; i++) { ref Dart o = ref q[i]; if (!o.on) continue; o.vy += o.g; o.x += o.vx; o.y += o.vy; if (++o.t > 300 || o.g > 0 && Wall(Fl(o.x / 16), Fl(o.y / 16))) { o.on = false; continue; } if (o.x > x - 5 && o.x < x + 25 && o.y > y - 5 && o.y < y + 47) { Wound(o.dmg, o.vx < 0 ? -1 : 1, true, "a shot"); o.on = false; } }
            if (shoot && aim >= 0 && t % 20 == 0) { ref Foe o = ref f[aim]; ref readonly Kin k = ref KIN[o.kin]; if (!Thorny(px, py, o.x + k.W / 2f, o.y + k.H / 2f) && U() < .67f) { float hit = Max(1, g.dps / 3f * 1.5f - k.Def * .5f); o.life -= hit; if (o.life <= 0) { o.on = false; kills++; } else if (k.Kb > 0) { int s = o.x > x ? 1 : -1; o.vx = 4 * k.Kb * s; o.vy = -2.5f * k.Kb; o.cy = 0; } } }
        }
        bool Clear(float X, float Y) { for (int i = Fl(X / 16); i <= Fl((X + 19.9f) / 16); i++) for (int j = Fl(Y / 16); j <= Fl((Y + 41.9f) / 16); j++) { int k = At(i, j); if (Full(k) || k == HALF && Y + 41.9f > j * 16 + 8 || k == TOP && Y < j * 16 + 8) return false; } return true; }
        bool Touches(int what) { for (int i = Fl(x / 16); i <= Fl((x + 19) / 16); i++) for (int j = Fl((y + 4) / 16); j <= Fl((y + 38) / 16); j++) if (At(i, j) == what) return true; return false; }
        void Unhook() => hs[0] = hs[1] = hs[2] = 0;
        void Add(int kind, int n, float X, float Y, float VX, float VY) { int b = 0; for (int i = 0; i < HAZ; i++) { if (!z[i].on) { b = i; break; } if (z[i].t > z[b].t) b = i; } z[b] = new Haz { on = true, kind = kind, n = n, x = X, y = Y, vx = VX, vy = VY }; }
        void Loose(int X, int Y) { for (int oy = Y - 1; oy <= Y; oy++) for (int ox = X - 1; ox <= X; ox++) if (ox > 1 && oy > 1 && ox < CW - 3 && oy < CH - 3) { int c = oy * CW + ox; if (t0[c] == CACT && t0[c + 1] == CACT && t0[c + CW] == CACT && t0[c + CW + 1] == CACT) { t0[c] = t0[c + 1] = t0[c + CW] = t0[c + CW + 1] = AIR; Add(ROLLER, 0, ox * 16 + 15.5f, oy * 16 + 16, 0, 0); return; } } }
        void Settle(int X, int Y)
        {
            for (int i = X - 1; i <= X + 1; i++) for (int j = Y + 1; j >= Y - 1; j--)
            {
                int k = At(i, j), under = At(i, j + 1); if (i < 2 || j < 2 || i >= CW - 2 || j >= CH - 2) continue; if (k == CACT && !Hard(under) && under != PLAT) { int o = At(i - 1, j) == CACT ? -1 : 1, v = At(i + o, j + 1); if (!Hard(v) && v != PLAT) Loose(i, j); continue; }
                if (k != SAND || Hard(under) || under == PLAT) continue; int n = 0; while (j - n > 1 && At(i, j - n) == SAND) { t0[(j - n) * CW + i] = AIR; n++; } Add(GRAINS, n, i * 16 + 8, j * 16 + 8, 0, .41f); if (At(i, j - n) == CACT) Settle(i, j - n + 1);
            }
        }
        void Swung(int side) { int l = Fl(x / 16), top = Fl(y / 16), dir = side != 0 ? side : face; for (int k = 1; k <= 2; k++) for (int j = top - 1; j <= top + 3; j++) { int i = dir < 0 ? l - k : l + 1 + k; if (At(i, j) == CACT) { Loose(i, j); return; } } }
        void Burst(float X, float Y) { for (int k = R(3, 5); k > 0; k--) { float a = U() * 6.283f, s = Sin(a) * 2; Add(PRICK, 0, X, Y, Cos(a) * 2, s > 0 ? -.7f * s : s); } }
        void Hazards()
        {
            if (Loosen && t % 90 == 0 && U() < .25f) { int cx = (int)(x / 16), cy = (int)(y / 16); for (int k = 0; k < 60; k++) { int X = cx + R(-28, 28), Y = cy + R(-16, 10); if (At(X, Y) == CACT) { Loose(X, Y); break; } } }
            for (int i = 0; i < HAZ; i++)
            {
                ref Haz h = ref z[i]; if (!h.on) continue; h.t++; float dmg, l = h.x, rr = h.x, a = h.y, b = h.y; string what;
                if (h.kind == ROLLER)
                {
                    if (h.t > 1 && h.vy <= 0 && h.vx == 0) { int X = Fl(h.x / 16), Y = Fl((h.y - 15.5f) / 16), go = 0; for (int k = 2; k <= 4 && go == 0; k++) { if (Wall(X - k, Y) || Wall(X - k, Y + 1)) go = 1; else if (Wall(X + k, Y) || Wall(X + k, Y + 1)) go = -1; } h.vx = .5f * (go != 0 ? go : X % 2 != 0 ? -1 : 1); }
                    if (h.vy <= 6 && h.vx != 0 && Abs(h.vx) < 7) h.vx += h.vx > 0 ? .05f : -.05f; h.vy += .3f; if (h.vy > 16) h.vy = 16; float vx = h.vx, vy = h.vy; Box(h.x - 15.5f, h.y - 15.5f, 31, 31, ref vx, ref vy, true); h.x += vx; h.y += vy;
                    if (vx != h.vx && h.t > 2) { h.on = false; Burst(h.x, h.y); continue; } if (vy != h.vy) { if (h.vy > 5) { h.vy *= -.65f; Burst(h.x, h.y); if (!h.on || h.kind != ROLLER) continue; } else h.vy = 0; } if (h.t > 1500) h.on = false; dmg = 70; l -= 15.5f; rr += 15.5f; a -= 15.5f; b += 15.5f; what = "a rolling cactus";
                }
                else if (h.kind == PRICK) { h.vy += .18f; h.x += h.vx * 1.5f; h.y += h.vy * 1.5f; if (h.t > 100 || Wall(Fl(h.x / 16), Fl(h.y / 16))) { h.on = false; continue; } dmg = 60; l -= 5; rr += 5; a -= 5; b += 5; what = "a cactus spike"; }
                else
                {
                    h.vy += .41f; if (h.vy > 10) h.vy = 10; h.y += h.vy; int X = Fl(h.x / 16), Y = Fl(h.y / 16); if (Y > CH - 3) { h.on = false; continue; } dmg = 20; l -= 7; rr += 7; a -= h.n * 16 - 8; b += 7; what = "falling sand";
                    if (Hard(At(X, Y + 1)) && h.y >= Y * 16 + 6) { for (int k = 0; k < h.n && Y - k > 1; k++) { ref byte c = ref t0[(Y - k) * CW + X]; if (c is AIR or WATER or WEB or THORN) c = SAND; } h.on = false; }
                }
                if (x < rr && x + 20 > l && y < b && y + 42 > a) Wound(dmg, h.vx < 0 ? -1 : 1, h.kind != GRAINS, what);
            }
            bool buried = false; for (int i = Fl((x + 2) / 16); i <= Fl((x + 18) / 16); i++) for (int j = Fl((y + 2) / 16); j <= Fl((y + 39) / 16); j++) buried |= At(i, j) == SAND; smother = buried ? smother + 1 : 0; if (smother > 5 && smother % 15 == 0) { life -= 5; hitby += 5; hurt = "falling sand"; }
        }
        bool Reach(int what, out int X, out int Y)
        {
            int l = Fl(x / 16), rr = Fl((x + 19.9f) / 16), top = Fl(y / 16), b = Fl((y + 41.9f) / 16); X = Y = -1;
            if (what == 5) { if (blocks <= 0) return false; int i = Fl((x + 10) / 16), j = (int)Ceiling((y + 41.99f) / 16); if (j < 2 || j >= CH - 2 || i < 2 || i >= CW - 2) return false; if (At(i, j) is not (AIR or WATER or WEB)) return false; X = i; Y = j; for (int k = 0; k < 4; k++) { int s = At(i + DX[k], j + DY[k]); if (Hard(s) || s == PLAT) return true; } return false; }
            if (g.pick == 0) return false; for (int j = top; j <= b; j++) for (int i = l; i <= rr; i++) if (At(i, j) == SAND) { X = i; Y = j; return i >= 2 && j >= 2 && i < CW - 2 && j < CH - 2; }
            if (what < 3) { for (int k = 1; k <= 2 && X < 0; k++) { int c = what == 1 ? l - k : rr + k; for (int j = top; j <= b; j++) if (Digs(At(c, j))) { X = c; Y = j; break; } } }
            else if (what == 3) { for (int k = 1; k <= 3 && X < 0; k++) for (int i = l; i <= rr; i++) if (Digs(At(i, top - k))) { X = i; Y = top - k; break; } }
            else for (int k = 1; k <= 2 && X < 0; k++) for (int i = l; i <= rr; i++) if (Digs(At(i, b + k))) { X = i; Y = b + k; break; }
            return X >= 2 && Y >= 2 && X < CW - 2 && Y < CH - 2;
        }
        void Hands(int what)
        {
            if (cool > 0) { cool--; return; } if (what == 0 || !Reach(what, out int X, out int Y)) return; if (what == 5) { t0[Y * CW + X] = SOLID; blocks--; cool = 12; return; }
            int l = Fl(x / 16), rr = Fl((x + 19.9f) / 16), c = Y * CW + X, k = t0[c]; cool = g.swing - 1; if (c != dug) { dug = c; harm = 0; } harm += k is SOFT or SAND ? g.pick * 2 : g.pick; int side = X < l ? -1 : X > rr ? 1 : 0;
            Swung(side); if (harm < 100) return;
            dug = -1; harm = 0; if (k is SOLID or SOFT or SAND) blocks++; int wet = AIR; for (int i = 0; i < 3; i++) { int s = At(X + (i == 0 ? 0 : i == 1 ? 1 : -1), Y + (i == 0 ? -1 : 0)); if (s == LAVA) wet = LAVA; else if (s == WATER && wet != LAVA) wet = WATER; } t0[c] = (byte)wet; if (wet == LAVA) for (int j = Y + 1; j < CH - 2 && j < Y + 14 && t0[j * CW + X] == AIR; j++) t0[j * CW + X] = LAVA;
            for (int i = 0; i < 3; i++) if (hs[i] != 0 && (int)(hx[i] / 16) == X && (int)(hy[i] / 16) == Y) hs[i] = 0; Settle(X, Y);
        }
        public static float[] Angles => ANGLE;
        static readonly float[] ANGLE = { 0, 25, 50, 70, 90, -25, -50, -70, -90 };
        void Tick(int dir, bool up, bool down, int thrown, bool dash, int hand)
        {
            Hands(hand); Foes(hand == 0 && cool == 0); Hazards();
            t++; bool wet = Touches(WATER), hang = Hooked; float grav = wet ? .2f : .4f, mf = wet ? 5 : 10.01f, js = wet ? 6.01f : g.js; int jh = wet ? 30 : g.jh; if (dir != 0) face = dir; const float sl = .2f;
            if (dir != 0 && vx * dir < 3) { if (vx * dir < -sl) vx += dir * sl; vx += dir * g.acc; } else if (dir != 0 && vx * dir < g.run) { if (vy == 0) vx += dir * g.acc * .2f; }
            else if (dir == 0 || vx * dir <= g.run || vy == 0) { float s = vy == 0 ? sl : sl * .5f; if (vx > s) vx -= s; else if (vx < -s) vx += s; else vx = 0; }
            bool fly = false, rel = !was;
            if (hang)
            {
                float fell = fall, X = 0, Y = 0; int n = 0; for (int i = 0; i < 3; i++) if (hs[i] != 0) { X += hx[i]; Y += hy[i]; n++; } X = X / n - x - 10; Y = Y / n - y - 21; float dd = Sqrt(X * X + Y * Y), k = dd > g.hp ? g.hp / dd : 1; vx = X * k; vy = Y * k; wing = g.wings; clouds = g.cloud; fall = y; jump = 0;
                if (up && rel) { if (Abs(vy) < .02f && !down) { vy = -js; jump = jh / 2; } else vy += .01f; if (vy != -js) fall = fell; Unhook(); hang = false; }
            }
            else
            {
                if (up)
                {
                    if (jump > 0) { if (vy == 0) jump = 0; else { vy = -js; jump--; } }
                    else if (vy == 0 && rel) { vy = -js; jump = jh; clouds = g.cloud; }
                    else if (rel && clouds > 0 && vy != 0) { clouds--; vy = -js; jump = jh * 3 / 4; fall = y; }
                    else if (wing > 0 && vy != 0) { fly = true; wing--; vy -= .1f; if (vy > 0) vy -= .5f; else if (vy > -js * .5f) vy -= .1f; if (vy < -js * 1.5f) vy = -js * 1.5f; fall = y; }
                }
                else jump = 0;
                if (vy == 0) wing = g.wings; if (!fly) { vy += grav; if (vy > mf) vy = mf; if (up && g.wings > 0 && wing == 0 && vy > mf / 3) { vy = mf / 3; fall = y; } }
            }
            was = up;
            if (g.ds > 0) { if (delay > 0) delay--; if (dashing) { float v = Abs(vx), lim = g.run > 3 ? g.run : 3; if (v > 12) vx *= g.dd == 20 ? .992f : .985f; else if (v > lim) vx *= g.dd == 20 ? .96f : .94f; else { dashing = false; delay = g.dd; } } else if (dash && delay == 0 && !hang) { vx = face * g.ds; dashing = true; } }
            if (Touches(WEB) && !hang) { vx = Math.Clamp(vx, -1, 1); vx *= Abs(vx) > .75f ? .85f : .6f; vy = Math.Clamp(vy, -5, 1); vy *= vy < 0 ? .96f : .3f; jump = 0; fall = y; }
            float wx = vx; if (vy >= grav && !hang && !down && wx != 0) { float nx = x + wx; if (!Clear(nx, y)) for (int s = 8; s <= 16; s += 8) { float bottom = Floor((y + 42 + 1) / 8) * 8 - s; if (y + 42 - bottom <= 16.1f && Clear(x, bottom - 42) && Clear(nx, bottom - 42)) { y = bottom - 42; break; } } }
            if (vy == grav && !hang && !down) { float nx = x + vx, b = y + 42, top = 1e9f; for (int i = Fl(nx / 16); i <= Fl((nx + 19.99f) / 16); i++) for (int j = Fl(b / 16); j <= Fl((b + 16) / 16); j++) { int k = At(i, j); if (!Hard(k) && k != PLAT) continue; float Y = j * 16 + (k == HALF ? 8 : 0); if (Y >= b - .01f && Y < top) top = Y; } if (top > b + .5f && top <= b + 16.1f && Clear(x, top - 42)) y = top - 42; }
            float cx = vx, cy = vy; Box(x, y, 20, 42, ref cx, ref cy, down); bool stopy = cy != vy, floor = stopy && vy > 0; if (stopy && vy < 0) jump = 0; if (cx != vx) { vx = cx; dashing = false; } vy = cy;
            float half = wet ? .5f : 1; x += stopy || !wet || cx == 0 ? cx : cx * half; y += stopy ? cy : cy * half; ground = floor; if (y < fall || wet) fall = y;
            if (floor) { float n = (y - fall) / 16; if (n > 25 && !g.nofall && g.wings == 0) { life -= (int)((n - 25) * 10); hurt = "a fall"; } fall = y; wing = g.wings; }
            if (thrown > 0 && g.hr > 0 && shot == 0) { if (g.hn == 1) Unhook(); float a = ANGLE[thrown - 1] * .0174533f; shot = 3; sx = x + 10; sy = y + 21; hvx = Sin(a) * g.hs; hvy = -Cos(a) * g.hs; }
            if (shot > 2) { if (--shot == 2) shot = 1; }
            else if (shot != 0)
            {
                sx += hvx; sy += hvy; float dx = sx - x - 10, dy = sy - y - 21, dd = Sqrt(dx * dx + dy * dy); if (shot == 2) { float s = 11 + g.hs * .3f; if (dd < s + 12) shot = 0; else { hvx = -dx / dd * s; hvy = -dy / dd * s; } }
                else
                {
                    bool got = false; for (int i = Fl((sx - 5) / 16); i <= Fl((sx + 4.9f) / 16) && !got; i++) for (int j = Fl((sy - 5) / 16); j <= Fl((sy + 4.9f) / 16); j++)
                    { int k = At(i, j); if (!Hard(k) && k != PLAT) continue; int b = 0; if (g.hn == 1) Unhook(); else { int o = 1 << 30; for (int s = 0; s < 3; s++) { if (hs[s] == 0) { b = s; break; } if (hs[s] < o) { o = hs[s]; b = s; } } } hs[b] = t + 1; hx[b] = i * 16 + 8; hy[b] = j * 16 + 8 + (k == HALF ? 4 : 0); got = true; break; }
                    if (got) shot = 0; else if (dd > g.hr) shot = 2;
                }
            }
            if (safe > 0) safe--; else { int hit = 0; bool cactus = false; for (int i = Fl((x - 2) / 16); i <= Fl((x + 22) / 16) && hit == 0; i++) for (int j = Fl((y - 2) / 16); j <= Fl((y + 44) / 16); j++) { int k = At(i, j); if (Hurts(k)) { int w = k == CACT ? (int)(25 - g.def * .5f) : 45; if (w > hit) { hit = Math.Max(1, w); cactus = k == CACT; } } } if (hit > 0) { life -= hit; hitby += hit; safe = 40; hurt = cactus ? "touching a cactus" : "spikes or thorns"; } }
            if (Touches(LAVA) || life <= 0) { over = 1; End = Touches(LAVA) ? "lava" : hurt; } else { float dx = x + 10 - (gx * 16 + 16), dy = y + 42 - (gy + 3) * 16; if (Abs(dx) < 24 && Abs(dy) < 26) over = 2; else if (t >= limit) { over = 3; End = "too slow"; } }
        }
        int way, upDown, toss, hand, sub; bool dashes;
        /// <summary>One tick of the game. Every fourth it asks the network again; the order is that of step() in move.c.</summary>
        public void Step(int[] a) { way = a[0] - 1; upDown = a[1]; toss = a[2]; dashes = a[3] != 0; hand = a[4]; sub = 0; hitby = 0; lifeWas = life; wasNear = Nearest(); }
        public void Tick()
        {
            if (over != 0) return; Tick(way, upDown == 1, upDown == 2, sub == 0 ? toss : 0, sub == 0 && dashes, hand); sub++; if (sub < EVERY && over == 0) return;
            int now = Nearest(), from = wasNear; if (now == FAR) now = from; if (from == FAR) from = now; bool lazy = now >= best && idle + EVERY > 240; Near += .02f * (from - now); Time -= .008f; float pain = g.life > 0 ? hitby / (float)g.life * 1.5f : Math.Max(0, lifeWas - life) / 200f * .5f; Pain -= pain; Ouch = pain; if (lazy) Lazy -= .02f; if (over == 1) Last = -3; else if (over == 2) Last = 1; else if (over == 3) Last = -.5f;
            if (now < best) { best = now; idle = 0; } else if (idle < 100000) idle += EVERY; ax += (x - ax) * .033f; ay += (y - ay) * .033f; bx += (x - bx) * .0067f; by += (y - by) * .0067f;
        }
        public bool Asks => over == 0 && sub >= EVERY || t == 0;
        int Nearest() { int cx = Fl(x / 16), cy = Fl((y + 41) / 16) - 2, b = FAR; for (int i = 0; i < 2; i++) for (int j = 0; j > -2; j--) { int X = cx + i, Y = cy + j; if (X > 0 && Y > 0 && X < CW - 2 && Y < CH - 3 && d[Y * CW + X] < b) b = d[Y * CW + X]; } return b; }
        /// <summary>How much of the way it has done at best.</summary>
        public float Part => over == 2 ? 1f : Math.Clamp(1f - best / (float)Math.Max(1, d0), 0f, 1f);
        public int Left => Nearest();
        static float Off(float v) => Math.Clamp(v / 200, -2, 2);
        static readonly float[] V = { 0, 1, .4f, .8f, -1, -.2f, 1, -.4f, .9f, 1.3f, -.7f, -.6f, 1.15f, -.85f }; static readonly float[] COS = new float[16], SIN = new float[16]; static Sim() { for (int k = 0; k < 16; k++) { COS[k] = Cos(k * .3926991f); SIN[k] = Sin(k * .3926991f); } }

        /// <summary>What the network sees, the same numbers as look() in move.c.</summary>
        public void Look(float[] o)
        {
            Array.Clear(o, 0, OBS); int n = 0; float X = x + 10, Y = y + 21;
            o[n++] = g.run / 6; o[n++] = g.js / 6; o[n++] = g.jh / 20f; o[n++] = g.hr / 400; o[n++] = g.hs / 15; o[n++] = g.hn / 3f; o[n++] = g.wings / 100f; o[n++] = g.cloud / 2f; o[n++] = g.ds / 15; o[n++] = g.dd / 30f; o[n++] = g.nofall ? 1 : 0;
            o[n++] = vx / 6; o[n++] = vy / 8; o[n++] = ground ? 1 : 0; o[n++] = jump / 15f; o[n++] = g.wings > 0 ? wing / (float)g.wings : 0; o[n++] = clouds; o[n++] = was ? 1 : 0; o[n++] = delay / 30f; o[n++] = dashing ? 1 : 0; o[n++] = life / (float)(g.life > 0 ? g.life : 200); o[n++] = (y - fall) / 400; o[n++] = face; o[n++] = Touches(WATER) ? 1 : 0;
            o[n++] = shot == 1 || shot > 2 ? 1 : 0; o[n++] = shot == 2 ? 1 : 0; if (shot != 0) { o[n] = (sx - X) / 300; o[n + 1] = (sy - Y) / 300; } n += 2; { int k = 0; float a = 0, b = 0; for (int i = 0; i < 3; i++) if (hs[i] != 0) { a += hx[i]; b += hy[i]; k++; } o[n++] = k; if (k > 0) { o[n] = (a / k - X) / 300; o[n + 1] = (b / k - Y) / 300; } n += 2; }
            o[n++] = (gx * 16 + 16 - X) / 1000; o[n++] = (gy * 16 + 27 - Y) / 1000; o[n++] = X % 16 / 16; o[n++] = (y + 42) % 16 / 16;
            {
                int cx = Fl(x / 16), cy = Fl((y + 41) / 16) - 2, ux = cx, uy = cy, bd = FAR; for (int i = 0; i < 2; i++) for (int j = 0; j > -2; j--) { int a = cx + i, b = cy + j; if (a > 0 && b > 0 && a < CW - 2 && b < CH - 3 && d[b * CW + a] < bd) { bd = d[b * CW + a]; ux = a; uy = b; } }
                o[n++] = bd == FAR ? 2 : bd / 100f; for (int k = 1, w = 0; k <= 25 && bd != FAR; k++) { for (int s = 0; s < 4; s++) { int c = (s + k) & 3, i = (uy + DY[c]) * CW + ux + DX[c]; if (d[i] < bd) { bd = d[i]; ux += DX[c]; uy += DY[c]; break; } } if (k is 5 or 12 or 25) { o[n + w] = (ux * 16 + 16 - X) / 200; o[n + w + 1] = (uy * 16 + 27 - Y) / 200; w += 2; } }
            }
            o[42] = g.pick > 0 ? (99 / g.pick + 1) * g.swing / 60f : 0; o[43] = g.pick > 0 ? (99 / (g.pick * 2) + 1) * g.swing / 60f : 0; o[44] = blocks > 100 ? 2 : blocks / 50f; o[45] = harm / 100f;
            n = 46; int px = Fl(X / 16) - PX / 2, py = Fl(Y / 16) - PY / 2 - 1; for (int j = 0; j < PY; j++) for (int i = 0; i < PX; i++) o[n++] = V[At(px + i, py + j)];
            n = OLD; o[n++] = (g.life > 0 ? g.life : 200) / 400f; o[n++] = g.def / 50f; o[n++] = g.dps / 100f; o[n++] = safe / 40f; o[n++] = heal > 0 ? 1 : 0;
            Span<bool> used = stackalloc bool[FOES]; Span<int> who = stackalloc int[SEEN]; for (int k = 0; k < SEEN; k++, n += 15)
            {
                int b = -1; who[k] = -1; float bd = 1100; for (int i = 0; i < FOES; i++) if (f[i].on && !used[i]) { float dx = f[i].x + KIN[f[i].kin].W / 2f - X, dy = f[i].y + KIN[f[i].kin].H / 2f - Y, s = Sqrt(dx * dx + dy * dy); if (Abs(dx) < 960 && Abs(dy) < 540 && s < bd) { bd = s; b = i; } } if (b < 0) continue;
                used[b] = true; who[k] = b; ref Foe e = ref f[b]; ref readonly Kin K = ref KIN[e.kin]; o[n] = 1; o[n + 1] = (e.x + K.W / 2f - X) / 300; o[n + 2] = (e.y + K.H / 2f - Y) / 300; o[n + 3] = e.vx / 6; o[n + 4] = e.vy / 6; o[n + 5 + K.Way] = 1; o[n + 12] = Min(2, Max(1, e.dmg - g.def * .5f) / (life + 1)); o[n + 13] = e.life / 300; o[n + 14] = K.W / 50f;
            }
            Span<float> P = stackalloc float[(DARTS + HAZ) * 5]; int cnt = 0; for (int i = 0; i < DARTS; i++) if (q[i].on) { P[cnt] = q[i].x; P[cnt + 1] = q[i].y; P[cnt + 2] = q[i].vx; P[cnt + 3] = q[i].vy; cnt += 5; } for (int i = 0; i < HAZ; i++) if (z[i].on) { P[cnt] = z[i].x; P[cnt + 1] = z[i].y; P[cnt + 2] = z[i].vx; P[cnt + 3] = z[i].vy; cnt += 5; }
            for (int i = 0; i < cnt; i += 5) P[i + 4] = Abs(P[i] - X) < 900 ? (P[i] - X) * (P[i] - X) + (P[i + 1] - Y) * (P[i + 1] - Y) : 1e12f; for (int k = 0; k < AIMS; k++) { int b = -1; for (int i = 0; i < cnt; i += 5) if (P[i + 4] < 1e11f && (b < 0 || P[i + 4] < P[b + 4])) b = i; if (b < 0) break; o[n] = (P[b] - X) / 300; o[n + 1] = (P[b + 1] - Y) / 300; o[n + 2] = P[b + 2] / 10; o[n + 3] = P[b + 3] / 10; n += 4; P[b + 4] = 1e12f; }
            n = MID; for (int k = 0; k < 16; k++) { float g1 = 1, h1 = 1; for (int s = 1; s <= 30; s++) { int c = At(Fl(X / 16 + COS[k] * s), Fl(Y / 16 + SIN[k] * s)); if (c == LAVA || Hurts(c)) { h1 = s / 30f; break; } if (Hard(c)) { g1 = s / 30f; break; } } o[n + k] = g1; o[n + 16 + k] = h1; } n += 32;
            { int fy = Fl((y + 41) / 16); for (int k = 0; k < 7; k++) { int a = Fl(X / 16) + (k - 3) * 2, s = 1; bool bad = false; for (; s < 40; s++) { int c = At(a, fy + s); if (c == LAVA || Hurts(c)) { bad = true; break; } if (Hard(c) || c == PLAT) break; } o[n + k] = s / 40f; o[n + 7 + k] = bad ? 1 : 0; } n += 14; }
            { int cx = Fl(x / 16), cy = Fl((y + 41) / 16) - 2, here = Nearest(); for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) { int i = cx + a * 4, j = cy + b * 3; float v = -2; if (i > 0 && j > 0 && i < CW - 2 && j < CH - 3 && d[j * CW + i] != FAR && here != FAR) v = Math.Clamp((here - d[j * CW + i]) / 12f, -2, 2); o[n++] = v; } }
            for (int k = 0; k < SEEN; k++, n += 3) { if (who[k] < 0) continue; ref Foe e = ref f[who[k]]; ref readonly Kin K = ref KIN[e.kin]; float dx = e.x + K.W / 2f - X, dy = e.y + K.H / 2f - Y, wx = e.vx - vx, wy = e.vy - vy, s = Math.Clamp(-(dx * wx + dy * wy) / (wx * wx + wy * wy + .01f), 0, 90); dx += wx * s; dy += wy * s; o[n] = s / 60; o[n + 1] = Min(4, Sqrt(dx * dx + dy * dy) / 100); o[n + 2] = Sight(X, Y, e.x + K.W / 2f, e.y + K.H / 2f) ? 1 : 0; }
            {
                int cx = Fl(X / 16), cy = Fl(Y / 16); bool calm = true; float far = 30, qx = 0, qy = 0; for (int j = -15; j <= 15; j++) for (int i = -24; i <= 24; i++) if (At(cx + i, cy + j) == CACT) { float s = Sqrt(i * i + j * j); if (s < far) { far = s; qx = i; qy = j; } } for (int i = 0; i < HAZ; i++) if (z[i].on && z[i].kind == ROLLER) { float a = (z[i].x - X) / 16, b = (z[i].y - Y) / 16, s = Sqrt(a * a + b * b); if (s < far) { far = s; qx = a; qy = b; } }
                if (far < 30) { calm = false; o[n] = 1 - far / 30; o[n + 1] = qx / 20; o[n + 2] = qy / 20; } int l = Fl(x / 16), top = Fl(y / 16); for (int k = 0; k < 3; k++) { float v = 0; for (int s = 1; s <= 12 && v == 0; s++) for (int i = l - 2 + 2 * k; i <= l - 1 + 2 * k; i++) if (At(i, top - s) == SAND) { v = (13 - s) / 12f; break; } o[n + 3 + k] = v; calm &= v == 0; }
                for (int k = 0; k < 16; k++) calm &= o[MID + 16 + k] >= 1; for (int k = 0; k < SEEN; k++) calm &= who[k] < 0; o[n + 6] = calm ? 1 : 0; n += 7;
            }
            for (int k = 1; k <= 5; k++) o[n++] = Reach(k, out _, out _) ? 1 : 0; o[n++] = cool / 20f; o[n++] = idle > 600 ? 1 : idle / 600f; o[n++] = Off(x - ax); o[n++] = Off(y - ay); o[n++] = Off(x - bx); o[n++] = Off(y - by);
        }
    }
}
