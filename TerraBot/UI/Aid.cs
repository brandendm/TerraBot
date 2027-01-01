using Microsoft.Xna.Framework;
using Terraria;
using TerraBot.Core;
using static TerraBot.UI.CrowdView;

namespace TerraBot.UI
{
    /// <summary>Help in plain words, and the card with which the bot asks for it.</summary>
    static class Aid
    {
        public static bool Coach, Swarm;
        public static readonly string[] CoachText = { "#What is this?", "100 bots try to get to the flag. After every try they learn: more of what went well, less of what didn't.", "#GOOD", "Copy this one. Use it on the quickest: it shows them what to do. It counts for all that were as quick.", "#BAD", "On one that died: don't do that. It counts for all that ended the same way.", "On one that made it: it was not good enough. A small push, only against those as slow. They never forget how to get there.", "#Skip", "No word on this one, show me the next. Fine for an okay run: being slow costs points anyway.", "#NEXT TRY", "Done rating. They learn and all run again. You may press it without rating anybody.", "#SHOW THEM HOW", "You play one yourself and they copy you. Best where nobody makes it: one good run can do more than hours of trying.", "#The four teams", "Each learns on its own. Every five tries the weakest becomes a copy of the best, or the newest network from GitHub.", "#Can I spoil it?", "No. A network is only saved as yours if it passes a test on places nobody practised on." };
        public static readonly string[] SwarmText = { "#What is this?", "A plan on paper, not real Terraria. Every little one is a run from the start to Moon Lord. It decides what to get or fight next, with the times the real bot needs.", "#Rate a run", "GOOD: play more like that. BAD: less like that. Skip: show me another.", "#Rate one decision", "After a try, click a decision: red is a mistake, green is clever. That teaches them the most.", "#MY IDEA", "Pick something to get or beat early. Red and Yellow try it, Green and Blue don't. After five tries you see whether it is quicker.", "#Start from", "Let them begin later, to practise the end. It uses the best state anybody has reached.", "#NEXT TRY", "Done. They learn from the try and your ratings, then a new one begins." };
        public static void Sheet(int x, int y, int w, int h, string[] text, ref bool open)
        {
            Back(x, y, w, h); Box(x, y, w, h, new Color(20, 24, 45) * .98f); if (Button(x + w - 76, y + 10, 64, "Close")) { open = false; return; } float t = y + 12; foreach (string s in text) { if (t > y + h - 20) break; if (s[0] == '#') { Text(s[1..], x + 14, t, Color.Gold, .84f); t += 21; continue; } foreach (string line in Wrap(s, w - 40, .74f)) { Text(line, x + 24, t, Color.White, .74f); t += 17; } t += 3; }
        }
        static System.Collections.Generic.IEnumerable<string> Wrap(string s, float room, float size) { string now = ""; foreach (string q in s.Split(' ')) { string a = now == "" ? q : now + " " + q; if (Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(a).X * size > room && now != "") { yield return now; now = q; } else now = a; } if (now != "") yield return now; }

        /// <summary>In the real run.</summary>
        public static void Draw()
        {
            if (Duel.On || Crowd.On || Journey.On || Cinema.On || Lab.Open) return; var bp = Main.LocalPlayer.GetModPlayer<BotPlayer>(); const int W = 560; int x = (Main.screenWidth - W) / 2, y = Main.screenHeight - 150;
            if (Help.Asking && bp.Mode == BotMode.Running) { Back(x, y, W, 88); Text("I'M STUCK. Can you show me?", x + 14, y + 8, Color.Gold, 1f); Text($"I was {Help.Why} and get no further.", x + 14, y + 34, Color.White, .78f, W - 28); if (Big(x + 14, y + 54, 250, 28, "SHOW IT (take over)", Good, .82f)) Help.Show(bp); if (Big(x + 272, y + 54, 180, 28, "Let it try on", new Color(60, 68, 120), .78f)) Help.No(); }
            else if (Help.Showing && bp.Mode == BotMode.PlayerControl) { Back(x, y, W, 88); Text("YOUR TURN. Get past it, with your usual keys.", x + 14, y + 8, Color.Gold, .95f); Text("When you are through, give it back. The bot plans on from there, and the spot is kept for the crowd to practise.", x + 14, y + 34, Color.White, .74f, W - 28); if (Big(x + 14, y + 54, 250, 28, "GIVE IT BACK (F6)", Go, .82f)) bp.ToggleControl(); }
            else if (Help.Note != "") { Back(x, y + 50, W, 32); Text(Help.Note, x + 14, y + 57, Color.LightGreen, .8f, W - 28); }
        }
    }
}
