using System;
using System.Collections.Generic;
using System.Linq;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    /// <summary>Checks every shipped level and prints the table for docs/LEVELS.md.</summary>
    internal static class Verify
    {
        public static int Run(string folder)
        {
            var reports = Report.ForFolder(folder);
            var solver = new LevelSolver();
            var problems = new List<string>();
            var ids = new HashSet<string>();
            int known = 0;
            foreach (var r in reports)
            {
                var l = r.Level;
                void Check(bool ok, string what) { if (!ok) problems.Add(l.Id + ": " + what); }
                bool lesson = l.Tag.StartsWith("teach:", StringComparison.Ordinal);
                Check(ids.Add(l.Id), "id used twice");
                var s = new PuzzleSession(l);
                Check(!s.Solved, "starts solved");
                Check(l.Solution.All(s.TryMove) && s.Solved && s.Moves == l.Par, "stored solution does not solve it at par");
                var best = solver.Solve(l.Start);
                Check(best != null && solver.Proven && best.Length == l.Par, "par is not the shortest");
                Check(r.Rating.Complete, "too big to rate");
                int ideas = Ideas(r.Rating), shown = Shown(l);
                if (lesson) known |= shown | ideas;
                Check((shown & ~known) == 0, "shows a piece before its lesson");
                Check(ideas != 0, "needs no idea");
                if (lesson) continue;
                Check(l.Chapter == 1 && l.Number <= 10 || !r.Rating.FollowerSolves, "the beam follower solves it");
                Check(l.Par >= (l.Chapter > 1 ? 4 : l.Number <= 6 ? 2 : 3), "par too low");
                Check(l.Chapter <= 3 || r.Passes >= (l.Chapter <= 5 ? 5 : 8), "guessed too quickly");
                Check(Math.Abs(l.Difficulty - r.Rating.Difficulty) < 0.06f, "stored difficulty is out of date");
            }

            Console.WriteLine("| Ch | Ideas needed | Difficulty first 6 / last 6 | Par min-median-max | Follower solves | Passes median (first 12 / last 12) | Random taps solve | One solution | Need a carry | Boards |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var g in reports.GroupBy(r => r.Level.Chapter))
            {
                var real = g.Where(r => !r.Level.Tag.StartsWith("teach:", StringComparison.Ordinal)).ToArray();
                int n = real.Length;
                int Median(IEnumerable<int> v) { var a = v.OrderBy(x => x).ToArray(); return a[a.Length / 2]; }
                double Mean(IEnumerable<Report> v) => v.Average(r => r.Level.Difficulty);
                Console.WriteLine($"| {g.Key} | {string.Join(" ", new[] { 1, 3, 4, 5, 6, 7, 8, 9 }.Select(i => real.Count(r => (Ideas(r.Rating) & 1 << i) != 0)))} | {Mean(real.Take(6)):0} / {Mean(real.Skip(n - 6)):0} | {real.Min(r => r.Level.Par)}-{Median(real.Select(r => r.Level.Par))}-{real.Max(r => r.Level.Par)} " +
                    $"| {real.Count(r => r.Rating.FollowerSolves)} of {n} | {Median(real.Take(12).Select(r => r.Passes))} / {Median(real.Skip(n - 12).Select(r => r.Passes))} " +
                    $"| {real.Average(r => r.TapperPercent):0}% | {real.Count(r => r.Rating.Solutions == 1) * 100 / n}% | {real.Count(r => r.Rating.NeedsCarry) * 100 / n}% " +
                    $"| {real.Select(r => r.Level.Start.Width + "x" + r.Level.Start.Height).Distinct().Count()} sizes |");
            }
            foreach (var p in problems) Console.WriteLine("PROBLEM " + p);
            Console.WriteLine($"{reports.Length} levels, {problems.Count} problems");
            return problems.Count == 0 ? 0 : 1;
        }

        /// <summary>The ideas a player sees on the board, with the same numbers.</summary>
        private static int Shown(LevelData l)
        {
            int shown = 0;
            foreach (var c in l.Start.Cells)
                shown |= c.Kind switch
                {
                    PieceKind.Mirror => 1 << 1, PieceKind.Filter => 1 << 4, PieceKind.Prism => 1 << 6, PieceKind.Dichroic => 1 << 7,
                    PieceKind.Wedge => 1 << 8, PieceKind.FlatMirror => 1 << 8, PieceKind.Fiber => 1 << 9, _ => 0
                };
            if (l.Start.Sockets.Any(x => x)) shown |= 1 << 5;
            if (l.Start.Cells.Any(c => c.Kind == PieceKind.Source && c.CanTurn)) shown |= 1 << 3;
            return shown;
        }

        /// <summary>The ideas a solution cannot do without, as bits numbered like LevelSpec.ForTheme.</summary>
        private static int Ideas(LevelRating r)
        {
            int ideas = 0;
            void Add(PieceKind k, int idea) { if ((r.NeededKinds & 1 << (int)k) != 0) ideas |= 1 << idea; }
            Add(PieceKind.Mirror, 1); Add(PieceKind.Filter, 4); Add(PieceKind.Prism, 6);
            Add(PieceKind.Dichroic, 7); Add(PieceKind.Wedge, 8); Add(PieceKind.Fiber, 9);
            if (r.NeedsMixing) ideas |= 1 << 3;
            if (r.NeedsCarry) ideas |= 1 << 5;
            return ideas;
        }
    }
}
