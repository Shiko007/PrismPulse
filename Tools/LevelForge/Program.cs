using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            switch (args.Length == 0 ? "help" : args[0])
            {
                case "bench": Bench(int.Parse(args[1]), int.Parse(args[2]), int.Parse(args[3])); return 0;
                case "rough": Campaign.Rough(args[1]); return 0;
                default: Console.WriteLine("bench theme difficulty count"); return 0;
            }
        }

        private static void Bench(int theme, int difficulty, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var spec = LevelSpec.ForTheme(theme, difficulty, new Rng((ulong)i));
                var w = new Workshop(spec, (ulong)i);
                var t = Stopwatch.StartNew();
                var level = w.Run();
                double ms = t.Elapsed.TotalMilliseconds;
                if (level == null) { Console.WriteLine($"none {ms:0} ms"); continue; }
                var r = w.Rating;
                Console.WriteLine($"{ms,5:0}ms work {w.Work,6} fit {w.Fit,5} D {level.Difficulty:0.0} par {level.Par}/{r.Par} sol {r.Solutions} luck {r.LuckBits / 256.0:0.0} pos {r.Positions} traps {r.Traps} shared {r.Shared} used {r.Used} idle {r.Idle}");
                if (i < 3) { var sb = new StringBuilder(); LevelCodec.WriteBoard(level.Start, sb, "\n"); Console.WriteLine(string.Join("\n", sb.ToString().Split('\n').Select(row => string.Concat(row.Split(' ').Select(c => c.PadRight(6)))))); }
            }
        }
    }
}
