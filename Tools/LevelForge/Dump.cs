using System;
using System.IO;
using System.Linq;
using System.Text;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    /// <summary>Light paths of levels as plain text, for draw.py.</summary>
    internal static class Dump
    {
        public static void Print(string file, Func<LevelData, bool> pick)
        {
            foreach (var l in LevelCodec.ReadAll(File.ReadAllText(file)).Where(pick))
            {
                var solved = l.Start.Clone();
                foreach (var m in l.Solution) if (m.Kind == MoveKind.Turn) solved.Turn(m.From, 1); else solved.Swap(m.From, m.To);
                Console.WriteLine($"{l.Id}|{l.Difficulty:0.0}|{l.Par}|{l.Tag}|{l.Start.Width}|{l.Start.Height}|{Side(l.Start)}|{Side(solved)}");
            }
        }

        private static string Side(BoardState b)
        {
            var map = new LightMap();
            new LightTracer().Trace(b, map);
            var sb = new StringBuilder();
            LevelCodec.WriteBoard(b, sb, " ");
            sb.Append(';');
            for (int k = 0; k < map.Out.Length; k++) if (map.Out[k] != LightColor.None) sb.Append($"{k >> 3},{k & 7},{(int)map.Out[k]} ");
            return sb.ToString();
        }
    }
}
