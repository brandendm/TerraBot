using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TerraBot.Core;
using static TerraBot.UI.CrowdView;

namespace TerraBot.UI
{
    /// <summary>What stands on the screen while networks are watched: a row of buttons for gear and number, and for the team fight the bosses' life and who did what.</summary>
    public static class Ring
    {
        static bool Hover(int x, int y, int w, int h) { bool o = new Rectangle(x, y, w, h).Contains(Main.mouseX, Main.mouseY); if (o) Main.LocalPlayer.mouseInterface = true; return o; }
        /// <summary>Changes something and begins again, without leaving the test.</summary>
        public static void Row(int y)
        {
            if (Duel.Hands || !(Duel.Moving || Duel.Netted)) return; const int w = 700; int x = (Main.screenWidth - w) / 2; Box(x, y, w, 32, new Color(20, 24, 45) * .85f); Hover(x, y, w, 32); int l = x + 4, t = y + 4;
            if (Duel.Moving)
            {
                if (Button(l, t, 220, "Gear: " + Moves.Gears[Moves.Gear].Name)) { Moves.Gear = (Moves.Gear + 1) % Moves.Gears.Length; Duel.Anew(); } if (Button(l + 224, t, 90, $"Bots: {Moves.Bots}", Moves.Bots > 1)) { Moves.Bots = Moves.Bots >= 5 ? 1 : Moves.Bots + 2; Duel.Anew(); }
                if (Button(l + 318, t, 120, Moves.Monsters ? "Monsters: on" : "Monsters: off", Moves.Monsters)) { Moves.Monsters = !Moves.Monsters; Duel.Anew(); } if (Button(l + 442, t, 120, "Somewhere else")) Duel.Anew(); if (Button(l + 566, t, 126, "Watch a crowd")) { Duel.Quit(); Crowd.Begin(); }
            }
            else
            {
                if (Button(l, t, 190, "Armor: " + Brain.Gears[Brain.Gear])) { Brain.Gear = (Brain.Gear + 1) % Brain.Gears.Length; Duel.Anew(); } if (Button(l + 194, t, 190, "Weapon: " + Brain.Arms[Brain.Arm].Name)) { Brain.Arm = (Brain.Arm + 1) % Brain.Arms.Length; Duel.Anew(); }
                if (Button(l + 388, t, 126, Brain.Mixed ? "A different one each" : "All the same one", Brain.Mixed)) { Brain.Mixed = !Brain.Mixed; if (Brain.Mixed && Brain.Bots == 1) Brain.Bots = 5; Duel.Anew(); } if (Button(l + 518, t, 80, $"Bots: {Brain.Bots}", Brain.Bots > 1)) { Brain.Bots = Brain.Bots >= 5 ? 1 : Brain.Bots + 2; Duel.Anew(); } if (Button(l + 602, t, 90, "Start over")) Duel.Anew();
            }
        }
        /// <summary>After a fight: the film of it.</summary>
        public static void After(int y)
        {
            if (Duel.Now != Duel.Phase.Between || Film.Last == "") return; int x = (Main.screenWidth - 420) / 2; Box(x, y, 420, 32, new Color(20, 24, 45) * .85f); Hover(x, y, 420, 32); string f = Film.Last; if (Button(x + 4, y + 4, 130, "Watch it again", true)) { Cinema.Show(f); return; } if (Button(x + 138, y + 4, 100, "Keep the film")) Film.Keep(f); if (Button(x + 242, y + 4, 80, "All films")) { Duel.Quit(); Cinema.Open(); return; } if (Film.News != "") Text(Film.News, x, y + 38, Color.Gold, .9f, 420);
        }
        public static void Team(int y)
        {
            if (!Duel.Netted || Duel.Race.Count < 2) return; int w = 320, x = Main.screenWidth - w - 14, rows = Duel.Race.Count, h = 76 + rows * 40; y = Math.Max(y, (Main.screenHeight - h) / 2); Box(x, y, w, h, new Color(20, 24, 45) * .9f); Hover(x, y, w, h); Text("Damage", x + 10, y + 7, Color.Gold, .9f); Text($"bosses have {rows} times their life", x + 92, y + 11, Color.Silver, .7f, 218);
            long all = Math.Max(1, Duel.Race.Sum(r => r.Damage)); float top = Math.Max(1, Duel.Race.Max(r => r.Damage)); int at = y + 32; foreach (var r in Duel.Race.OrderByDescending(r => r.Damage))
            {
                int secs = Math.Max(1, (r.End > 0 ? r.End : Duel.Clock) / 60); Box(x + 8, at, (w - 16) * r.Damage / top, 36, r.Tint * .22f); Text($"{r.Name}  {r.Arm}", x + 12, at + 2, r.Dead ? r.Tint * .6f : r.Tint, .76f, 196); Text($"{r.Damage}  ({100 * r.Damage / all}%)", x + 214, at + 2, Color.White, .74f, 98);
                Life(x + 12, at + 24, 90, r.Dead ? 0f : r.Body.statLife / (float)Math.Max(1, r.Body.statLifeMax2)); Text($"{r.Damage / secs} a second, chased {r.Chased / 60} s{(r.Dead ? ", dead" : "")}", x + 110, at + 18, Color.Silver, .68f, 204); at += 40;
            }
            Text("Whoever is chased does less: compare several fights.", x + 10, at + 2, Color.Gray, .68f, w - 20); if (Duel.Now == Duel.Phase.BotPlays && Button(x + 10, at + 18, w - 20, "Watch the next one")) Duel.WatchNext();
        }
        /// <summary>In the world: life over every head. On top: the two bosses.</summary>
        public static void Heads() { if (Duel.Netted) foreach (var r in Duel.Race) if (!r.Dead) { Vector2 g = r.Body.Top - Main.screenPosition; Life(g.X - 18, g.Y - 8, 36, r.Body.statLife / (float)Math.Max(1, r.Body.statLifeMax2)); } }
        public static void Bosses(int y)
        {
            if (!Duel.Netted || Duel.Hands) return; int x = (Main.screenWidth - 700) / 2, k = 0; foreach (NPC q in Main.ActiveNPCs) if (q.type is NPCID.Retinazer or NPCID.Spazmatism) { int l = x + k++ * 354; float v = q.life / (float)Math.Max(1, q.lifeMax); Box(l, y, 346, 22, Color.Black * .7f); Box(l + 2, y + 2, 342 * v, 18, q.type == NPCID.Retinazer ? new Color(200, 60, 60) : new Color(70, 170, 70)); string who = q.target is > 0 and < 255 && Duel.Race.FirstOrDefault(r => r.Slot == q.target) is { } r ? $", after {r.Name}" : ""; Text($"{q.GivenOrTypeName} {q.life} of {q.lifeMax}{who}", l + 8, y + 2, Color.White, .74f, 330); if (k == 2) break; }
        }
    }
}
