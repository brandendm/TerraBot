// check trace: runs the copy beside what was written down. One tick at a time, and freely for a second or two.
#include <stdio.h>
#include "sim.h"
typedef struct { uint8_t on; float x, y, vx, vy, ox, oy; uint8_t cx, cy; int dir, dirY, w, h; uint8_t wet; float ai[3]; } N;
static int TYPE; static FILE *f; static void rd(void *p, int n) { if (fread(p, n, 1, f) != 1) exit(3); }
static N readN() { N n; rd(&n.on, 1); rd(&n.x, 24); rd(&n.cx, 1); rd(&n.cy, 1); rd(&n.dir, 16); rd(&n.wet, 1); rd(n.ai, 12); return n; }
typedef struct { float x, y, vx, vy; int dir; uint8_t jump, bad; float run[4]; int j; } P;
static P readP() { P p; rd(&p.x, 16); rd(&p.dir, 4); rd(&p.jump, 1); rd(&p.bad, 1); rd(p.run, 16); rd(&p.j, 4); return p; }
static Mob mob(N n) { return (Mob){ {n.x, n.y}, {n.vx, n.vy}, {n.ox, n.oy}, n.cx, n.cy, n.dir, n.dirY, n.w, n.h, 1, 1, TYPE, n.ai[0], n.ai[1], n.ai[2] }; }
int main(int c, char **a)
{
    f = fopen(a[1], "rb"); TYPE = atoi(a[3]); int free_ = atoi(a[2]), magic, scenes = 0; long steps = 0, off = 0, runs = 0, bodyOff = 0, bodySteps = 0; double e60[3] = {0}; long near2 = 0, near8 = 0; int shown = 0; double bodyFree = 0; long bodyRuns = 0, bodyNear = 0;
    while (fread(&magic, 4, 1, f) == 1)
    {
        Map m; rd(&m.x0, 4); rd(&m.y0, 4); rd(&m.w, 4); rd(&m.h, 4); uint8_t *t = malloc(m.w * m.h); rd(t, m.w * m.h); m.t = t;
        int put, T; rd(&put, 4); rd(&T, 4); int j0; uint8_t rel; float js; int jh; rd(&j0, 4); rd(&rel, 1); rd(&js, 4); rd(&jh, 4);
        P *p = malloc((T + 1) * sizeof(P)); N *n = malloc((T + 1) * put * sizeof(N));
        for (int i = 0; i <= T; i++) { p[i] = readP(); for (int k = 0; k < put; k++) n[i * put + k] = readN(); }
        scenes++;
        for (int i = 1; i < T; i++)
        {
            if (p[i].bad || p[i + 1].bad) break;
            for (int k = 0; k < put; k++)
            {
                N *q = &n[i * put + k], *r = q + put; if (!q->on || !r->on || q->wet || r->wet) continue;
                Mob b = mob(*q); flyer(&m, &b, (V2){ p[i + 1].x, p[i + 1].y }, 1 << 20); steps++;
                double d = hypot(b.p.x - r->x, b.p.y - r->y) + hypot(b.v.x - r->vx, b.v.y - r->vy);
                if (d > 0.01) { off++; if (shown++ < 12) printf("off scene %d t %d bat %d: from (%.3f %.3f) v (%.3f %.3f) old (%.3f %.3f) c%d%d dir %d %d -> real (%.3f %.3f) v (%.3f %.3f), copy (%.3f %.3f) v (%.3f %.3f)\n", scenes, i, k, q->x, q->y, q->vx, q->vy, q->ox, q->oy, q->cx, q->cy, q->dir, q->dirY, r->x, r->y, r->vx, r->vy, b.p.x, b.p.y, b.v.x, b.v.y); }
            }
        }
        // Freely: player and bats both on their own, from a start every 40 ticks.
        for (int i = 1; i + free_ < T; i += 40)
        {
            int ok = 1; for (int s = 0; s <= free_; s++) if (p[i + s].bad) ok = 0; if (!ok) continue;
            Body b = { {p[i].x, p[i].y}, {p[i].vx, p[i].vy}, p[i].j, !p[i].jump, 0, p[i].run[0], p[i].run[1] > p[i].run[0] ? p[i].run[1] : p[i].run[0], p[i].run[2], p[i].run[3], js, jh };
            Mob q[16]; int use[16]; for (int k = 0; k < put; k++) { q[k] = mob(n[i * put + k]); use[k] = 1; for (int s = 0; s <= free_; s++) if (!n[(i + s) * put + k].on || n[(i + s) * put + k].wet) use[k] = 0; }
            for (int s = 1; s <= free_; s++) { bodyStep(&m, &b, p[i + s].dir, p[i + s].jump); for (int k = 0; k < put; k++) if (use[k]) flyer(&m, &q[k], b.p, 1 << 20); }
            double bd = hypot(b.p.x - p[i + free_].x, b.p.y - p[i + free_].y); bodyRuns++; bodyFree += bd; bodyNear += bd < 2;
            for (int k = 0; k < put; k++) if (use[k]) { N *r = &n[(i + free_) * put + k]; double d = hypot(q[k].p.x - r->x, q[k].p.y - r->y); runs++; near2 += d < 2; near8 += d < 16; }
        }
        free(t); free(p); free(n);
    }
    printf("%d scenes. One tick: %ld of %ld bat steps off (%.3f%%). %d ticks on its own: body within 2px %.1f%% of %ld, bats within 2px %.1f%%, within a block %.1f%% of %ld\n", scenes, off, steps, 100. * off / steps, free_, 100. * bodyNear / bodyRuns, bodyRuns, 100. * near2 / runs, 100. * near8 / runs, runs);
}
