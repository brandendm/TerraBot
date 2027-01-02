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
#define OLD (46 + PX * PY)
#define MID (OLD + 5 + SEEN * 15 + AIMS * 4)
#define OBS (MID + 16 * 2 + 14 + 25 + SEEN * 3 + 7 + 11)
#define EVERY 4
#include "foes.h"
#define FOES 5
#define DARTS 6
#define SEEN 5
#define AIMS 4
typedef struct { const uint8_t *t; int w, h; } Land; static Land L[64]; static int NL;
// Lessons somebody built in the game (Crowd.cs): one piece of ground each, with its own start and goal. They make up a small share of practice, whatever they are like.
typedef struct { const uint8_t *t; int fx, fy, gx, gy, own; float g[18]; } Lesson; static Lesson LE[512]; static int NLE; static float lessons = .1f; void set_lessons(float p) { lessons = p; }
int lesson(const uint8_t *t, int fx, int fy, int gx, int gy) { if (NLE >= 512) return 0; LE[NLE++] = (Lesson){ t, fx, fy, gx, gy }; return NLE; }
void lesson_gear(const float *g) { if (NLE) { memcpy(LE[NLE - 1].g, g, sizeof LE[0].g); LE[NLE - 1].own = 1; } }   // what it was hard with: two in three trips there carry just that
void land(const uint8_t *t, int w, int h) { L[NL].t = t; L[NL].w = w; L[NL++].h = h; }
enum { AIR, SOLID, PLAT, HALF, LAVA, WATER, TOP, WEB, SOFT, IRON, SPIKE, THORN, SAND, CACT };
// Sand falls when what it lies on goes; a rolling cactus (two by two) comes loose when it loses its hold or a pick or an arrow hits it, and then it is the worst thing in the caves: about 70 a hit, and spikes wherever it bounces. All numbers measured in the game (drill prickle).
#define HURTS(t) ((t) == SPIKE || (t) == THORN || (t) == CACT)
#define HAZ 12
typedef struct { int on, kind, n, t; float x, y, vx, vy; } Haz; enum { ROLLER = 1, GRAINS, PRICK };
typedef struct { float run, acc, js; int jh, wings; float wup; float hr, hs, hp; int hn, cloud; float ds; int dd, nofall, pick, swing, blocks, life, def, dps, foes; } Gear;
typedef struct {
    unsigned r; int l, x0, y0, t, limit, jump, was, ground, wing, clouds, face, delay, dashing, over, life, hs[3], fixed, gx, gy, d0, best; float x, y, vx, vy, hx[3], hy[3], hvx, hvy, fall; int shot; float sx, sy; Gear g, set; int far; uint16_t d[CW * CH]; int blocks, cool, dug, harm, safe, heal, next, hitby, kills, again, saves, uses, lesson, built, idle, smother; unsigned decor; float ax, ay, bx, by; Foe f[FOES]; Dart q[DARTS]; Haz z[HAZ]; uint8_t t0[CW * CH];
} M;
static unsigned rnd(M *m) { m->r ^= m->r << 13; m->r ^= m->r >> 17; m->r ^= m->r << 5; return m->r; }
static float u(M *m) { return (rnd(m) & 0xffffff) / 16777216.f; }
static int R(M *m, int a, int b) { return a + (int)(u(m) * (b - a + 1)); }
static int at(const M *m, int x, int y) { if (x < 1 || y < 1 || x >= CW - 1 || y >= CH - 1) return SOLID; return m->t0[y * CW + x]; }
#define FULL(t) ((t) == SOLID || (t) == SOFT || (t) == IRON || (t) == SPIKE || (t) == SAND || (t) == CACT)
#define HARD(t) (FULL(t) || (t) == HALF || (t) == TOP)
// For the lesson about them: lenses of sand in the rock and rolling cacti on the floors, more than any world has, the same ones each time for the same place.
static void desert(M *m)
{
    unsigned keep = m->r; m->r = m->decor; for (int k = R(m, 5, 12); k > 0; k--) { int cx = R(m, 8, CW - 9), cy = R(m, 8, CH - 9); float rx = R(m, 4, 14), ry = R(m, 2, 7); for (int y = (int)(cy - ry); y <= cy + ry; y++) for (int x = (int)(cx - rx); x <= cx + rx; x++) if (x > 1 && y > 1 && x < CW - 2 && y < CH - 2 && (x - cx) * (x - cx) / rx / rx + (y - cy) * (y - cy) / ry / ry <= 1) { uint8_t *c = &m->t0[y * CW + x]; if ((*c == SOLID || *c == SOFT) && FULL(c[CW])) *c = SAND; } }
    for (int k = 0, n = 0; k < 900 && n < 16; k++) { int x = R(m, 4, CW - 6), y = R(m, 4, CH - 6); uint8_t *c = &m->t0[y * CW + x]; if (c[0] == AIR && c[1] == AIR && c[CW] == AIR && c[CW + 1] == AIR && FULL(c[2 * CW]) && FULL(c[2 * CW + 1]) && c[2 * CW] != CACT && c[2 * CW + 1] != CACT) { c[0] = c[1] = c[CW] = c[CW + 1] = CACT; n++; } }
    m->r = keep;
}
static void copy(M *m) { if (m->built) { memcpy(m->t0, LE[m->built - 1].t, sizeof m->t0); return; } const Land *l = L + m->l; for (int y = 0; y < CH; y++) { int Y = y + m->y0; for (int x = 0; x < CW; x++) { int X = x + m->x0; m->t0[y * CW + x] = X < 0 || Y < 0 || X >= l->w || Y >= l->h ? SOLID : l->t[(size_t)Y * l->w + X]; } } if (m->lesson == 2) desert(m); }
// Ticks to dig one tile, 0 for nothing there, -1 for never.
static int work(const M *m, int t) { if (!HARD(t)) return t == LAVA ? -1 : 0; if (!m->g.pick || t == IRON || t == SPIKE || t == CACT) return -1; int p = t == SOFT || t == SAND ? m->g.pick * 2 : m->g.pick; return (99 / p + 1) * m->g.swing + (t == SAND ? 15 : 0); }   // under sand one digs only if there is no other way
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
    for (int y = 1; y < CH - 1; y++) for (int x = 1; x < CW - 1; x++) if (HURTS(m->t0[y * CW + x])) for (int j = y - 3 < 0 ? 0 : y - 3; j <= y + 1; j++) for (int i = x - 2 < 0 ? 0 : x - 2; i <= x + 1 && i < CW; i++) hot[j * CW + i] = 1;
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
static void fighter(M *m, Gear *g, int p) { if (u(m) * 100 >= p) return; static const int L[] = { 100, 200, 300, 400, 500 }, D[] = { 4, 8, 16, 28, 45 }, W[] = { 12, 20, 40, 70, 120 }; int k = R(m, 0, 4); g->life = L[k]; g->def = D[R(m, k ? k - 1 : 0, k < 4 ? k + 1 : 4)]; g->dps = W[R(m, k ? k - 1 : 0, k < 4 ? k + 1 : 4)]; g->foes = R(m, 1, 4) + 10 * (u(m) < .65f); }
static int focus = 60; /* of a hundred trips so many with monsters */ void set_focus(int p) { focus = p; }
static int special; void set_special(int k) { special = k; }
/// One job, as the Twins' network had one: about after the Wall of Flesh, with what the bot really carries there (census of 99 games: 62% a hook, 45% boots, 200 to 400 life, mostly 5 defense) and up to good armor, monsters always.
static Gear after(M *m)
{
    Gear g = { .run = 3, .acc = .08f, .js = 5.01f, .jh = 15 }; if (u(m) < .5f) g.run = 6; if (u(m) < .1f) { g.jh = 20; g.js = 6.51f; } if (u(m) < .35f) g.cloud = 1; g.nofall = u(m) < .1f; if (u(m) < .08f) { g.wings = 100; g.wup = 7.5f; }
    if (u(m) < .7f) { int k = R(m, 0, 4); static const float r[] = { 300, 330, 400, 440, 400 }, v[] = { 10, 11.5f, 13, 15, 14 }; g.hr = r[k]; g.hs = v[k]; g.hn = k == 4 ? 3 : 1; g.hp = 11; }
    if (u(m) < .35f) { g.pick = 40; g.swing = 13; } else { g.pick = 100; g.swing = 18; } g.blocks = R(m, 30, 250); g.life = 200 + 20 * R(m, 0, 10); g.def = u(m) < .45f ? R(m, 4, 11) : R(m, 12, 40); g.dps = R(m, 30, 100); g.foes = 10 + R(m, 1, 4); return g;
}
static Gear gearof(const float *g);
static Gear some(M *m)
{
    if (special) return after(m);
    Gear g = { .run = 3, .acc = .08f, .js = 5.01f, .jh = 15 }; if (u(m) < .7f) { static const int p[] = { 35, 40, 50, 55, 100 }, w[] = { 15, 13, 11, 17, 18 }; int k = R(m, 0, 4); g.pick = p[k]; g.swing = w[k]; g.blocks = u(m) < .8f ? R(m, 10, 200) : 0; }
    if (u(m) < .5f) { g.run = u(m) < .5f ? 6 : 6.75f; } if (u(m) < .25f) { g.jh = 20; g.js = 6.51f; }
    if (u(m) < .65f) { int k = R(m, 0, 4); static const float r[] = { 300, 300, 400, 440, 440 }, s[] = { 10, 11.5f, 14, 15, 17 }; static const int n[] = { 1, 1, 3, 1, 3 }; g.hr = r[k]; g.hs = s[k]; g.hn = n[k]; g.hp = 11; }
    if (u(m) < .3f) { g.wings = R(m, 0, 1) ? 100 : 160; g.wup = 7.5f; } if (u(m) < .3f) g.cloud = R(m, 1, 2); if (u(m) < .3f) { int k = R(m, 0, 1); g.ds = k ? 16.9f : 14.5f; g.dd = k ? 20 : 30; } g.nofall = u(m) < .3f; fighter(m, &g, focus); return g;
}
static int nearest(const M *m, float x, float y) { int cx = (int)floorf(x / 16), cy = (int)floorf((y + 41) / 16) - 2, b = FAR; for (int i = 0; i < 2; i++) for (int j = 0; j > -2; j--) { int X = cx + i, Y = cy + j; if (X > 0 && Y > 0 && X < CW - 2 && Y < CH - 3 && m->d[Y * CW + X] < b) b = m->d[Y * CW + X]; } return b; }
static int lavaby(const M *m, int x, int y) { for (int j = y - 6; j <= y + 12; j += 2) for (int i = x - 12; i <= x + 13; i += 2) if (i > 0 && j > 0 && i < CW && j < CH && m->t0[j * CW + i] == LAVA) return 1; return 0; }
static int goal(M *m, int lesson, int tries) { for (int k = 0; k < tries; k++) { int x = R(m, 3, CW - 6), y = R(m, 3, CH - 8), d = m->d[y * CW + x]; if (d >= 25 && d <= (m->far ? m->far : m->g.pick ? 260 : 180) && stand(m, x, y) && (lesson != 1 || lavaby(m, x, y) || lavaby(m, m->gx, m->gy))) { m->x = x * 16 + 6; m->y = (y + 3) * 16 - 42; m->d0 = d; return 1; } } return 0; }
static int forced = -1; void set_lesson(int k) { forced = k; } static int shared = 8; /* trips that share a place and its map: drawing it took nearly all of the time */ void set_shared(int n) { shared = n; }
static void start(M *m)
{
    int ok = 0; Gear old = m->g;
    if (!m->fixed && m->uses > 0 && --m->uses > 0)
    {
        // Same place, same goal, same pick; from somewhere else and with other things on.
        int climbs = old.hr || old.wings; for (int k = 0; k < 20; k++) { m->g = some(m); if ((m->g.hr || m->g.wings) == climbs) break; } if ((m->g.hr || m->g.wings) != climbs) { m->g.hr = old.hr; m->g.hs = old.hs; m->g.hn = old.hn; m->g.hp = old.hp; m->g.wings = old.wings; m->g.wup = old.wup; }
        m->g.pick = old.pick; m->g.swing = old.swing; if (old.pick) { if (!m->g.blocks) m->g.blocks = old.blocks; } else m->g.blocks = 0; copy(m); ok = goal(m, m->lesson, 80);
    }
    if (!ok && !m->fixed && NLE && u(m) < lessons * shared / (1 - lessons + lessons * shared))
    {
        m->built = R(m, 1, NLE); m->lesson = 0; m->x0 = m->y0 = 0; const Lesson *l = LE + m->built - 1; m->g = l->own && u(m) < .67f ? gearof(l->g) : some(m); copy(m); m->gx = l->gx; m->gy = l->gy; flood(m); int d = m->d[l->fy * CW + l->fx]; if (d > 0 && d < 1500 && stand(m, l->fx, l->fy)) { m->x = l->fx * 16 + 6; m->y = (l->fy + 3) * 16 - 42; m->d0 = d; m->uses = 1; ok = 1; }
    }
    if (!ok)
    {
        m->built = 0; m->g = m->fixed ? m->set : some(m); { float q = u(m); m->lesson = forced >= 0 ? forced : m->fixed ? 0 : q < .28f ? 1 : q < .56f ? 2 : 0; } m->uses = shared;   // a good quarter of the trips begin or end beside lava, as many lead through sand and rolling cacti
        for (;;)
        {
            m->l = R(m, 0, NL - 1); Land *l = L + m->l; m->x0 = R(m, 45, l->w - CW - 45); m->y0 = R(m, (int)(l->h * (m->lesson == 1 ? .55f : .22f)), l->h - CH - 45); m->decor = rnd(m) | 1; copy(m); ok = 0;
            for (int k = 0; k < 60 && !ok; k++) { m->gx = R(m, 3, CW - 6); m->gy = R(m, 3, CH - 8); ok = stand(m, m->gx, m->gy); } if (!ok) continue; if (m->lesson == 1) { int hot = 0; for (int k = 0; k < CW * CH; k += 37) hot += m->t0[k] == LAVA; if (!hot) continue; } flood(m);
            if (goal(m, m->lesson, 80)) break;
        }
    }
    memset(m->z, 0, sizeof m->z); m->smother = 0; m->idle = 0; m->ax = m->bx = m->x; m->ay = m->by = m->y; m->best = m->d0; m->vx = m->vy = 0; m->t = m->jump = m->was = m->ground = m->delay = m->dashing = m->over = 0; m->life = m->g.life ? m->g.life : 200; m->safe = m->heal = m->kills = m->hitby = 0; memset(m->f, 0, sizeof m->f); memset(m->q, 0, sizeof m->q); m->next = R(m, 0, 200); m->wing = m->g.wings; m->clouds = m->g.cloud; m->face = 1; m->hs[0] = m->hs[1] = m->hs[2] = 0; m->shot = 0; m->blocks = m->g.blocks; m->cool = 0; m->safe = 0; m->dug = -1; m->harm = 0; m->fall = m->y; m->again = m->saves = 0; m->limit = 60 * (12 + m->d0 / 5);
}
// The game's TileCollision
static void box(const M *m, float X, float Y, const float W, const float H, float *VX, float *VY, int down)
{
    float vx = *VX, vy = *VY, rx = vx, ry = vy, nx = X + vx, ny = Y + vy; int a = -1, b = -1, c = -1, d = -1;
    int x1 = (int)floorf(X / 16) - 2, x2 = (int)floorf((X + W) / 16) + 3, y1 = (int)floorf(Y / 16) - 2, y2 = (int)floorf((Y + H) / 16) + 3;
    for (int i = x1; i < x2; i++) for (int j = y1; j < y2; j++)
    {
        int t = at(m, i, j); if (!HARD(t) && t != PLAT) continue; float tx = i * 16, ty = j * 16, h = 16; if (t == HALF) { ty += 8; h = 8; } if (t == TOP) h = 8;
        if (!(nx + W > tx && nx < tx + 16 && ny + H > ty && ny < ty + h)) continue; int top = t == PLAT;
        if (Y + H <= ty) { if (top && down) continue; c = i; d = j; if (h < 16) d++; if (c != a) { ry = ty - (Y + H); } }
        else if (top) continue;
        else if (X + W <= tx) { a = i; b = j; if (b != d) rx = tx - (X + W); if (c == a) ry = vy; }
        else if (X >= tx + 16) { a = i; b = j; if (b != d) rx = tx + 16 - X; if (c == a) ry = vy; }
        else if (Y >= ty + h) { c = i; d = j; ry = ty + h - Y + .01f; if (d == b) rx = vx; }
    }
    *VX = rx; *VY = ry;
}
static void collide(M *m, float *VX, float *VY, int down) { box(m, m->x, m->y, 20, 42, VX, VY, down); }
static int wall(const M *m, int x, int y) { return HARD(at(m, x, y)); }
// A clear line for an arrow.
static int sight(const M *m, float x, float y, float X, float Y) { float dx = X - x, dy = Y - y, n = (fabsf(dx) > fabsf(dy) ? fabsf(dx) : fabsf(dy)) / 8 + 1; for (int i = 1; i < (int)n; i++) { int t = at(m, (int)floorf((x + dx * i / n) / 16), (int)floorf((y + dy * i / n) / 16)); if (HARD(t)) return 0; } return 1; }
// Would an arrow on that line end in a rolling cactus? Then it is not shot.
static int thorny(const M *m, float x, float y, float X, float Y) { float dx = X - x, dy = Y - y, n = sqrtf(dx * dx + dy * dy) + .01f; dx /= n; dy /= n; for (int q = 1; q < 100; q++) { int t = at(m, (int)floorf((x + dx * q * 8) / 16), (int)floorf((y + dy * q * 8) / 16)); if (t == CACT) return 1; if (HARD(t)) return 0; } return 0; }
static void wound(M *m, float dmg, int dir, int knock)
{
    if (m->safe > 0) return; int d = (int)(dmg * (.85f + .3f * u(m)) - m->g.def * .5f); if (d < 1) d = 1; m->life -= d; m->hitby += d; m->safe = 40; if (knock && !m->hs[0] && !m->hs[1] && !m->hs[2]) { m->vx = 4.5f * dir; m->vy = -3.5f; m->jump = 0; }
}
static void dart(M *m, Foe *f, float speed, float g) { const float x = f->x + KIN[f->kin].w / 2.f, y = f->y + KIN[f->kin].h / 2.f; float dx = m->x + 10 - x, dy = m->y + 21 - y, n = sqrtf(dx * dx + dy * dy) + .01f; dy -= g * n / speed * n / speed * .5f; n = sqrtf(dx * dx + dy * dy) + .01f; for (int i = 0; i < DARTS; i++) if (!m->q[i].on) { m->q[i] = (Dart){ 1, 0, x, y, dx / n * speed, dy / n * speed, f->dmg * .8f, g }; return; } }
// Turns up out of sight, as the game does it: 62 to 84 blocks off to a side or 35 to 47 up or down; here somewhat nearer, for more to learn a minute.
static void come(M *m)
{
    for (int i = 0; i < FOES; i++) if (!m->f[i].on) for (int k = 0; k < 30; k++)
    {
        int hard = m->g.foes >= 10, kin = R(m, 0, KINS - 1); if (mixing && u(m) < .5f) { float z = u(m) * mixed; for (kin = 0; kin < KINS - 1 && (z -= mix[kin]) > 0; kin++) ; } if (KIN[kin].hard > hard) continue; int dx = R(m, -60, 60), dy = R(m, -35, 35); if (abs(dx) < 28 && abs(dy) < 20) continue;
        int x = (int)(m->x / 16) + dx, y = (int)(m->y / 16) + dy; if (x < 4 || y < 4 || x >= CW - 6 || y >= CH - 6) continue; int w = KIN[kin].way, free = w == GHOST || w == WORM || (at(m, x, y) == AIR && at(m, x + 1, y) == AIR && at(m, x, y + 1) == AIR && at(m, x + 1, y + 1) == AIR && at(m, x, y + 2) == AIR && at(m, x + 1, y + 2) == AIR); if (!free) continue;
        if (w != GHOST && w != WORM && w != BAT) { int d = 0; while (d < 12 && !wall(m, x, y + 3 + d) && at(m, x, y + 3 + d) != PLAT) d++; if (d == 12) continue; y += d; if (at(m, x, y + 2) != AIR) continue; }
        float z = .75f + .5f * u(m); m->f[i] = (Foe){ 1, kin, 1, R(m, 0, 60), 0, 0, 0, x * 16, (y + 3) * 16 - KIN[kin].h - .1f, 0, 0, KIN[kin].life * (.75f + .5f * u(m)), KIN[kin].dmg * (.75f + .5f * u(m)), KIN[kin].v * z }; return;
    }
}
static void foes(M *m, int shoot)
{
    Gear *g = &m->g; if (!g->foes) return; int cap = g->foes % 10, n = 0; for (int i = 0; i < FOES; i++) n += m->f[i].on; if (--m->next <= 0) { if (n < cap) come(m); m->next = R(m, 150, 700); }
    if (m->heal > 0) m->heal--; else if (m->life < g->life * .4f) { m->life += 100; if (m->life > g->life) m->life = g->life; m->heal = 3600; } if (m->t % 30 == 0 && m->life < g->life) m->life++;
    float px = m->x + 10, py = m->y + 21; Foe *aim = 0; float near = 640;
    for (int i = 0; i < FOES; i++)
    {
        Foe *f = m->f + i; if (!f->on) continue; int w = KIN[f->kin].way, W = KIN[f->kin].w, H = KIN[f->kin].h; float fx = f->x + W / 2.f, fy = f->y + H / 2.f, dx = px - fx, dy = py - fy, dist = sqrtf(dx * dx + dy * dy), a = KIN[f->kin].a; if (dist > 1700) { f->on = 0; continue; } int dir = dx < 0 ? -1 : 1, dv = dy < 0 ? -1 : 1, ground = f->cy == 1; f->t++;
        if (w == WALK || w == ARCHER || w == CASTER)
        {
            int stop = w == CASTER; if (w == ARCHER && dist < 700 && sight(m, fx, fy, px, py)) { stop = 1; f->vx *= .9f; if (f->t % 90 == 30) dart(m, f, 11, .1f); } if (w == CASTER) { f->vx *= .9f; if (f->t % 110 == 60 && dist < 800) dart(m, f, 6, 0); if (f->t > 650) { f->on = 0; continue; } }
            if (f->t % 60 == 0 || f->stuck == 0) f->dir = dir; if (!stop) { if (f->vx * f->dir > f->v) { if (ground) f->vx *= .8f; } else { f->vx += a * f->dir; if (f->vx * f->dir > f->v) f->vx = f->v * f->dir; } }
            if (ground && !stop) { int X = (int)floorf((f->x + W / 2 + (W / 2 + 15) * f->dir) / 16), Y = (int)floorf((f->y + H - 15) / 16); if (wall(m, X, Y - 2)) f->vy = wall(m, X, Y - 3) ? -8 : -7; else if (wall(m, X, Y - 1)) f->vy = -6; else if (wall(m, X, Y) && f->cx) f->vy = -5; else if (dy < -20 && !wall(m, X, Y + 1) && !wall(m, X + f->dir, Y + 1)) { f->vy = -8; f->vx *= 1.5f; } if (f->cx) { if (++f->stuck > 90) { f->dir = -f->dir; f->stuck = -120; } } else if (f->stuck > 0) f->stuck = 0; } if (f->stuck < 0) f->stuck++;
        }
        else if (w == HOP) { if (ground) { f->vx *= .8f; if (f->t > 45) { f->t = R(m, 0, 20); f->vx = f->v * dir; f->vy = -6 - 3 * u(m); } } }
        else if (w == BAT) { if (f->cx) { f->vx = f->vx * -.5f; if (fabsf(f->vx) < 2) f->vx = 2 * -f->dir; } if (f->cy) f->vy = f->cy == 1 ? -1.2f : 1.2f; f->dir = dir; if (f->vx * dir < f->v) f->vx += dir * (f->vx * dir < 0 ? .27f : .2f); if (f->vy * dv < 1.5f) f->vy += dv * .08f; if (f->t % 400 > 330) { f->vy -= .15f * dv; f->vx -= .2f * dir; } }
        else if (w == GHOST) { if (f->vx * dir < f->v) f->vx += dir * a; if (f->vy * dv < f->v * .75f) f->vy += dv * a * .5f; }
        else
        {
            // Swims in the ground and falls in the air, the head alone.
            int in = wall(m, (int)floorf(fx / 16), (int)floorf(fy / 16)); if (!in) { f->vy += .11f; if (f->vy > f->v) f->vy = f->v; if (fabsf(f->vx) + fabsf(f->vy) < f->v * .4f) f->vx += f->vx < 0 ? -a * 1.1f : a * 1.1f; }
            else { float q = f->v / (dist + .1f), tx = dx * q, ty = dy * q; f->vx += f->vx < tx ? a : -a; f->vy += f->vy < ty ? a : -a; }
        }
        if (w == GHOST || w == WORM) { f->x += f->vx; f->y += f->vy; }
        else { if (w != BAT) { f->vy += .3f; if (f->vy > 10) f->vy = 10; } float vx = f->vx, vy = f->vy; box(m, f->x, f->y, W, H, &vx, &vy, w != BAT && dy > 24); f->cx = vx != f->vx; f->cy = vy != f->vy ? f->vy > 0 ? 1 : 2 : 0; f->x += vx; f->y += vy; if (!f->cx || w != BAT) f->vx = vx; if (!f->cy || w != BAT) f->vy = f->cy == 1 ? 0 : vy; }
        if (m->x < f->x + W && m->x + 20 > f->x && m->y < f->y + H && m->y + 42 > f->y) wound(m, f->dmg, dir, 1);
        if (dist < near && (w == GHOST || w == WORM ? sight(m, px, py, fx, fy) : sight(m, px, py, fx, fy))) { near = dist; aim = f; }
    }
    for (int i = 0; i < DARTS; i++) { Dart *q = m->q + i; if (!q->on) continue; q->vy += q->g; q->x += q->vx; q->y += q->vy; if (++q->t > 300 || (q->g > 0 && wall(m, (int)floorf(q->x / 16), (int)floorf(q->y / 16)))) { q->on = 0; continue; } if (q->x > m->x - 5 && q->x < m->x + 25 && q->y > m->y - 5 && q->y < m->y + 47) { wound(m, q->dmg, q->vx < 0 ? -1 : 1, 1); q->on = 0; } }
    // It shoots by itself at whoever is nearest in a clear line, when the hands are free. A third misses.
    if (shoot && aim && m->t % 20 == 0 && !thorny(m, px, py, aim->x + KIN[aim->kin].w / 2.f, aim->y + KIN[aim->kin].h / 2.f) && u(m) < .67f) { int k = aim->kin; float hit = g->dps / 3.f * 1.5f - KIN[k].def * .5f; if (hit < 1) hit = 1; aim->life -= hit; if (aim->life <= 0) { aim->on = 0; m->kills++; } else if (KIN[k].kb > 0) { int d = aim->x > m->x ? 1 : -1; aim->vx = 4 * KIN[k].kb * d; aim->vy = -2.5f * KIN[k].kb; aim->cy = 0; } }
}
static int clear(M *m, float x, float y) { for (int i = (int)floorf(x / 16); i <= (int)floorf((x + 19.9f) / 16); i++) for (int j = (int)floorf(y / 16); j <= (int)floorf((y + 41.9f) / 16); j++) { int t = at(m, i, j); if (FULL(t) || (t == HALF && y + 41.9f > j * 16 + 8) || (t == TOP && y < j * 16 + 8)) return 0; } return 1; }
static int touches(M *m, int what) { for (int i = (int)floorf(m->x / 16); i <= (int)floorf((m->x + 19) / 16); i++) for (int j = (int)floorf((m->y + 4) / 16); j <= (int)floorf((m->y + 38) / 16); j++) if (at(m, i, j) == what) return 1; return 0; }
static void unhook(M *m) { m->hs[0] = m->hs[1] = m->hs[2] = 0; }
static void haz(M *m, int kind, int n, float x, float y, float vx, float vy) { int b = 0; for (int i = 0; i < HAZ; i++) { if (!m->z[i].on) { b = i; break; } if (m->z[i].t > m->z[b].t) b = i; } m->z[b] = (Haz){ 1, kind, n, 0, x, y, vx, vy }; }
// The cactus with this tile comes loose.
static void loose(M *m, int x, int y)
{
    for (int oy = y - 1; oy <= y; oy++) for (int ox = x - 1; ox <= x; ox++) if (ox > 1 && oy > 1 && ox < CW - 3 && oy < CH - 3) { uint8_t *c = &m->t0[oy * CW + ox]; if (c[0] == CACT && c[1] == CACT && c[CW] == CACT && c[CW + 1] == CACT) { c[0] = c[1] = c[CW] = c[CW + 1] = AIR; haz(m, ROLLER, 0, ox * 16 + 15.5f, oy * 16 + 16, 0, 0); return; } }
}
// After a tile has gone: what lay on it falls.
static void settle(M *m, int x, int y)
{
    for (int i = x - 1; i <= x + 1; i++) for (int j = y + 1; j >= y - 1; j--)
    {
        int t = at(m, i, j), u_ = at(m, i, j + 1); if (i < 2 || j < 2 || i >= CW - 2 || j >= CH - 2) continue; if (t == CACT && !HARD(u_) && u_ != PLAT) { int o = at(m, i - 1, j) == CACT ? -1 : 1, v = at(m, i + o, j + 1); if (!HARD(v) && v != PLAT) loose(m, i, j); continue; }
        if (t != SAND || HARD(u_) || u_ == PLAT) continue; int n = 0; while (j - n > 1 && at(m, i, j - n) == SAND) { m->t0[(j - n) * CW + i] = AIR; n++; } haz(m, GRAINS, n, i * 16 + 8, j * 16 + 8, 0, .41f); if (at(m, i, j - n) == CACT) settle(m, i, j - n + 1);
    }
}
// A swing of the pick cuts loose what stands within two blocks on that side.
static void swung(M *m, int side) { int l = (int)floorf(m->x / 16), t = (int)floorf(m->y / 16); int d = side ? side : m->face; for (int k = 1; k <= 2; k++) for (int j = t - 1; j <= t + 3; j++) { int x = d < 0 ? l - k : l + 1 + k; if (at(m, x, j) == CACT) { loose(m, x, j); return; } } }
static void burst(M *m, float x, float y) { for (int k = R(m, 3, 5); k > 0; k--) { float a = u(m) * 6.283f, s = sinf(a) * 2; haz(m, PRICK, 0, x, y, cosf(a) * 2, s > 0 ? -.7f * s : s); } }
static void hazards(M *m)
{
    if (m->lesson == 2 && m->t % 90 == 0 && u(m) < .25f) { int cx = (int)(m->x / 16), cy = (int)(m->y / 16); for (int k = 0; k < 60; k++) { int x = cx + R(m, -28, 28), y = cy + R(m, -16, 10); if (at(m, x, y) == CACT) { loose(m, x, y); break; } } }   // as by a stray arrow
    for (int i = 0; i < HAZ; i++)
    {
        Haz *z = m->z + i; if (!z->on) continue; z->t++; float dmg = 0, l = z->x, r = z->x, a = z->y, b = z->y;
        if (z->kind == ROLLER)
        {
            if (z->t > 1 && z->vy <= 0 && z->vx == 0) { int X = (int)floorf(z->x / 16), Y = (int)floorf((z->y - 15.5f) / 16), go = 0; for (int k = 2; k <= 4 && !go; k++) { if (wall(m, X - k, Y) || wall(m, X - k, Y + 1)) go = 1; else if (wall(m, X + k, Y) || wall(m, X + k, Y + 1)) go = -1; } z->vx = .5f * (go ? go : X % 2 ? -1 : 1); }
            if (z->vy <= 6 && z->vx && fabsf(z->vx) < 7) z->vx += z->vx > 0 ? .05f : -.05f; z->vy += .3f; if (z->vy > 16) z->vy = 16; float vx = z->vx, vy = z->vy; box(m, z->x - 15.5f, z->y - 15.5f, 31, 31, &vx, &vy, 1); z->x += vx; z->y += vy;
            if (vx != z->vx && z->t > 2) { z->on = 0; burst(m, z->x, z->y); continue; } if (vy != z->vy) { if (z->vy > 5) { z->vy *= -.65f; burst(m, z->x, z->y); if (!z->on || z->kind != ROLLER) continue; } else z->vy = 0; } if (z->t > 1500) z->on = 0; dmg = 70; l -= 15.5f; r += 15.5f; a -= 15.5f; b += 15.5f;
        }
        else if (z->kind == PRICK) { z->vy += .18f; z->x += z->vx * 1.5f; z->y += z->vy * 1.5f; if (z->t > 100 || wall(m, (int)floorf(z->x / 16), (int)floorf(z->y / 16))) { z->on = 0; continue; } dmg = 60; l -= 5; r += 5; a -= 5; b += 5; }
        else
        {
            z->vy += .41f; if (z->vy > 10) z->vy = 10; z->y += z->vy; int X = (int)floorf(z->x / 16), Y = (int)floorf(z->y / 16); if (Y > CH - 3) { z->on = 0; continue; } dmg = 20; l -= 7; r += 7; a -= z->n * 16 - 8; b += 7;
            if (HARD(at(m, X, Y + 1)) && z->y >= Y * 16 + 6) { for (int k = 0; k < z->n && Y - k > 1; k++) { uint8_t *c = &m->t0[(Y - k) * CW + X]; if (*c == AIR || *c == WATER || *c == WEB || *c == THORN) *c = SAND; } z->on = 0; }
        }
        if (m->x < r && m->x + 20 > l && m->y < b && m->y + 42 > a) wound(m, dmg, z->vx < 0 ? -1 : 1, z->kind != GRAINS);
    }
    int in = 0; for (int i = (int)floorf((m->x + 2) / 16); i <= (int)floorf((m->x + 18) / 16); i++) for (int j = (int)floorf((m->y + 2) / 16); j <= (int)floorf((m->y + 39) / 16); j++) in |= at(m, i, j) == SAND; m->smother = in ? m->smother + 1 : 0; if (m->smother > 5 && m->smother % 15 == 0) { m->life -= 5; m->hitby += 5; }
}
// The tile such a deed would be done to; 0 if there is none, and then the network may not choose it: it used to stand for half a minute digging at thin air or at what no pick breaks.
#define DIGS(t) ((t) == SOLID || (t) == SOFT || (t) == SAND || (t) == HALF || (t) == TOP)
static int reach(const M *m, int what, int *X, int *Y)
{
    int l = (int)floorf(m->x / 16), r = (int)floorf((m->x + 19.9f) / 16), t = (int)floorf(m->y / 16), b = (int)floorf((m->y + 41.9f) / 16), x = -1, y = -1;
    if (what == 5)
    {
        if (m->blocks <= 0) return 0; x = (int)floorf((m->x + 10) / 16); y = (int)ceilf((m->y + 41.99f) / 16); if (y < 2 || y >= CH - 2 || x < 2 || x >= CW - 2) return 0; int k = at(m, x, y); if (k != AIR && k != WATER && k != WEB) return 0;
        *X = x; *Y = y; static const int dx[] = { 1, -1, 0, 0 }, dy[] = { 0, 0, 1, -1 }; for (int i = 0; i < 4; i++) { int q = at(m, x + dx[i], y + dy[i]); if (HARD(q) || q == PLAT) return 1; } return 0;
    }
    if (!m->g.pick) return 0;
    for (int j = t; j <= b; j++) for (int i = l; i <= r; i++) if (at(m, i, j) == SAND) { *X = i; *Y = j; return i >= 2 && j >= 2 && i < CW - 2 && j < CH - 2; }   // buried: first of all out of that
    if (what < 3) { for (int k = 1; k <= 2 && x < 0; k++) { int c = what == 1 ? l - k : r + k; for (int j = t; j <= b; j++) if (DIGS(at(m, c, j))) { x = c; y = j; break; } } }
    else if (what == 3) { for (int k = 1; k <= 3 && x < 0; k++) for (int i = l; i <= r; i++) if (DIGS(at(m, i, t - k))) { x = i; y = t - k; break; } }
    else for (int k = 1; k <= 2 && x < 0; k++) for (int i = l; i <= r; i++) if (DIGS(at(m, i, b + k))) { x = i; y = b + k; break; }
    *X = x; *Y = y; return x >= 2 && y >= 2 && x < CW - 2 && y < CH - 2;
}
// The hands: 1 to 4 dig what is in the way to the left, right, above, below; 5 puts a block under the feet. As with a mouse that finds the right tile by itself, never further than three tiles.
static void hands(M *m, int what)
{
    if (m->cool > 0) { m->cool--; return; } int x, y; if (!what || !reach(m, what, &x, &y)) return; if (what == 5) { m->t0[y * CW + x] = SOLID; m->blocks--; m->cool = 12; return; }
    int l = (int)floorf(m->x / 16), r = (int)floorf((m->x + 19.9f) / 16); int c = y * CW + x, k = m->t0[c]; m->cool = m->g.swing - 1; if (c != m->dug) { m->dug = c; m->harm = 0; } m->harm += k == SOFT || k == SAND ? m->g.pick * 2 : m->g.pick; swung(m, x < l ? -1 : x > r ? 1 : 0); if (m->harm < 100) return;
    m->dug = -1; m->harm = 0; if (k == SOLID || k == SOFT || k == SAND) m->blocks++; int wet = AIR; static const int nx[] = { 0, 1, -1 }, ny[] = { -1, 0, 0 }; for (int i = 0; i < 3; i++) { int q = at(m, x + nx[i], y + ny[i]); if (q == LAVA) wet = LAVA; else if (q == WATER && wet != LAVA) wet = WATER; } m->t0[c] = wet; if (wet == LAVA) for (int j = y + 1; j < CH - 2 && j < y + 14 && m->t0[j * CW + x] == AIR; j++) m->t0[j * CW + x] = LAVA;   // what stands beside it runs in
    for (int i = 0; i < 3; i++) if (m->hs[i] && (int)(m->hx[i] / 16) == x && (int)(m->hy[i] / 16) == y) m->hs[i] = 0;
    settle(m, x, y);
}
static void tick(M *m, int dir, int up, int down, int throw, int dash, int hand)
{
    hands(m, hand); foes(m, hand == 0 && m->cool == 0); hazards(m);
    Gear *g = &m->g; m->t++; int wet = touches(m, WATER), hang = m->hs[0] || m->hs[1] || m->hs[2]; float grav = wet ? .2f : .4f, mf = wet ? 5 : 10.01f, js = wet ? 6.01f : g->js; int jh = wet ? 30 : g->jh; if (dir) m->face = dir;
    // the legs
    float *vx = &m->vx, sl = .2f, ac = g->acc;
    if (dir && *vx * dir < 3) { if (*vx * dir < -sl) *vx += dir * sl; *vx += dir * ac; } else if (dir && *vx * dir < g->run) { if (m->vy == 0) *vx += dir * ac * .2f; }
    else if (!dir || *vx * dir <= g->run || m->vy == 0) { float s = m->vy == 0 ? sl : sl * .5f; if (*vx > s) *vx -= s; else if (*vx < -s) *vx += s; else *vx = 0; }
    int fly = 0, rel = !m->was;
    if (hang)
    {
        float fell = m->fall; float hx = 0, hy = 0; int n = 0; for (int k = 0; k < 3; k++) if (m->hs[k]) { hx += m->hx[k]; hy += m->hy[k]; n++; } hx = hx / n - m->x - 10; hy = hy / n - m->y - 21; float dd = sqrtf(hx * hx + hy * hy), k = dd > g->hp ? g->hp / dd : 1; int still = m->vy == 0; m->vx = hx * k; m->vy = hy * k; m->wing = g->wings; m->clouds = g->cloud; m->fall = m->y; m->jump = 0; (void)still;
        if (up && rel) { if (fabsf(m->vy) < .02f && !down) { m->vy = -js; m->jump = jh / 2; } else m->vy += .01f; if (m->vy != -js) m->fall = fell; unhook(m); hang = 0; }   // letting go in the same tick does not save from a fall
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
    if (m->safe > 0) m->safe--; else { int hit = 0; for (int i = (int)floorf((m->x - 2) / 16); i <= (int)floorf((m->x + 22) / 16) && !hit; i++) for (int j = (int)floorf((m->y - 2) / 16); j <= (int)floorf((m->y + 44) / 16); j++) { int t = at(m, i, j); if (HURTS(t)) { int d = t == CACT ? (int)(25 - m->g.def * .5f) : 45; if (d > hit) hit = d < 1 ? 1 : d; } } if (hit) { m->life -= hit; m->hitby += hit; m->safe = 40; } }
    if (touches(m, LAVA) || m->life <= 0) m->over = 1; else { float dx = m->x + 10 - (m->gx * 16 + 16), dy = m->y + 42 - (m->gy + 3) * 16; if (fabsf(dx) < 24 && fabsf(dy) < 26) m->over = 2; else if (m->t >= m->limit) m->over = 3; }
}
static float far_(float v) { v /= 200; return v > 2 ? 2 : v < -2 ? -2 : v; }
static void look(M *m, float *o)
{
    memset(o, 0, OBS * sizeof *o); int n = 0; Gear *g = &m->g; float X = m->x + 10, Y = m->y + 21;
    o[n++] = g->run / 6; o[n++] = g->js / 6; o[n++] = g->jh / 20.f; o[n++] = g->hr / 400; o[n++] = g->hs / 15; o[n++] = g->hn / 3.f; o[n++] = g->wings / 100.f; o[n++] = g->cloud / 2.f; o[n++] = g->ds / 15; o[n++] = g->dd / 30.f; o[n++] = g->nofall;
    o[n++] = m->vx / 6; o[n++] = m->vy / 8; o[n++] = m->ground; o[n++] = m->jump / 15.f; o[n++] = g->wings ? m->wing / (float)g->wings : 0; o[n++] = m->clouds; o[n++] = m->was; o[n++] = m->delay / 30.f; o[n++] = m->dashing; o[n++] = m->life / (float)(m->g.life ? m->g.life : 200); o[n++] = (m->y - m->fall) / 400; o[n++] = m->face; o[n++] = touches(m, WATER);
    o[n++] = m->shot == 1 || m->shot > 2; o[n++] = m->shot == 2; if (m->shot) { o[n] = (m->sx - X) / 300; o[n + 1] = (m->sy - Y) / 300; } n += 2; { int k = 0; float hx = 0, hy = 0; for (int i = 0; i < 3; i++) if (m->hs[i]) { hx += m->hx[i]; hy += m->hy[i]; k++; } o[n++] = k; if (k) { o[n] = (hx / k - X) / 300; o[n + 1] = (hy / k - Y) / 300; } n += 2; }
    o[n++] = (m->gx * 16 + 16 - X) / 1000; o[n++] = (m->gy * 16 + 27 - Y) / 1000; o[n++] = fmodf(X, 16) / 16; o[n++] = fmodf(m->y + 42, 16) / 16;
    // the way there through the air: 5, 12 and 25 steps on
    int cx = (int)floorf(m->x / 16), cy = (int)floorf((m->y + 41) / 16) - 2, bx = cx, by = cy, bd = FAR; for (int i = 0; i < 2; i++) for (int j = 0; j > -2; j--) { int x = cx + i, y = cy + j; if (x > 0 && y > 0 && x < CW - 2 && y < CH - 3 && m->d[y * CW + x] < bd) { bd = m->d[y * CW + x]; bx = x; by = y; } }
    o[n++] = bd == FAR ? 2 : bd / 100.f; for (int k = 1, w = 0; k <= 25 && bd != FAR; k++) { static const int dx[] = { 1, -1, 0, 0 }, dy[] = { 0, 0, 1, -1 }; for (int z = 0; z < 4; z++) { int q = (z + k) & 3, i = (by + dy[q]) * CW + bx + dx[q]; if (m->d[i] < bd) { bd = m->d[i]; bx += dx[q]; by += dy[q]; break; } } if (k == 5 || k == 12 || k == 25) { o[n + w] = (bx * 16 + 16 - X) / 200; o[n + w + 1] = (by * 16 + 27 - Y) / 200; w += 2; } } n += 6;
    o[42] = g->pick ? (99 / g->pick + 1) * g->swing / 60.f : 0; o[43] = g->pick ? (99 / (g->pick * 2) + 1) * g->swing / 60.f : 0; o[44] = m->blocks > 100 ? 2 : m->blocks / 50.f; o[45] = m->harm / 100.f;
    n = 46; int px = (int)floorf(X / 16) - PX / 2, py = (int)floorf(Y / 16) - PY / 2 - 1; static const float V[] = { 0, 1, .4f, .8f, -1, -.2f, 1, -.4f, .9f, 1.3f, -.7f, -.6f, 1.15f, -.85f }; for (int j = 0; j < PY; j++) for (int i = 0; i < PX; i++) o[n++] = V[at(m, px + i, py + j)];
    n = OLD; int L_ = g->life ? g->life : 200; o[n++] = L_ / 400.f; o[n++] = g->def / 50.f; o[n++] = g->dps / 100.f; o[n++] = m->safe / 40.f; o[n++] = m->heal > 0;
    int used[FOES] = { 0 }, who[SEEN] = { -1, -1, -1, -1, -1 }; for (int k = 0; k < SEEN; k++, n += 15)
    {
        int b = -1; float bd = 1100; for (int i = 0; i < FOES; i++) if (m->f[i].on && !used[i]) { float dx = m->f[i].x + KIN[m->f[i].kin].w / 2.f - X, dy = m->f[i].y + KIN[m->f[i].kin].h / 2.f - Y, d = sqrtf(dx * dx + dy * dy); if (fabsf(dx) < 960 && fabsf(dy) < 540 && d < bd) { bd = d; b = i; } } if (b < 0) continue;
        used[b] = 1; who[k] = b; Foe *f = m->f + b; int K = f->kin; float *q = o + n; q[0] = 1; q[1] = (f->x + KIN[K].w / 2.f - X) / 300; q[2] = (f->y + KIN[K].h / 2.f - Y) / 300; q[3] = f->vx / 6; q[4] = f->vy / 6; q[5 + KIN[K].way] = 1; float d = f->dmg - g->def * .5f; q[12] = (d < 1 ? 1 : d) / (m->life + 1) > 2 ? 2 : (d < 1 ? 1 : d) / (m->life + 1); q[13] = f->life / 300; q[14] = KIN[K].w / 50.f;
    }
    // What flies, rolls or falls towards it, the nearest four.
    { float P[DARTS + HAZ][5]; int c = 0; for (int i = 0; i < DARTS; i++) if (m->q[i].on) { P[c][0] = m->q[i].x; P[c][1] = m->q[i].y; P[c][2] = m->q[i].vx; P[c++][3] = m->q[i].vy; } for (int i = 0; i < HAZ; i++) if (m->z[i].on) { P[c][0] = m->z[i].x; P[c][1] = m->z[i].y; P[c][2] = m->z[i].vx; P[c++][3] = m->z[i].vy; }
      for (int i = 0; i < c; i++) P[i][4] = fabsf(P[i][0] - X) < 900 ? (P[i][0] - X) * (P[i][0] - X) + (P[i][1] - Y) * (P[i][1] - Y) : 1e12f; for (int k = 0; k < AIMS; k++) { int b = -1; for (int i = 0; i < c; i++) if (P[i][4] < 1e11f && (b < 0 || P[i][4] < P[b][4])) b = i; if (b < 0) break; o[n] = (P[b][0] - X) / 300; o[n + 1] = (P[b][1] - Y) / 300; o[n + 2] = P[b][2] / 10; o[n + 3] = P[b][3] / 10; n += 4; P[b][4] = 1e12f; } }
    // The same once more as plain numbers, as the Twins' network had them: nothing to puzzle out of a picture. Sixteen ways: how far to ground, how far to lava or spikes, 30 tiles at most.
    n = MID; for (int k = 0; k < 16; k++) { float ca = cosf(k * .3926991f), sa = sinf(k * .3926991f); float g1 = 1, h1 = 1; for (int q = 1; q <= 30; q++) { int t = at(m, (int)floorf(X / 16 + ca * q), (int)floorf(Y / 16 + sa * q)); if (t == LAVA || HURTS(t)) { h1 = q / 30.f; break; } if (HARD(t)) { g1 = q / 30.f; break; } } o[n + k] = g1; o[n + 16 + k] = h1; } n += 32;
    // Seven columns: how deep it goes down there, and whether lava or spikes wait below.
    { int fy = (int)floorf((m->y + 41) / 16); for (int k = 0; k < 7; k++) { int x = (int)floorf(X / 16) + (k - 3) * 2, q = 1, bad = 0; for (; q < 40; q++) { int t = at(m, x, fy + q); if (t == LAVA || HURTS(t)) { bad = 1; break; } if (HARD(t) || t == PLAT) break; } o[n + k] = q / 40.f; o[n + 7 + k] = bad; } n += 14; }
    // How much nearer the goal is from places round about.
    { int c0x = (int)floorf(m->x / 16), c0y = (int)floorf((m->y + 41) / 16) - 2, here = nearest(m, m->x, m->y); for (int b_ = -2; b_ <= 2; b_++) for (int a_ = -2; a_ <= 2; a_++) { int x = c0x + a_ * 4, y = c0y + b_ * 3; float v = -2; if (x > 0 && y > 0 && x < CW - 2 && y < CH - 3 && m->d[y * CW + x] != FAR && here != FAR) { v = (here - m->d[y * CW + x]) / 12.f; v = v > 2 ? 2 : v < -2 ? -2 : v; } o[n++] = v; } }
    // Each monster: when it will be nearest if both go on like this, how near, and whether there is a clear line.
    for (int k = 0; k < SEEN; k++, n += 3) { if (who[k] < 0) continue; Foe *f = m->f + who[k]; float dx = f->x + KIN[f->kin].w / 2.f - X, dy = f->y + KIN[f->kin].h / 2.f - Y, wx = f->vx - m->vx, wy = f->vy - m->vy, t = -(dx * wx + dy * wy) / (wx * wx + wy * wy + .01f); t = t < 0 ? 0 : t > 90 ? 90 : t; dx += wx * t; dy += wy * t; float d = sqrtf(dx * dx + dy * dy) / 100; o[n] = t / 60; o[n + 1] = d > 4 ? 4 : d; o[n + 2] = sight(m, X, Y, f->x + KIN[f->kin].w / 2.f, f->y + KIN[f->kin].h / 2.f); }
    // The nearest rolling cactus, sand overhead (left, above, right), and whether there is nothing at all to be careful of: then it may run.
    { int bx = (int)floorf(X / 16), by_ = (int)floorf(Y / 16), calm = 1; float best = 30, qx = 0, qy = 0; for (int j = -15; j <= 15; j++) for (int i = -24; i <= 24; i++) if (at(m, bx + i, by_ + j) == CACT) { float d = sqrtf(i * i + j * j); if (d < best) { best = d; qx = i; qy = j; } } for (int i = 0; i < HAZ; i++) if (m->z[i].on && m->z[i].kind == ROLLER) { float i_ = (m->z[i].x - X) / 16, j_ = (m->z[i].y - Y) / 16, d = sqrtf(i_ * i_ + j_ * j_); if (d < best) { best = d; qx = i_; qy = j_; } }
      if (best < 30) { calm = 0; o[n] = 1 - best / 30; o[n + 1] = qx / 20; o[n + 2] = qy / 20; } int l = (int)floorf(m->x / 16), t = (int)floorf(m->y / 16); for (int k = 0; k < 3; k++) { float v = 0; for (int q = 1; q <= 12 && v == 0; q++) for (int i = k == 0 ? l - 2 : k == 1 ? l : l + 2; i <= (k == 0 ? l - 1 : k == 1 ? l + 1 : l + 3); i++) if (at(m, i, t - q) == SAND) { v = (13 - q) / 12.f; break; } o[n + 3 + k] = v; calm &= v == 0; }
      for (int k = 0; k < 16; k++) calm &= o[MID + 16 + k] >= 1; for (int k = 0; k < SEEN; k++) calm &= who[k] < 0; o[n + 6] = calm; n += 7; }
    // What the hands could do here at all, when they are free again, how long it has come no nearer, and where it was two and ten seconds ago: a memory.
    for (int k = 1; k <= 5; k++) { int x, y; o[n++] = reach(m, k, &x, &y); } o[n++] = m->cool / 20.f; o[n++] = m->idle > 600 ? 1 : m->idle / 600.f; o[n++] = far_(m->x - m->ax); o[n++] = far_(m->y - m->ay); o[n++] = far_(m->x - m->bx); o[n++] = far_(m->y - m->by);
}
static Gear gearof(const float *g) { return (Gear){ .run = g[0], .acc = .08f, .js = g[1], .jh = (int)g[2], .hr = g[3], .hs = g[4], .hp = 11, .hn = (int)g[5], .wings = (int)g[6], .wup = 7.5f, .cloud = (int)g[7], .ds = g[8], .dd = (int)g[9], .nofall = (int)g[10], .pick = (int)g[11], .swing = (int)g[12], .blocks = (int)g[13], .life = (int)g[14], .def = (int)g[15], .dps = (int)g[16], .foes = (int)g[17] }; }
static float price = .5f; /* of a wound on trips without monsters */ void set_price(float p) { price = p; }
static M *past[2]; static int kept;
/// Practice only: after a death it goes back a few seconds and tries again, in a third of the cases.
void replays(int n) { free(past[0]); free(past[1]); past[0] = malloc(n * sizeof(M)); past[1] = malloc(n * sizeof(M)); kept = n; }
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
        M *q = m + i; const int *k = a + i * 5; int was = nearest(q, q->x, q->y); q->hitby = 0; int life = q->life; for (int t = 0; t < EVERY && !q->over; t++) tick(q, k[0] - 1, k[1] == 1, k[1] == 2, t ? 0 : k[2], t ? 0 : k[3], k[4]);
        int now = nearest(q, q->x, q->y); if (now == FAR) now = was; if (was == FAR) was = now; if (now < q->best) { q->best = now; q->idle = 0; } else if (q->idle < 100000) q->idle += EVERY; q->ax += (q->x - q->ax) * .033f; q->ay += (q->y - q->ay) * .033f; q->bx += (q->x - q->bx) * .0067f; q->by += (q->y - q->by) * .0067f;
        float hurt = q->g.life ? q->hitby / (float)q->g.life * 1.5f : (life - q->life > 0 ? life - q->life : 0) / 200.f * price;
        r[i] = .02f * (was - now) - .008f - hurt - (q->idle > 240 ? .02f : 0);   // no nearer for four seconds: that costs, or standing at an edge for ever is cheaper than the jump
        if (q->over == 1) r[i] -= 3; if (q->over == 2) r[i] += 1; if (q->over == 3) r[i] -= .5f; d[i] = q->over;
        st[i * 4] = q->over; st[i * 4 + 1] = q->over == 2 ? 1 : 1 - (float)q->best / q->d0; st[i * 4 + 2] = q->t / 60.f; st[i * 4 + 3] = q->d0; if (kept == n && !q->over && q->t % 120 < EVERY && q->life > 0) { if (q->saves) past[1][i] = past[0][i]; past[0][i] = *q; q->saves++; if (q->saves > 1) past[0][i].saves = 1; }
        if (q->over) { if (q->again) st[i * 4] += 10; if (kept == n && q->over == 1 && q->saves > 1 && q->again < 3 && u(q) < .5f) { int again = q->again + 1; unsigned seed = q->r; *q = past[1][i]; q->r = seed; q->again = again; q->saves = 0; q->over = 0; for (int z = 0; z < 3; z++) rnd(q); } else start(q); }
        look(q, o + i * OBS);
    }
}
/// For checking against the real game: one body, keys for every tick, where it is after each.
void trace(M *m, int l, int x0, int y0, float x, float y, const float *g, const int *a, int n, float *out) { memset(m, 0, sizeof *m); m->l = l; m->x0 = x0; m->y0 = y0; m->x = x - x0 * 16; m->y = y - y0 * 16; m->fall = m->y; m->life = 9999; m->limit = 1 << 30; m->gx = m->gy = -999; m->face = 1; m->dug = -1; m->g = gearof(g); copy(m); for (int i = 0; i < n; i++) { tick(m, a[i * 4] - 1, a[i * 4 + 1] == 1, a[i * 4 + 1] == 2, a[i * 4 + 2], a[i * 4 + 3], 0); out[i * 4] = m->x + x0 * 16; out[i * 4 + 1] = m->y + y0 * 16; out[i * 4 + 2] = m->vx; out[i * 4 + 3] = m->vy; } }
/// The first look of a trip, to compare with the game's side of it (Mover.cs).
void peek(M *m, int l, int x0, int y0, float x, float y, int gx, int gy, const float *g, float *o) { memset(m, 0, sizeof *m); m->l = l; m->x0 = x0; m->y0 = y0; m->x = x - x0 * 16; m->y = y - y0 * 16; m->fall = m->y; m->life = 200; m->face = 1; m->gx = gx - x0; m->gy = gy - y0; m->g = gearof(g); m->wing = m->g.wings; m->clouds = m->g.cloud; m->blocks = m->g.blocks; m->dug = -1; copy(m); flood(m); look(m, o); }
/// One body on ground handed over, step by step: to compare with Sim.cs, and to go through a run from the game once more (lessons.py). st: 4 life, 5 the marks so far.
void place(M *m, const uint8_t *t, const float *g, int fx, int fy, int tx, int ty, unsigned seed) { memset(m, 0, sizeof *m); m->g = gearof(g); memcpy(m->t0, t, sizeof m->t0); m->gx = tx; m->gy = ty; flood(m); m->x = fx * 16 + 6; m->y = (fy + 3) * 16 - 42; m->d0 = m->d[fy * CW + fx]; m->r = seed | 1; m->ax = m->bx = m->x; m->ay = m->by = m->y; m->best = m->d0; m->life = m->g.life ? m->g.life : 200; m->next = R(m, 0, 200); m->wing = m->g.wings; m->clouds = m->g.cloud; m->face = 1; m->blocks = m->g.blocks; m->dug = -1; m->fall = m->y; m->limit = 60 * (12 + m->d0 / 5); }
void loosen(M *m) { m->lesson = 2; }
int one(M *q, const int *k, float *st) { int was = nearest(q, q->x, q->y), life = q->life; q->hitby = 0; for (int t = 0; t < EVERY && !q->over; t++) tick(q, k[0] - 1, k[1] == 1, k[1] == 2, t ? 0 : k[2], t ? 0 : k[3], k[4]); int now = nearest(q, q->x, q->y); if (now == FAR) now = was; if (was == FAR) was = now; if (now < q->best) { q->best = now; q->idle = 0; } else if (q->idle < 100000) q->idle += EVERY; q->ax += (q->x - q->ax) * .033f; q->ay += (q->y - q->ay) * .033f; q->bx += (q->x - q->bx) * .0067f; q->by += (q->y - q->by) * .0067f; st[4] = q->life;
    st[5] += .02f * (was - now) - .008f - (q->g.life ? q->hitby / (float)q->g.life * 1.5f : (life - q->life > 0 ? life - q->life : 0) / 200.f * .5f) - (q->idle > 240 ? .02f : 0) + (q->over == 1 ? -3 : q->over == 2 ? 1 : q->over == 3 ? -.5f : 0); return q->over; }
