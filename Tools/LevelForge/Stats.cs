using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PrismPulse.Core.Board;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    /// <summary>What different simulated players make of a level.</summary>
    internal sealed class Report
    {
        public LevelData Level;
        public LevelRating Rating;
        /// <summary>Median passes of the human-like player (cap 2000).</summary>
        public int Passes;
        /// <summary>Share of random tappers who solve it within 20 x par actions on lit pieces, in percent.</summary>
        public int TapperPercent;

        public static Report For(LevelData level)
        {
            var rater = new LevelRater();
            var r = new Report { Level = level, Rating = rater.Rate(level.Start, 400000) };
            var rng = new Rng(99);
            r.Passes = Enumerable.Range(0, 21).Select(_ => rater.Passes(level.Start, rng, 2000)).OrderBy(x => x).ElementAt(10);
            r.TapperPercent = Enumerable.Range(0, 50).Count(_ => Tap(level, rng)) * 2;
            return r;
        }

        private static bool Tap(LevelData level, Rng rng)
        {
            var s = new PuzzleSession(level);
            var lit = new System.Collections.Generic.List<Move>();
            for (int n = level.Par * 20; n > 0; n--)
            {
                lit.Clear();
                var b = s.Board;
                for (int i = 0; i < b.Count; i++)
                {
                    if (b.CanTurn(i) && (s.Light.Arriving[i] != LightColor.None || b.Cells[i].Kind == PieceKind.Source)) lit.Add(Move.Turn(i));
                    if (b.CanCarry(i)) { int to = rng.Below(b.Count); if (to != i && b.Sockets[to]) lit.Add(Move.Carry(i, to)); }
                }
                if (lit.Count == 0) return false;
                s.TryMove(lit[rng.Below(lit.Count)]);
                if (s.Solved) return true;
            }
            return false;
        }

        public static Report[] ForFolder(string folder)
        {
            var levels = Enumerable.Range(1, 10).Select(c => Path.Combine(folder, $"chapter{c:00}.txt")).Where(File.Exists)
                .SelectMany(f => LevelCodec.ReadAll(File.ReadAllText(f))).ToArray();
            var reports = new Report[levels.Length];
            Parallel.For(0, levels.Length, new ParallelOptions { MaxDegreeOfParallelism = 7 }, i => reports[i] = For(levels[i]));
            return reports;
        }

        public static void PrintCsv(string folder)
        {
            Console.WriteLine("id,D,par,luck,positions,sensible,traps,shared,groups,solutions,idle,passes,tapper,size,needsCarry,follower");
            foreach (var r in ForFolder(folder))
                Console.WriteLine(FormattableString.Invariant($"{r.Level.Id},{r.Rating.Difficulty},{r.Level.Par},{r.Rating.LuckBits / 256.0:0.0},{r.Rating.Positions},{r.Rating.Sensible},{r.Rating.Traps},{r.Rating.Shared},{r.Rating.Groups},{r.Rating.Solutions},{r.Rating.Idle},{r.Passes},{r.TapperPercent},{r.Level.Start.Width}x{r.Level.Start.Height},{r.Rating.NeedsCarry},{r.Rating.FollowerSolves}"));
        }
    }
}
