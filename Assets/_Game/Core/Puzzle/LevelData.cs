using PrismPulse.Core.Board;

namespace PrismPulse.Core.Puzzle
{
    public enum MoveKind : byte { Turn, Carry }

    /// <summary>One player action: a clockwise quarter turn, or a piece carried between sockets (swapping if occupied).</summary>
    public readonly struct Move
    {
        public readonly MoveKind Kind;
        public readonly int From;
        public readonly int To;
        private Move(MoveKind kind, int from, int to) { Kind = kind; From = from; To = to; }
        public static Move Turn(int cell) => new Move(MoveKind.Turn, cell, cell);
        public static Move Carry(int from, int to) => new Move(MoveKind.Carry, from, to);
        public override string ToString() => Kind == MoveKind.Turn ? $"turn {From}" : $"carry {From}>{To}";
    }

    /// <summary>A finished puzzle. Never change Start; clone it.</summary>
    public sealed class LevelData
    {
        /// <summary>Stable id used in saves, such as "c03-012" or "daily-20261226".</summary>
        public string Id;
        /// <summary>1-based chapter, 0 for daily and endless puzzles.</summary>
        public int Chapter;
        /// <summary>1-based place in the chapter.</summary>
        public int Number;
        public BoardState Start;
        /// <summary>Moves of the best known solution, always equal to Solution.Length.</summary>
        public int Par;
        public Move[] Solution;
        /// <summary>0 (trivial) to 100.</summary>
        public float Difficulty;
        /// <summary>Teaching or landmark tag, such as "teach:prism" or "finale". Empty for most levels.</summary>
        public string Tag = "";
    }
}
