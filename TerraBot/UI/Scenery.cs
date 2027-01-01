using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot.UI
{
    /// <summary>Draws the ground of a film with the game's own pictures: sky, walls, blocks with their edges and slopes, trees, water and lava.</summary>
    static class Scenery
    {
        static void Put(Texture2D t, float x, float y, int fx, int fy, int w, int h, Color c) { if (fx >= 0 && fy >= 0 && fx < t.Width && fy < t.Height) Main.spriteBatch.Draw(t, new Vector2(x, y), new Rectangle(fx, fy, Math.Min(w, t.Width - fx), Math.Min(h, t.Height - fy)), c); }
        /// <summary>Which picture a block has among its neighbours, as the game chooses it. v is the same small variation every time.</summary>
        static (int X, int Y) Edge(bool u, bool d, bool l, bool r, int v) => (u, d, l, r) switch
        {
            (true, true, true, true) => (18 + 18 * v, 18), (false, true, true, true) => (18 + 18 * v, 0), (true, false, true, true) => (18 + 18 * v, 36), (true, true, false, true) => (0, 18 * v), (true, true, true, false) => (72, 18 * v),
            (true, true, false, false) => (90, 18 * v), (false, false, true, true) => (108 + 18 * v, 72), (false, true, false, true) => (36 * v, 54), (false, true, true, false) => (18 + 36 * v, 54), (true, false, false, true) => (36 * v, 72), (true, false, true, false) => (18 + 36 * v, 72),
            (false, true, false, false) => (108 + 18 * v, 0), (true, false, false, false) => (108 + 18 * v, 54), (false, false, false, true) => (162, 18 * v), (false, false, true, false) => (216, 18 * v), _ => (162 + 18 * v, 54),
        };
        public static void Draw(Film.Scene s, int W, int H, Vector2 o)
        {
            int x0 = Math.Max(0, (int)(-o.X / 16) - 3), x1 = Math.Min(W, (int)((Main.screenWidth - o.X) / 16) + 4), y0 = Math.Max(0, (int)(-o.Y / 16) - 1), y1 = Math.Min(H, (int)((Main.screenHeight - o.Y) / 16) + 6);
            // Sky, and below the surface the earth behind everything.
            Color high = s.Day ? new Color(50, 100, 200) : new Color(8, 10, 32), low = s.Day ? new Color(140, 185, 245) : new Color(28, 30, 70); float edge = o.Y + s.Surface * 16f; for (int y = 0; y < Main.screenHeight && y < edge; y += 12) CrowdView.Box(0, y, Main.screenWidth, 12, Color.Lerp(high, low, y / (float)Main.screenHeight));
            if (edge < Main.screenHeight) { float from = Math.Max(0f, edge); Main.instance.LoadBackground(2); var b = TextureAssets.Background[2].Value; CrowdView.Box(0, from, Main.screenWidth, Main.screenHeight - from, new Color(38, 28, 24)); for (float y = edge + MathF.Floor((from - edge) / 96f) * 96f; y < Main.screenHeight; y += 96f) for (float x = o.X % 128f - 128f; x < Main.screenWidth; x += 128f) Put(b, x, y, 16, 0, 128, 96, new Color(120, 120, 120)); }
            Color wall = new(150, 150, 150);
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++)
            {
                int k = y * W + x, q = s.Wall[k]; if (q <= 0 || q >= WallID.Count) continue; if (s.Type[k] > 0 && s.Form[k] == 0 && Main.tileSolid[Math.Min(s.Type[k] - 1, TileID.Count - 1)] && !Main.tileSolidTop[Math.Min(s.Type[k] - 1, TileID.Count - 1)] && Main.tileBlockLight[Math.Min(s.Type[k] - 1, TileID.Count - 1)]) continue;
                Main.instance.LoadWall(q); Put(TextureAssets.Wall[q].Value, o.X + x * 16, o.Y + y * 16, 36 + 36 * ((x * 7 + y * 3) % 3) + 8, 36 + 8, 16, 16, wall);
            }
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++)
            {
                int k = y * W + x, wet = s.Wet[k]; float px = o.X + x * 16, py = o.Y + y * 16; if (wet > 0) { int deep = Math.Clamp((wet & 63) * 16 / 63, 2, 16); if (y > 0 && s.Wet[k - W] > 0) deep = 16; CrowdView.Box(px, py + 16 - deep, 16, deep, (wet >> 6) switch { 1 => new Color(255, 90, 20) * .95f, 2 => new Color(255, 190, 40) * .85f, 3 => new Color(190, 120, 255) * .8f, _ => new Color(40, 100, 230) * .55f }); }
                int type = s.Type[k] - 1; if (type < 0 || type >= TileID.Count || type is TileID.WaterDrip or TileID.LavaDrip or TileID.HoneyDrip or TileID.SandDrip) continue; Main.instance.LoadTiles(type); var t = TextureAssets.Tile[type].Value; int fx = s.FX[k], fy = s.FY[k];
                if (type == TileID.Trees && fy >= 198 && fx is 22 or 44 or 66 && type == TileID.Trees) { int v = Math.Clamp((fy - 198) / 22, 0, 2); if (fx == 22) Put(TextureAssets.TreeTop[0].Value, px - 32, py - 64, v * 82, 0, 80, 80, Color.White); else if (fx == 44) Put(TextureAssets.TreeBranch[0].Value, px - 24, py - 12, 0, v * 42, 40, 40, Color.White); else Put(TextureAssets.TreeBranch[0].Value, px, py - 12, 42, v * 42, 40, 40, Color.White); continue; }
                if (fx < 0 || fy < 0) { bool Full(int i, int j) { if (i < 0 || j < 0 || i >= W || j >= H) return true; int q = s.Type[j * W + i] - 1; return q == type || q >= 0 && q < TileID.Count && Main.tileSolid[type] && Main.tileSolid[q] && !Main.tileSolidTop[q] && !TileID.Sets.Platforms[q]; } (fx, fy) = Edge(Full(x, y - 1), Full(x, y + 1), Full(x - 1, y), Full(x + 1, y), (x * 7 + y * 3) % 3); }
                int w = 16, h = 16, up = 0; switch (type) { case TileID.Trees: case TileID.Torches: w = h = 20; px -= 2; break; case TileID.Plants: case TileID.CorruptPlants: case TileID.JunglePlants: case TileID.MushroomPlants: case TileID.HallowedPlants: case TileID.CrimsonPlants: h = 20; up = 4; break; case TileID.Plants2: case TileID.JunglePlants2: case TileID.HallowedPlants2: h = 32; up = 16; break; }
                py -= up; int form = s.Form[k]; if (form == 0) Put(t, px, py, fx, fy, w, h, Color.White); else if (form == 1) Put(t, px, py + 8, fx, fy, 16, 8, Color.White);
                else for (int i = 0; i < 8; i++) { int cut = form is 2 or 4 ? i * 2 : 14 - i * 2; /* how much is missing in this strip */ if (form is 2 or 3) Put(t, px + i * 2, py + cut, fx + i * 2, fy, 2, 16 - cut, Color.White); else Put(t, px + i * 2, py, fx + i * 2, fy + cut, 2, 16 - cut, Color.White); }
            }
        }
    }
}
