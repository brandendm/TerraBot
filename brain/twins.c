// The Twins on a stack of platforms, by the game's own rules (NPC.cs aiStyle 30 and 31, normal mode), thousands of fights side by side. The network moves the feet, the bow shoots by itself.
#include <math.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
#define SHOTS 48
#define OBS 92
#define EVERY 3
typedef struct { float x, y; } V;
typedef struct { V c, v; float a0, a1, a2, a3, l1; int life, max, on; } Eye;
typedef struct { V c, v; int kind, left, dmg; } Shot; // 0 straight and fast (laser), 1 cursed flame, 2 flamethrower
typedef struct {
    V c, v; int life, max, def, immune, burn, fire, potion, jump, air, wing, wings, face, regen; float run; int ground, was;
    int bow, use, cool; Eye e[2]; Shot s[SHOTS]; int half, floors, gap, t, over, taken, hurts; unsigned r; int fixed;
} F;
static float nowings = .5f, shortw = 0; void mix(float a, float b) { nowings = a; shortw = b; } // which fights it practises: share without wings, share with weak ones
static unsigned rnd(F *f) { f->r ^= f->r << 13; f->r ^= f->r >> 17; f->r ^= f->r << 5; return f->r; }
static float u(F *f) { return (rnd(f) & 0xffffff) / 16777216.f; }
static int R(F *f, int a, int b) { return a + (int)(u(f) * (b - a + 1)); }
static float len(V a) { return sqrtf(a.x * a.x + a.y * a.y) + 1e-6f; }
static void gear(F *f, int hp, int def, int bow, int use, int wings, int half, int floors)
{ f->max = hp; f->def = def; f->bow = bow; f->use = use; f->wings = wings; f->half = half; f->floors = floors; }
static void start(F *f)
{
    unsigned r = f->r; int fx = f->fixed; F k = *f; memset(f, 0, sizeof *f); f->r = r; f->fixed = fx;
    if (fx) gear(f, k.max, k.def, k.bow, k.use, k.wings, k.half, k.floors);
    // Every fight with other gear: from what it has today to what it could have, so the same network answers "what does it take".
    else gear(f, R(f, 14, 25) * 20, R(f, 6, 60), R(f, 40, 110), R(f, 12, 24), u(f) < nowings ? 0 : u(f) < shortw ? R(f, 20, 60) : R(f, 60, 180), R(f, 45, 160) * 16, R(f, 1, 5));
    f->gap = fx ? 144 : R(f, 6, 14) * 16; f->run = 6; f->life = f->max; f->c = (V){ (u(f) - .5f) * f->half, -21 }; f->ground = 1; f->face = 1;
    for (int i = 0; i < 2; i++) { float s = u(f) < .5f ? -1 : 1; f->e[i] = (Eye){ { f->c.x + s * (600 + 500 * u(f)), -500 - 300 * u(f) } }; f->e[i].on = 1; f->e[i].life = f->e[i].max = i ? 20000 : 23000; }
}
static void hurt(F *f, int dmg)
{
    float d = roundf(dmg * (0.85f + 0.3f * u(f))) - f->def * 0.5f; int n = d < 1 ? 1 : (int)d; f->life -= n; f->taken += n; f->hurts++; f->immune = n == 1 ? 20 : 40; f->regen = 0;
}
static void fire(F *f, V at, V v, int kind, int dmg)
{
    for (int i = 0; i < SHOTS; i++) if (f->s[i].left <= 0) { f->s[i] = (Shot){ at, v, kind, kind == 2 ? 15 : kind == 1 ? 260 : 200, dmg }; return; }
}
static void toward(Eye *e, V d, float sp, float acc)
{
    float k = sp / len(d); d.x *= k; d.y *= k;
    if (e->v.x < d.x) { e->v.x += acc; if (e->v.x < 0 && d.x > 0) e->v.x += acc; } else if (e->v.x > d.x) { e->v.x -= acc; if (e->v.x > 0 && d.x < 0) e->v.x -= acc; }
    if (e->v.y < d.y) { e->v.y += acc; if (e->v.y < 0 && d.y > 0) e->v.y += acc; } else if (e->v.y > d.y) { e->v.y -= acc; if (e->v.y > 0 && d.y < 0) e->v.y -= acc; }
}
static void charge(F *f, Eye *e, float sp) { V d = { f->c.x - e->c.x, f->c.y - e->c.y }; float k = sp / len(d); e->v = (V){ d.x * k, d.y * k }; e->a1 = 2; }
static void slow(Eye *e, float k) { e->v.x *= k; e->v.y *= k; if (fabsf(e->v.x) < .1f) e->v.x = 0; if (fabsf(e->v.y) < .1f) e->v.y = 0; }
static void aim(F *f, Eye *e, float sp, float jitter, float ahead, int kind, int dmg, float times)
{
    V d = { f->c.x - e->c.x, f->c.y - e->c.y }; float k = sp / len(d); d.x = d.x * k + R(f, -40, 40) * jitter; d.y = d.y * k + R(f, -40, 40) * jitter;
    if (kind == 2) { d.x += e->v.x * .5f; d.y += e->v.y * .5f; } fire(f, (V){ e->c.x + d.x * ahead, e->c.y + d.y * ahead }, (V){ d.x * times, d.y * times }, kind, dmg);
}
static void spin(Eye *e) { e->a2 += e->a0 == 1 ? .005f : -.005f; if (e->a2 < 0) e->a2 = 0; if (++e->a1 >= 100) { e->a0++; e->a1 = 0; if (e->a0 == 3) e->a2 = 0; } slow(e, .98f); }
static void retinazer(F *f, Eye *e)
{
    float h = (float)e->life / e->max, side = e->c.x < f->c.x + 10 ? -1 : 1; V p = f->c;
    if (e->a0 == 0)
    {
        if (e->a1 == 0)
        {
            V d = { p.x + side * 300 - e->c.x, p.y - 300 - e->c.y }; float far = len(d); toward(e, d, 7, .1f);
            if (++e->a2 >= 600) { e->a1 = 1; e->a2 = e->a3 = 0; }
            else if (e->c.y + 55 < p.y - 21 && far < 400 && ++e->a3 >= 60) { e->a3 = 0; aim(f, e, 9, .08f, 15, 0, 40, 3); }
        }
        else if (e->a1 == 1) charge(f, e, 12);
        else { if (++e->a2 >= 25) slow(e, .96f); if (e->a2 >= 70) { e->a2 = 0; if (++e->a3 >= 4) e->a1 = e->a3 = 0; else e->a1 = 1; } }
        if (h < .4f) { e->a0 = 1; e->a1 = e->a2 = e->a3 = 0; } return;
    }
    if (e->a0 < 3) { spin(e); return; }
    float add = 1 + (h < .75f) + (h < .5f) + (h < .25f) + 2 * (h < .1f);
    if (e->a1 == 0)
    {
        toward(e, (V){ p.x - e->c.x, p.y - 300 - e->c.y }, 8, .15f); if (++e->a2 >= 300) { e->a1 = 1; e->a2 = e->a3 = 0; }
        e->l1 += add; if (e->l1 > 180) { e->l1 = 0; aim(f, e, 8.5f, 0, 15, 0, 50, 3); }
    }
    else
    {
        toward(e, (V){ p.x + side * 340 - e->c.x, p.y - e->c.y }, 8, .2f); e->l1 += 1 + .5f * (h < .75f) + .75f * (h < .5f) + (h < .25f) + 1.5f * (h < .1f);
        if (e->l1 > 60) { e->l1 = 0; aim(f, e, 9, 0, 15, 0, 36, 3); } if (++e->a2 >= 180) e->a1 = e->a2 = e->a3 = 0;
    }
}
static void spazmatism(F *f, Eye *e)
{
    float h = (float)e->life / e->max, side = e->c.x < f->c.x + 10 ? -1 : 1; V p = f->c;
    if (e->a0 == 0)
    {
        if (e->a1 == 0)
        {
            toward(e, (V){ p.x + side * 400 - e->c.x, p.y - e->c.y }, 12, .4f);
            if (++e->a2 >= 600) { e->a1 = 1; e->a2 = e->a3 = 0; } else if (++e->a3 >= 60) { e->a3 = 0; aim(f, e, 12, .05f, 4, 1, 50, 1); }
        }
        else if (e->a1 == 1) charge(f, e, 13);
        else { if (++e->a2 >= 8) slow(e, .9f); if (e->a2 >= 42) { e->a2 = 0; if (++e->a3 >= 10) e->a1 = e->a3 = 0; else e->a1 = 1; } }
        if (h < .4f) { e->a0 = 1; e->a1 = e->a2 = e->a3 = 0; } return;
    }
    if (e->a0 < 3) { spin(e); return; }
    if (e->a1 == 0)
    {
        toward(e, (V){ p.x + side * 180 - e->c.x, p.y - e->c.y }, 4, .1f); if (++e->a2 >= 400) { e->a1 = 1; e->a2 = e->a3 = 0; }
        e->l1 += 1 + (h < .75f) + (h < .5f) + (h < .25f) + 2 * (h < .1f); if (e->l1 > 8) { e->l1 = 0; aim(f, e, 6, .01f, -1, 2, 60, 1); }
    }
    else if (e->a1 == 1) charge(f, e, 14);
    else { if (++e->a2 >= 50) slow(e, .93f); if (e->a2 >= 80) { e->a2 = 0; if (++e->a3 >= 6) e->a1 = e->a3 = 0; else e->a1 = 1; } }
}
static int box(V a, float aw, float ah, V b, float bw, float bh) { return fabsf(a.x - b.x) < (aw + bw) * .5f && fabsf(a.y - b.y) < (ah + bh) * .5f; }
static void feet(F *f, int dir, int up, int down)
{
    if (dir) f->face = dir; float *vx = &f->v.x, acc = .08f, sl = .2f;
    if (dir && *vx * dir < 3) { if (*vx * dir < -sl) *vx += dir * sl; *vx += dir * acc; }
    else if (dir && *vx * dir < f->run && f->ground) *vx += dir * acc;
    else if (f->ground) { if (*vx > sl) *vx -= sl; else if (*vx < -sl) *vx += sl; else *vx = 0; }
    else { if (*vx > sl * .5f) *vx -= sl * .5f; else if (*vx < -sl * .5f) *vx += sl * .5f; else *vx = 0; }
    int fly = 0;
    if (up) { if (f->jump > 0) { if (f->v.y == 0) f->jump = 0; else { f->v.y = -5.01f; f->jump--; } } else if (f->ground && !f->was) { f->v.y = -5.01f; f->jump = 15; f->wing = f->wings; } else if (f->wing > 0 && !f->ground) { fly = 1; f->wing--; f->v.y -= .1f; if (f->v.y > 0) f->v.y -= .5f; else if (f->v.y > -2.5f) f->v.y -= .1f; if (f->v.y < -7.5f) f->v.y = -7.5f; } }
    else f->jump = 0;
    f->was = up; if (!fly) { f->v.y += .4f; if (f->v.y > 10) f->v.y = 10; if (up && f->wings && f->wing == 0 && f->v.y > 3.3f) f->v.y = 3.3f; }
    float old = f->c.y + 21, now = old + f->v.y; f->ground = 0;
    if (fabsf(f->c.x) < f->half) for (int k = f->floors - 1; k >= 0; k--) { float y = -k * f->gap; if (f->v.y >= 0 && old <= y + .01f && now >= y && !(down && k > 0)) { now = y; f->v.y = 0; f->ground = 1; f->wing = f->wings; break; } }
    f->c.y = now - 21; f->c.x += f->v.x; if (f->c.x < -f->half + 12) { f->c.x = -f->half + 12; f->v.x = 0; } if (f->c.x > f->half - 12) { f->c.x = f->half - 12; f->v.x = 0; }
}
static float tick(F *f, int dir, int up, int down)
{
    float got = 0; f->t++; feet(f, dir, up, down); if (f->immune > 0) f->immune--;
    for (int i = 0; i < 2; i++) if (f->e[i].on) { Eye *e = &f->e[i]; if (i) retinazer(f, e); else spazmatism(f, e); e->c.x += e->v.x; e->c.y += e->v.y; if (!f->immune && box(e->c, 100, 110, f->c, 20, 42)) hurt(f, (i ? 45 : 50) * (e->a0 >= 3 ? 1.5f : 1)); }
    for (int i = 0; i < SHOTS; i++) if (f->s[i].left > 0)
    {
        Shot *s = &f->s[i]; s->left--; int n = s->kind == 0 ? 3 : s->kind == 2 ? 4 : 1; float w = s->kind == 0 ? 4 : s->kind == 1 ? 16 : 66;
        for (int k = 0; k < n; k++) { float q = s->kind == 0 ? 1.f / 3 : 1; s->c.x += s->v.x * q; s->c.y += s->v.y * q; if (!f->immune && box(s->c, w, w, f->c, 20, 42)) { hurt(f, s->dmg); if (s->kind) { float z = u(f); int b = z < .375f ? 180 : z < .69f ? 90 : 0; if (b > f->burn) f->burn = b; } if (s->kind == 0) { s->left = 0; break; } } }
    }
    if (f->burn > 0) { f->burn--; f->regen = 0; if (f->t % 5 == 0) { f->life--; f->taken++; } } else if (++f->regen > 300 && f->regen % 40 == 0 && f->life < f->max) f->life++;
    if (f->potion > 0) f->potion--; if (!f->potion && f->life > 0 && f->life < f->max * .45f) { f->life += 150; if (f->life > f->max) f->life = f->max; f->potion = 3600; }
    Eye *e = f->e[0].on ? &f->e[0] : &f->e[1]; if (f->cool > 0) f->cool--;
    if (!f->cool) { float d = len((V){ e->c.x - f->c.x, e->c.y - f->c.y }); if (d < 1100) { f->cool = f->use; float p = .95f - d / 1400 - .02f * len(e->v); if (u(f) < p) { int def = (e->a0 >= 3 ? (e == f->e ? 28 : 20) : 10), n = f->bow - def / 2; if (n < 1) n = 1; if (u(f) < .08f) n *= 2; if (n > e->life) n = e->life; e->life -= n; got += n; if (e->life <= 0) e->on = 0; } } }
    if (f->life <= 0) f->over = 1; else if (!f->e[0].on && !f->e[1].on) f->over = 2; else if (f->t >= 9 * 3600) f->over = 3; return got;
}
static void look(F *f, float *o)
{
    memset(o, 0, OBS * sizeof *o); int n = 0; float up = -(f->c.y + 21);
    o[n++] = (float)f->life / f->max; o[n++] = f->max / 400.f; o[n++] = f->def / 40.f; o[n++] = f->bow * 1.f / f->use / 5; o[n++] = f->v.x / 6; o[n++] = f->v.y / 8; o[n++] = f->ground; o[n++] = f->jump / 15.f; o[n++] = f->wing / 100.f; o[n++] = f->wings / 100.f; o[n++] = f->immune / 40.f; o[n++] = f->burn / 120.f; o[n++] = f->potion / 3600.f;
    o[n++] = f->c.x / 1000; o[n++] = (f->half - f->c.x) / 1000; o[n++] = (f->half + f->c.x) / 1000; o[n++] = up / 500; o[n++] = f->floors / 4.f; o[n++] = fmodf(up + 1e4f * f->gap, f->gap) / f->gap; o[n++] = f->gap / 160.f; o[n++] = f->was;
    for (int i = 0; i < 2; i++) { Eye *e = &f->e[i]; if (e->on) { float *q = o + n, x = e->c.x - f->c.x, y = e->c.y - f->c.y, d = len((V){ x, y }); q[0] = 1; q[1] = x / 500; q[2] = y / 500; q[3] = e->v.x / 10; q[4] = e->v.y / 10; q[5] = (float)e->life / e->max; q[6] = e->a0 >= 1 && e->a0 < 3; q[7] = e->a0 >= 3; q[8] = e->a1 == 0; q[9] = e->a1 == 2; q[10] = e->a2 / (e->a1 == 2 ? 60 : 500); q[11] = e->a3 / (e->a1 == 0 ? 60 : 10); q[12] = x / d; q[13] = y / d; q[14] = 100 / (d + 50); } n += 15; }
    // The seven bullets that come closest soonest.
    float best[7]; int who[7], m = 0;
    for (int i = 0; i < SHOTS; i++) if (f->s[i].left > 0) { Shot *s = &f->s[i]; float x = s->c.x - f->c.x, y = s->c.y - f->c.y, vx = s->v.x - f->v.x, vy = s->v.y - f->v.y, t = -(x * vx + y * vy) / (vx * vx + vy * vy + .01f); if (t < -4) continue; float mx = x + vx * t, my = y + vy * t, z = t + len((V){ mx, my }) * .3f; int k = m < 7 ? m++ : 7; if (k == 7) { if (z >= best[6]) continue; k = 6; } while (k > 0 && best[k - 1] > z) { best[k] = best[k - 1]; who[k] = who[k - 1]; k--; } best[k] = z; who[k] = i; }
    for (int k = 0; k < m && n + 5 < OBS; k++) { Shot *s = &f->s[who[k]]; float *q = o + n; q[0] = (s->c.x - f->c.x) / 300; q[1] = (s->c.y - f->c.y) / 300; q[2] = s->v.x / 15; q[3] = s->v.y / 15; q[4] = s->kind == 0 ? .5f : 1; n += 5; }
}
int size(void) { return sizeof(F); } int obs(void) { return OBS; }
void begin(F *f, int n, unsigned seed, const int *g) { for (int i = 0; i < n; i++) { f[i].r = (seed * 7919u + i + 1) * 2654435761u | 1; f[i].fixed = g != 0; if (g) gear(f + i, g[0], g[1], g[2], g[3], g[4], g[5], g[6]); for (int k = 0; k < 5; k++) rnd(f + i); start(f + i); } }
void see(F *f, int n, float *o) { for (int i = 0; i < n; i++) look(f + i, o + i * OBS); }
/// st: how it ended (1 dead, 2 won, 3 time), share of the Twins' life gone, seconds.
void step(F *f, int n, const int *a, float *r, uint8_t *d, float *o, float *st)
{
#pragma omp parallel for schedule(static)
    for (int i = 0; i < n; i++)
    {
        F *q = f + i; int life = q->taken; float got = 0; int dir = a[i] % 3 - 1, k = a[i] / 3; for (int t = 0; t < EVERY && !q->over; t++) got += tick(q, dir, k == 1, k == 2);
        r[i] = got / 43000 * 4 - (float)(q->taken - life) / q->max * .5f; if (q->over == 1) r[i] -= 1; if (q->over == 2) r[i] += 3; d[i] = q->over;
        st[i * 3] = q->over; st[i * 3 + 1] = 1 - (float)((q->e[0].on ? q->e[0].life : 0) + (q->e[1].on ? q->e[1].life : 0)) / 43000; st[i * 3 + 2] = q->t / 60.f; if (q->over) start(q); look(q, o + i * OBS);
    }
}
