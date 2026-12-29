// The practice arena: many fights side by side. The network steers (left, right, stay, with or without jumping) every 3 ticks; shooting is automatic, as in the mod.
#include <stdio.h>
#define TABLES
#include "sim.h"
#define MOBS 8
#define SHOTS 28
#define SLOTS 8
#ifdef WIDE
#define GX 15
#define GY 10
#else
#define GX 10
#define GY 7
#endif
#define SELF 16
#ifdef MORE
#define PER 18
#else
#define PER 14
#endif
#define OBS (SELF + SLOTS * PER + (2 * GX + 1) * (2 * GY + 1) * 2)
#define EVERY 3
typedef struct { int x0, y0, w, h; uint16_t *t, *mir; float s[4]; int life, max, def; float maxRun, accRun, accel, slow, jumpSpeed; int jumpHeight, dmg, use; float speed, knock; int hell, near, n; struct { int id; float x, y, vx, vy; int life; } m[8]; } Start;
static Start *S; static int nS, nLand; static Start *Lnd; static float wander = 0; void setWander(float w) { wander = w; }
/// The same place seen in a mirror: slopes swap sides.
static uint16_t *mirror(const uint16_t *t, int w, int h)
{
    static const uint8_t sw[16] = {0, 1, 2, 4, 3, 6, 5, 7, 9, 8, 11, 10, 12, 13, 14, 15}; uint16_t *m = malloc(roomFor(w, h));
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { uint16_t v = t[y * w + w - 1 - x]; m[y * w + x] = (v & ~15) | sw[v & 15]; } tables(m, w, h); return m;
}
typedef struct { Start *s; Map m; Body b; int life, max, def, immune, lavaCool, fire, burn, heading, use, cool, tick, limit, dead, kills, potion, fallY, dmg; float x0, best; Mob q[MOBS]; Shot h[SHOTS]; unsigned r; float back; int taken, hits[8], spawn, flip, hell, n[8], shots, strikes, dealt, lavaHits; float fuzz[3]; int rested, regen; } Fight;

static const struct { int id, type, w, h, dmg, def, life; float kb; } KIND[] = { {60, HELLBAT, 24, 19, 35, 8, 46, .8f}, {62, DEMON, 28, 48, 32, 8, 120, .8f}, {24, IMP, 18, 40, 30, 16, 70, .5f}, {59, LAVASLIME, 26, 19, 15, 10, 50, 1},
    {16, MOTHER, 45, 30, 20, 7, 90, .6f}, {1, SLIME, 24, 18, 7, 2, 25, 1}, {-5, SLIME, 21, 16, 13, 4, 30, .95f}, {-3, SLIME, 21, 16, 6, 0, 14, 1.2f}, {-7, SLIME, 28, 21, 12, 6, 40, .9f}, {-8, SLIME, 24, 18, 12, 4, 35, 1}, {-9, SLIME, 28, 21, 15, 7, 45, 1} };
/// For holding it against the real game: nothing new turns up, no potion.
static int calm = 0; void setCalm(int c) { calm = c; }
static float unit(unsigned *r) { return RND(r, 1 << 20) / 1048576.f; }
static void born(Fight *f, int id, V2 at, V2 v)
{
    for (int i = 0; i < MOBS; i++) if (f->q[i].life <= 0)
    {
        int k = 0; while (KIND[k].id != id) k++;
        f->q[i] = (Mob){ at, v, {0, 0}, 0, 0, 1, 1, KIND[k].w, KIND[k].h, 0, KIND[k].life, KIND[k].type, 0, 0, 0, 0, KIND[k].life, KIND[k].dmg, KIND[k].def, KIND[k].kb };
        // While practising every fight is a bit harder or easier than the game, so that no single number has to be exactly right.
        if (f->fuzz[0] > 0) { Mob *q = &f->q[i]; q->damage = q->damage * f->fuzz[0] + 0.5f; q->life = q->life * f->fuzz[1] + 0.5f; if (q->life < 1) q->life = 1; q->lifeMax = q->life; } return;
    }
}
static int alive(Fight *f) { int n = 0; for (int i = 0; i < MOBS; i++) n += f->q[i].life > 0; return n; }
static void spawn(Fight *f, float near, float far)
{
    static const int hell[] = {60, 60, 60, 60, 62, 62, 62, 59, 59, 24, 24}, cave[] = {16, 16, 1, 1, -5, -8, -9, -7, -3, -9, 60};
    int id = f->hell ? hell[RND(&f->r, 11)] : cave[RND(&f->r, 11)];
    for (int k = 0; k < 40; k++)
    {
        float a = unit(&f->r) * 6.2832f, d = near + (far - near) * unit(&f->r); V2 p = { f->b.p.x + cosf(a) * d, f->b.p.y + sinf(a) * d * 0.7f };
        if (p.x < f->m.x0 * 16 + 80 || p.y < f->m.y0 * 16 + 80 || p.x > (f->m.x0 + f->m.w) * 16 - 130 || p.y > (f->m.y0 + f->m.h) * 16 - 130) continue;
        if (solid(&f->m, (V2){ p.x - 2, p.y - 2 }, 50, 54) || wetIn(&f->m, p, 46, 50) && id != 59) continue;
        if (id == 24 || id == 59 || id < 24) { int g = 0; for (int y = 0; y < 14 && !g; y++) g = !OPENISH(code(&f->m, (int)p.x / 16, (int)p.y / 16 + 3 + y) & 15); if (!g) continue; }
        born(f, id, p, (V2){ unit(&f->r) * 4 - 2, unit(&f->r) * 2 - 1 }); return;
    }
}
static void reset(Fight *f, int which)
{
    unsigned r = f->r; float back = 0; memset(f, 0, sizeof *f); f->r = r; Start *s = f->s = &S[which >= 0 ? which % nS : RND(&f->r, nS)]; f->m = (Map){ s->t, s->x0, s->y0, s->w, s->h };
    int roam = which < 0 && unit(&f->r) < wander, hell = s->hell; if (which < 0 && wander > 0 && RND(&f->r, 2)) { if (!s->mir) {
#pragma omp critical
        if (!s->mir) s->mir = mirror(s->t, s->w, s->h); } f->m.t = s->mir; f->flip = 1; }
    if (roam && nLand && RND(&f->r, 5)) { Start *l; do l = &Lnd[RND(&f->r, nLand)]; while (l->hell != hell && RND(&f->r, 4)); f->flip = RND(&f->r, 2); f->m = (Map){ f->flip ? l->mir : l->t, l->x0, l->y0, l->w, l->h }; hell = l->hell; } f->hell = hell;
    if (which < 0 && !calm) { f->fuzz[0] = 0.85f + 0.4f * unit(&f->r); f->fuzz[1] = 0.8f + 0.5f * unit(&f->r); }
    f->b = (Body){ {s->s[0], s->s[1]}, {s->s[2], s->s[3]}, 0, 1, 0, 0, s->maxRun, s->accRun, s->accel, s->slow, s->jumpSpeed, s->jumpHeight };
    int plain = !roam; if (f->flip && plain) { f->b.p.x = (2 * s->x0 + s->w) * 16.f - s->s[0] - PW; f->b.v.x = -s->s[2]; }
    if (roam)
    {
        // Anywhere it can stand, dry and out of the rock.
        f->b.v.x = f->b.v.y = 0; for (int k = 0; k < 400; k++)
        {
            int x = f->m.x0 + 34 + RND(&f->r, f->m.w - 68), y = f->m.y0 + 26 + RND(&f->r, f->m.h - 52); V2 p = { x * 16 + 6, y * 16 - PH }; int a = code(&f->m, x, y) & 15, b = code(&f->m, x + 1, y) & 15;
            if (!a && !b || solid(&f->m, p, PW, PH) || wetIn(&f->m, p, PW, PH) || lavaIn(&f->m, p, PW, PH) || hotTouch(&f->m, p, PW, PH) && RND(&f->r, 6)) continue;
            f->b.p = p; break;
        }
        if (RND(&f->r, 4) == 0) { f->b.v.x = unit(&f->r) * 6 - 3; f->b.v.y = -unit(&f->r) * 5; }
    }
    f->max = s->max; f->def = s->def; f->life = s->max * (0.3f + 0.7f * unit(&f->r)); f->dmg = s->dmg > 0 ? s->dmg : 12; f->limit = 840; f->heading = RND(&f->r, 5) == 0 ? 0 : RND(&f->r, 2) * 2 - 1; f->potion = RND(&f->r, 2); f->x0 = f->best = f->b.p.x; f->fallY = f->b.p.y;
    if (plain) for (int i = 0; i < s->n; i++) { float w = 0; for (int k = 0; k < 11; k++) if (KIND[k].id == s->m[i].id) w = KIND[k].w; born(f, s->m[i].id, (V2){ f->flip ? (2 * s->x0 + s->w) * 16.f - s->m[i].x - w : s->m[i].x, s->m[i].y }, (V2){ f->flip ? -s->m[i].vx : s->m[i].vx, s->m[i].vy }); }
    f->spawn = 60 + RND(&f->r, 200); int want = 2 + RND(&f->r, 4); while (alive(f) < want) { int a = alive(f); spawn(f, 260, 800); if (alive(f) == a) break; }
}
static void shoot(Fight *f)
{
    // Picks what the bot picks: near and weak first, and fireballs are targets too.
    V2 c = { f->b.p.x + PW / 2, f->b.p.y + PH / 2 }; int best = -1; float bd = 1e9f; V2 at = c, go = {0, 0};
    for (int i = 0; i < MOBS; i++) { Mob *q = &f->q[i]; if (q->life <= 0) continue; float d = hypotf(q->p.x + q->w / 2 - c.x, q->p.y + q->h / 2 - c.y) - q->w * 0.5f, z = d + q->life * 0.5f; if (d < 520 && z < bd && canHitLine(&f->m, f->b.p, PW, PH, q->p, q->w, q->h)) { bd = z; best = i; at = (V2){ q->p.x + q->w / 2, q->p.y + q->h / 2 }; go = q->v; } }
    for (int i = 0; i < SHOTS; i++) { Shot *q = &f->h[i]; if (!q->on || q->type != BALL) continue; float d = hypotf(q->p.x + 8 - c.x, q->p.y + 8 - c.y) - 8, z = d + 0.5f; if (d < 520 && z < bd && canHitLine(&f->m, f->b.p, PW, PH, q->p, 16, 16)) { bd = z; best = 1000 + i; at = (V2){ q->p.x + 8, q->p.y + 8 }; go = q->v; } }
    if (best < 0) return;
    V2 a = at, o = at; float sp = f->s->speed;
    for (int k = 0; k < 3; k++) { float t = hypotf(a.x - c.x, a.y - c.y) / sp, u = t > 15 ? t - 15 : 0, e = best >= 1000 ? t : t < 24 ? t : 24; a.x = o.x + go.x * e; a.y = o.y + go.y * e - 0.05f * u * u; }
    float d = hypotf(a.x - c.x, a.y - c.y); if (d < 1) d = 1;
    // Holds fire when the arrow would end in a block on the way, as the bot does.
    float gap = hypotf(at.x - c.x, at.y - c.y); if (gap > 100) { V2 w = { (a.x - c.x) / d * sp, (a.y - c.y) / d * sp }, z = c; const Map *m = &f->m; for (int t = 1; t < 120; t++) { if (t > 15) w.y += 0.1f; z.x += w.x; z.y += w.y; if (hypotf(z.x - c.x, z.y - c.y) > gap - 32) break; if (!OPENISH(TILE((int)(z.x / 16), (int)(z.y / 16)))) return; } }
    for (int i = 0; i < SHOTS; i++) if (!f->h[i].on) { f->h[i] = (Shot){ {c.x - 5, c.y - 5}, {(a.x - c.x) / d * sp, (a.y - c.y) / d * sp}, 1, 1, 10, 10, f->dmg, 0 }; f->use = f->s->use; f->shots++; return; }
}
static void loose(Fight *f, Shot s) { if (f->fuzz[0] > 0) s.damage = s.damage * f->fuzz[0] + 0.5f; for (int i = 0; i < SHOTS; i++) if (!f->h[i].on) { f->h[i] = s; return; } }
static void lose(Fight *f, int d) { f->life -= d; f->taken += d; if (f->life <= 0) f->dead = 1; }
/// Player.UpdateLifeRegen: life comes back slowly, sooner after a long time without a hit and when standing still. On fire it goes 1 at a time, on hot tiles 5 at a time.
/// Returns whether hot tiles slow it down this tick.
static int mend(Fight *f)
{
    int rate = 0, hot = f->burn > 0; if (f->fire > 0) { f->fire--; rate -= 8; f->rested = 0; } if (hot) { f->burn--; rate -= 60; f->rested = 0; }
    if (f->rested < 3600) f->rested++; int t = f->rested, k = t < 1800 ? t / 300 : t < 2400 ? 6 : t < 3000 ? 7 : t < 3600 ? 8 : 9;
    rate += (int)(k * (f->b.v.x != 0 ? 0.5f : 1.25f) * (f->max / 400.f * 0.85f + 0.15f) + 0.5f); f->regen += rate;
    while (f->regen >= 120) { f->regen -= 120; if (f->life < f->max) f->life++; }
    if (hot) while (f->regen <= -600) { f->regen += 600; lose(f, 5); }
    else while (f->regen <= -120) { f->regen += 120; lose(f, 1); }
    return hot;
}
static int hurt(Fight *f, int damage, int by) { int d = harm(damage, f->def, 0.85f + 0.3f * unit(&f->r)); lose(f, d); f->hits[by] += d; f->n[by]++; f->rested = 0; f->immune = d == 1 ? 20 : 40; return d; }
static int slot(int t) { return t == SLIME ? 0 : t == MOTHER ? 1 : t == LAVASLIME ? 2 : t == HELLBAT ? 3 : t == DEMON ? 4 : t == IMP ? 5 : t == BALL ? 6 : 7; }

static void tick(Fight *f, int dir, int jump)
{
    Body *b = &f->b; if (f->immune > 0) f->immune--; if (f->use > 0) f->use--; if (f->cool > 0) f->cool--;
    int knock = 0, hot = mend(f); if (f->dead) { f->tick++; return; }
    if (f->immune <= 0) for (int i = 0; i < MOBS; i++) { Mob *q = &f->q[i]; if (q->life > 0 && touch(b->p, PW, PH, q->p, q->w, q->h)) { knock = q->p.x + q->w / 2 < b->p.x + PW / 2 ? 1 : -1; hurt(f, q->damage, slot(q->type)); break; } }
    if (f->immune <= 0) for (int i = 0; i < SHOTS; i++) { Shot *s = &f->h[i]; if (s->on && s->type == BALL && touch(b->p, PW, PH, s->p, s->w, s->h)) { knock = s->p.x + s->w / 2 < b->p.x + PW / 2 ? 1 : -1; hurt(f, s->damage, 6); if (RND(&f->r, 3) == 0) f->fire = 420; break; } }
    float keep = b->maxRun, keep2 = b->accel; if (hot) { b->maxRun *= 0.5f; b->accel *= 0.5f; }
    int air = b->v.y != 0; bodyStep(&f->m, b, dir, jump, knock); b->maxRun = keep; b->accel = keep2;
    if (b->v.y <= 0 || b->wet) { if (air && b->v.y == 0 && !b->wet) { int fell = (int)(b->p.y / 16) - (int)(f->fallY / 16); if (fell > 25) { lose(f, (fell - 25) * 10); f->rested = 0; } } f->fallY = b->p.y; }
    if (f->lavaCool > 0) f->lavaCool--;
    if (lavaIn(&f->m, b->p, PW, PH)) { if (f->lavaCool <= 0) { int d = harm(80, f->def, 1); lose(f, d); f->hits[7] += d; f->lavaHits++; f->lavaCool = 40; f->rested = 0; } f->fire = 420; } else if (b->wet == WATER) f->fire = 0;
    if (hotTouch(&f->m, b->p, PW, PH)) f->burn = 20;
    if (f->potion && !calm && f->life < f->max * 0.42f && f->life > 0) { f->life += 100; if (f->life > f->max) f->life = f->max; f->potion = 0; }
    if (f->use <= 0) shoot(f);
    for (int i = 0; i < MOBS; i++)
    {
        Mob *q = &f->q[i]; if (q->life <= 0) continue; V2 c = { b->p.x + PW / 2, b->p.y + PH / 2 };
        if (q->type == HELLBAT || q->type == DEMON)
        {
            if (flyer(&f->m, q, b->p, RND(&f->r, 300), b->wet)) { float x = c.x - (q->p.x + q->w * 0.5f) + RND(&f->r, 201) - 100, y = c.y - (q->p.y + q->h * 0.5f) + RND(&f->r, 201) - 100, d = 0.2f / hypotf(x, y); loose(f, (Shot){ {q->p.x + q->w * 0.5f - 21, q->p.y + q->h * 0.5f - 21}, {x * d, y * d}, 44, 1, 43, 43, 42, 0 }); }
        }
        else if (q->type == IMP)
        {
            int k = imp(&f->m, q, b->p); if (k == 2) impPlace(&f->m, q, b->p, b->v, &f->r);
            if (k == 1) { V2 o = { q->p.x + q->w / 2 + q->dir * 8 - 8, q->p.y + 20 - 16 }; float x = c.x - o.x - 8, y = c.y - o.y - 8, d = 5 / hypotf(x, y); loose(f, (Shot){ o, {x * d, y * d}, BALL, 1, 16, 16, 30, 0 }); }
        }
        else slime(&f->m, q, b->p, 1);
        if (fabsf(q->p.x - b->p.x) > 1500 || fabsf(q->p.y - b->p.y) > 1100) q->life = 0;
    }
    for (int i = 0; i < SHOTS; i++)
    {
        Shot *s = &f->h[i]; if (!s->on) continue; if (!shotMove(&f->m, s)) continue;
        if (fabsf(s->p.x - b->p.x) > 1200 || fabsf(s->p.y - b->p.y) > 900) { s->on = 0; continue; }
        if (s->type == 1)
        {
            for (int k = 0; k < SHOTS && s->on; k++) if (f->h[k].on && f->h[k].type == BALL && touch(s->p, 10, 10, f->h[k].p, 16, 16)) f->h[k].on = s->on = 0;
            for (int k = 0; k < MOBS && s->on; k++)
            {
                Mob *q = &f->q[k]; if (q->life <= 0 || !touch(s->p, 10, 10, q->p, q->w, q->h)) continue;
                int crit = RND(&f->r, 25) == 0, d = harm(s->damage, q->defense, 0.85f + 0.3f * unit(&f->r)) * (crit ? 2 : 1); f->strikes++; f->dealt += d; strike(q, d, f->s->knock, s->v.x < 0 ? -1 : 1, crit); s->on = 0; if (q->type == IMP) q->ai0 = 400;
                if (q->life <= 0) { f->kills++; if (q->type == MOTHER) { int n = 2 + RND(&f->r, 2); Mob was = *q; for (int z = 0; z < n; z++) { int z0 = alive(f); born(f, -5, (V2){ was.p.x + was.w / 2 - 10, was.p.y + was.h - 16 }, (V2){ was.v.x * 2 + (RND(&f->r, 40) - 20) * 0.1f + z * was.dir * 0.3f, was.v.y - RND(&f->r, 10) * 0.1f - z }); if (alive(f) > z0) for (int u = 0; u < MOBS; u++) if (f->q[u].type == SLIME && f->q[u].w == 21 && f->q[u].life == f->q[u].lifeMax && f->q[u].ai0 == 0 && f->q[u].ai2 == 0) f->q[u].ai0 = -1000 * RND(&f->r, 3); } } }
            }
        }
        else if (s->type == 44 && f->immune <= 0 && touch(b->p, PW, PH, s->p, 43, 43)) { hurt(f, s->damage, 7); b->v.x = s->v.x < 0 ? -4.5f : 4.5f; b->v.y = -3.5f; }
    }
    if (!calm && --f->spawn <= 0) { f->spawn = 40 + RND(&f->r, 160); if (alive(f) < 7) spawn(f, 560, 900); }
    f->tick++;
}
/// What the network gets to see. The mod fills in the same numbers from the real game.
static void look(Fight *f, float *o)
{
    Body *b = &f->b; memset(o, 0, OBS * 4); int k = 0; float c[SELF] = { b->v.x / 6, b->v.y / 10, b->v.y == 0, b->jump / 15.f, b->release, b->wet != 0, f->fire > 0, f->burn > 0, f->life / (float)f->max, f->life / 200.f, f->def / 30.f, f->immune / 40.f, f->heading, b->maxRun / 6, b->accRun / 6, b->jumpSpeed / 10 };
    memcpy(o, c, sizeof c); o += SELF; float cx = b->p.x + PW / 2, cy = b->p.y + PH / 2;
    struct { float d; int i; } z[MOBS + SHOTS]; int n = 0;
    for (int i = 0; i < MOBS; i++) if (f->q[i].life > 0) { float d = fabsf(f->q[i].p.x + f->q[i].w / 2 - cx) + fabsf(f->q[i].p.y + f->q[i].h / 2 - cy); if (d < 1100) { z[n].d = d; z[n++].i = i; } }
    for (int i = 0; i < SHOTS; i++) if (f->h[i].on && f->h[i].type != 1) { float d = fabsf(f->h[i].p.x + f->h[i].w / 2 - cx) + fabsf(f->h[i].p.y + f->h[i].h / 2 - cy); if (d < 1100) { z[n].d = d; z[n++].i = MOBS + i; } }
    for (int s = 0; s < SLOTS && s < n; s++)
    {
        int m = s; for (int j = s + 1; j < n; j++) if (z[j].d < z[m].d) m = j; __typeof__(z[0]) t = z[s]; z[s] = z[m]; z[m] = t; float *q = o + s * PER; int i = z[s].i; float x, y, vx, vy, w, h, d; int type;
        if (i < MOBS) { Mob *a = &f->q[i]; x = a->p.x + a->w / 2; y = a->p.y + a->h / 2; vx = a->v.x; vy = a->v.y; w = a->w; h = a->h; d = a->damage; type = a->type; } else { Shot *a = &f->h[i - MOBS]; x = a->p.x + a->w / 2; y = a->p.y + a->h / 2; vx = a->v.x; vy = a->v.y; w = a->w; h = a->h; d = a->damage; type = a->type; }
        q[slot(type)] = 1; q[8] = (x - cx) / 300; q[9] = (y - cy) / 300; q[10] = vx / 8; q[11] = vy / 8; d = (d - f->def * 0.5f) / (f->life > 0 ? f->life : 1); q[12] = d > 2 ? 2 : d; q[13] = (w + h) / 60;
#ifdef MORE
        if (i < MOBS) { Mob *a = &f->q[i]; float c0 = a->ai0 / 300.f, c1 = a->ai1 / 300.f; q[14] = c0 > 2 ? 2 : c0 < -2 ? -2 : c0; q[15] = c1 > 2 ? 2 : c1 < -2 ? -2 : c1; q[16] = a->dir; q[17] = a->life / (float)(a->lifeMax > 0 ? a->lifeMax : 1); }
#endif

    }
    o += SLOTS * PER; int tx = (int)(cx / 16), ty = (int)(cy / 16);
    for (int y = -GY; y <= GY; y++) for (int x = -GX; x <= GX; x++, o += 2) { int v = code(&f->m, tx + x, ty + y), s = v & 15; o[0] = !s ? 0 : PLAT(s) ? 0.5f : 1; o[1] = v & LAVA || v & HOT ? 1 : v & WATER ? 0.3f : 0; }
}

int load(const char *file)
{
    FILE *f = fopen(file, "rb"); int magic; nS = 0; S = calloc(4000, sizeof(Start));
    while (fread(&magic, 4, 1, f) == 1) { Start *s = &S[nS++]; fread(&s->x0, 16, 1, f); s->t = malloc(roomFor(s->w, s->h)); fread(s->t, s->w * s->h * 2, 1, f); tables(s->t, s->w, s->h); fread(s->s, 16, 1, f); fread(&s->life, 12, 1, f); fread(&s->maxRun, 20, 1, f); fread(&s->jumpHeight, 12, 1, f); fread(&s->speed, 8, 1, f); fread(&s->hell, 12, 1, f); fread(s->m, 24, s->n, f); }
    fclose(f); return nS;
}
int land(const char *file)
{
    FILE *f = fopen(file, "rb"); if (!f) return 0; int magic; nLand = 0; Lnd = calloc(6000, sizeof(Start));
    while (nLand < 6000 && fread(&magic, 4, 1, f) == 1) { Start *s = &Lnd[nLand++]; fread(&s->x0, 16, 1, f); fread(&s->hell, 4, 1, f); s->t = malloc(roomFor(s->w, s->h)); fread(s->t, s->w * s->h * 2, 1, f); tables(s->t, s->w, s->h); s->mir = mirror(s->t, s->w, s->h); }
    fclose(f); return nLand;
}
int obsSize(void) { return OBS; }
Fight *create(int n, int seed) { Fight *f = calloc(n, sizeof(Fight)); for (int i = 0; i < n; i++) { f[i].r = seed * 7919u + i * 104729u + 1; reset(&f[i], -1); f[i].tick = RND(&f[i].r, 600); } return f; }
void see(Fight *f, int n, float *o) {
#pragma omp parallel for schedule(static)
    for (int i = 0; i < n; i++) look(&f[i], o + i * OBS); }
/// stats per finished fight: died, share of life lost, kills, blocks made toward the goal a second, ticks
static float timeCost = 0.35f; void setCost(float c) { timeCost = c; }
void step(Fight *fs, int n, const int *act, float *rew, uint8_t *done, float *o, float *st)
{
#pragma omp parallel for schedule(dynamic, 16)
    for (int i = 0; i < n; i++)
    {
        Fight *f = &fs[i]; int life = f->life, kills = f->kills, taken = f->taken; float x = f->b.p.x;
        int out = 0; for (int t = 0; t < EVERY && !f->dead; t++) tick(f, act[i] % 3 - 1, act[i] >= 3);
        float r = -2.f * (f->taken - taken) / f->max + 0.08f * (f->kills - kills);
        // Getting on with it counts, but only as new ground: running back and forth earns nothing.
        float p = f->heading ? (f->b.p.x - f->best) * f->heading : 0; if (p > 0) { f->best = f->b.p.x; r += timeCost * p / 840.f; }
        if (f->dead) r -= 1.5f;
        int cx = (int)f->b.p.x / 16 - f->m.x0, cy = (int)f->b.p.y / 16 - f->m.y0; out = cx < 14 || cy < 14 || cx > f->m.w - 16 || cy > f->m.h - 16;
        rew[i] = r; done[i] = f->dead ? 1 : f->tick >= f->limit || out ? 2 : 0; float *q = st + i * 5; q[4] = 0;
        if (done[i]) { q[0] = f->dead; q[1] = f->taken / (float)f->max; q[2] = f->kills; q[3] = f->heading ? (f->best - f->x0) * f->heading / 16 / (f->tick / 60.f) : -1; q[4] = f->tick; reset(f, -1); }
        look(f, o + i * OBS);
    }
}
/// The same fights for everybody: place k with luck s.
void place(Fight *f, int n, const int *k, const int *luck) { for (int i = 0; i < n; i++) { f[i].r = luck[i] * 2654435761u + 12345; for (int j = 0; j < 3; j++) RND(&f[i].r, 7); reset(&f[i], k[i]); } }
int isDead(Fight *f, int i) { return f[i].dead; }
/// How a fight stands: life, max, def, heading, dead, ticks, kills, then the enemies as id, x, y, vx, vy, and last the hurt by kind.
int tell(Fight *fs, int i, float *o)
{
    Fight *f = &fs[i]; o[0] = f->life; o[1] = f->max; o[2] = f->def; o[3] = f->heading; o[4] = f->dead; o[5] = f->tick; o[6] = f->kills; int n = 0;
    for (int k = 0; k < MOBS; k++) if (f->q[k].life > 0) { int j = 0; while (KIND[j].life != f->q[k].lifeMax || KIND[j].dmg != f->q[k].damage) j++; float *q = o + 8 + n++ * 5; q[0] = KIND[j].id; q[1] = f->q[k].p.x; q[2] = f->q[k].p.y; q[3] = f->q[k].v.x; q[4] = f->q[k].v.y; }
    o[7] = n; for (int k = 0; k < 8; k++) o[100 + k] = f->hits[k]; for (int k = 0; k < 8; k++) o[110 + k] = f->n[k]; o[108] = f->taken; o[109] = f->b.p.x; o[118] = f->lavaHits; o[119] = f->strikes; return n;
}
/// Ticks on without starting over when it ends.
void once(Fight *fs, int n, const int *act, float *o)
{
    for (int i = 0; i < n; i++) { Fight *f = &fs[i]; int cx = (int)f->b.p.x / 16 - f->m.x0, cy = (int)f->b.p.y / 16 - f->m.y0; if (cx < 14 || cy < 14 || cx > f->m.w - 16 || cy > f->m.h - 16) { look(f, o + i * OBS); continue; } for (int t = 0; t < EVERY && !f->dead && f->tick < f->limit; t++) tick(f, act[i] % 3 - 1, act[i] >= 3); look(f, o + i * OBS); }
}
/// Looks ahead in the fight itself: every way to move for a moment, then every way to go on, played out against its own guesses of the dice.
/// A way that is already worse than the best one so far is given up at once.
static float ahead(const Fight *f0, int a, int ta, int b, int span, unsigned seed, float way, float cut)
{
    Fight f = *f0; f.r = seed; f.spawn = 1 << 20; f.potion = 0; f.limit = 1 << 20; int life = f.life; float x = f.b.p.x, per = 1.f / (life > 1 ? life : 1), most = f0->heading ? way * span * 5 / 320 : 0;
    for (int t = 0; t < span; t++)
    {
        int k = t < ta ? a : b; tick(&f, k % 3 - 1, k >= 3 && (t < ta || t % 40 < 20)); if (f.dead) return 3 + 2.f * (span - t) / span;
        if ((life - f.life) * per - most >= cut) return cut + 1;
        int cx = (int)f.b.p.x / 16 - f.m.x0, cy = (int)f.b.p.y / 16 - f.m.y0; if (cx < 14 || cy < 14 || cx > f.m.w - 16 || cy > f.m.h - 16) break;
    }
    float lost = (life - f.life) * per; int foes = 0; for (int i = 0; i < MOBS; i++) foes += f.q[i].life > 0;
    return lost + (f.fire > 0) * 0.05f + foes * 0.02f - (f0->heading ? way * f0->heading * (f.b.p.x - x) / 320 : 0);
}
static long plans, done; long spent(int which) { return which ? done : plans; }
/// act holds what each did last; plan is where the best plan stays between calls: first move, how long, then what.
void search(Fight *fs, int n, int *act, int *plan, int span, int dice, float way, int turns, const int *T, int every)
{
#pragma omp parallel for schedule(dynamic, 1) reduction(+:plans,done)
    for (int i = 0; i < n; i++)
    {
        Fight *f = &fs[i]; int *p = plan + i * 3; if (f->dead) { act[i] = 1; continue; }
        // In between it carries on with its plan.
        if (f->tick % every && f->tick > 0) { act[i] = p[1] > 0 ? p[0] : p[2]; p[1] -= EVERY; continue; }
        float best = 1e9f; int ba = 1, bt = 0, bb = 1; done++;
        for (int c = -1; c < 6 * turns * 6; c++)
        {
            int a, t, b; if (c < 0) { a = p[0]; t = p[1] > 0 ? p[1] : 0; b = p[2]; } else { b = c % 6; t = T[c / 6 % turns]; a = c / 6 / turns; if (a == b && c / 6 % turns) continue; }
            float s = 0; plans++; for (int d = 0; d < dice && s < best * dice; d++) s += ahead(f, a, t, b, span, 1234567u + f->tick * 7919u + d * 104729u, way, best * dice - s); s /= dice; if (a != 1) s += 0.001f; if (s < best) { best = s; ba = a; bt = t; bb = b; }
        }
        p[0] = ba; p[1] = bt - EVERY; p[2] = bb; act[i] = bt > 0 ? ba : bb;
    }
}

/// What each of the six moves would come to: the best that can follow it, for teaching. q gets n*6 costs, lower is better.
void teach(Fight *fs, int n, float *q, int span, float way, int every)
{
    static const int T[2] = {6, 18};
#pragma omp parallel for schedule(dynamic, 1)
    for (int i = 0; i < n; i++)
    {
        Fight *f = &fs[i]; unsigned seed = 1234567u + f->tick * 7919u + i * 31u; if (f->dead) { for (int a = 0; a < 6; a++) q[i * 6 + a] = 0; continue; }
        for (int a = 0; a < 6; a++)
        {
            float best = 1e9f; for (int k = 0; k < 2; k++) for (int b = 0; b < 6; b++) { if (a == b && k) continue; float s = ahead(f, a, T[k], b, span, seed, way, best); if (s < best) best = s; }
            q[i * 6 + a] = best;
        }
    }
}
/// The same for some of the fights only.
void pick(Fight *fs, const int *idx, int n, float *q, int span, float way)
{
    static const int T[3] = {6, 12, 18};
#pragma omp parallel for schedule(dynamic, 1)
    for (int i = 0; i < n; i++)
    {
        Fight *f = &fs[idx[i]]; unsigned seed = 1234567u + f->tick * 7919u + idx[i] * 31u;
        for (int a = 0; a < 6; a++)
        {
            float best = 1e9f; int k = seed % 3; for (int b = 0; b < 6; b++) { float s = ahead(f, a, T[k], b, span, seed, way, best); if (s < best) best = s; }
            q[i * 6 + a] = best;
        }
    }
}
/// How far each fight's clock and health stand, to know which moments are worth a lesson.
void state(Fight *f, int n, float *o) { for (int i = 0; i < n; i++) { float d = 1e9f; for (int k = 0; k < MOBS; k++) if (f[i].q[k].life > 0) { float z = hypotf(f[i].q[k].p.x - f[i].b.p.x, f[i].q[k].p.y - f[i].b.p.y); if (z < d) d = z; } o[i * 2] = d; o[i * 2 + 1] = f[i].life / (float)f[i].max; } }
