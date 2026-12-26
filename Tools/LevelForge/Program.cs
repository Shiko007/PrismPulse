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
                case "pool": Campaign.Pool(args[1], int.Parse(args[2]), int.Parse(args[3]), int.Parse(args[4]), int.Parse(args[5])); return 0;
                case "pick": Campaign.Pick(args[1], args[2]); return 0;
                case "mix": Mix.Run(args[1], args[2], args[3]); return 0;
                case "start": Start.Run(args[1], int.Parse(args[2]), int.Parse(args[3])); return 0;
                case "tune": Tune(int.Parse(args[1]), int.Parse(args[2]), args.Length > 3 ? int.Parse(args[3]) : 24); return 0;
                case "quick": Quick(int.Parse(args[1])); return 0;
                case "hints": Hints(args[1]); return 0;
                case "bank": Bank.Make(args[1], int.Parse(args[2]), int.Parse(args[3]), args.Length > 4 && args[4] == "hard"); return 0;
                case "verify": return Verify.Run(args[1]);
                case "stats": Report.PrintCsv(args[1]); return 0;
                case "dump": Dump.Print(args[1], l => args.Length < 3 || args.Skip(2).Contains(l.Number.ToString())); return 0;
                default: Console.WriteLine(
@"pool FOLDER CHAPTER PER_LEVEL ROUND THREADS   make candidates (appends to FOLDER/poolNN.txt)
pick FOLDER OUTPUT                            choose 36 per chapter into OUTPUT/chapterNN.txt
mix LEVELS OUTPUT TABLE                       deal the picked levels out again, ideas mixed
start LEVELS TRIES THREADS                     make chapters 1 to 5 again, simple and slow
verify LEVELS                                 check all levels, print the table for docs/LEVELS.md
bank FILE TRIES THREADS [hard]                  find seeds for daily and endless, write SeedBankData.cs
stats LEVELS                                  one csv line per level
dump FILE [numbers]                           light paths for draw.py
hints LEVELS | quick COUNT | bench THEME DIFFICULTY COUNT | tune STEPS WORK [COUNT]   measurements"); return 0;
            }
        }

        // What a phone would make: daily and endless puzzles, one thread.
        private static void Quick(int count)
        {
            var rater = new LevelRater();
            for (int mode = 0; mode < 2; mode++)
            {
                var times = new System.Collections.Generic.List<double>();
                var gaps = new System.Collections.Generic.List<double>();
                for (int i = 0; i < count; i++)
                {
                    var date = new DateTime(2026, 12, 26).AddDays(i);
                    var spec = mode == 0 ? LevelSpec.ForDaily(date) : LevelSpec.ForEndless(i);
                    var t = Stopwatch.StartNew();
                    var level = LevelGenerator.Generate(spec, mode == 0 ? LevelSpec.DailySeed(date) : (ulong)i);
                    double ms = t.Elapsed.TotalMilliseconds;
                    times.Add(ms);
                    var r = rater.Rate(level.Start, 100000);
                    gaps.Add(Math.Abs(level.Difficulty - spec.Difficulty));
                    Console.WriteLine($"{level.Id} {ms:0}ms want {spec.Difficulty} got {level.Difficulty:0.0} par {level.Par} sol {r.Solutions} idle {r.Idle} follower {r.FollowerSolves} {spec.Layout} {level.Start.Width}x{level.Start.Height}");
                    level.Number = i;
                    System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "quick.txt"), LevelCodec.Write(level) + "\n");
                }
                times.Sort(); gaps.Sort();
                Console.WriteLine($"median {times[count / 2]:0} ms, worst {times[count - 1]:0} ms; difficulty off by median {gaps[count / 2]:0.0}, worst {gaps[count - 1]:0.0}");
            }
        }

        // How long a hint takes from messed-up positions.
        private static void Hints(string folder)
        {
            var solver = new LevelSolver();
            var rng = new Rng(4);
            var all = new System.Collections.Generic.List<(double ms, int effort, string id, bool ok, bool proven)>();
            for (int c = 1; c <= 10; c++)
                foreach (var l in LevelCodec.ReadAll(System.IO.File.ReadAllText(System.IO.Path.Combine(folder, $"chapter{c:00}.txt"))))
                    for (int k = 0; k < 4; k++)
                    {
                        var b = l.Start.Clone();
                        for (int n = 0; n < 40 * k; n++)
                        {
                            int i = rng.Below(b.Count), j = rng.Below(b.Count);
                            if (b.CanTurn(i)) b.Turn(i, 1);
                            if (b.CanCarry(i) && b.Sockets[j]) b.Swap(i, j);
                        }
                        var t = Stopwatch.StartNew();
                        var m = solver.Solve(b);
                        all.Add((t.Elapsed.TotalMilliseconds, solver.Effort, l.Id, m != null, solver.Proven));
                    }
            all.Sort();
            Console.WriteLine($"hints: median {all[all.Count / 2].ms:0.00} ms, 95% {all[all.Count * 95 / 100].ms:0.0} ms, worst {all[^1].ms:0} ms ({all[^1].id}, {all[^1].effort}), none found {all.Count(a => !a.ok)}, unproven {all.Count(a => !a.proven)}");
        }

        // Average fit for a number of improvement steps with the same total work.
        private static void Tune(int steps, int work, int count)
        {
            for (int c = 1; c <= 10; c++)
            {
                var fits = new int[count];
                int chapter = c;
                System.Threading.Tasks.Parallel.For(0, count, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 7 }, i =>
                {
                    int want = Campaign.Curve(chapter, 4 + i * 31 / count);
                    var spec = LevelSpec.ForTheme(chapter, want, new Rng((ulong)i));
                    spec.Steps = steps; spec.WorkLimit = work; spec.RateLimit = 1500 + want * want * 4;
                    spec.GoodEnough = -20;
                    var w = new Workshop(spec, (ulong)i);
                    fits[i] = w.Run() == null ? -1500 : w.Fit; if (w.Terms != null) lock (fits) Console.WriteLine($"{chapter} {want} {spec.Layout} {spec.Symmetry} {spec.Width}x{spec.Height} fit {w.Fit} : D{w.Terms[0]} miss{w.Terms[1]} par{w.Terms[3]} sol{w.Terms[4]} idle{w.Terms[5]} clut{w.Terms[6]} lit{w.Terms[7]} free{w.Terms[8]} lamps{w.Terms[9]} busy{w.Terms[10]} sh{w.Terms[11]}"); else lock (fits) Console.WriteLine($"{chapter} {want} {spec.Layout} {spec.Symmetry} {spec.Width}x{spec.Height} NONE");
                });
                Console.Write($"{c}:{fits.Average():0} ({fits.Count(f => f > -100)})  ");
            }
            Console.WriteLine();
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
