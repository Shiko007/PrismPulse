using System.Collections.Generic;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    /// <summary>Hand-made lessons. Each shows one idea and little else. Format: see LevelCodec.</summary>
    internal static class Teaching
    {
        private static readonly string[][] Lessons =
        {
            new[] { "1", "turn",          ". . Tw . .   . . . . .     . . . . .     L1w . M1* . .   . . . . ." },
            new[] { "1", "mirror",        ". . . Tw .   . . . . .     . M1* . M1* . . . . . .       . L0w . . ." },
            new[] { "1", "path",          ". . M1* . M0* . . . . .    M1* . M1* . . . . . . Tw     L0w . . . ." },
            new[] { "1", "choice",        "M1* . Tw # M0* . . . . .   M0* . M0* . M1* . . . . .    . . L0w . ." },
            new[] { "2", "splitter",      ". . Tw . .   . . . . .     L1w . S1* . Tw . . . . .     . . . . ." },
            new[] { "2", "branches",      ". M1* . . Tw . . . . .     . S1* . M0* . . . . . .      . L0w . Tw ." },
            new[] { "3", "mixing",        ". . . . .    . . . . .     L1r . Tm . M0* . . . . .     . . . . L0b" },
            new[] { "3", "lamp",          ". . . . .    L0g* . . M0* . . . . . .   L1r . . Ty .    . . . . ." },
            new[] { "4", "filter",        ". . M1* . M1* . . Gr . .   L1w . M1* . Tr . . Gb . .    . . M1* . M0*" },
            new[] { "4", "filter-mix",    ". . . . .    L1w S0* Gr M0* . . Gg . . . . M0* . Ty .   . . . . ." },
            new[] { "5", "carry",         ". . . Tw .   . M0_ . . .   . . . . .     L1w . . _ .     . . . . ." },
            new[] { "5", "swap",          "L1w . . M0_ . . Tw . . .   . . . . .     . M0* . M1_ .   . . . . ." },
            new[] { "6", "prism",         ". . Tg . .   . . . . .     Tr . P3* . Tb . . . . .      . . L0w . ." },
            new[] { "6", "prism-join",    ". . L2g . L2b . . . . .    L1r . P3* . M1* . . . . .    . . Tw . ." },
            new[] { "7", "dichroic",      ". . Tr . .   . . . . .     L1y . D1r* . Tg . . . . .    . . . . ." },
            new[] { "7", "dichroic-chain", ". Tr . . .  . . . . .     L1w D1r* . D0g* Tb . . . . . . . . Tg ." },
            new[] { "8", "wedge",         ". . . . Tw   . . . . .     . . . . .     . B3* . . .     . L0w . . ." },
            new[] { "8", "diagonal",      ". . . . .    . . I1* . .   . . . . .     B3* . . . Tw    L0w . . . ." },
            new[] { "9", "fiber",         ". . . . Tw   . . . . .     . . . # .     L1w . O2&1* # O0&1 . . . # ." },
            new[] { "9", "fiber-ends",    ". . . . .    O1&1* Tw . M0* . . . # . . . . # O3&1* .   L0w . # . ." },
            new[] { "10", "spectrum",     "Tr . Tg . Tb . . . . .     M0* . P3* . M1* . . . . .    . . L0w . ." },
            new[] { "10", "journey",      "M1* . O3&1 . Tb . . . . .  D1g* . B0* . O0&1 . . . . .  L0c . . . Tg" },
        };

        public static List<LevelData> For(int chapter)
        {
            var list = new List<LevelData>();
            var solver = new LevelSolver();
            var rater = new LevelRater();
            foreach (var l in Lessons)
            {
                if (l[0] != chapter.ToString()) continue;
                var board = LevelCodec.ReadBoard(5, 5, l[2]);
                var solution = solver.Solve(board);
                if (solution == null || solution.Length == 0) throw new System.Exception("Lesson " + l[1] + " is broken");
                list.Add(new LevelData
                {
                    Chapter = chapter, Tag = "teach:" + l[1], Start = board, Solution = solution, Par = solution.Length,
                    Difficulty = System.Math.Min(10, rater.Rate(board, 100000).Difficulty)
                });
            }
            return list;
        }
    }
}
