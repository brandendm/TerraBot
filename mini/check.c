// check trace ticks: runs the copy beside what was written down. One tick at a time, then freely.
#include <stdio.h>
#include "sim.h"
static FILE *f; static void rd(void *p, int n) { if (fread(p, n, 1, f) != 1) exit(3); }
typedef struct { uint8_t on; float x, y, vx, vy, ox, oy; uint8_t cx, cy; int dir, dirY; uint8_t wet; float ai[4]; int life; uint8_t stair, lava; } N;
typedef struct { float x, y, vx, vy; int dir; uint8_t jump, bad; float run[4]; int j, imm, hurt, def; float js; int jh; uint8_t firm; } P;
typedef struct { int id, type; float x, y, vx, vy, ai; int w, h, dmg; } Q;
typedef struct { int w, h, dmg, def, max; float kb; } K;
#define SH 12
static N readN() { N n; rd(&n.on, 1); rd(&n.x, 24); rd(&n.cx, 2); rd(&n.dir, 8); rd(&n.wet, 1); rd(n.ai, 16); rd(&n.life, 4); rd(&n.stair, 2); return n; }
static P readP() { P p; rd(&p.x, 16); rd(&p.dir, 4); rd(&p.jump, 2); rd(p.run, 16); rd(&p.j, 24); rd(&p.firm, 1); return p; }
static int SWIM = -1; static K *kinds; static int id;
static Mob mob(N n, int k) { K q = kinds[k]; return (Mob){ {n.x, n.y}, {n.vx, n.vy}, {n.ox, n.oy}, n.cx, n.cy, n.dir, n.dirY, q.w, q.h, n.stair, n.life, id < 0 ? SLIME : id, n.ai[0], n.ai[1], n.ai[2], n.ai[3], q.max, q.dmg, q.def, q.kb, n.wet }; }
static int WP; static void move(const Map *m, Mob *b, V2 p) { if (b->type == HELLBAT || b->type == DEMON) flyer(m, b, p, 1 << 20, WP); else if (b->type == IMP) imp(m, b, p); else slime(m, b, p, 1); }
static Body body(P p, float js, int jh) { return (Body){ {p.x, p.y}, {p.vx, p.vy}, p.j, !p.jump, 0, p.bad & 2, p.run[0], p.run[1] > p.run[0] ? p.run[1] : p.run[0], p.run[2], p.run[3], js, jh }; }
static int inside(const Map *m, float x, float y) { int a = x / 16 - m->x0, b = y / 16 - m->y0; return a > 3 && b > 3 && a < m->w - 5 && b < m->h - 5; }
static int v0(int b) { return (b & 2) != 0; }
int main(int c, char **a)
{
    f = fopen(a[1], "rb"); int FR = atoi(a[2]), magic, scenes = 0, shown = 0, show = c > 3 ? atoi(a[3]) : 5; if (c > 4) SWIM = atoi(a[4]); long steps = 0, off = 0, runs = 0, n2 = 0, n16 = 0, br = 0, b2 = 0, bs = 0, bo = 0;
    long hitReal = 0, hitBoth = 0, hitOnly = 0, kn = 0, knOk = 0, hr = 0, hb = 0, ho = 0, ss = 0, so = 0;
    while (fread(&magic, 4, 1, f) == 1)
    {
        Map m; rd(&m.x0, 16); uint16_t *t = malloc(m.w * m.h * 2); rd(t, m.w * m.h * 2); m.t = t;
        int put, T, jh; uint8_t rel; float js; rd(&put, 4); rd(&T, 4); rd(&id, 4); rd(&rel, 1); rd(&js, 4); rd(&jh, 4); kinds = malloc(put * sizeof(K)); rd(kinds, put * sizeof(K));
        P *p = malloc((T + 1) * sizeof(P)); N *n = malloc((T + 1) * put * sizeof(N)); Q *q = malloc((T + 1) * SH * sizeof(Q));
        for (int i = 0; i <= T; i++) { p[i] = readP(); for (int k = 0; k < put; k++) n[i * put + k] = readN(); rd(q + i * SH, SH * sizeof(Q)); }
        scenes++;
        for (int i = 1; i < T; i++)
        {
            if (p[i].bad & 33) continue; WP = v0(p[i + 1].bad); if (p[i + 1].bad & 33 || !inside(&m, p[i].x, p[i].y)) break;
            P *u = &p[i], *v = u + 1; V2 np = { v->x, v->y };
            // The body, and who runs into it.
            int knock = 0; if (u->imm <= 1) for (int k = 0; k < put && !knock; k++) { N *r = &n[i * put + k]; if (r->on && touch((V2){ u->x, u->y }, PW, PH, (V2){ r->x, r->y }, kinds[k].w, kinds[k].h)) knock = r->x + kinds[k].w / 2 < u->x + PW / 2 ? 1 : -1; }
            int real = v->hurt > 0; hr += real; hb += real && knock; ho += knock && !real;
            P now = *u; memcpy(now.run, v->run, 16); Body b = body(now, v->js, v->jh); bodyStep(&m, &b, v->dir, v->jump, u->firm ? 0 : knock); bs++; double bd = hypot(b.p.x - v->x, b.p.y - v->y);
            int shotHit = real && !knock; if (bd > 0.05 && !shotHit) { bo++; if (shown++ < show) printf("body scene %d t %d (%.2f %.2f) v (%.3f %.3f) dir %d j%d knock %d real %d -> (%.2f %.2f) v (%.3f %.3f) copy (%.2f %.2f) v (%.3f %.3f)\n", scenes, i, u->x, u->y, u->vx, u->vy, v->dir, v->jump, knock, real, v->x, v->y, v->vx, v->vy, b.p.x, b.p.y, b.v.x, b.v.y); }
            // Monsters, then shots; an arrow that hits changes its monster the same tick.
            Mob w[16]; for (int k = 0; k < put; k++) { N *r = &n[i * put + k]; w[k] = mob(*r, k); if (r->on) move(&m, &w[k], np); }
            for (int s = 0; s < SH; s++)
            {
                Q *z = &q[i * SH + s]; if (z->id < 0 || !inside(&m, z->x, z->y)) continue; Q *y = 0; for (int e = 0; e < SH; e++) if (q[(i + 1) * SH + e].id == z->id && q[(i + 1) * SH + e].type == z->type) y = &q[(i + 1) * SH + e];
                Shot h = { {z->x, z->y}, {z->vx, z->vy}, z->type, 1, z->w, z->h, z->dmg, z->ai }; shotMove(&m, &h); int hit = -1;
                if (h.on && z->type == 1) for (int k = 0; k < put && hit < 0; k++) if (n[i * put + k].on && touch(h.p, h.w, h.h, w[k].p, w[k].w, w[k].h)) hit = k;
                if (hit >= 0) { N *r = &n[i * put + hit], *e = r + put; int lost = r->life - e->life; if (e->on && lost > 0) { strike(&w[hit], lost, 2.5f, h.v.x < 0 ? -1 : 1, 0); w[hit].stair = -7; } else if (!e->on) w[hit].stair = -7; hitBoth += lost > 0 || !e->on; hitOnly += lost <= 0 && e->on; h.on = 0; }
                ss++; int ok = y ? h.on && hypot(h.p.x - y->x, h.p.y - y->y) < 0.05 : !h.on; if (!ok) { so++; if (shown++ < show) printf("shot scene %d t %d type %d (%.2f %.2f) v (%.3f %.3f) age %g -> %s (%.2f %.2f) copy on %d (%.2f %.2f) v (%.3f %.3f)\n", scenes, i, z->type, z->x, z->y, z->vx, z->vy, z->ai, y ? "on" : "gone", y ? y->x : 0, y ? y->y : 0, h.on, h.p.x, h.p.y, h.v.x, h.v.y); }
            }
            for (int k = 0; k < put; k++)
            {
                N *r = &n[i * put + k], *e = r + put; if (!r->on) continue; int lost = r->life - e->life; if (lost > 0 || !e->on) hitReal++;
                int wetNow = r->wet || e->wet; if (!e->on || wetNow != SWIM && SWIM >= 0 || !inside(&m, r->x, r->y)) continue;
                double d = hypot(w[k].p.x - e->x, w[k].p.y - e->y) + hypot(w[k].v.x - e->vx, w[k].v.y - e->vy);
                if (w[k].stair == -7) { kn++; double d2 = d; if (d > 0.02) { Mob g = mob(*r, k); move(&m, &g, np); strike(&g, lost, 2.5f, w[k].v.x < 0 ? -1 : 1, 1); d2 = hypot(g.v.x - e->vx, g.v.y - e->vy); } knOk += d2 < 0.02; if (d2 > 0.02 && shown++ < show) printf("knock scene %d t %d lost %d/%d kb %.2f was (%.3f %.3f) -> (%.3f %.3f) copy (%.3f %.3f)\n", scenes, i, lost, kinds[k].max, kinds[k].kb, r->vx, r->vy, e->vx, e->vy, w[k].v.x, w[k].v.y); continue; }
                steps++; if (d > 0.01) { off++; if (shown++ < show) printf("mob scene %d t %d #%d (%.3f %.3f) v (%.3f %.3f) old (%.3f %.3f) c%d%d dir %d ai %g %g %g %g lost %d -> (%.3f %.3f) v (%.3f %.3f) copy (%.3f %.3f) v (%.3f %.3f)\n", scenes, i, k, r->x, r->y, r->vx, r->vy, r->ox, r->oy, r->cx, r->cy, r->dir, r->ai[0], r->ai[1], r->ai[2], r->ai[3], lost, e->x, e->y, e->vx, e->vy, w[k].p.x, w[k].p.y, w[k].v.x, w[k].v.y); }
            }
        }
        for (int i = 1; i + FR < T; i += 40)
        {
            int ok = 1; for (int s = 0; s <= FR; s++) if ((p[i + s].bad & 33) || p[i + s].hurt) ok = 0; if (!ok || p[i].imm < 1000) continue;
            Body b = body(p[i], p[i + 1].js, p[i + 1].jh); Mob z[16]; int use[16]; for (int k = 0; k < put; k++) { z[k] = mob(n[i * put + k], k); use[k] = 1; for (int s = 0; s <= FR; s++) { N *r = &n[(i + s) * put + k]; if (!r->on || !inside(&m, r->x, r->y)) use[k] = 0; } }
            for (int s = 1; s <= FR; s++) { bodyStep(&m, &b, p[i + s].dir, p[i + s].jump, 0); for (int k = 0; k < put; k++) if (use[k]) move(&m, &z[k], b.p); }
            br++; b2 += hypot(b.p.x - p[i + FR].x, b.p.y - p[i + FR].y) < 2;
            for (int k = 0; k < put; k++) if (use[k]) { N *r = &n[(i + FR) * put + k]; double d = hypot(z[k].p.x - r->x, z[k].p.y - r->y); runs++; n2 += d < 2; n16 += d < 16; }
        }
        free(t); free(p); free(n); free(q); free(kinds);
    }
    printf("%d: %d scenes | monster ticks off %ld of %ld | body ticks off %ld of %ld | shots off %ld of %ld | arrow hits: real %ld, copy too %ld, copy only %ld | knockback right %ld of %ld | body hit: real %ld, copy too %ld, copy only %ld", id, scenes, off, steps, bo, bs, so, ss, hitReal, hitBoth, hitOnly, knOk, kn, hr, hb, ho);
    if (br) printf(" | %d ticks alone: body %ld of %ld, monsters %ld (a block: %ld) of %ld", FR, b2, br, n2, n16, runs); puts("");
}
