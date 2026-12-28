// A small copy of the parts of the game that a fight in hell needs. Same order and the same arithmetic as the real thing.
#include <math.h>
#include <stdint.h>
#include <string.h>
#include <stdlib.h>
typedef struct { float x, y; } V2;
typedef struct { const uint16_t *t; int x0, y0, w, h; } Map;      // see Trace.cs for the codes
static inline int code(const Map *m, int x, int y) { x -= m->x0; y -= m->y0; return (unsigned)x < (unsigned)m->w && (unsigned)y < (unsigned)m->h ? m->t[y * m->w + x] : 1; }
#define TILE(x, y) (code(m, x, y) & 15)
#define PLAT(c) ((c) >= 7)
#define WATER 16
#define LAVA 32
#define HOT 64
static inline int slopeOf(int c) { return c >= 8 ? c - 7 : c >= 3 && c <= 6 ? c - 2 : 0; }

/// Behind the tiles of a map lie three tables that tell in one go whether a whole box has none of a kind: 0 anything solid, 1 slopes, 2 liquid, 3 hot.
#ifdef TABLES
#define KINDS 4
static size_t roomFor(int w, int h) { return (size_t)w * h * 2 + (size_t)KINDS * (w + 1) * (h + 1) * 2; }
static void tables(uint16_t *t, int w, int h)
{
    for (int k = 0; k < KINDS; k++)
    {
        uint16_t *s = t + w * h + k * (w + 1) * (h + 1); memset(s, 0, (w + 1) * 2);
        for (int y = 0; y < h; y++) { uint16_t row = 0; s[(y + 1) * (w + 1)] = 0; for (int x = 0; x < w; x++) { int v = t[y * w + x], c = v & 15; row += k == 0 ? c != 0 : k == 1 ? c >= 3 && c != 7 : k == 2 ? (v & (WATER | LAVA)) != 0 || v >> 8 : (v & HOT) != 0; s[(y + 1) * (w + 1) + x + 1] = s[y * (w + 1) + x + 1] + row; } }
    }
}
static inline int none(const Map *m, int k, int a, int b, int c, int d)
{
    a -= m->x0; b -= m->x0; c -= m->y0; d -= m->y0; if (a < 0 || c < 0 || b > m->w || d > m->h) return 0; int W = m->w + 1; const uint16_t *s = m->t + m->w * m->h + k * W * (m->h + 1);
    return (uint16_t)(s[d * W + b] - s[c * W + b] - s[d * W + a] + s[c * W + a]) == 0;
}
#else
#define none(m, k, a, b, c, d) 0
#endif
/// In water or lava: 0 no, else WATER or LAVA. A small box in the middle counts, the way the game asks it.
static int wetIn(const Map *m, V2 p, int W, int H)
{
    int w = 10 > W ? W : 10, h = H / 2; float x = p.x + W / 2 - w / 2, y = p.y + H / 2 - h / 2;
    int a = (int)(p.x / 16.f) - 1, b = (int)((p.x + W) / 16.f) + 2, c = (int)(p.y / 16.f) - 1, d = (int)((p.y + H) / 16.f) + 2;
    if (!none(m, 2, a, b, c, d)) for (int i = a; i < b; i++) for (int j = c; j < d; j++)
    {
        int k = code(m, i, j), l = k >> 8; float ty = j * 16; int th = 16;
        if (l) { float e = (256 - l) / 32.f; ty += e * 2; th -= (int)(e * 2); }
        else { int u; if (!slopeOf(k & 15) || !((u = code(m, i, j - 1)) >> 8)) continue; k = u; }
        if (x + w > i * 16 && x < i * 16 + 16 && y + h > ty && y < ty + th) return k & (WATER | LAVA);
    }
    return 0;
}
static int lavaIn(const Map *m, V2 p, int W, int H)
{
    int a = (int)(p.x / 16.f) - 1, b = (int)((p.x + W) / 16.f) + 2, c = (int)(p.y / 16.f) - 1, d = (int)((p.y + H) / 16.f) + 2;
    if (!none(m, 2, a, b, c, d)) for (int i = a; i < b; i++) for (int j = c; j < d; j++)
    {
        int k = code(m, i, j), l = k >> 8; if (!l || !(k & LAVA)) continue; float e = (256 - l) / 32.f, ty = j * 16 + e * 2; int th = 16 - (int)(e * 2);
        if (p.x + W > i * 16 && p.x < i * 16 + 16 && p.y + H > ty && p.y < ty + th) return 1;
    }
    return 0;
}

static V2 tileCollision(const Map *m, V2 p, V2 v, int W, int H, int fall, int fall2, int *upOut)
{
    int up = 0; V2 r = v; float nx = p.x + v.x, ny = p.y + v.y;
    int a = (int)(p.x / 16.f) - 1, b = (int)((p.x + W) / 16.f) + 2, c = (int)(p.y / 16.f) - 1, d = (int)((p.y + H) / 16.f) + 2;
    int n1 = -1, n2 = -1, n3 = -1, n4 = -1; float n6 = (d + 3) * 16;
    if (!none(m, 0, a, b, c, d)) for (int i = a; i < b; i++) for (int j = c; j < d; j++)
    {
        int k = TILE(i, j); if (!k) continue;
        float tx = i * 16, ty = j * 16; int th = 16; if (k == 2) { ty += 8; th = 8; }
        if (!(nx + W > tx) || !(nx < tx + 16) || !(ny + H > ty) || !(ny < ty + th)) continue;
        int s = slopeOf(k), f1 = 0, f2 = 0;
        if (s > 2) { if (s == 3 && p.y + fabsf(v.x) >= ty && p.x >= tx) f2 = 1; if (s == 4 && p.y + fabsf(v.x) >= ty && p.x + W <= tx + 16) f2 = 1; }
        else if (s > 0) { f1 = 1; if (s == 1 && p.y + H - fabsf(v.x) <= ty + th && p.x >= tx) f2 = 1; if (s == 2 && p.y + H - fabsf(v.x) <= ty + th && p.x + W <= tx + 16) f2 = 1; }
        if (f2) continue;
        if (p.y + H <= ty)
        {
            if ((!(PLAT(k) && fall) || !(v.y <= 1.f || fall2)) && n6 > ty)
            { n3 = i; n4 = j; if (th < 16) n4++; if (n3 != n1 && !f1) { r.y = ty - (p.y + H); n6 = ty; } }
        }
        else if (p.x + W <= tx && !PLAT(k))
        { int q = slopeOf(TILE(i - 1, j)); if (q != 2 && q != 4) { n1 = i; n2 = j; if (n2 != n4) r.x = tx - (p.x + W); if (n3 == n1) r.y = v.y; } }
        else if (p.x >= tx + 16 && !PLAT(k))
        { int q = slopeOf(TILE(i + 1, j)); if (q != 1 && q != 3) { n1 = i; n2 = j; if (n2 != n4) r.x = tx + 16 - p.x; if (n3 == n1) r.y = v.y; } }
        else if (p.y >= ty + th && !PLAT(k))
        { up = 1; n3 = i; n4 = j; r.y = ty + th - p.y + 0.01f; if (n4 == n2) r.x = v.x; }
    }
    if (upOut) *upOut = up;
    return r;
}

static void walkDownSlope(const Map *m, const V2 *p, V2 *v, int W, int H, float g)
{
    if (v->y != g) return;
    int a = (int)(p->x / 16.f), b = (int)((p->x + W) / 16.f), c = (int)((p->y + H + 4) / 16.f); float n = (c + 3) * 16; int bi = -1, bj = -1, want = v->x < 0 ? 2 : 1, px = (int)p->x, py = (int)p->y;
    for (int i = a; i <= b; i++) for (int j = c; j <= c + 1; j++)
    {
        int k = TILE(i, j); if (!k) continue;
        int y = j * 16 + (k == 2 ? 8 : 0);
        if (!(i * 16 < px + W && px < i * 16 + 16 && j * 16 - 17 < py + H && py < j * 16 - 1) || !((float)y <= n)) continue;
        if (n == (float)y)
        {
            if (!slopeOf(k)) continue;
            if (bi != -1 && slopeOf(TILE(bi, bj))) { if (slopeOf(k) == want) { bi = i; bj = j; } } else { bi = i; bj = j; }
        }
        else { n = y; bi = i; bj = j; }
    }
    if (bi == -1) return;
    int s = slopeOf(TILE(bi, bj)); float tx = bi * 16, ty = bj * 16;
    if (s == 2 && p->y + H >= ty + (tx + 16 - (p->x + W)) && v->x < 0) v->y += fabsf(v->x);
    if (s == 1 && p->y + H >= ty + (p->x - tx) && v->x > 0) v->y += fabsf(v->x);
}

static int slopeCollision(const Map *m, V2 *P, V2 *V, int W, int H, int fall)   // returns stairFall
{
    V2 p = *P, v = *V, r = p, u = v; int ar[5] = {0}, stairFall = 0; float y1 = p.y, y2 = p.y;
    int a = (int)(p.x / 16.f) - 1, b = (int)((p.x + W) / 16.f) + 2, c = (int)(p.y / 16.f) - 1, d = (int)((p.y + H) / 16.f) + 2;
    if (none(m, 1, a, b, c, d)) return 0;
    for (int i = a; i < b; i++) for (int j = c; j < d; j++)
    {
        int k = TILE(i, j); if (k < 3 || k == 7) continue;       // only slopes do anything here
        float tx = i * 16, ty = j * 16; int s = slopeOf(k), pl = PLAT(k);
        if (!(p.x + W > tx) || !(p.x < tx + 16) || !(p.y + H > ty) || !(p.y < ty + 16)) continue;
        if (pl)
        {
            if (v.y < 0) continue;
            if (p.y + H < j * 16 || p.y + H - (1 + fabsf(v.x)) > j * 16 + 16) continue;
            if (((s == 1 && v.x >= 0) || (s == 2 && v.x <= 0)) && (p.y + H) / 16.f - 1.f == (float)j) continue;
        }
        int f2 = fall && pl; float q = 0;
        if (s >= 3)
        {
            q = s == 3 ? p.x - tx : tx + 16 - (p.x + W);
            if (q >= 0) { if (p.y <= ty + 16 - q) { float e = ty + 16 - p.y - q; if (p.y + e > y2) { r.y = p.y + e; y2 = r.y; if (u.y < 0.0101f) u.y = 0.0101f; ar[s] = 1; } } }
            else if (p.y > ty) { float e = ty + 16; if (r.y < e) { r.y = e; if (u.y < 0.0101f) u.y = 0.0101f; } }
            continue;
        }
        q = s == 1 ? p.x - tx : tx + 16 - (p.x + W);
        if (q >= 0)
        {
            if (!(p.y + H >= ty + q)) continue;
            float e = ty - (p.y + H) + q; if (!(p.y + e < y1)) continue;
            if (f2) { stairFall = 1; continue; }
            r.y = p.y + e; y1 = r.y; if (u.y > 0) u.y = 0; ar[s] = 1; continue;
        }
        if (pl && !(p.y + H - 4 - fabsf(v.x) <= ty)) { if (f2) stairFall = 1; continue; }
        float e = ty - H; if (!(r.y > e)) continue;
        if (f2) { stairFall = 1; continue; }
        r.y = e; if (u.y > 0) u.y = 0;
    }
    V2 w = { r.x - p.x, r.y - p.y }; if (w.x == 0 && w.y == 0) { *P = r; *V = u; return stairFall; }
    V2 z = tileCollision(m, p, w, W, H, 0, 0, 0);
    if (z.y > w.y) { float e = w.y - z.y; r.y = p.y + z.y; if (ar[1]) r.x = p.x - e; if (ar[2]) r.x = p.x + e; u.x = u.y = 0; }
    else if (z.y < w.y) { float e = z.y - w.y; r.y = p.y + z.y; if (ar[3]) r.x = p.x - e; if (ar[4]) r.x = p.x + e; u.x = u.y = 0; }
    *P = r; *V = u; return stairFall;
}

#define OPENISH(k) (!(k) || PLAT(k))
static void stepUp(const Map *m, V2 *p, const V2 *v, int W, int H)
{
    int d = v->x < 0 ? -1 : v->x > 0 ? 1 : 0; float nx = p->x + v->x, ny = p->y;
    int x = (int)((nx + W / 2 + (W / 2 + 1) * d) / 16.f), y = (int)((ny + H - 1) / 16.f), hh = H / 16 + (H % 16 != 0);
    for (int j = 2; j < hh + 1; j++) if (!OPENISH(TILE(x, y - j))) return;
    if (!OPENISH(TILE(x - d, y - hh))) return;
    int t1 = TILE(x, y - 1), t4 = TILE(x, y - hh - 1), t0 = TILE(x, y); float mid = p->x + W / 2;
    if (!(OPENISH(t1) || slopeOf(t1) == 1 && mid > x * 16 || slopeOf(t1) == 2 && mid < x * 16 + 16 || t1 == 2 && OPENISH(t4))) return;
    int s = slopeOf(t0), top = s == 1 || s == 2;
    int ok = (t0 && (!top || s == 1 && mid < x * 16 || s == 2 && mid > x * 16 + 16) && (!top || p->y + H > y * 16) && !PLAT(t0)) || t1 == 2;
    if (!ok || !((float)(x * 16) < nx + W) || !((float)(x * 16 + 16) > nx)) return;
    float f = y * 16; if (t1 == 2) f -= 8; else if (t0 == 2) f += 8;
    if (!(f < ny + H)) return;
    if ((double)(ny + H - f) <= 16.1) p->y = f - H;
}
static void stepDown(const Map *m, V2 *p, const V2 *v, int W, int H)
{
    float nx = p->x + v->x, ny = floorf((p->y + H) / 16.f) * 16.f - H; int a = (int)(nx / 16.f), b = (int)((nx + W) / 16.f), c = (int)((ny + H + 4) / 16.f), hh = H / 16 + (H % 16 != 0); float best = (c + hh) * 16;
    for (int i = a; i <= b; i++) for (int j = c; j <= c + 1; j++)
    {
        int k = TILE(i, j); if (!k) continue; int y = j * 16 + (k == 2 ? 8 : 0);
        if (i * 16 < p->x + W && p->x < i * 16 + 16 && j * 16 - 17 < p->y + H && p->y < j * 16 - 1 && y < best) best = y;
    }
    float e = best - (p->y + H); if (e > 7 && e < 17) p->y = best - H;
}

#define PW 20
#define PH 42
#define SLIME 1
#define MOTHER 16
#define IMP 24
#define BALL 25
#define LAVASLIME 59
#define HELLBAT 60
#define DEMON 62
typedef struct { V2 p, v; int jump, release, stair, wet; float maxRun, accRun, accel, slow, jumpSpeed; int jumpHeight; } Body;
/// knock: thrown left or right by a hit this tick, 0 when not
static void bodyStep(const Map *m, Body *b, int dir, int jump, int knock)
{
    V2 v = b->v; float G = 0.4f, top = 10.01f, js = b->jumpSpeed; int jh = b->jumpHeight;
    if (b->wet) { G = 0.2f; top = 5; js = 6.01f; jh = 30; }
    if (dir < 0 && v.x > -b->maxRun) { if (v.x > b->slow) v.x -= b->slow; v.x -= b->accel; }
    else if (dir > 0 && v.x < b->maxRun) { if (v.x < -b->slow) v.x += b->slow; v.x += b->accel; }
    else if (dir < 0 && v.x > -b->accRun) { if (v.y == 0) { if (v.x > b->slow) v.x -= b->slow; v.x -= b->accel * 0.2f; } }
    else if (dir > 0 && v.x < b->accRun) { if (v.y == 0) { if (v.x < -b->slow) v.x += b->slow; v.x += b->accel * 0.2f; } }
    else { float s = v.y == 0 ? b->slow : b->slow * 0.5f; if (v.x > s) v.x -= s; else if (v.x < -s) v.x += s; else v.x = 0; }
    if (jump)
    {
        if (b->jump > 0) { if (v.y == 0) b->jump = 0; else { v.y = -js; b->jump--; } }
        else if (v.y == 0 && b->release) { v.y = -js; b->jump = jh; }
        b->release = 0;
    }
    else { b->jump = 0; b->release = 1; }
    v.y += G; if (v.y > top) v.y = top;
    if (knock) { v.x = 4.5f * knock; v.y = 4.5f * -7.f / 9.f; }
    walkDownSlope(m, &b->p, &v, PW, PH, G);
    if (v.y == G) stepDown(m, &b->p, &v, PW, PH);
    if (v.y >= G) stepUp(m, &b->p, &v, PW, PH);
    int was = b->wet; b->wet = wetIn(m, b->p, PW, PH); if (was != b->wet) { if (!was || !b->wet) { if (b->jump > b->jumpHeight / 5 && !was) b->jump = b->jumpHeight / 5; } }
    int up; V2 o = v; v = tileCollision(m, b->p, v, PW, PH, 0, 0, &up); if (up) b->jump = 0;
    if (b->wet) { b->p.x += v.x != o.x ? v.x : v.x * 0.5f; b->p.y += v.y != o.y ? v.y : v.y * 0.5f; } else { b->p.x += v.x; b->p.y += v.y; }
    b->stair = slopeCollision(m, &b->p, &v, PW, PH, b->stair); b->v = v;
}

typedef struct { V2 p, v, old; int cx, cy, dir, dirY, w, h, stair, life, type; float ai0, ai1, ai2, ai3; int lifeMax, damage, defense; float resist; int wet, lavaCool, tx, ty; } Mob;
static float ax(float v, int d, float max, float acc, float far, float turn)
{
    if (d < 0 && v > -max) { v -= acc; if (v > max) v -= far; else if (v > 0) v += turn; if (v < -max) v = -max; }
    else if (d > 0 && v < max) { v += acc; if (v < -max) v += far; else if (v < 0) v -= turn; if (v > max) v = max; }
    return v;
}
/// Walls, slopes and moving on: the same for everything that does not go through walls.
static void mobMove(const Map *m, Mob *n, int fall)
{
    if (n->v.x < 0.005 && n->v.x > -0.005) n->v.x = 0;
    walkDownSlope(m, &n->p, &n->v, n->w, n->h, 0.3f);
    int was = n->wet; n->wet = wetIn(m, n->p, n->w, n->h); if (was && !n->wet) n->v.x *= 0.5f;
    if (n->lavaCool > 0) n->lavaCool--; else if (n->type == SLIME || n->type == MOTHER) if (lavaIn(m, n->p, n->w, n->h)) { n->life -= 50; n->lavaCool = 30; }
    n->old = n->v; n->cx = n->cy = 0; int up; n->v = tileCollision(m, n->p, n->v, n->w, n->h, fall, fall, &up);
    if (up) n->v.y = 0.01f;
    n->cx = n->old.x != n->v.x; n->cy = n->old.y != n->v.y; if (n->wet) { n->p.x += n->cx ? n->v.x : n->v.x * 0.5f; n->p.y += n->cy ? n->v.y : n->v.y * 0.5f; } else { n->p.x += n->v.x; n->p.y += n->v.y; }
    if (fall) n->stair = 1;
    int s = slopeCollision(m, &n->p, &n->v, n->w, n->h, n->stair); n->stair = s || fall;
}
static void bounce(Mob *n)
{
    if (n->cx) { n->v.x = n->old.x * -0.5f; if (n->dir == -1 && n->v.x > 0 && n->v.x < 2) n->v.x = 2; if (n->dir == 1 && n->v.x < 0 && n->v.x > -2) n->v.x = -2; }
    if (n->cy) { n->v.y = n->old.y * -0.5f; if (n->v.y > 0 && n->v.y < 1) n->v.y = 1; if (n->v.y < 0 && n->v.y > -1) n->v.y = -1; }
}
static void face(Mob *n, V2 p)
{
    n->dir = (float)((int)p.x + PW / 2) < n->p.x + n->w / 2 ? -1 : 1; n->dirY = (float)((int)p.y + PH / 2) < n->p.y + n->h / 2 ? -1 : 1;
}
/// Is there a clear line between two boxes, the way monsters ask it.
static int canHit(const Map *m, V2 p, int W, int H, V2 q, int W2, int H2)
{
    int x = ((int)p.x + W / 2) / 16, y = ((int)p.y + H / 2) / 16, u = ((int)q.x + W2 / 2) / 16, v = ((int)q.y + H2 / 2) / 16, k;
    do
    {
        if (x == u && y == v) return 1;
        if (abs(x - u) > abs(y - v)) { x += x >= u ? -1 : 1; if (TILE(x, y - 1) == 1 && TILE(x, y + 1) == 1) return 0; }
        else { y += y >= v ? -1 : 1; if (TILE(x - 1, y) == 1 && TILE(x + 1, y) == 1) return 0; }
        k = TILE(x, y);
    } while (OPENISH(k));
    return 0;
}
/// The stricter line of sight, which the bot shoots by: no solid block beside the line either.
static int canHitLine(const Map *m, V2 p, int W, int H, V2 q, int W2, int H2)
{
    int x = (int)((p.x + W / 2) / 16), y = (int)((p.y + H / 2) / 16), u = (int)((q.x + W2 / 2) / 16), v = (int)((q.y + H2 / 2) / 16), nx = abs(x - u), ny = abs(y - v), sx = u > x ? 1 : u < x ? -1 : 0, sy = v > y ? 1 : v < y ? -1 : 0;
    float ax = 1, ay = 1, cx = 0, cy = 0; if (!nx && !ny) return 1; if (!nx || !ny) { if (!nx) ax = 0; if (!ny) ay = 0; } else if (nx > ny) ax = nx / (float)ny; else ay = ny / (float)nx;
    if (none(m, 0, (x < u ? x : u) - 1, (x > u ? x : u) + 2, (y < v ? y : v) - 1, (y > v ? y : v) + 2)) return 1;
    int turn = y < v ? 2 : 1, end = 0;
    for (int guard = 0; guard < 600 && !end; guard++)
    {
        if (turn == 2)
        {
            cx += ax; int k = (int)cx; cx = fmodf(cx, 1);
            for (int j = 0; j < k; j++) { if (!OPENISH(TILE(x, y - 1)) || !OPENISH(TILE(x, y + 1)) || !OPENISH(TILE(x, y))) return 0; if (!nx && !ny) { end = 1; break; } x += sx; nx--; if (!nx && !ny && k == 1) end = 1; }
            if (ny) turn = 1;
        }
        else
        {
            cy += ay; int k = (int)cy; cy = fmodf(cy, 1);
            for (int j = 0; j < k; j++) { if (!OPENISH(TILE(x - 1, y)) || !OPENISH(TILE(x + 1, y)) || !OPENISH(TILE(x, y))) return 0; if (!nx && !ny) { end = 1; break; } y += sy; ny--; if (!nx && !ny && k == 1) end = 1; }
            if (nx) turn = 2;
        }
        if (!OPENISH(TILE(x, y))) return 0;
    }
    return 1;
}
/// Bats and demons. Returns 1 when a demon throws a sickle; where that goes is up to chance.
static int flyer(const Map *m, Mob *n, V2 player, int nextShots, int wetPlayer)
{
    bounce(n); face(n, player); int demon = n->type != HELLBAT, shoot = 0;
    n->v.x = ax(n->v.x, n->dir, 4, 0.1f, 0.1f, 0.05f); n->v.y = ax(n->v.y, n->dirY, 1.5f, 0.04f, 0.05f, 0.03f);
    if (n->wet) { if (n->v.y > 0) n->v.y *= 0.95f; n->v.y -= 0.5f; if (n->v.y < -4) n->v.y = -4; face(n, player); }
    n->v.x = ax(n->v.x, n->dir, 4, 0.1f, demon ? 0.1f : 0.07f, demon ? 0.05f : 0.03f); n->v.y = ax(n->v.y, n->dirY, 1.5f, 0.04f, demon ? 0.05f : 0.03f, demon ? 0.03f : 0.02f);
    if (++n->ai1 > 200)
    {
        if (!wetPlayer && canHit(m, n->p, n->w, n->h, player, PW, PH)) n->ai1 = 0;
        float a = demon ? 0.12f : 0.2f, b = demon ? 0.07f : 0.1f, X = demon ? 3 : 4, Y = demon ? 1.25f : 1.5f;
        if (n->ai1 > 1000) n->ai1 = 0;
        if (++n->ai2 > 0) { if (n->v.y < Y) n->v.y += b; } else if (n->v.y > -Y) n->v.y -= b;
        if (n->ai2 < -150 || n->ai2 > 150) { if (n->v.x < X) n->v.x += a; } else if (n->v.x > -X) n->v.x -= a;
        if (n->ai2 > 300) n->ai2 = -300;
    }
    if (demon)
    {
        n->ai0++;
        if (n->ai0 == 20 || n->ai0 == 40 || n->ai0 == 60 || n->ai0 == 80) shoot = canHit(m, n->p, n->w, n->h, player, PW, PH);
        else if (n->ai0 >= 300 + nextShots) n->ai0 = 0;
    }
    mobMove(m, n, 1);
    return shoot;
}

static int solid(const Map *m, V2 p, int W, int H)
{
    int a = (int)(p.x / 16.f) - 1, b = (int)((p.x + W) / 16.f) + 2, c = (int)(p.y / 16.f) - 1, d = (int)((p.y + H) / 16.f) + 2;
    for (int i = a; i < b; i++) for (int j = c; j < d; j++)
    {
        int k = TILE(i, j); if (OPENISH(k)) continue; float ty = j * 16; int th = 16; if (k == 2) { ty += 8; th = 8; }
        if (p.x + W > i * 16 && p.x < i * 16 + 16 && p.y + H > ty && p.y < ty + th) return 1;
    }
    return 0;
}
static void gravity(Mob *n) { n->v.y += n->wet ? 0.2f : 0.3f; float t = n->wet ? 7 : 10; if (n->v.y > t) n->v.y = t; }
/// All slimes, awake: underground, at night, or once hurt.
static void slime(const Map *m, Mob *n, V2 player, int awake)
{
    int lava = n->type == LAVASLIME;
    if (n->ai2 > 1) n->ai2--;
    if (n->wet)
    {
        if (n->cy) n->v.y = -2;
        if (n->v.y < 0 && n->ai3 == n->p.x) { n->dir = -n->dir; n->ai2 = 200; }
        if (n->v.y > 0) n->ai3 = n->p.x;
        if (n->v.y > 2) n->v.y *= 0.9f; else if (lava && n->dirY < 0) n->v.y -= 0.8f;
        n->v.y -= 0.5f; if (n->v.y < (lava ? -10 : -4)) n->v.y = lava ? -10 : -4;
        if (n->ai2 == 1 && awake) face(n, player);
    }
    if (n->ai2 == 0) { n->ai0 = -100; n->ai2 = 1; face(n, player); }
    if (n->v.y == 0)
    {
        if (n->cy && n->old.y != 0 && solid(m, n->p, n->w, n->h)) n->p.x -= n->v.x + n->dir;
        if (n->ai3 == n->p.x) { n->dir = -n->dir; n->ai2 = 200; }
        n->ai3 = 0; n->v.x *= 0.8f; if (n->v.x > -0.1 && n->v.x < 0.1) n->v.x = 0;
        n->ai0 += 1; if (awake) n->ai0 += 1; if (lava) n->ai0 += 2;
        int j = n->ai0 >= 0 ? 1 : 0; if (n->ai0 >= -1000 && n->ai0 <= -500) j = 2; if (n->ai0 >= -2000 && n->ai0 <= -1500) j = 3;
        if (j)
        {
            if (awake && n->ai2 == 1) face(n, player);
            if (j == 3) { n->v.y = lava ? -10 : -8; n->v.x += 3 * n->dir; if (lava) n->v.x += 0.5f * n->dir; n->ai0 = -200; n->ai3 = n->p.x; }
            else { n->v.y = -6; n->v.x += (lava ? 4 : 2) * n->dir; n->ai0 = -120 + (j == 1 ? -1000 : -2000); }
        }
    }
    else if (n->dir == 1 && n->v.x < 3 || n->dir == -1 && n->v.x > -3)
    {
        if (n->cx && fabsf(n->v.x) == 0.2f) n->p.x -= 1.4f * n->dir;
        if (n->cy && n->old.y != 0 && solid(m, n->p, n->w, n->h)) n->p.x -= n->v.x + n->dir;
        if (n->dir == -1 && n->v.x < 0.01 || n->dir == 1 && n->v.x > -0.01) n->v.x += 0.2f * n->dir; else n->v.x *= 0.93f;
    }
    gravity(n); mobMove(m, n, 0);
}

/// Stands, throws a fireball at 100, 200 and 300, and goes somewhere else at 650. Returns 1 for a throw, 2 when it wants a new place.
static int imp(const Map *m, Mob *n, V2 player)
{
    int r = 0; face(n, player); n->v.x *= 0.93f; if (n->v.x > -0.1 && n->v.x < 0.1) n->v.x = 0;
    if (n->ai0 == 0) n->ai0 = 500;
    if (n->ai2 != 0 && n->ai3 != 0) { n->p.x = n->ai2 * 16 - n->w / 2 + 8; n->p.y = n->ai3 * 16 - n->h; n->v.x = n->v.y = 0; n->ai2 = n->ai3 = 0; }
    n->ai0++; if (n->ai0 == 100 || n->ai0 == 200 || n->ai0 == 300) n->ai1 = 30;
    if (n->ai0 >= 650) { n->ai0 = 1; r = 2; }
    if (n->ai1 > 0) { n->ai1--; if (n->ai1 == 25) r = 1; }
    gravity(n); mobMove(m, n, 0); return r;
}
#define RND(r, n) ((int)((*(r) = *(r) * 1664525u + 1013904223u) >> 8) % (n))
/// Finds the imp a floor within 20 blocks of the player, not too close.
static void impPlace(const Map *m, Mob *n, V2 p, V2 v, unsigned *r)
{
    int px = (int)(p.x + PW / 2) / 16, py = (int)(p.y + PH / 2) / 16, mx = (int)(n->p.x + n->w / 2) / 16, my = (int)(n->p.y + n->h / 2) / 16;
    for (int k = 0; k < 100; k++)
    {
        int x = px + RND(r, 41) - 20;
        for (int y = py + RND(r, 41) - 20; y < py + 20; y++)
        {
            if (y >= my - 1 && y <= my + 1 && x >= mx - 1 && x <= mx + 1 || !TILE(x, y)) continue;
            int ok = !(code(m, x, y - 1) & LAVA) ; for (int i = x - 1; i <= x + 1 && ok; i++) for (int j = y - 4; j <= y - 1; j++) if (!OPENISH(TILE(i, j))) ok = 0;
            if (!ok) continue;
            float ax0 = p.x + (v.x < 0 ? v.x * 20 : 0), ax1 = p.x + PW + (v.x > 0 ? v.x * 20 : 0), ay0 = p.y + (v.y < 0 ? v.y * 20 : 0), ay1 = p.y + PH + (v.y > 0 ? v.y * 20 : 0);
            if (ax0 < x * 16 + 96 && ax1 > x * 16 - 80 && ay0 < y * 16 + 96 && ay1 > y * 16 - 80) break;
            n->ai1 = 20; n->ai2 = x; n->ai3 = y; return;
        }
    }
}
/// Something burning hot against the body?
static int hotTouch(const Map *m, V2 p, int W, int H)
{
    int a = (int)((p.x - 1) / 16.f), b = (int)((p.x + W + 1) / 16.f), c = (int)((p.y - 1) / 16.f), d = (int)((p.y + H + 1) / 16.f);
    if (none(m, 3, a, b + 1, c, d + 1)) return 0;
    for (int i = a; i <= b; i++) for (int j = c; j <= d; j++) if (code(m, i, j) & HOT) if (p.x + W + 0.5f > i * 16 && p.x - 0.5f < i * 16 + 16 && p.y + H + 0.5f > j * 16 && p.y - 0.5f < j * 16 + 16) return 1;
    return 0;
}

/// Damage after armor. The game rolls 85 to 115 percent first; roll is that factor.
static int harm(float damage, int defense, float roll) { float d = roundf(damage * roll) - defense * 0.5f; return d < 1 ? 1 : (int)d; }
/// Hit by something of the player's: life off, and thrown back.
static void strike(Mob *n, int damage, float knock, int dir, int crit)
{
    n->life -= damage; knock *= n->resist; if (knock <= 0) return;
    if (knock > 8) knock = 8 + (knock - 8) * 0.9f;
    if (crit) knock *= 1.4f;
    int fly = n->type == HELLBAT || n->type == DEMON;
    if (damage * 10 > n->lifeMax)
    {
        if (dir < 0 && n->v.x > -knock) { if (n->v.x > 0) n->v.x -= knock; n->v.x -= knock; if (n->v.x < -knock) n->v.x = -knock; }
        else if (dir > 0 && n->v.x < knock) { if (n->v.x < 0) n->v.x += knock; n->v.x += knock; if (n->v.x > knock) n->v.x = knock; }
        float up = knock * (fly ? -0.5f : -0.75f); if (n->v.y > up) { n->v.y += up; if (n->v.y < up) n->v.y = up; }
    }
    else { n->v.y = -knock * (fly ? 0.5f : 0.75f) * n->resist; n->v.x = knock * dir * n->resist; }   // yes, twice
}
static int touch(V2 a, int W, int H, V2 b, int W2, int H2) { int x = a.x, y = a.y, u = b.x, v = b.y; return x < u + W2 && u < x + W && y < v + H2 && v < y + H; }

/// What flies: 1 is an arrow, 44 a demon's sickle. Returns 0 when it hits a wall.
typedef struct { V2 p, v; int type, on, w, h, damage; float age; } Shot;
static int shotMove(const Map *m, Shot *s)
{
    if (s->type == BALL) { s->p.x += s->v.x; s->p.y += s->v.y; return 1; }
    s->age++; int W = s->w, H = s->h;
    if (s->type == 44) { if (s->age >= 30) { if (s->age < 100) { s->v.x *= 1.06f; s->v.y *= 1.06f; } else s->age = 200; } W -= 36; H -= 36; }
    else { if (s->age >= 15) { s->age = 15; s->v.y += 0.1f; } if (s->v.y > 16) s->v.y = 16; }
    V2 c = { s->p.x + s->w * 0.5f - W * 0.5f, s->p.y + s->h * 0.5f - H * 0.5f }, was = s->v, v = tileCollision(m, c, was, W, H, 1, 1, 0);
    s->v = v; if (v.x != was.x || v.y != was.y) return s->on = 0;
    int wet = wetIn(m, s->p, s->w, s->h); s->p.x += v.x * (wet ? 0.5f : 1); s->p.y += v.y * (wet ? 0.5f : 1); return 1;
}
