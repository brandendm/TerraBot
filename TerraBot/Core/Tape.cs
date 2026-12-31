using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TerraBot.Core
{
    /// <summary>
    /// Every turn of a challenge, tick by tick: where, how fast, which keys, where to, what is in the hand, the hook, air and life, and what the boss did meanwhile. One file a turn, and the name says whose:
    /// "YOU" or "BOT". So the two can be laid side by side. The land is in a file of its own. All of it stays on this computer.
    /// </summary>
    public static class Tape
    {
        static StreamWriter w; static string who = ""; static int n, hooks, jumps, uses, wet, air, potions, hurt, healed, last, low; static bool jumped, hooked, used, sick; static float way; static Vector2 before; static readonly Dictionary<string, (int n, int sum)> by = new(); static readonly Dictionary<string, int> held = new();
        public static string Folder => Path.Combine(Main.SavePath, "TerraBot duels"); public static bool Runs => w != null; static string stamp = ""; public static string Stamp => stamp;
        static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>A new challenge: the ground as it is, once for both turns. # solid, = platform, ~ water, L lava, H honey, . open.</summary>
        public static void Ground(string key, Rectangle a)
        {
            stamp = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + " " + key;
            try
            {
                Directory.CreateDirectory(Folder); foreach (var old in new DirectoryInfo(Folder).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc).Skip(300)) old.Delete();
                using var z = new StreamWriter(new GZipStream(File.Create(Path.Combine(Folder, stamp + " land.txt.gz")), CompressionLevel.Fastest)); z.WriteLine($"x {a.X} y {a.Y} w {a.Width} h {a.Height}"); var s = new StringBuilder();
                for (int y = a.Y; y < a.Bottom; y++) { s.Clear(); for (int x = a.X; x < a.Right; x++) { if (x < 0 || y < 0 || x >= Main.maxTilesX || y >= Main.maxTilesY) { s.Append('#'); continue; } Tile t = Main.tile[x, y]; bool full = t.HasUnactuatedTile && Main.tileSolid[t.TileType]; s.Append(full && !Main.tileSolidTop[t.TileType] ? '#' : full ? '=' : t.LiquidAmount > 60 ? t.LiquidType == LiquidID.Lava ? 'L' : t.LiquidType == LiquidID.Honey ? 'H' : '~' : t.HasTile && t.TileType == TileID.MinecartTrack ? '-' : '.'); } z.WriteLine(s); }
            }
            catch (Exception e) { ModContent.GetInstance<TerraBot>().Logger.Warn("the land could not be written", e); }
        }

        public static void Begin(bool you, int go, string head)
        {
            End(""); who = you ? "YOU" : "BOT"; n = hooks = jumps = uses = wet = air = potions = hurt = healed = 0; low = 999; way = 0f; by.Clear(); held.Clear(); var p = Buddy.Me; before = p.position; last = p.statLife; jumped = hooked = used = sick = false;
            try
            {
                w = new StreamWriter(Path.Combine(Folder, $"{stamp} {who}{(you ? " try " + go : "")}.csv")); w.WriteLine($"# {who} | {head} | world {Main.worldName} seed {Main.ActiveWorldFileData.Seed} | TerraBot {ModContent.GetInstance<TerraBot>().Version}");
                w.WriteLine("# keys: L left R right U up D down J jump A attack or use T right click H hook. state: g on the ground w in water u head under c in a cart. NPC lines: N,tick,type,x,y,vx,vy,life,ai0,ai1,ai2,ai3. HURT lines: what, damage, life left.");
                w.WriteLine("tick,x,y,vx,vy,keys,state,life,breath,held,aimx,aimy,hookx,hooky");
            }
            catch (Exception e) { w = null; ModContent.GetInstance<TerraBot>().Logger.Warn("the turn is not recorded", e); }
        }

        public static void Tick(int clock)
        {
            if (w == null) return; Player p = Buddy.Me; n++; bool under = Collision.DrownCollision(p.position, p.width, p.height, p.gravDir); var k = new StringBuilder();
            if (p.controlLeft) k.Append('L'); if (p.controlRight) k.Append('R'); if (p.controlUp) k.Append('U'); if (p.controlDown) k.Append('D'); if (p.controlJump) k.Append('J'); if (p.controlUseItem) k.Append('A'); if (p.controlUseTile) k.Append('T'); if (p.controlHook) k.Append('H');
            Vector2 aim = who == "YOU" ? Main.MouseWorld : p.GetModPlayer<BotPlayer>().Aimed; string hx = "", hy = ""; bool line = false;
            // The player's own list is empty between the turns: look for the hook that holds.
            foreach (Projectile q in Main.ActiveProjectiles) if (q.owner == p.whoAmI && q.aiStyle == 7 && q.ai[0] == 2f) { line = true; hx = F(q.Center.X); hy = F(q.Center.Y); break; }
            w.WriteLine($"{clock},{F(p.position.X)},{F(p.position.Y)},{F(p.velocity.X)},{F(p.velocity.Y)},{k},{(p.velocity.Y == 0f ? "g" : "")}{(p.wet ? "w" : "")}{(under ? "u" : "")}{(p.mount.Active && p.mount.Cart ? "c" : "")},{p.statLife},{p.breath},{p.HeldItem.type},{F(aim.X)},{F(aim.Y)},{hx},{hy}");
            if (clock % 2 == 0) foreach (NPC q in Main.ActiveNPCs) if (q.boss || !q.friendly && q.damage > 0 && Vector2.DistanceSquared(q.Center, p.Center) < 900f * 900f) w.WriteLine($"N,{clock},{q.type},{F(q.position.X)},{F(q.position.Y)},{F(q.velocity.X)},{F(q.velocity.Y)},{q.life},{F(q.ai[0])},{F(q.ai[1])},{F(q.ai[2])},{F(q.ai[3])}");
            if (line && !hooked) hooks++; hooked = line; if (p.controlJump && !jumped) jumps++; jumped = p.controlJump; if (p.controlUseItem && !used) uses++; used = p.controlUseItem; if (p.wet) wet++; if (under) air++; if (p.potionDelay > 0 && !sick) potions++; sick = p.potionDelay > 0;
            if (p.statLife < last) hurt += last - p.statLife; else healed += p.statLife - last; last = p.statLife; low = Math.Min(low, p.breath); float step = Vector2.Distance(before, p.position); if (step < 200f) way += step; before = p.position; if (!p.HeldItem.IsAir) held[p.HeldItem.Name] = held.GetValueOrDefault(p.HeldItem.Name) + 1;
        }

        public static void Hurt(string what, int damage, int left) { if (w == null) return; w.WriteLine($"HURT,{Duel.Clock},{what.Replace(',', ' ')},{damage},{left}"); var o = by.GetValueOrDefault(what); by[what] = (o.n + 1, o.sum + damage); }

        public static void End(string how)
        {
            if (w == null) return; string sum = $"{who}: {how}; {way / 16f:0} blocks travelled, {hooks} hooks, {jumps} jumps, {uses} clicks, {wet / 60f:0.0}s in water, {air / 60f:0.0}s head under, lowest air {low}, {potions} potions, {hurt} life lost, {healed} healed; held {string.Join(", ", held.OrderByDescending(h => h.Value).Take(4).Select(h => $"{h.Key} {h.Value / 60f:0}s"))}; hurt by {string.Join(", ", by.OrderByDescending(b => b.Value.sum).Take(6).Select(b => $"{b.Key} {b.Value.n}x {b.Value.sum}"))}";
            try { w.WriteLine("# " + sum); w.Dispose(); File.AppendAllText(Path.Combine(Folder, "summary.txt"), $"{stamp} | {sum}\n"); } catch (IOException) { } w = null; BotLog.Write(sum);
        }
    }

    public class TapeHurt : ModPlayer
    {
        public override void OnHurt(Player.HurtInfo info)
        {
            if (!Tape.Runs || !Buddy.On || Player.whoAmI != Buddy.Slot) return; var s = info.DamageSource; string what = s.TryGetCausingEntity(out Entity e) ? e is NPC n ? n.TypeName : e is Projectile q ? "shot: " + q.Name : e.GetType().Name : "other";
            Tape.Hurt(what, info.Damage, Player.statLife - info.Damage);
        }
    }
}
