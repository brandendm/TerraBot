// A file is a piece of memory here.
#pragma once
typedef struct { const unsigned char *p, *end; } FILE; extern FILE disk; static inline FILE *fopen(const char *n, const char *m) { (void)n; (void)m; return &disk; } static inline void fclose(FILE *f) { (void)f; }
static inline unsigned long fread(void *d, unsigned long s, unsigned long n, FILE *f) { if ((unsigned long)(f->end - f->p) < s * n) return 0; __builtin_memcpy(d, f->p, s * n); f->p += s * n; return n; }
