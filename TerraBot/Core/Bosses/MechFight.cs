using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace TerraBot.Core.Bosses
{
    /// <summary>
    /// The Twins or Skeletron Prime with a repeater, on a long flat runway. First rough version: keeps its distance, shoots all the time, turns round the moment a charge begins
    /// (it goes to where one was when it began), Spazmatism before Retinazer. Fighter still looks at every step for what is about to hit.
    /// </summary>
    public sealed class MechFight : IJob
    {
        public Runner Legs { get; } = new(); public bool Finished { get; private set; } public bool Won { get; private set; }
        public string Doing { get; private set; } = "getting ready"; public bool AllowShelter => waiting;
        readonly bool twins; EyeRunway runway = new(); int deaths = -1, builds, shift = -1, seen, dir = 1, start, hurt, last, turned; bool waiting; uint used; float speed; string hope = "";
        readonly bool own; public MechFight(bool twins, bool own = false) { this.twins = twins; this.own = own; }
        bool Is(NPC n) => own ? Own.Is(n) : twins ? n.type is NPCID.Spazmatism or NPCID.Retinazer : n.type == NPCID.SkeletronPrime;
        string Name => own ? Own.Title : twins ? "the Twins" : "Skeletron Prime";
        int Summon => twins ? ItemID.MechanicalEye : ItemID.MechanicalSkull;
        bool Down => own ? Own.Won : twins ? NPC.downedMechBoss2 : NPC.downedMechBoss3;
        public int Left { get; private set; } = -1;
        /// <summary>The middle of a long platform that stands there already.</summary>
        public int Arena = -1;

        Inputs End(string why, bool won = false) { Won = won; Finished = true; Doing = $"{Name}: {why}"; BotLog.Write($"{Doing}, {seen / 60}s, life left {Left} of {start}, taken {hurt}, {hope}", true); Legs.Forget(); return default; }

        NPC Target(Player p)
        {
            NPC best = null; foreach (NPC n in Main.ActiveNPCs) if (Is(n)) if (best == null || n.type == NPCID.Spazmatism || own && Vector2.DistanceSquared(n.Center, p.Center) < Vector2.DistanceSquared(best.Center, p.Center)) best = n; return best;
        }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Legs.Stats = stats; Legs.Synchronous = sync; waiting = false; if (Finished) return default; int d = p.GetModPlayer<BotPlayer>().Runner.Deaths; if (deaths < 0) deaths = d;
            if (p.dead || d > deaths) { if (seen > 0) return End("it died"); deaths = d; runway = new EyeRunway(); shift = -1; }
            NPC foe = Target(p);
            if (foe == null)
            {
                if (seen > 0) return Down ? End("defeated", true) : Main.dayTime ? End("morning came") : End("it is gone");
                if (used > 0) { Doing = "waiting for " + Name; return Main.GameUpdateCount - used > 900 ? End("it never came") : default; }
                if (Pack.Slot(p, i => i.type == Summon) < 0) return End("nothing to call it with"); if (Pack.BowSlot(p) < 0) return End("no bow");
                if (!runway.Ready && builds < 3)
                {
                    if (shift >= 0) { if (Legs.Want is not ColumnGoal c || c.X != shift) Legs.Begin(new ColumnGoal(shift, 1)); Doing = "moving to a better spot"; var step = Legs.Tick(p); if (!Legs.Finished) return step; shift = -1; }
                    if (runway.Prepare(p, stats, out var build)) { Doing = "building the runway"; return build; }
                    if (!runway.Ready) { builds++; runway = new EyeRunway(); shift = Runner.Where(p).X + (builds % 2 == 0 ? 20 : -20) * builds; return default; }
                }
                if (Main.dayTime) { waiting = true; Doing = "waiting for dark"; return default; } if (Main.time > 16000) { waiting = true; Doing = "too late tonight"; return default; }
                Doing = "calling " + Name; if (p.itemAnimation > 0 || !p.releaseUseItem || !Pack.Hold(p, Pack.Slot(p, i => i.type == Summon))) return default;
                Stash.Toast(p); used = Main.GameUpdateCount; return new Inputs { Use = true, Aim = p.Center - new Vector2(0, 100) };
            }
            int life = 0; foreach (NPC n in Main.ActiveNPCs) if (Is(n) && (n.realLife < 0 || n.realLife == n.whoAmI)) life += n.life; Left = life;
            if (seen++ == 0) { start = life; last = p.statLife; hope = Readiness.Say(p, life, foe.defense, twins ? 50 : 47); BotLog.Write($"{Name} is here, {life} life, defense {p.statDefense}, life {p.statLife}, bow {p.inventory[Pack.BowSlot(p)].Name}, runway {runway.Ready}, {hope}", true); }
            if (p.statLife < last) hurt += last - p.statLife; last = p.statLife; Doing = $"fighting {Name} ({100L * life / Math.Max(1, start)}%)";
            if (seen % 600 == 0) BotLog.Write($"{Name} {seen / 60}s, left {life}, player {p.statLife}, taken {hurt}");

            // Who comes straight at it, and fast? That charge goes to where it is now.
            bool charge = false; NPC near = foe; foreach (NPC n in Main.ActiveNPCs) if (Is(n))
            {
                Vector2 to = p.Center - n.Center; if (to.Length() < (p.Center - near.Center).Length()) near = n;
                float v = n.velocity.Length(); if (v > 9f && to.Length() < v * 45f && Vector2.Dot(Vector2.Normalize(to), Vector2.Normalize(n.velocity)) > 0.9f) charge = true;
            }
            int x = (int)(p.Center.X / 16f), mid = Arena >= 0 ? Arena : runway.Ready ? runway.Center : x; int half = Arena >= 0 ? Duel.Half - 8 : 42; float dx = p.Center.X - near.Center.X;
            if (charge && speed == 0f && seen - turned > 40) { dir = Math.Abs(dx) < 48f ? -dir : near.velocity.X != 0f ? -Math.Sign(near.velocity.X) : -dir; turned = seen; speed = 1f; }
            if (!charge) speed = 0f;
            if (!charge && seen - turned > 50 && Math.Abs(dx) < 16f * 38f) dir = dx >= 0f ? 1 : -1;
            // At the end of the runway: back, under it.
            if ((x - mid) * dir >= half) { dir = -dir; turned = seen; }
            var io = new Inputs { Dir = dir };
            if (charge && Math.Abs(near.Center.Y - p.Center.Y) < 90f && Math.Abs(dx) < 16f * 22f) io.Jump = p.velocity.Y == 0f ? p.releaseJump : p.jump > 0;
            Shoot(p, foe, ref io);
            return io;
        }
        /// <summary>The bow at one of them, a little ahead of it.</summary>
        internal static void Shoot(Player p, NPC foe, ref Inputs io)
        {
            int bow = Pack.BowSlot(p); if (bow >= 0)
            {
                Item b = p.inventory[bow]; float fly = b.shootSpeed + 3f; Vector2 at = foe.Center; for (int k = 0; k < 3; k++) { float t = Math.Min(60f, Vector2.Distance(at, p.Center) / fly); at = foe.Center + foe.velocity * t * 0.8f; }
                float far = Vector2.Distance(at, p.Center) / fly; at.Y -= Math.Max(0f, far - 15f) * Math.Max(0f, far - 15f) * 0.05f; if (Pack.Hold(p, bow)) { io.Aim = at; io.Use = Vector2.Distance(foe.Center, p.Center) < 1100f; }
            }
        }
    }
}
