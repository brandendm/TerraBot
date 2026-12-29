using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// Learns a trick from the person playing. While they have control and squeeze through an opening the body shouldn't fit,
    /// it writes down the last second and a half and half a second after: keys, position, speed, hook, and the blocks around it.
    /// </summary>
    public static class Watch
    {
        static readonly Queue<string> past = new(); static int after, quiet, told; static uint hooked;
        static bool Full(int x, int y) => Grid.InBounds(x, y) && Main.tile[x, y].HasUnactuatedTile && Main.tileSolid[Main.tile[x, y].TileType] && !Main.tileSolidTop[Main.tile[x, y].TileType];

        /// <summary>The body's middle is in an opening less than three high or less than two wide.</summary>
        static string Tight(Player p)
        {
            int x = (int)(p.Center.X / 16f), high = 0, wide = 0, y0 = (int)(p.position.Y / 16f), y1 = (int)((p.position.Y + p.height - 1) / 16f);
            int free = -1; for (int y = y0; y <= y1; y++) if (!Full(x, y)) { free = y; break; }
            if (free < 0) return "inside the wall";
            for (int y = free; y > free - 5 && !Full(x, y); y--) high++; for (int y = free + 1; y < free + 5 && !Full(x, y); y++) high++;
            int m = (int)(p.Center.Y / 16f); if (!Full(x, m)) { wide = 1; for (int k = 1; k < 4 && !Full(x - k, m); k++) wide++; for (int k = 1; k < 4 && !Full(x + k, m); k++) wide++; }
            return high < 3 ? $"{high} high" : wide == 1 ? "1 wide" : null;
        }

        public static void Tick(Player p)
        {
            if (p.dead || p.mount.Active || told > 40) return;
            if (p.grappling[0] >= 0 || p.controlHook) hooked = Main.GameUpdateCount;
            string at = "no hook"; if (p.grappling[0] >= 0) { var h = Main.projectile[p.grappling[0]].Center; at = $"hook {h.X / 16f:0.00},{h.Y / 16f:0.00}"; }
            past.Enqueue($"{p.position.X / 16f:0.000},{p.position.Y / 16f:0.000} v {p.velocity.X:0.00},{p.velocity.Y:0.00} {(p.controlLeft ? "L" : "")}{(p.controlRight ? "R" : "")}{(p.controlUp ? "U" : "")}{(p.controlDown ? "D" : "")}{(p.controlJump ? "J" : "")}{(p.controlHook ? "H" : "")}{(p.controlUseItem ? "u" : "")} {at} mouse {Main.MouseWorld.X / 16f:0.0},{Main.MouseWorld.Y / 16f:0.0}");
            while (past.Count > 90) past.Dequeue();
            if (quiet > 0) quiet--;
            if (after > 0) { if (--after == 0) Tell(p); return; }
            if (quiet == 0 && Main.GameUpdateCount - hooked < 90 && Main.GameUpdateCount > 90 && Tight(p) is string how) { after = 30; quiet = 180; why = how; }
        }
        static string why;

        static void Tell(Player p)
        {
            told++; var s = new StringBuilder($"WATCH you went through something tight ({why}), {p.miscEquips[4]?.Name}, size {p.width}x{p.height}\n");
            foreach (string l in past) s.Append("  W ").Append(l).Append('\n');
            int cx = (int)(p.Center.X / 16f), cy = (int)(p.Center.Y / 16f);
            for (int y = cy - 10; y <= cy + 10; y++) { s.Append($"  M {y} "); for (int x = cx - 16; x <= cx + 16; x++) s.Append(!Grid.InBounds(x, y) || !Main.tile[x, y].HasUnactuatedTile ? '.' : !Full(x, y) ? ',' : Main.tile[x, y].IsHalfBlock ? '_' : Main.tile[x, y].Slope != 0 ? (char)('0' + (int)Main.tile[x, y].Slope) : '#'); s.Append('\n'); }
            s.Append($"  M left column {cx - 16}"); BotLog.Write(s.ToString());
        }
    }
}
