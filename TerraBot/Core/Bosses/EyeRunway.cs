using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core.Bosses
{
    // A dirt runway above surface mobs. Only count a placement once the tile exists.
    internal sealed class EyeRunway
    {
        const int Half = 64;
        int center, row, top, left, right, stalled, elapsed;
        bool done;
        public bool Ready { get; private set; }
        public int Center => center;
        public int Row => row;
        public int Radius => Math.Min(center - left, right - center);

        bool Stop(string why)
        {
            done = true;
            Ready = why == "complete" && Radius == Half;
            BotLog.Write($"Eye runway: {why}, span {left}..{right}, row {row}, ticks {elapsed}", true);
            return false;
        }

        public bool Prepare(Player p, in MoveStats stats, out Inputs io)
        {
            io = default;
            if (done) return false;
            if (elapsed % 120 == 0) BotLog.Write($"runway progress {p.Center} top={top} left={left} right={right}");
            if (++elapsed > 3800 || ++stalled > 540) return Stop("timed out");
            int x = (int)(p.Center.X / 16);
            int feet = (int)Math.Round(p.Bottom.Y / 16);
            if (center == 0)
            {
                if (p.velocity.Y != 0 || p.wet) return true;
                if (Main.expertMode || Pack.Count(p, i => i.type == ItemID.DirtBlock) < 170)
                    return Stop("use terrain");
                // Find a clear launch column with ground and overhead clearance.
                for (int k = 0; k <= 8 && center == 0; k++)
                {
                    int a = x + (k % 2 == 0 ? k / 2 : -(k + 1) / 2);
                    if (!Grid.InBounds(a - Half, feet - 40) || !Grid.InBounds(a + Half, feet - 40) || !Grid.Solid(a, feet)) continue;
                    bool open = true;
                    for (int y = feet - 1; y >= feet - 30; y--)
                        if (Main.tile[a,y].HasTile && !Main.tileCut[Main.tile[a,y].TileType]) { open = false; break; }
                    if (open) center = left = right = a;
                }
                if (center == 0) return Stop("no launch point");
                top = feet;
                row = top - 40;
                BotLog.Write($"Eye runway: start {center},{top} target row {row}");
            }
            if (feet > top + 2 || Math.Abs(x-center) > Half+3) return Stop("left build site");
            int slot = Pack.Slot(p, i => i.type == ItemID.DirtBlock);
            if (slot < 0) return Stop("out of dirt");
            while (top > row && Math.Abs(x-center) <= 5 && Grid.Solid(center, top-1)) { top--; stalled = 0; }
            if (top > row)
            {
                float dx = center*16+8 - p.Center.X;
                io.Dir = Steer.To(p.Center.X, p.velocity.X, center*16+8, stats.Slow);
                if (Math.Abs(dx) > 7) return true;
                io.Jump = p.velocity.Y == 0 ? p.releaseJump : p.jump > 0;
                io.Aim = new Vector2(center*16+8, top*16-8);
                io.Use = Pack.Hold(p,slot) && p.Bottom.Y <= (top-1)*16;
                return true;
            }
            while (left > center-Half && Math.Abs(x-left) <= 5 && Grid.Solid(left-1,row)) { left--; stalled=0; }
            while (right < center+Half && Math.Abs(x-right) <= 5 && Grid.Solid(right+1,row)) { right++; stalled=0; }
            int side = right < center+Half ? 1 : left > center-Half ? -1 : 0;
            int edge = side > 0 ? right : left;
            int mark = side == 0 ? center : edge-side;
            io.Dir = Steer.To(p.Center.X,p.velocity.X,mark*16+8,stats.Slow);
            if (side == 0)
            {
                stalled=0;
                if (Math.Abs(x-center) <= 2 && p.velocity.Y == 0) return Stop("complete");
                return true;
            }
            if (Math.Abs(x-edge) > 3) { stalled=0; return true; }
            io.Aim = new Vector2((edge+side)*16+8,row*16+8);
            io.Use = Pack.Hold(p,slot);
            return true;
        }
    }
}

