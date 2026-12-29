#include <stdio.h>
#include <time.h>
#include "sim.h"
int main(int c, char **a)
{
    FILE *f = fopen(a[1], "rb"); int magic; Map m; fread(&magic, 4, 1, f); fread(&m.x0, 4, 1, f); fread(&m.y0, 4, 1, f); fread(&m.w, 4, 1, f); fread(&m.h, 4, 1, f); uint8_t *t = malloc(m.w * m.h); fread(t, m.w * m.h, 1, f); m.t = t;
    int put, T, j; fread(&put, 4, 1, f); fread(&T, 4, 1, f); fseek(f, 4 + 1 + 4 + 4 + put * 24, SEEK_CUR); float s[4]; fread(s, 16, 1, f);
    struct timespec A, B; clock_gettime(CLOCK_MONOTONIC, &A); unsigned r = 7; long ticks = 0; double keep = 0;
    for (int g = 0; g < 3000; g++)
    {
        Body b = { {s[0], s[1]}, {s[2], s[3]}, 0, 1, 0, 3, 3, 0.08f, 0.2f, 5.01f, 15 }; Mob q[4];
        for (int k = 0; k < 4; k++) q[k] = (Mob){ {s[0] + k * 60 - 90, s[1] - 60}, {0, 0}, {0, 0}, 0, 0, 1, 1, k & 1 ? 24 : 28, k & 1 ? 19 : 48, 1, 1, k & 1 ? HELLBAT : DEMON };
        int d = 0, u = 0; for (int i = 0; i < 840; i++) { r = r * 1103515245 + 12345; if (!(r >> 20 & 31)) d = (r >> 16) % 3 - 1; if (!(r >> 24 & 15)) u = !u; bodyStep(&m, &b, d, u, 0); for (int k = 0; k < 4; k++) flyer(&m, &q[k], b.p, 300); ticks++; }
        keep += b.p.x;
    }
    clock_gettime(CLOCK_MONOTONIC, &B); double e = B.tv_sec - A.tv_sec + (B.tv_nsec - A.tv_nsec) * 1e-9; printf("%.0f thousand ticks a second on one core, player and four monsters; %.0f fights of 14 s a second (%g)\n", ticks / e / 1000, 3000 / e, keep);
}
