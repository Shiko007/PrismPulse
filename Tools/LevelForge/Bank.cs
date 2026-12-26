using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PrismPulse.Core.Generation;

namespace PrismPulse.LevelForge
{
    /// <summary>Looks for seeds that give good daily and endless puzzles fast.</summary>
    internal static class Bank
    {
        public static void Make(string file, int tries, int threads, bool hard, int only = 0)
        {
            var good = new List<(int theme, int want, int seed, int reached)>();
            Parallel.For(0, tries, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                int theme = only > 0 ? only : 3 + i % 8, want = hard ? 46 + i / 8 % 18 : 26 + i / 8 % 38, seed = i + (only > 0 ? 200001 : hard ? 100001 : 1);
                var w = new Workshop(SeedBank.Spec(theme, want, seed), (ulong)seed);
                var level = w.Run();
                if (level == null) return;
                var r = w.Rating;
                if (w.Work > 250000 || r.Idle > 0 || r.FreeCrystals > 0 || r.Solutions > 4 || r.Groups > 1 || r.Score < (hard ? 440 : 240)) return;
                if (w.Fit + Math.Abs(r.Score - want * 10) < -70) return;
                if (r.Par > 12) return;
                var report = Report.For(level);
                if (report.Passes < 8 || report.TapperPercent > 40) return;
                lock (good) good.Add((theme, want, seed, r.Score));
            });
            // The hard round, and rounds for one theme, add to what is there already.
            for (int i = 0; (hard || only > 0) && i < SeedBank.Count; i++) good.Add((SeedBank.Theme(i), SeedBank.Want(i), (int)SeedBank.Seed(i), SeedBank.Reached(i)));
            // Shuffled by seed so that neighbours in the list are not alike.
            var lines = good.OrderBy(g => Rng.Hash((ulong)g.seed)).Select(g => $"{g.theme * 1000 + g.want}, {g.seed}, {g.reached}").ToList();
            var sb = new StringBuilder("// Made by LevelForge bank. Do not edit.\nnamespace PrismPulse.Core.Generation\n{\n    internal static partial class SeedBank\n    {\n        private static readonly int[] Data =\n        {\n");
            for (int i = 0; i < lines.Count; i += 8) sb.Append("            ").Append(string.Join(", ", lines.Skip(i).Take(8))).Append(",\n");
            sb.Append("        };\n    }\n}\n");
            File.WriteAllText(file, sb.ToString());
            for (int t = 3; t <= 10; t++)
                Console.WriteLine($"theme {t}: " + string.Join(" ", Enumerable.Range(2, 6).Select(d => $"{d * 10}+:{good.Count(g => g.theme == t && g.reached / 100 == d)}")));
        }
    }
}
