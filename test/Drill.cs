using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using TerraBot.Core;

namespace TerraBot
{
    /// <summary>Test rig only: Voodoo Demons one after the other, born where they were born in real games. How many does the bot get the doll from?</summary>
    public static class Drill
    {
        static int bAt = 60 * 60, bWho = -1, bBorn, bk; static int bGot, bAll; static bool bDied;
        /// <summary>While the bridge is being built: one every two minutes.</summary>
        public static void Build(Player p, BotPlayer bp, int t)
        {
            if (bp.Job is not HellRun { Building: { } b }) return;
            if (p.dead) bDied = true;
            int s = Pack.Slot(p, i => i.type == ItemID.GuideVoodooDoll); if (s >= 0) { bGot++; p.inventory[s].TurnToAir(); BotLog.Write($"DRILL b{bk} GOT after {(t - bBorn) / 60.0:0.0}s"); bWho = -2; bAt = t + 60 * 100; return; }
            if (bWho >= 0 && !(Main.npc[bWho].active && Main.npc[bWho].type == NPCID.VoodooDemon) && !Main.item.Any(i => i.active && i.type == ItemID.GuideVoodooDoll) || bWho >= 0 && t - bBorn > 60 * 100)
            { BotLog.Write($"DRILL b{bk} {(bDied ? "KILLED" : "GONE")} after {(t - bBorn) / 60.0:0.0}s {bp.Doing} length {b.Length}"); Main.npc[bWho].active = false; bWho = -2; bAt = t + 60 * 100; return; }
            if (bWho >= 0 || t < bAt || p.dead || b.Length < 60 || p.velocity.Y != 0f) return;
            for (int g = 0; g < 80; g++)
            {
                bk = (int)((Main.ActiveWorldFileData.Seed * 7 + bAll * 13 + g) % (at.Length / 2)); int x = (int)(p.Center.X + at[bk * 2]) / 16, y = (int)(p.Center.Y + at[bk * 2 + 1]) / 16; if (y < Main.UnderworldLayer || !Grid.InBounds(x, y)) continue;
                bool free = true; for (int u = -1; u <= 1 && free; u++) for (int v = -3; v <= 0; v++) if (!Grid.InBounds(x + u, y + v) || Grid.Solid(x + u, y + v) || Grid.Wet(x + u, y + v)) { free = false; break; }
                if (!free) continue; bWho = NPC.NewNPC(null, x * 16 + 8, y * 16, NPCID.VoodooDemon); bBorn = t; bDied = false; bAll++; BotLog.Write($"DRILL b{bk} born {at[bk * 2]},{at[bk * 2 + 1]} length {b.Length}"); return;
            }
            bAt = t + 600;
        }

        static readonly int[] at = { -655,637,-1287,381,1203,519,-1172,-99,-1031,-409,1263,477,1211,29,-1191,75,1268,557,-1086,317,600,605,-323,589,1309,-3,1216,-3,-1117,-3,1262,461,-53,605,-1140,-75,700,653,1068,-275,-1014,653,-1264,-3,319,637,766,557,-1220,173,1239,461,1271,605,1298,557,1159,-3,-1137,-227,1267,-3,650,653,-444,605,1111,317,-1329,-3,1149,477,1170,58,1147,445,1265,-83,1044,-3,-1314,653,1166,391,1126,-3,-644,589,-92,653,1193,-3,1260,-3,1134,-3,-1226,413,-1154,445,-1168,-323,1184,-3,1240,-3,1060,-3,1288,461,592,637,-1359,-227,-1161,-3,1174,-3,-1183,85,-1354,269,-1097,-3,-1356,-355,1241,397,-188,573,-1227,237,1184,-441,-382,653,-1245,349,1257,493,1108,-3,1297,333,-1326,269,1030,413,1110,-3,1247,-3,-1327,436,-1179,-3,1314,-3,1234,285,-1083,173,1239,-3,-967,573,779,557,705,589,-1191,13,-1168,-3,-1056,-3,1319,-179,-1171,-3,-1070,-3,1130,77,-1182,109,-1107,-3,30,605,-1247,-3,1179,461,-1126,317,1281,109,1254,445,-1280,269,-1203,-3,1296,-3,1034,-163,1324,-3,1140,-3,1262,381,545,557,1069,-3,1288,-3,812,621,1271,-3,136,557,1290,445,-1060,-3,-1292,-3,1148,-179,607,573,-1324,-3,12,637,-1123,27,803,557,1061,-115,1123,247,1068,477,-1043,-163,1162,-3,-1318,-451,1178,-179,-1158,-3,-1256,493,-1328,333,-434,650,-1049,653,-1177,-243,-1346,205,-1119,-3,-974,557,1146,77,-1076,-3,1132,-3,-1248,477,1224,61,923,653,-1125,-3,-1344,-3,-1217,397,-153,557,-153,653,-1168,173,1064,-387,-1156,365,-648,653,1187,-3,1200,-3,-145,557,-1305,-371,1231,109,636,653,-1319,365,1042,-3,-1135,-3,-1237,-195,1092,269,-1054,253,-1317,-131,1106,-291,-1073,-3,1232,509,-1108,-419,625,653,1236,-3,194,637,1050,445,-1164,-3,1293,-345,1097,-3,-1126,-3,1109,-3,-1199,349,1144,535,-1145,-131,1136,285,-1284,-3,-1276,349,-160,637,-1288,28,-1169,253,1152,-115,-1253,-115,394,637,-1052,-131,1287,221,1074,381,-1235,637,1145,493,-1045,397,-1217,-3,-1147,653,-1152,-3,-1095,-3,-798,605,1311,-3,1105,-3,1286,301,-1329,20,-1116,-147,-1210,-179,1169,509,-1211,-131,1139,429,-1060,37,-1119,419,1301,-163,-1051,-3,-1328,269,-1136,-3,1311,20,923,557,1307,189,1131,557,-1167,-339,1234,-67,479,573,-1197,493,-1054,461,1271,634,1059,-3,-242,557,-1295,-227,-1071,77,1276,-163,-1273,-57,1212,-3,-1362,-3,-1302,189,-1252,-3,1034,23,1195,-195,-1036,-3 };
        public static int Rep; static int k = -1, pause = 60 * 15, born, who = -1, safe; static Vector2 deck; static Item[] bag; static int got, lost, died, late; static long took; static bool over;
        static readonly System.Text.StringBuilder track = new();
        static void End(string how, int t) { if (how != "GOT") BotLog.Write($"DRILLTRACK {k} {how} {track}"); track.Clear(); who = -1; pause = 60 * 12; BotLog.Write($"DRILL {k} {how} after {(t - born) / 60.0:0.0}s"); }
        public static void Tick(Player p, BotPlayer bp, int t)
        {
            if (k < 0) k = (int)(Main.ActiveWorldFileData.Seed % 40) * 6 + Rep * 60;
            bag ??= p.inventory.Select(i => i.Clone()).ToArray();
            if (p.dead) { if (who >= 0) { died++; Main.npc[who].active = false; End("KILLED", t); } p.respawnTimer = 0; over = true; return; }
            if (over) { over = false; p.position = deck; p.velocity = default; p.fallStart = (int)(deck.Y / 16); p.statLife = p.statLifeMax2; return; }
            if (p.velocity.Y == 0f && bp.Doing.StartsWith("hunt") && !p.lavaWet) deck = p.position;
            var doll = Main.item.FirstOrDefault(i => i.active && i.type == ItemID.GuideVoodooDoll);
            if (doll != null)
            {
                bool ok = bp.Job is HellRun { Ready: true }; if (!ok) { int x = (int)(doll.Center.X / 16), y = (int)(doll.Center.Y / 16); ok = true; for (int q = -2; q <= 2; q++) if (!BankGoal.Ground(x + q, y, 70)) ok = false; }
                doll.active = false; if (who >= 0) { if (ok) { got++; took += t - born; End("GOT", t); } else { lost++; End("BURNT", t); } }
            }
            if (who >= 0)
            {
                var n = Main.npc[who]; if ((t - born) % 60 == 1) track.Append($"[{p.Center.X / 16:0},{p.Center.Y / 16:0} {(int)p.velocity.X} | {n.Center.X / 16:0},{n.Center.Y / 16:0} {bp.Doing}] "); if (!n.active || n.type != NPCID.VoodooDemon) { lost++; End("GONE", t); }
                else if (t - born > 60 * 150) { late++; n.active = false; End("STUCK", t); }
                return;
            }
            if (--pause > 0 || !bp.Doing.StartsWith("hunt")) { if (pause < -60 * 120) { BotLog.Write("DRILL not hunting: " + bp.Doing); pause = 60; } return; }
            foreach (NPC z in Main.ActiveNPCs) if (z.type == NPCID.VoodooDemon) z.active = false;
            for (int g = 0; g < 60; g++)
            {
                k = (k + 1) % (at.Length / 2); int x = (int)(p.Center.X + at[k * 2]) / 16, y = (int)(p.Center.Y + at[k * 2 + 1]) / 16; if (y < Main.UnderworldLayer || !Grid.InBounds(x, y)) continue;
                for (int d = 0; d < 9 && who < 0; d++) foreach (int s in new[] { d, -d })
                { bool free = true; for (int u = -1; u <= 1 && free; u++) for (int v = -3; v <= 0; v++) if (!Grid.InBounds(x + u, y + s + v) || Grid.Solid(x + u, y + s + v) || Grid.Wet(x + u, y + s + v)) { free = false; break; } if (!free) continue; who = NPC.NewNPC(null, x * 16 + 8, (y + s) * 16, NPCID.VoodooDemon); born = t; break; }
                if (who >= 0 && who < 200) { for (int i = 0; i < bag.Length; i++) p.inventory[i] = bag[i].Clone(); p.potionDelay = 0; p.ClearBuff(BuffID.PotionSickness); p.statLife = Math.Max(p.statLife, (int)(p.statLifeMax2 * (0.5f + 0.1f * (k % 6)))); BotLog.Write($"DRILL {k} born {(Main.npc[who].Center.X - p.Center.X):0},{(Main.npc[who].Center.Y - p.Center.Y):0} life {p.statLife}"); return; }
            }
            pause = 600;
        }
        public static void Sum() { int n = got + lost + died + late; Console.WriteLine($"DRILLED {n}: got {got} lost {lost} killed {died} stuck {late}, {(got > 0 ? took / 60.0 / got : 0):0.0}s each"); }
    }
}
