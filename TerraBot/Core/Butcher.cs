using Microsoft.Xna.Framework;
using System;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// Before the Wall: six rotten chunks or vertebrae from the surface of the corruption or crimson, for the Mechanical Worm. There they come all the time and have little life;
    /// in hardmode hardly any of those that drop them are left.
    /// </summary>
    public class Butcher : IJob
    {
        public Runner Legs { get; } = new();
        public bool Finished { get; private set; }
        public string Doing { get; private set; } = "off to the corruption for chunks";
        readonly Hunter hunter = new(); int ticks, dir, turns, home, pace; bool there; readonly int limit;
        public Butcher(int minutes = 9) => limit = minutes * 3600;
        void End(string why, Player p) { Finished = true; BotLog.Write($"butcher: {why}, {ticks / 60}s, {Harvest.Meat(p)} chunks, me at {Runner.Where(p)}", true); Legs.Forget(); }

        public Inputs Tick(Player p, in MoveStats stats, bool sync)
        {
            Legs.Stats = stats; Legs.Synchronous = sync; Spot here = Runner.Where(p); var io = new Inputs();
            if (p.dead) { there = false; Legs.Forget(); return io; }
            if (ticks++ == 0) dir = Main.dungeonX > Main.maxTilesX / 2 ? 1 : -1;
            if (Harvest.Meat(p) >= Harvest.Parts) { End("enough", p); return io; }
            if (ticks > limit) { End("that takes too long", p); return io; }
            if (hunter.Collect(p, Legs, ref io)) { Doing = "picking up chunks"; return io; }
            if (p.ZoneCorrupt || p.ZoneCrimson || there && Math.Abs(here.X - home) < 60)
            {
                if (!there) { there = true; home = Math.Clamp(here.X + dir * 35, 400, Main.maxTilesX - 400); BotLog.Write($"corruption at {here} after {ticks / 60}s", true); }
                Doing = $"hunting for chunks ({Harvest.Meat(p)} of {Harvest.Parts})";
                if (here.Y < Main.worldSurface + 10 && hunter.Tick(p, here, Legs, true, true, true, ref io)) return io;
                if (Legs.Want is not ColumnGoal || Legs.Finished) Legs.Begin(new ColumnGoal(home + (pace++ % 2 == 0 ? 30 : -30)));
                return Legs.Tick(p);
            }
            there = false; Doing = "off to the corruption for chunks";
            if (here.X < 420 || here.X > Main.maxTilesX - 420) { dir = here.X < 420 ? 1 : -1; if (++turns > 200) { End("no corruption", p); return io; } }
            if (Legs.Want is not ColumnGoal c || Legs.Finished || Math.Sign(c.X - here.X) != dir) Legs.Begin(new ColumnGoal(Math.Clamp(here.X + dir * 150, 400, Main.maxTilesX - 400)));
            return Legs.Tick(p);
        }
    }
}
