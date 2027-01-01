using System;
using System.Collections.Generic;
using System.IO;
using Terraria;

namespace TerraBot.Core
{
    /// <summary>Everything the bot does, kept in full in TerraBot-log.txt in the tModLoader save folder.</summary>
    public static class BotLog
    {
        static StreamWriter file; static readonly Queue<string> tail = new(); public static IEnumerable<string> Tail(int n) { var l = new List<string>(tail); return l.GetRange(System.Math.Max(0, l.Count - n), System.Math.Min(n, l.Count)); }
        public static readonly List<string> Recent = new();
        public static string FilePath => Path.Combine(Main.SavePath, "TerraBot-log.txt");

        /// <summary>For test runs: don't write every line to disk straight away.</summary>
        public static bool Quiet;

        public static void Open()
        {
            Close();
            Recent.Clear();
            Deathbed.Clear();
            try { file = new StreamWriter(FilePath, false) { AutoFlush = !Quiet }; } catch (IOException) { try { file = new StreamWriter(FilePath.Replace(".txt", " 2.txt"), false) { AutoFlush = !Quiet }; } catch (IOException) { file = null; } }   // the other window has it
        }

        public static void Close() { file?.Dispose(); file = null; }

        public static void Write(string line, bool show = false)
        {
            string s = $"[{Main.GameUpdateCount}] {line}"; tail.Enqueue(s); if (tail.Count > 200) tail.Dequeue();
            file?.WriteLine(s);
            if (show)
            {
                Recent.Add(line);
                if (Recent.Count > 5) Recent.RemoveAt(0);
            }
        }

        /// <summary>A picture of the blocks around a place, for working out afterwards what was in the way.</summary>
        public static void Map(string why, int cx, int cy, int w = 14, int h = 8)
        {
            Write($"map around {cx},{cy}: {why}");
            Spot me = Runner.Where(Buddy.Me);
            for (int y = cy - h; y <= cy + h; y++)
            {
                var s = new System.Text.StringBuilder("  | ");
                for (int x = cx - w; x <= cx + w; x++)
                {
                    if (!Grid.InBounds(x, y)) continue;
                    var t = Terraria.Main.tile[x, y];
                    s.Append(x >= me.X && x <= me.X + 1 && y <= me.Y && y > me.Y - 3 ? '@' : Grid.Solid(x, y) ? '#' : Grid.Platform(x, y) ? '=' : Grid.Lava(x, y) ? 'L' : t.HasTile ? ',' : '.');
                }
                Write(s + $"  {y}");
            }
        }
    }
}
