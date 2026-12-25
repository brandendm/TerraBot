namespace TerraBot.Core
{
    /// <summary>
    /// A window of the world around the search, each tile looked up once and boiled down to a few bits.
    /// The planner asks about the same tiles thousands of times, so this is most of its speed.
    /// </summary>
    public class TileMap
    {
        const int HalfW = 340, HalfH = 260;
        const byte Known = 1, FBlocks = 2, FSolid = 4, FSupport = 8, FBad = 16, FHurts = 32, FWet = 64, FDamp = 128;
        readonly int x0, y0;
        readonly byte[] cells = new byte[HalfW * 2 * HalfH * 2];

        /// <summary>Things that hurt from standing next to them, as far as the search has come across any.</summary>
        public readonly System.Collections.Generic.List<Microsoft.Xna.Framework.Point> Prickly = new();

        public TileMap(int cx, int cy) { x0 = cx - HalfW; y0 = cy - HalfH; }

        public bool Inside(int x, int y) => x > x0 + 2 && y > y0 + 6 && x < x0 + HalfW * 2 - 3 && y < y0 + HalfH * 2 - 4 && Grid.InBounds(x, y);

        byte At(int x, int y)
        {
            int cx = x - x0, cy = y - y0;
            if ((uint)cx >= HalfW * 2 || (uint)cy >= HalfH * 2) return Known | FBlocks | FSolid | FBad;
            ref byte c = ref cells[cy * HalfW * 2 + cx];
            if (c != 0) return c;
            byte v = Known;
            if (!Grid.InBounds(x, y)) v |= FBlocks | FSolid | FBad;
            else
            {
                if (Grid.Blocks(x, y)) v |= FBlocks;
                if (Grid.Solid(x, y)) v |= FSolid | FSupport;
                else if (Grid.Platform(x, y)) v |= FSupport;
                if (Grid.BadLiquid(x, y)) v |= FBad;
                if (Grid.Hurts(x, y)) { v |= FHurts; if (Terraria.Main.tile[x, y].TileType is Terraria.ID.TileID.RollingCactus or Terraria.ID.TileID.Cactus) Prickly.Add(new Microsoft.Xna.Framework.Point(x, y)); }
                if (Grid.Wet(x, y)) v |= FWet;
                if (Grid.Damp(x, y)) v |= FDamp;
            }
            return c = v;
        }

        readonly short[] digs = new short[HalfW * 2 * HalfH * 2];   // ticks + 2, 0 is not looked up yet

        /// <summary>Ticks to mine, or -1.</summary>
        public int Dig(int x, int y, int pick, int useTime)
        {
            int cx = x - x0, cy = y - y0;
            if ((uint)cx >= HalfW * 2 || (uint)cy >= HalfH * 2) return -1;
            ref short d = ref digs[cy * HalfW * 2 + cx];
            if (d == 0) d = (short)(System.Math.Min(30000, Grid.DigTicks(x, y, pick, useTime)) + 2);
            return d - 2;
        }

        /// <summary>Safe to fly through.</summary>
        public bool Open(int x, int y) => (At(x, y) & (FBlocks | FBad | FHurts)) == 0;
        public bool Blocks(int x, int y) => (At(x, y) & FBlocks) != 0;
        public bool Solid(int x, int y) => (At(x, y) & FSolid) != 0;
        public bool Support(int x, int y) => (At(x, y) & FSupport) != 0;
        public bool Bad(int x, int y) => (At(x, y) & FBad) != 0;
        public bool Hurts(int x, int y) => (At(x, y) & FHurts) != 0;
        public bool Damp(int x, int y) => (At(x, y) & FDamp) != 0;
        public bool Wet(int x, int y) => (At(x, y) & FWet) != 0;
    }
}
