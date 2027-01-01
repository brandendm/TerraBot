// Getting from A to B in real ground by the game's own rules for the body, thousands of trips side by side. The network holds the keys and the hook; what it carries changes from trip to trip.
// Ground: pieces of generated test worlds. Copied: running, jumping, falling, water, steps, platforms, half blocks (every floor slope counts as one), hooks, wings, a cloud jump, dashes, falls that hurt, lava (deadly).
// Not in it: enemies, digging, placing blocks, ropes, mounts, doors, slopes on ceilings (solid).   cc -O3 -march=native -ffast-math -fopenmp -shared -fPIC -o move.so move.c -lm
#include <math.h>
#include <string.h>
#include <stdlib.h>
#include <stdint.h>
#define CW 220
#define CH 150
#define FAR 65535
#define PX 27
#define PY 23
#define OBS (46 + PX * PY)
#define EVERY 4
typedef struct { const uint8_t *t; int w, h; } Land; static Land L[64]; static int NL;
void land(const uint8_t *t, int w, int h) { L[NL].t = t; L[NL].w = w; L[NL++].h = h; }
enum { AIR, SOLID, PLAT, HALF, LAVA, WATER, TOP, WEB, SOFT, IRON, SPIKE, THORN };
typedef struct { float run, acc, js; int jh, wings; float wup; float hr, hs, hp; int hn, cloud; float ds; int dd, nofall, pick, swing, blocks; } Gear;
typedef struct {
    unsigned r; int l, x0, y0, t, limit, jump, was, ground, wing, clouds, face, delay, dashing, over, life, hs[3], fixed, gx, gy, d0, best; float x, y, vx, vy, hx[3], hy[3], hvx, hvy, fall; int shot; float sx, sy; Gear g, set; int far; uint16_t d[CW * CH]; int blocks, cool, dug, harm, safe; uint8_t t0[CW * CH];
} M;
static unsigned rnd(M *m) { m->r ^= m->r << 13; m->r ^= m->r >> 17; m->r ^= m->r << 5; return m->r; }
static float u(M *m) { return (rnd(m) & 0xffffff) / 16777216.f; }
static int R(M *m, int a, int b) { return a + (int)(u(m) * (b - a + 1)); }
static int at(const M *m, int x, int y) { if (x < 1 || y < 1 || x >= CW - 1 || y >= CH - 1) return SOLID; return m->t0[y * CW + x]; }
#define FULL(t) ((t) == SOLID || (t) == SOFT || (t) == IRON || (t) == SPIKE)
#define HARD(t) (FULL(t) || (t) == HALF || (t) == TOP)
static void copy(M *m) { const Land *l = L + m->l; for (int y = 0; y < CH; y++) { int Y = y + m->y0; for (int x = 0; x < CW; x++) { int X = x + m->x0; m->t0[y * CW + x] = X < 0 || Y < 0 || X >= l->w || Y >= l->h ? SOLID : l->t[(size_t)Y * l->w + X]; } } }
// Ticks to dig one tile, 0 for nothing there, -1 for never.
static int work(const M *m, int t) { if (!HARD(t)) return t == LAVA ? -1 : 0; if (!m->g.pick || t == IRON || t == SPIKE) return -1; int p = t == SOFT ? m->g.pick * 2 : m->g.pick; return (99 / p + 1) * m->g.swing; }
static int digs(const M *m, int x, int y, int t) { if (HARD(t) && (at(m, x, y - 1) == LAVA || at(m, x - 1, y) == LAVA || at(m, x + 1, y) == LAVA)) return -1; return work(m, t); }
static int room(const M *m, int x, int y) { for (int i = 0; i < 2; i++) for (int j = 0; j < 3; j++) { int t = at(m, x + i, y + j); if (FULL(t) || t == TOP || t == LAVA || (t == HALF && j < 2)) return 0; } return 1; }
// How far every place is from the goal for somebody two wide and three high, in steps of a walk (five ticks): through the air, and with a pick also through the ground, for what the digging takes.
#define RING 512
static void flood(M *m)
{
    static _Thread_local int nxt[4 * CW * CH + 1], who[4 * CW * CH + 1], head[RING]; int e_ = 0; memset(m->d, 255, sizeof m->d); memset(head, 255, sizeof head); int g = m->gy * CW + m->gx, left = 1, up = !m->g.hr && !m->g.wings ? 3 : 0; m->d[g] = 0; who[0] = g; nxt[0] = -1; head[0] = e_++;
    static _Thread_local uint8_t done[CW * CH], hot[CW * CH]; memset(done, 0, sizeof done); memset(hot, 0, sizeof hot);
    // Within reach of lava every step counts as nine: rather a detour than a way along its shore.
    for (int y = 1; y < CH - 1; y++) for (int x = 1; x < CW - 1; x++) if (m->t0[y * CW + x] == LAVA && !(m->t0[(y - 1) * CW + x] == LAVA && m->t0[y * CW + x - 1] == LAVA && m->t0[y * CW + x + 1] == LAVA)) for (int j = y - 6 < 0 ? 0 : y - 6; j <= y + 1; j++) for (int i = x - 3 < 0 ? 0 : x - 3; i <= x + 2 && i < CW; i++) hot[j * CW + i] = 1;
    for (int y = 1; y < CH - 1; y++) for (int x = 1; x < CW - 1; x++) if (m->t0[y * CW + x] >= SPIKE) for (int j = y - 3 < 0 ? 0 : y - 3; j <= y + 1; j++) for (int i = x - 2 < 0 ? 0 : x - 2; i <= x + 1 && i < CW; i++) hot[j * CW + i] = 1;
    for (int at_ = 0; left > 0; at_++) for (int e; (e = head[at_ % RING]) >= 0;)
    {
        int c = who[e]; head[at_ % RING] = nxt[e]; left--; if (done[c] || m->d[c] != at_) continue; done[c] = 1; int x = c % CW, y = c / CW;
        for (int k = 0; k < 4; k++)
        {
            static const int dx[] = { 1, -1, 0, 0 }, dy[] = { 0, 0, 1, -1 }; int nx = x + dx[k], ny = y + dy[k], n = ny * CW + nx; if (nx < 1 || ny < 1 || nx >= CW - 2 || ny >= CH - 3 || done[n]) continue;
            int cost = hot[n] ? 9 : 1, no = 0; if (k == 2) cost += up;   // from below: upwards
            // what is new in the way on the step from there to here
            if (k < 2) { int X = k == 0 ? x : x + 1; for (int j = 0; j < 3; j++) { int t = at(m, X, y + j), w = t == HALF && j == 2 ? 0 : digs(m, X, y + j, t); if (w < 0) { no = 1; break; } cost += (w + 4) / 5; } } else { int Y = k == 2 ? y : y + 2; for (int i = 0; i < 2; i++) { int t = at(m, x + i, Y), w = t == HALF && k == 3 ? 0 : digs(m, x + i, Y, t); if (w < 0) { no = 1; break; } cost += (w + 4) / 5; } }
            if (no || at_ + cost >= FAR) continue; if (cost >= RING) cost = RING - 1; if (!m->g.pick && !room(m, nx, ny)) continue; if (at_ + cost < m->d[n]) { m->d[n] = at_ + cost; int h = (at_ + cost) % RING; who[e_] = n; nxt[e_] = head[h]; head[h] = e_++; left++; }
        }
    }
}
static int stand(const M *m, int x, int y) { if (!room(m, x, y)) return 0; int a = at(m, x, y + 3), b = at(m, x + 1, y + 3); return FULL(a) || a == PLAT || a == HALF || FULL(b) || b == PLAT || b == HALF; }
static Gear some(M *m)
{
    Gear g = { .run = 3, .acc = .08f, .js = 5.01f, .jh = 15 }; if (u(m) < .7f) { static const int p[] = { 35, 40, 50, 55, 100 }, w[] = { 15, 13, 11, 17, 18 }; int k = R(m, 0, 4); g.pick = p[k]; g.swing = w[k]; g.blocks = u(m) < .8f ? R(m, 10, 200) : 0; }
    if (u(m) < .5f) { g.run = u(m) < .5f ? 6 : 6.75f; } if (u(m) < .25f) { g.jh = 20; g.js = 6.51f; }
    if (u(m) < .65f) { int k = R(m, 0, 4); static const float r[] = { 300, 300, 400, 440, 440 }, s[] = { 10, 11.5f, 14, 15, 17 }; static const int n[] = { 1, 1, 3, 1, 3 }; g.hr = r[k]; g.hs = s[k]; g.hn = n[k]; g.hp = 11; }
    if (u(m) < .3f) { g.wings = R(m, 0, 1) ? 100 : 160; g.wup = 7.5f; } if (u(m) < .3f) g.cloud = R(m, 1, 2); if (u(m) < .3f) { int k = R(m, 0, 1); g.ds = k ? 16.9f : 14.5f; g.dd = k ? 20 : 30; } g.nofall = u(m) < .3f; return g;
}
static int nearest(const M *m, float x, float y) { int cx = (int)floorf(x / 16), cy = (int)floorf((y + 41) / 16) - 2, b = FAR; for (int i = 0; i < 2; i++) for (int j = 0; j > -2; j--) { int X = cx + i, Y = cy + j; if (X > 0 && Y > 0 && X < CW - 2 && Y < CH - 3 && m->d[Y * CW + X] < b) b = m->d[Y * CW + X]; } return b; }
static int lavaby(const M *m, int x, int y) { for (int j = y - 6; j <= y + 12; j += 2) for (int i = x - 12; i <= x + 13; i += 2) if (i > 0 && j > 0 && i < CW && j < CH && m->t0[j * CW + i] == LAVA) return 1; return 0; }
static void start(M *m)
{
    m->g = m->fixed ? m->set : some(m);
    int lesson = !m->fixed && u(m) < .35f;   // a third of the trips begin or end beside lava
    for (;;)
    {
        m->l = R(m, 0, NL - 1); Land *l = L + m->l; m->x0 = R(m, 45, l->w - CW - 45); m->y0 = R(m, (int)(l->h * (lesson ? .55f : .22f)), l->h - CH - 45); copy(m); int ok = 0;
        for (int k = 0; k < 60 && !ok; k++) { m->gx = R(m, 3, CW - 6); m->gy = R(m, 3, CH - 8); ok = stand(m, m->gx, m->gy); } if (!ok) continue; flood(m);
        ok = 0; for (int k = 0; k < 80 && !ok; k++) { int x = R(m, 3, CW - 6), y = R(m, 3, CH - 8), d = m->d[y * CW + x]; if (d >= 25 && d <= (m->far ? m->far : m->g.pick ? 260 : 180) && stand(m, x, y) && (!lesson || lavaby(m, x, y) || lavaby(m, m->gx, m->gy))) { ok = 1; m->x = x * 16 + 6; m->y = (y + 3) * 16 - 42; m->d0 = d; } } if (ok) break;
    }
    m->best = m->d0; m->vx = m->vy = 0; m->t = m->jump = m->was = m->ground = m->delay = m->dashing = m->over = 0; m->life = 200; m->wing = m->g.wings; m->clouds = m->g.cloud; m->face = 1; m->hs[0] = m->hs[1] = m->hs[2] = 0; m->shot = 0; m->blocks = m->g.blocks; m->cool = 0; m->safe = 0; m->dug = -1; m->harm = 0; m->fall = m->y; m->limit = 60 * (12 + m->d0 / 5);
}
// The game's TileCollision
static void collide(M *m, float *VX, float *VY, int down)
{
    float vx = *VX, vy = *VY, rx = vx, ry = vy, X = m->x, Y = m->y, nx = X + vx, ny = Y + vy; int a = -1, b = -1, c = -1, d = -1;
    int x1 = (int)floorf(X / 16) - 2, x2 = (int)floorf((X + 20) / 16) + 3, y1 = (int)floorf(Y / 16) - 2, y2 = (int)floorf((Y + 42) / 16) + 3;
    for (int i = x1; i < x2; i++) for (int j = y1; j < y2; j++)
    {
        int t = at(m, i, j); if (!HARD(t) && t != PLAT) continue; float tx = i * 16, ty = j * 16, h = 16; if (t == HALF) { ty += 8; h = 8; } if (t == TOP) h = 8;
        if (!(nx + 20 > tx && nx < tx + 16 && ny + 42 > ty && ny < ty + h)) continue; int top = t == PLAT;
        if (Y + 42 <= ty) { if (top && down) continue; c = i; d = j; if (h < 16) d++; if (c != a) { ry = ty - (Y + 42); } }
        else if (top) continue;
        else if (X + 20 <= tx) { a = i; b = j; if (b != d) rx = tx - (X + 20); if (c == a) ry = vy; }
        else if (X >= tx + 16) { a = i; b = j; if (b != d) rx = tx + 16 - X; if (c == a) ry = vy; }
        else if (Y >= ty + h) { c = i; d = j; ry = ty + h - Y + .01f; if (d == b) rx = vx; }
    }
    *VX = rx; *VY = ry;
}
static int clear(M *m, float x, float y) { for (int i = (int)floorf(x / 16); i <= (int)floorf((x + 19.9f) / 16); i++) for (int j = (int)floorf(y / 16); j <= (int)floorf((y + 41.9f) / 16); j++) { int t = at(m, i, j); if (FULL(t) || (t == HALF && y + 41.9f > j * 16 + 8) || (t == TOP && y < j * 16 + 8)) return 0; } return 1; }
static int touches(M *m, int what) { for (int i = (int)floorf(m->x / 16); i <= (int)floorf((m->x + 19) / 16); i++) for (int j = (int)floorf((m->y + 4) / 16); j <= (int)floorf((m->y + 38) / 16); j++) if (at(m, i, j) == what) return 1; return 0; }
static void unhook(M *m) { m->hs[0] = m->hs[1] = m->hs[2] = 0; }
// The hands: 1 to 4 dig what is in the way to the left, right, above, below; 5 puts a block under the feet. As with a mouse that finds the right tile by itself, never further than three tiles.
static void hands(M *m, int what)
{
    if (m->cool > 0) { m->cool--; return; } if (!what) return; int l = (int)floorf(m->x / 16), r = (int)floorf((m->x + 19.9f) / 16), t = (int)floorf(m->y / 16), b = (int)floorf((m->y + 41.9f) / 16);
    if (what == 5)
    {
        if (m->blocks <= 0) return; int x = (int)floorf((m->x + 10) / 16), y = (int)ceilf((m->y + 41.99f) / 16); if (y < 2 || y >= CH - 2 || x < 2 || x >= CW - 2) return; int k = at(m, x, y); if (k != AIR && k != WATER && k != WEB) return;
        int by = 0; static const int dx[] = { 1, -1, 0, 0 }, dy[] = { 0, 0, 1, -1 }; for (int i = 0; i < 4; i++) { int q = at(m, x + dx[i], y + dy[i]); by |= HARD(q) || q == PLAT; } if (!by) return; m->t0[y * CW + x] = SOLID; m->blocks--; m->cool = 12; return;
    }
    if (!m->g.pick) return; int x = -1, y = -1;
    if (what < 3) { for (int k = 1; k <= 2 && x < 0; k++) { int c = what == 1 ? l - k : r + k; for (int j = t; j <= b; j++) if (HARD(at(m, c, j))) { x = c; y = j; break; } } }
    else if (what == 3) { for (int k = 1; k <= 3 && x < 0; k++) for (int i = l; i <= r; i++) if (HARD(at(m, i, t - k))) { x = i; y = t - k; break; } }
    else for (int k = 1; k <= 2 && x < 0; k++) for (int i = l; i <= r; i++) if (HARD(at(m, i, b + k))) { x = i; y = b + k; break; }
    if (x < 2 || y < 2 || x >= CW - 2 || y >= CH - 2) return; int c = y * CW + x, k = m->t0[c]; m->cool = m->g.swing - 1; if (k == IRON || k == SPIKE) return; if (c != m->dug) { m->dug = c; m->harm = 0; } m->harm += k == SOFT ? m->g.pick * 2 : m->g.pick; if (m->harm < 100) return;
    m->dug = -1; m->harm = 0; if (k == SOLID || k == SOFT) m->blocks++; int wet = AIR; static const int nx[] = { 0, 1, -1 }, ny[] = { -1, 0, 0 }; for (int i = 0; i < 3; i++) { int q = at(m, x + nx[i], y + ny[i]); if (q == LAVA) wet = LAVA; else if (q == WATER && wet != LAVA) wet = WATER; } m->t0[c] = wet; if (wet == LAVA) for (int j = y + 1; j < CH - 2 && j < y + 14 && m->t0[j * CW + x] == AIR; j++) m->t0[j * CW + x] = LAVA;   // what stands beside it runs in
    for (int i = 0; i < 3; i++) if (m->hs[i] && (int)(m->hx[i] / 16) == x && (int)(m->hy[i] / 16) == y) m->hs[i] = 0;
}
static void tick(M *m, int dir, int up, int down, int throw, int dash, int hand)
{
    hands(m, hand);
    Gear *g = &m->g; m->t++; int wet = touches(m, WATER), hang = m->hs[0] || m->hs[1] || m->hs[2]; float grav = wet ? .2f : .4f, mf = wet ? 5 : 10.01f, js = wet ? 6.01f : g->js; int jh = wet ? 30 : g->jh; if (dir) m->face = dir;
    // the legs
    float *vx = &m->vx, sl = .2f, ac = g->acc;
    if (dir && *vx * dir < 3) { if (*vx * dir < -sl) *vx += dir * sl; *vx += dir * ac; } else if (dir && *vx * dir < g->run) { if (m->vy == 0) *vx += dir * ac * .2f; }
    else if (!dir || *vx * dir <= g->run || m->vy == 0) { float s = m->vy == 0 ? sl : sl * .5f; if (*vx > s) *vx -= s; else if (*vx < -s) *vx += s; else *vx = 0; }
    int fly = 0, rel = !m->was;
    if (hang)
    {
        float hx = 0, hy = 0; int n = 0; for (int k = 0; k < 3; k++) if (m->hs[k]) { hx += m->hx[k]; hy += m->hy[k]; n++; } hx = hx / n - m->x - 10; hy = hy / n - m->y - 21; float dd = sqrtf(hx * hx + hy * hy), k = dd > g->hp ? g->hp / dd : 1; int still = m->vy == 0; m->vx = hx * k; m->vy = hy * k; m->wing = g->wings; m->clouds = g->cloud; m->fall = m->y; m->jump = 0; (void)still;
        if (up && rel) { if (fabsf(m->vy) < .02f && !down) { m->vy = -js; m->jump = jh / 2; } else m->vy += .01f; unhook(m); hang = 0; }
    }
    else
    {
        if (up)
        {
            if (m->jump > 0) { if (m->vy == 0) m->jump = 0; else { m->vy = -js; m->jump--; } }
            else if (m->vy == 0 && rel) { m->vy = -js; m->jump = jh; m->clouds = g->cloud; }
            else if (rel && m->clouds > 0 && m->vy != 0) { m->clouds--; m->vy = -js; m->jump = jh * 3 / 4; m->fall = m->y; }
            else if (m->wing > 0 && m->vy != 0) { fly = 1; m->wing--; m->vy -= .1f; if (m->vy > 0) m->vy -= .5f; else if (m->vy > -js * .5f) m->vy -= .1f; if (m->vy < -js * 1.5f) m->vy = -js * 1.5f; m->fall = m->y; }
        }
        else m->jump = 0;
        if (m->vy == 0) m->wing = g->wings;
        if (!fly) { m->vy += grav; if (m->vy > mf) m->vy = mf; if (up && g->wings && m->wing == 0 && m->vy > mf / 3) { m->vy = mf / 3; m->fall = m->y; } }
    }
    m->was = up;
    // dashes
    if (g->ds > 0) { if (m->delay > 0) m->delay--; if (m->dashing) { float v = fabsf(m->vx), lim = g->run > 3 ? g->run : 3; if (v > 12) m->vx *= g->dd == 20 ? .992f : .985f; else if (v > lim) m->vx *= g->dd == 20 ? .96f : .94f; else { m->dashing = 0; m->delay = g->dd; } } else if (dash && !m->delay && !hang) { m->vx = m->face * g->ds; m->dashing = 1; } }
    if (touches(m, WEB) && !hang) { if (*vx > 1) *vx = 1; if (*vx < -1) *vx = -1; *vx *= fabsf(*vx) > .75f ? .85f : .6f; if (m->vy > 1) m->vy = 1; if (m->vy < -5) m->vy = -5; m->vy *= m->vy < 0 ? .96f : .3f; m->jump = 0; m->fall = m->y; }
    // steps up, collision
    float wx = m->vx;
    if (m->vy >= grav && !hang && !down && wx) { float nx = m->x + wx; if (!clear(m, nx, m->y)) for (int s = 8; s <= 16; s += 8) { float bottom = floorf((m->y + 42 + 1) / 8) * 8 - s; if (m->y + 42 - bottom <= 16.1f && clear(m, m->x, bottom - 42) && clear(m, nx, bottom - 42)) { m->y = bottom - 42; break; } } }
    if (m->vy == grav && !hang && !down) // down a step without falling
    { float nx = m->x + m->vx, b = m->y + 42, top = 1e9f; for (int i = (int)floorf(nx / 16); i <= (int)floorf((nx + 19.99f) / 16); i++) for (int j = (int)floorf(b / 16); j <= (int)floorf((b + 16) / 16); j++) { int t = at(m, i, j); if (!HARD(t) && t != PLAT) continue; float y = j * 16 + (t == HALF ? 8 : 0); if (y >= b - .01f && y < top) top = y; } if (top > b + .5f && top <= b + 16.1f && clear(m, m->x, top - 42)) m->y = top - 42; }
    float cx = m->vx, cy = m->vy; collide(m, &cx, &cy, down); int stopy = cy != m->vy, floor_ = stopy && m->vy > 0; if (stopy && m->vy < 0) m->jump = 0; if (cx != m->vx) { m->vx = cx; m->dashing = 0; } m->vy = cy;
    float k = wet ? .5f : 1; m->x += stopy || !wet || cx == 0 ? cx : cx * k; m->y += stopy ? cy : cy * k; m->ground = floor_;
    if (m->y < m->fall || wet) m->fall = m->y;
    if (floor_) { float n = (m->y - m->fall) / 16; if (n > 25 && !g->nofall && !g->wings) m->life -= (int)((n - 25) * 10); m->fall = m->y; m->wing = g->wings; }
    // the hook
    if (throw && g->hr && !m->shot) { if (g->hn == 1) unhook(m);   // a single hook lets go of the old place as it is thrown
        static const float an[] = { 0, 25, 50, 70, 90, -25, -50, -70, -90 }; float q = an[throw - 1] * .0174533f; m->shot = 3; m->sx = m->x + 10; m->sy = m->y + 21; m->hvx = sinf(q) * g->hs; m->hvy = -cosf(q) * g->hs; }
    if (m->shot > 2) { if (--m->shot == 2) m->shot = 1; } else if (m->shot)
    {
        m->sx += m->hvx; m->sy += m->hvy; float dx = m->sx - m->x - 10, dy = m->sy - m->y - 21, dd = sqrtf(dx * dx + dy * dy); 
        if (m->shot == 2) { float s = 11 + g->hs * .3f; if (dd < s + 12) m->shot = 0; else { m->hvx = -dx / dd * s; m->hvy = -dy / dd * s; } }
        else
        {
            int got = 0; for (int i = (int)floorf((m->sx - 5) / 16); i <= (int)floorf((m->sx + 4.9f) / 16) && !got; i++) for (int j = (int)floorf((m->sy - 5) / 16); j <= (int)floorf((m->sy + 4.9f) / 16); j++)
            { int t = at(m, i, j); if (!HARD(t) && t != PLAT) continue; int k = 0; if (g->hn == 1) unhook(m); else { int o = 1 << 30; for (int z = 0; z < 3; z++) { if (m->hs[z] == 0) { k = z; break; } if (m->hs[z] < o) { o = m->hs[z]; k = z; } } } m->hs[k] = m->t + 1; m->hx[k] = i * 16 + 8; m->hy[k] = j * 16 + 8 + (t == HALF ? 4 : 0); got = 1; break; }
            if (got) m->shot = 0; else if (dd > g->hr) m->shot = 2;
        }
    }
    if (m->safe > 0) m->safe--; else { int hit = 0; for (int i = (int)floorf((m->x - 2) / 16); i <= (int)floorf((m->x + 22) / 16) && !hit; i++) for (int j = (int)floorf((m->y - 2) / 16); j <= (int)floorf((m->y + 44) / 16); j++) { int t = at(m, i, j); if (t == SPIKE || t == THORN) { hit = 1; break; } } if (hit) { m->life -= 45; m->safe = 40; } }
    if (touches(m, LAVA) || m->life <= 0) m->over = 1; else { float dx = m->x + 10 - (m->gx * 16 + 16), dy = m->y + 42 - (m->gy + 3) * 16; if (fabsf(dx) < 24 && fabsf(dy) < 26) m->over = 2; else if (m->t >= m->limit) m->over = 3; }
}
static void look(M *m, float *o)
{
    memset(o, 0, OBS * sizeof *o); int n = 0; Gear *g = &m->g; float X = m->x + 10, Y = m->y + 21;
    o[n++] = g->run / 6; o[n++] = g->js / 6; o[n++] = g->jh / 20.f; o[n++] = g->hr / 400; o[n++] = g->hs / 15; o[n++] = g->hn / 3.f; o[n++] = g->wings / 100.f; o[n++] = g->cloud / 2.f; o[n++] = g->ds / 15; o[n++] = g->dd / 30.f; o[n++] = g->nofall;
    o[n++] = m->vx / 6; o[n++] = m->vy / 8; o[n++] = m->ground; o[n++] = m->jump / 15.f; o[n++] = g->wings ? m->wing / (float)g->wings : 0; o[n++] = m->clouds; o[n++] = m->was; o[n++] = m->delay / 30.f; o[n++] = m->dashing; o[n++] = m->life / 200.f; o[n++] = (m->y - m->fall) / 400; o[n++] = m->face; o[n++] = touches(m, WATER);
    o[n++] = m->shot == 1 || m->shot > 2; o[n++] = m->shot == 2; if (m->shot) { o[n] = (m->sx - X) / 300; o[n + 1] = (m->sy - Y) / 300; } n += 2; { int k = 0; float hx = 0, hy = 0; for (int i = 0; i < 3; i++) if (m->hs[i]) { hx += m->hx[i]; hy += m->hy[i]; k++; } o[n++] = k; if (k) { o[n] = (hx / k - X) / 300; o[n + 1] = (hy / k - Y) / 300; } n += 2; }
    o[n++] = (m->gx * 16 + 16 - X) / 1000; o[n++] = (m->gy * 16 + 27 - Y) / 1000; o[n++] = fmodf(X, 16) / 16; o[n++] = fmodf(m->y + 42, 16) / 16;
    // the way there through the air: 5, 12 and 25 steps on
    int cx = (int)floorf(m->x / 16), cy = (int)floorf((m->y + 41) / 16) - 2, bx = cx, by = cy, bd = FAR; for (int i = 0; i < 2; i++) for (int j = 0; j > -2; j--) { int x = cx + i, y = cy + j; if (x > 0 && y > 0 && x < CW - 2 && y < CH - 3 && m->d[y * CW + x] < bd) { bd = m->d[y * CW + x]; bx = x; by = y; } }
    o[n++] = bd == FAR ? 2 : bd / 100.f; for (int k = 1, w = 0; k <= 25 && bd != FAR; k++) { static const int dx[] = { 1, -1, 0, 0 }, dy[] = { 0, 0, 1, -1 }; for (int z = 0; z < 4; z++) { int q = (z + k) & 3, i = (by + dy[q]) * CW + bx + dx[q]; if (m->d[i] < bd) { bd = m->d[i]; bx += dx[q]; by += dy[q]; break; } } if (k == 5 || k == 12 || k == 25) { o[n + w] = (bx * 16 + 16 - X) / 200; o[n + w + 1] = (by * 16 + 27 - Y) / 200; w += 2; } } n += 6;
    o[42] = g->pick ? (99 / g->pick + 1) * g->swing / 60.f : 0; o[43] = g->pick ? (99 / (g->pick * 2) + 1) * g->swing / 60.f : 0; o[44] = m->blocks > 100 ? 2 : m->blocks / 50.f; o[45] = m->harm / 100.f;
    n = 46; int px = (int)floorf(X / 16) - PX / 2, py = (int)floorf(Y / 16) - PY / 2 - 1; static const float V[] = { 0, 1, .4f, .8f, -1, -.2f, 1, -.4f, .9f, 1.3f, -.7f, -.6f }; for (int j = 0; j < PY; j++) for (int i = 0; i < PX; i++) o[n++] = V[at(m, px + i, py + j)];
}
static Gear gearof(const float *g) { return (Gear){ .run = g[0], .acc = .08f, .js = g[1], .jh = (int)g[2], .hr = g[3], .hs = g[4], .hp = 11, .hn = (int)g[5], .wings = (int)g[6], .wup = 7.5f, .cloud = (int)g[7], .ds = g[8], .dd = (int)g[9], .nofall = (int)g[10], .pick = (int)g[11], .swing = (int)g[12], .blocks = (int)g[13] }; }
int size(void) { return sizeof(M); } int obs(void) { return OBS; }
/// g: null for a new set each trip, else run, jump speed, jump height, hook range, speed, count, wing time, cloud jumps, dash speed, dash rest, no fall damage, pick, its ticks a swing, blocks
void begin(M *m, int n, unsigned seed, const float *g, int far) { for (int i = 0; i < n; i++) { memset(m + i, 0, sizeof *m); m[i].r = (seed * 7919u + i + 1) * 2654435761u | 1; m[i].far = far; if (g) { m[i].fixed = 1; m[i].set = gearof(g); } for (int k = 0; k < 5; k++) rnd(m + i); start(m + i); } }
void see(M *m, int n, float *o) { for (int i = 0; i < n; i++) look(m + i, o + i * OBS); }
/// a: five numbers each: way (0 left 1 none 2 right), 1 jump 2 down, hook (0 none, 1 to 9 a direction), dash, hands (1 to 4 dig left right up down, 5 a block below).  st: how it ended (1 dead 2 there 3 too slow), share of the way, seconds, length of the way
void step(M *m, int n, const int *a, float *r, uint8_t *d, float *o, float *st)
{
#pragma omp parallel for schedule(static)
    for (int i = 0; i < n; i++)
    {
        M *q = m + i; const int *k = a + i * 5; int was = nearest(q, q->x, q->y); int life = q->life; for (int t = 0; t < EVERY && !q->over; t++) tick(q, k[0] - 1, k[1] == 1, k[1] == 2, t ? 0 : k[2], t ? 0 : k[3], k[4]);
        int now = nearest(q, q->x, q->y); if (now == FAR) now = was; if (was == FAR) was = now; if (now < q->best) q->best = now;
        r[i] = .02f * (was - now) - .008f - (life - q->life) / 200.f * .5f; if (q->over == 1) r[i] -= 3; if (q->over == 2) r[i] += 1; if (q->over == 3) r[i] -= .5f; d[i] = q->over;
        st[i * 4] = q->over; st[i * 4 + 1] = q->over == 2 ? 1 : 1 - (float)q->best / q->d0; st[i * 4 + 2] = q->t / 60.f; st[i * 4 + 3] = q->d0; if (q->over) start(q); look(q, o + i * OBS);
    }
}
/// For checking against the real game: one body, keys for every tick, where it is after each.
void trace(M *m, int l, int x0, int y0, float x, float y, const float *g, const int *a, int n, float *out) { memset(m, 0, sizeof *m); m->l = l; m->x0 = x0; m->y0 = y0; m->x = x - x0 * 16; m->y = y - y0 * 16; m->fall = m->y; m->life = 9999; m->limit = 1 << 30; m->gx = m->gy = -999; m->face = 1; m->dug = -1; m->g = gearof(g); copy(m); for (int i = 0; i < n; i++) { tick(m, a[i * 4] - 1, a[i * 4 + 1] == 1, a[i * 4 + 1] == 2, a[i * 4 + 2], a[i * 4 + 3], 0); out[i * 4] = m->x + x0 * 16; out[i * 4 + 1] = m->y + y0 * 16; out[i * 4 + 2] = m->vx; out[i * 4 + 3] = m->vy; } }
/// The first look of a trip, to compare with the game's side of it (Mover.cs).
void peek(M *m, int l, int x0, int y0, float x, float y, int gx, int gy, const float *g, float *o) { memset(m, 0, sizeof *m); m->l = l; m->x0 = x0; m->y0 = y0; m->x = x - x0 * 16; m->y = y - y0 * 16; m->fall = m->y; m->life = 200; m->face = 1; m->gx = gx - x0; m->gy = gy - y0; m->g = gearof(g); m->wing = m->g.wings; m->clouds = m->g.cloud; m->blocks = m->g.blocks; m->dug = -1; copy(m); flood(m); look(m, o); }
