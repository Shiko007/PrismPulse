using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    internal static class Campaign
    {
        public static int Curve(int chapter, int number)
        {
            int teach = chapter == 1 ? 4 : 2;
            double t = (number - teach - 1) / (double)(35 - teach);
            double lo = 18 + 2.6 * (chapter - 1), hi = 34 + 5.5 * (chapter - 1);
            double d = lo + (hi - lo) * t + new[] { 0, 1.5, 3, 4, 5, -5 }[(number - 1) % 6] * 0.8;
            return (int)Math.Round(Math.Max(lo, d));
        }

        public static void Rough(string folder)
        {
            for (int c = 1; c <= 10; c++)
            {
                var levels = Teaching.For(c);
                int first = levels.Count + 1;
                var made = new LevelData[36 - levels.Count];
                int chapter = c;
                Parallel.For(0, made.Length, new ParallelOptions { MaxDegreeOfParallelism = 7 }, i =>
                {
                    LevelData best = null; int fit = int.MinValue;
                    for (int k = 0; k < 6; k++)
                    {
                        ulong seed = (ulong)(chapter * 100000 + i * 100 + k);
                        var spec = LevelSpec.ForTheme(chapter, Curve(chapter, first + i), new Rng(seed));
                        var w = new Workshop(spec, seed);
                        var level = w.Run();
                        if (level != null && w.Fit > fit) { best = level; fit = w.Fit; }
                    }
                    made[i] = best ?? throw new Exception($"nothing for {chapter}-{first + i}");
                });
                levels.AddRange(made);
                for (int i = 0; i < 36; i++) { levels[i].Number = i + 1; levels[i].Id = $"c{c:00}-{i + 1:000}"; }
                levels[35].Tag = "finale";
                File.WriteAllText(Path.Combine(folder, $"chapter{c:00}.txt"), string.Concat(levels.Select(l => LevelCodec.Write(l) + "\n")));
                Console.WriteLine($"{c}: " + string.Join(" ", levels.Select(l => $"{l.Difficulty:0}")));
            }
        }
    }
}
