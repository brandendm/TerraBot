using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot
{
    /// <summary>Test rig only: writes down what the real game does with a body, a few monsters and what flies between them, tick by tick, so that the small copy can be held against it.</summary>
    public static class Trace
    {
        const int Shots = 12;
        /// <summary>trace folder file scenes ticks netID count fight(0/1)</summary>
        public static void Run(string[] a, Player p, BotPlayer bp, Action tick, Action<int, bool> steer)
        {
            var files = Directory.GetFiles(a[1], "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            using var w = new BinaryWriter(File.Create(a[2])); int want = int.Parse(a[3]), T = int.Parse(a[4]), id = int.Parse(a[5]), count = int.Parse(a[6]), made = 0; bool fight = a[7] == "1", swim = a.Length > 8 && a[8] == "1"; var rnd = new Random(3);
            bool hell = id is 60 or 62 or 59 or 24; foreach (int k in Enumerable.Range(0, files.Length).OrderBy(_ => rnd.Next()))
            {
                if (made >= want) break;
                var m = Moment.Load(files[k]); if (m.MaxX != Main.maxTilesX || m.MaxY != Main.maxTilesY || hell != (m.Y0 + 90 > Main.UnderworldLayer)) continue;
                m.Put(p, bp); bp.Stop(); foreach (var n in Main.npc) n.active = false; foreach (var q in Main.projectile) q.active = false;
                for (int i = 0; i < p.buffType.Length; i++) { p.buffType[i] = 0; p.buffTime[i] = 0; }
                p.wet = p.lavaWet = p.honeyWet = false; p.wetCount = 0; if (Collision.WetCollision(p.position, p.width, p.height) || Collision.SolidCollision(p.position, p.width, p.height)) continue;
                var mine = new List<int>(); int put = 0;
                for (int c = 0; c < 300 && put < count; c++)
                {
                    var at = p.Center + new Vector2(rnd.Next(-420, 421), rnd.Next(-260, 200)); if (Collision.SolidCollision(at - new Vector2(24, 24), 56, 56) || !swim && Collision.WetCollision(at - new Vector2(24, 24), 56, 56)) continue;
                    int i = NPC.NewNPC(null, (int)at.X, (int)at.Y, id < 0 ? 1 : id); if (id < 0) { Main.npc[i].SetDefaults(id); Main.npc[i].position = at; } Main.npc[i].velocity = new Vector2(rnd.Next(-30, 31) / 10f, rnd.Next(-15, 16) / 10f); Main.npc[i].value = 0; put++; mine.Add(i);
                }
                if (put == 0) continue;
                // Tiles around it: 0 air, 1 solid, 2 half, 3-6 sloped, 7 platform, 8-11 sloped platform, +16 water, +32 lava, +64 burns to touch; high byte: how full of liquid.
                int hw = 80, hh = 60, X0 = Math.Clamp((int)(p.Center.X / 16) - hw, 5, Main.maxTilesX - 2 * hw - 5), Y0 = Math.Clamp((int)(p.Center.Y / 16) - hh, 5, Main.maxTilesY - 2 * hh - 5);
                w.Write(0x54524145); w.Write(X0); w.Write(Y0); w.Write(2 * hw); w.Write(2 * hh);
                for (int y = 0; y < 2 * hh; y++) for (int x = 0; x < 2 * hw; x++) w.Write(Code(X0 + x, Y0 + y));
                w.Write(put); w.Write(T); w.Write(id); w.Write(p.releaseJump); w.Write(Player.jumpSpeed); w.Write(Player.jumpHeight);
                foreach (int i in mine) { NPC n = Main.npc[i]; w.Write(n.width); w.Write(n.height); w.Write(n.damage); w.Write(n.defense); w.Write(n.lifeMax); w.Write(n.knockBackResist); }
                int dir = 0, hold = 0; bool jump = false; int hurt = 0, full = p.statLifeMax2;
                void Row()
                {
                    w.Write(p.position.X); w.Write(p.position.Y); w.Write(p.velocity.X); w.Write(p.velocity.Y); w.Write(dir); w.Write(jump); w.Write((byte)((p.dead ? 1 : 0) | (p.wet ? 2 : 0) | (p.lavaWet ? 4 : 0) | (p.HasBuff(BuffID.OnFire) ? 8 : 0) | (p.HasBuff(BuffID.Burning) ? 16 : 0) | (p.webbed || p.stickyBreak > 0 ? 32 : 0)));
                    w.Write(p.maxRunSpeed); w.Write(p.accRunSpeed); w.Write(p.runAcceleration); w.Write(p.runSlowdown); w.Write(p.jump);
                    w.Write(p.immune ? p.immuneTime : 0); w.Write(hurt); w.Write((int)p.statDefense); w.Write(Player.jumpSpeed); w.Write(Player.jumpHeight); w.Write(p.noKnockback);
                    foreach (int i in mine)
                    {
                        NPC n = Main.npc[i]; w.Write(n.active && n.netID == id); w.Write(n.position.X); w.Write(n.position.Y); w.Write(n.velocity.X); w.Write(n.velocity.Y); w.Write(n.oldVelocity.X); w.Write(n.oldVelocity.Y); w.Write(n.collideX); w.Write(n.collideY);
                        w.Write(n.direction); w.Write(n.directionY); w.Write(n.wet); for (int q = 0; q < 4; q++) w.Write(n.ai[q]); w.Write(n.life); w.Write(n.stairFall); w.Write((byte)((n.lavaWet ? 1 : 0)));
                    }
                    int balls = 0; foreach (NPC n in Main.npc) if (n.active && n.type == 25 && balls < 6) { balls++; w.Write(5000 + n.whoAmI); w.Write(25); w.Write(n.position.X); w.Write(n.position.Y); w.Write(n.velocity.X); w.Write(n.velocity.Y); w.Write(n.target == 255 ? 0f : 1f); w.Write(n.width); w.Write(n.height); w.Write(n.damage); }
                    for (int i = 0, c = balls; c < Shots; i++, c++)
                    {
                        while (i < 1000 && !(Main.projectile[i].active && Main.projectile[i].type is 1 or 44 && Main.projectile[i].active)) i++;
                        Projectile q = i < 1000 ? Main.projectile[i] : null; w.Write(q == null ? -1 : q.identity); w.Write(q?.type ?? 0); w.Write(q?.position.X ?? 0f); w.Write(q?.position.Y ?? 0f); w.Write(q?.velocity.X ?? 0f); w.Write(q?.velocity.Y ?? 0f); w.Write(q?.ai[0] ?? 0f); w.Write(q?.width ?? 0); w.Write(q?.height ?? 0); w.Write(q?.damage ?? 0);
                    }
                }
                Row();
                for (int t = 0; t < T; t++)
                {
                    if (hold-- <= 0) { hold = rnd.Next(5, 50); dir = rnd.Next(3) - 1; }
                    if (rnd.Next(jump ? 9 : 30) == 0) jump = !jump;
                    foreach (var n in Main.npc) if (n.active && n.type != 25 && !mine.Contains(n.whoAmI)) n.active = false;
                    if (!fight) { p.immuneTime = 1 << 28; p.immune = true; }
                    else if (t % 25 == 7)
                    {
                        NPC n = Main.npc[mine[rnd.Next(put)]]; if (n.active) { var v = n.Center - p.Center; v.Normalize(); Projectile.NewProjectile(null, p.Center, v * 9.6f + new Vector2(0, -0.3f), 1, 9, 2.5f, Main.myPlayer); }
                    }
                    p.statLife = full; steer(dir, jump); tick(); hurt = full - p.statLife; Row();
                }
                made++;
            }
            Console.WriteLine($"RESULT trace {made} scenes of {id}");
        }
        /// <summary>starts folder file: every recorded moment as a place to practise: the land, the body, the gear and what was around.</summary>
        public static void Starts(string[] a, Player p, BotPlayer bp, Action tick, Action<int, bool> steer)
        {
            var files = Directory.GetFiles(a[1], "*.mom", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray(); int n0 = 0; using var w = new BinaryWriter(File.Create(a[2]));
            foreach (var file in files)
            {
                var m = Moment.Load(file); if (m.MaxX != Main.maxTilesX || m.MaxY != Main.maxTilesY) continue;
                m.Put(p, bp); bp.Stop(); foreach (var q in Main.projectile) q.active = false; var pos = p.position; var vel = p.velocity; int life = p.statLife;
                var near = Main.npc.Where(n => n.active && !n.friendly && n.damage > 0).Select(n => (n.netID, n.position, n.velocity, n.life)).ToArray(); foreach (var n in Main.npc) n.active = false;
                int lost = 0; steer(0, false); for (int i = 0; i < 3; i++) { p.immune = true; p.immuneTime = 60; tick(); foreach (var n in Main.npc) n.active = false; }
                Item bow = Pack.BowSlot(p) is int s and >= 0 ? p.inventory[s] : null; Item arrow = p.inventory.Skip(54).Concat(p.inventory.Take(54)).FirstOrDefault(i => i.stack > 0 && i.ammo == AmmoID.Arrow);
                int W = m.W, H = Moment.H; w.Write(0x53544152); w.Write(m.X0); w.Write(m.Y0); w.Write(W); w.Write(H); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) w.Write(Code(m.X0 + x, m.Y0 + y));
                w.Write(pos.X); w.Write(pos.Y); w.Write(vel.X); w.Write(vel.Y); w.Write(life); w.Write(p.statLifeMax2); w.Write((int)p.statDefense); w.Write(p.maxRunSpeed); w.Write(Math.Max(p.accRunSpeed, p.maxRunSpeed)); w.Write(p.runAcceleration); w.Write(p.runSlowdown); w.Write(Player.jumpSpeed); w.Write(Player.jumpHeight);
                w.Write(bow == null || arrow == null ? 0 : p.GetWeaponDamage(bow) + arrow.damage); w.Write(bow?.useTime ?? 30); w.Write((bow?.shootSpeed ?? 6.6f) + (arrow?.shootSpeed ?? 3f)); w.Write((bow?.knockBack ?? 0f) + (arrow?.knockBack ?? 2f)); w.Write(m.Y0 + 90 > Main.UnderworldLayer ? 1 : 0);
                var ok = near.Where(q => q.netID is 60 or 62 or 24 or 59 or 16 or 1 or -5 or -3 or -7 or -8 or -9).Take(8).ToArray(); w.Write(near.Length); w.Write(ok.Length); foreach (var q in ok) { w.Write(q.netID); w.Write(q.position.X); w.Write(q.position.Y); w.Write(q.velocity.X); w.Write(q.velocity.Y); w.Write(q.life); }
                n0++;
            }
            Console.WriteLine($"RESULT starts {n0}");
        }
        /// <summary>land file count: pieces of this world to practise in, half from hell, half from the caves. Gear is filled in later.</summary>
        public static void Land(string[] a)
        {
            using var w = new BinaryWriter(File.Create(a[1])); int count = int.Parse(a[2]); var rnd = new Random(Main.worldID); const int W = 200, H = 150;
            for (int k = 0; k < count; k++)
            {
                bool hell = k % 2 == 0; int x0 = rnd.Next(60, Main.maxTilesX - W - 60), y0 = hell ? Main.maxTilesY - 45 - H - rnd.Next(0, 30) : rnd.Next((int)Main.rockLayer - 40, Main.UnderworldLayer - H + 30);
                w.Write(0x4C414E44); w.Write(x0); w.Write(y0); w.Write(W); w.Write(H); w.Write(hell ? 1 : 0); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) w.Write(Code(x0 + x, y0 + y));
            }
            Console.WriteLine($"RESULT land {count}");
        }
        static ushort Code(int x, int y)
        {
            Tile t = Main.tile[x, y]; int c = 0;
            if (t.HasTile && !t.IsActuated)
            {
                if (Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]) c = t.IsHalfBlock ? 2 : t.Slope != 0 ? 2 + (int)t.Slope : 1;
                else if (Main.tileSolidTop[t.TileType] && (Main.tileSolid[t.TileType] || t.TileFrameY == 0)) c = t.Slope != 0 ? 7 + (int)t.Slope : 7;
            }
            if (t.LiquidAmount > 0) c += t.LiquidType == LiquidID.Lava ? 32 : 16;
            if (t.HasTile && !t.IsActuated && TileID.Sets.TouchDamageHot[t.TileType]) c += 64;
            return (ushort)(c | t.LiquidAmount << 8);
        }
    }
}
