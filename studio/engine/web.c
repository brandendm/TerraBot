// The training engine itself (../../mini/fight.c), with a door for the page.
#include "../../mini/fight.c"
#ifdef __wasm__
FILE disk;
int openPlaces(const unsigned char *p, int n) { disk.p = p; disk.end = p + n; return load(""); }
#endif
/// Everything on the stage, for drawing: player, enemies, shots. Returns how many numbers.
int scene(Fight *f, float *o)
{
    int k = 0; Body *b = &f->b; o[k++] = b->p.x; o[k++] = b->p.y; o[k++] = b->v.x; o[k++] = b->v.y; o[k++] = f->life; o[k++] = f->max; o[k++] = f->tick; o[k++] = f->dead; o[k++] = f->kills; o[k++] = f->taken; o[k++] = f->immune; o[k++] = f->fire > 0; o[k++] = f->burn > 0; o[k++] = f->heading; o[k++] = f->x0; o[k++] = b->wet;
    int m = k++; o[m] = 0; for (int i = 0; i < MOBS; i++) if (f->q[i].life > 0) { Mob *q = &f->q[i]; o[m]++; o[k++] = i; o[k++] = q->type; o[k++] = q->p.x; o[k++] = q->p.y; o[k++] = q->w; o[k++] = q->h; o[k++] = q->life; o[k++] = q->lifeMax; o[k++] = q->v.x; o[k++] = q->v.y; }
    int s = k++; o[s] = 0; for (int i = 0; i < SHOTS; i++) if (f->h[i].on) { Shot *q = &f->h[i]; o[s]++; o[k++] = q->type; o[k++] = q->p.x; o[k++] = q->p.y; o[k++] = q->w; o[k++] = q->h; o[k++] = q->v.x; o[k++] = q->v.y; }
    for (int i = 0; i < 8; i++) o[k++] = f->hits[i]; return k;
}
void map(Fight *f, int *o) { o[0] = (int)(long)f->m.t; o[1] = f->m.x0; o[2] = f->m.y0; o[3] = f->m.w; o[4] = f->m.h; }
void one(Fight *f, int dir, int jump) { if (!f->dead) tick(f, dir, jump); }
