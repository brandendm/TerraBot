using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot
{
    /// <summary>Test rig only: writes down what the real game does with a body and a few monsters, tick by tick, so that the small copy can be held against it.</summary>
    public static class Trace
    {
        /// <summary>trace folder file moments ticks type count</summary>
        public static void Run(string[] a, Player p, BotPlayer bp, Action tick, Action<int, bool> steer)
        {
            var files = Directory.GetFiles(a[1], "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            using var w = new BinaryWriter(File.Create(a[2])); int want = int.Parse(a[3]), T = int.Parse(a[4]), type = int.Parse(a[5]), count = int.Parse(a[6]), made = 0; var rnd = new Random(3);
            int step = Math.Max(1, files.Length / (want * 3));
            for (int k = 0; k < files.Length && made < want; k += step)
            {
                var m = Moment.Load(files[k]); if (m.MaxX != Main.maxTilesX || m.MaxY != Main.maxTilesY || m.Y0 + 90 < Main.UnderworldLayer) continue;
                m.Put(p, bp); bp.Stop(); foreach (var n in Main.npc) n.active = false; foreach (var q in Main.projectile) q.active = false;
                for (int i = 0; i < p.buffType.Length; i++) { p.buffType[i] = 0; p.buffTime[i] = 0; }
                if (p.wet || p.lavaWet) continue;
                int put = 0; var mine = new System.Collections.Generic.List<int>();
                for (int c = 0; c < 200 && put < count; c++)
                {
                    var at = p.Center + new Vector2(rnd.Next(-420, 421), rnd.Next(-260, 200)); if (Collision.SolidCollision(at - new Vector2(16, 16), 40, 40) || Collision.WetCollision(at - new Vector2(16, 16), 40, 40)) continue;
                    int i = NPC.NewNPC(null, (int)at.X, (int)at.Y, type); Main.npc[i].velocity = new Vector2(rnd.Next(-30, 31) / 10f, rnd.Next(-15, 16) / 10f); put++; mine.Add(i);
                }
                if (put == 0) continue;
                // Tiles around it: 0 air, 1 solid, 2 half, 3-6 sloped, 7 platform, 8-11 sloped platform, +16 water, +32 lava.
                int hw = 80, hh = 60, X0 = Math.Clamp((int)(p.Center.X / 16) - hw, 5, Main.maxTilesX - 2 * hw - 5), Y0 = Math.Clamp((int)(p.Center.Y / 16) - hh, 5, Main.maxTilesY - 2 * hh - 5);
                w.Write(0x54524143); w.Write(X0); w.Write(Y0); w.Write(2 * hw); w.Write(2 * hh);
                for (int y = 0; y < 2 * hh; y++) for (int x = 0; x < 2 * hw; x++) w.Write(Code(X0 + x, Y0 + y));
                w.Write(put); w.Write(T); w.Write(p.jump); w.Write(p.releaseJump); w.Write(Player.jumpSpeed); w.Write(Player.jumpHeight);
                int dir = 0, hold = 0; bool jump = false; p.immune = true; p.immuneTime = 1 << 28;
                void Row()
                {
                    w.Write(p.position.X); w.Write(p.position.Y); w.Write(p.velocity.X); w.Write(p.velocity.Y); w.Write(dir); w.Write(jump); w.Write(p.wet || p.dead);
                    w.Write(p.maxRunSpeed); w.Write(p.accRunSpeed); w.Write(p.runAcceleration); w.Write(p.runSlowdown); w.Write(p.jump);
                    foreach (int i in mine) { NPC n = Main.npc[i]; w.Write(n.active && n.type == type); w.Write(n.position.X); w.Write(n.position.Y); w.Write(n.velocity.X); w.Write(n.velocity.Y); w.Write(n.oldVelocity.X); w.Write(n.oldVelocity.Y); w.Write(n.collideX); w.Write(n.collideY); w.Write(n.direction); w.Write(n.directionY); w.Write(n.width); w.Write(n.height); w.Write(n.wet); w.Write(n.ai[0]); w.Write(n.ai[1]); w.Write(n.ai[2]); }
                    
                }
                Row();
                for (int t = 0; t < T; t++)
                {
                    if (hold-- <= 0) { hold = rnd.Next(5, 50); dir = rnd.Next(3) - 1; }
                    if (rnd.Next(jump ? 9 : 30) == 0) jump = !jump;
                    p.statLife = p.statLifeMax2; p.immuneTime = 1 << 28; p.immune = true; foreach (var n in Main.npc) if (n.active && !mine.Contains(n.whoAmI)) n.active = false;
                    steer(dir, jump); tick(); Row();
                }
                made++;
            }
            Console.WriteLine($"RESULT trace {made} scenes");
        }
        static byte Code(int x, int y)
        {
            Tile t = Main.tile[x, y]; int c = 0;
            if (t.HasTile && !t.IsActuated)
            {
                if (Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]) c = t.IsHalfBlock ? 2 : t.Slope != 0 ? 2 + (int)t.Slope : 1;
                else if (Main.tileSolidTop[t.TileType] && (Main.tileSolid[t.TileType] || t.TileFrameY == 0)) c = t.Slope != 0 ? 7 + (int)t.Slope : 7;
            }
            if (t.LiquidAmount > 0) c += t.LiquidType == LiquidID.Lava ? 32 : 16;
            return (byte)c;
        }
    }
}
