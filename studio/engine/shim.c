// What the C library would do, for a page that has none.
typedef unsigned long size_t; extern unsigned char __heap_base; static unsigned long top;
void *memset(void *d, int c, size_t n) { unsigned char *p = d; while (n--) *p++ = c; return d; }
void *memcpy(void *d, const void *s, size_t n) { unsigned char *p = d; const unsigned char *q = s; while (n--) *p++ = *q++; return d; }
void *malloc(size_t n) { if (!top) top = (unsigned long)&__heap_base; top = (top + 15) & ~15ul; unsigned long at = top; top += n; unsigned long have = __builtin_wasm_memory_size(0) * 65536ul; if (top > have) __builtin_wasm_memory_grow(0, (top - have + 65535) / 65536); return (void *)at; }
void *calloc(size_t a, size_t b) { void *p = malloc(a * b); memset(p, 0, a * b); return p; }
void free(void *p) { (void)p; }
