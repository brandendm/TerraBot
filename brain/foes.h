// The monsters of move.c: what killed the bot most, by the way they move. Stats from the game; speed, damage and life vary by a quarter, so that no number has to be exactly right. Included by move.c.
enum { WALK, HOP, BAT, GHOST, WORM, ARCHER, CASTER };
static const struct { int way, w, h, dmg, def, life; float kb, v, a; int hard; } KIN[] = {
    { WALK, 18, 40, 55, 28, 260, .4f, 2, .07f, 1 },      // Possessed Armor
    { WALK, 18, 40, 40, 28, 260, .4f, 2, .07f, 1 },      // Armored Skeleton
    { WALK, 18, 40, 20, 8, 60, .5f, 1.5f, .07f, 0 },     // Skeleton
    { WALK, 18, 40, 40, 30, 370, .4f, 3, .07f, 1 },      // Chaos Elemental, without its jumps through space
    { WALK, 32, 31, 65, 34, 270, .3f, 4, .07f, 1 },      // Basilisk
    { WALK, 50, 31, 38, 16, 110, .4f, 5, .1f, 0 },       // Antlion Charger
    { WALK, 50, 20, 30, 10, 80, .25f, 2, .07f, 0 },      // Wall Creeper
    { HOP, 52, 26, 65, 26, 220, .3f, 6, 0, 1 },          // Herpling
    { HOP, 24, 18, 14, 4, 45, 1, 2.5f, 0, 0 },           // slimes
    { BAT, 26, 20, 75, 30, 200, .75f, 4, .1f, 1 },       // Illuminant Bat
    { BAT, 26, 20, 45, 16, 100, .75f, 4, .1f, 1 },       // Giant Bat
    { BAT, 22, 18, 13, 2, 16, .8f, 4, .1f, 0 },          // Cave Bat
    { BAT, 24, 19, 35, 8, 46, .8f, 4, .1f, 0 },          // Hellbat
    { GHOST, 24, 44, 65, 16, 160, .7f, 2.5f, .1f, 1 },   // Wraith
    { GHOST, 24, 62, 65, 18, 240, .7f, 2.2f, .1f, 1 },   // Floaty Gross
    { WORM, 34, 34, 58, 18, 500, 0, 10, .2f, 1 },        // Dune Splicer
    { WORM, 22, 22, 20, 4, 90, 0, 7, .1f, 0 },           // worms of the caves
    { ARCHER, 18, 40, 45, 14, 210, .55f, 1, .07f, 1 },   // Skeleton Archer
    { CASTER, 18, 40, 30, 16, 70, .5f, 0, 0, 0 },        // Fire Imp and other casters
};
#define KINS ((int)(sizeof KIN / sizeof KIN[0]))
// Which monsters come: all alike, or half of them by how often each kills the bot in whole games (data/loop.json, movelearn.py). Off while a run from the game is gone through again.
static float mix[KINS], mixed; static int mixing; void set_mix(const float *w, int n) { mixed = 0; for (int i = 0; i < KINS; i++) mixed += mix[i] = i < n && w[i] > 0 ? w[i] : 0; mixing = mixed > 0; } void use_mix(int on) { mixing = on && mixed > 0; } int kins(void) { return KINS; }
typedef struct { int on, kin, dir, t, stuck, cx, cy; float x, y, vx, vy, life, dmg, v; } Foe;
typedef struct { int on, t; float x, y, vx, vy, dmg, g; } Dart;
