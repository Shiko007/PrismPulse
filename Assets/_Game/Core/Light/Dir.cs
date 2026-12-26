namespace PrismPulse.Core.Light
{
    /// <summary>
    /// The direction light travels, clockwise in 45 degree steps. North is towards row 0 (up on screen).
    /// </summary>
    public enum Dir : byte { N = 0, NE = 1, E = 2, SE = 3, S = 4, SW = 5, W = 6, NW = 7 }

    public static class DirExtensions
    {
        private static readonly int[] Dx = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private static readonly int[] Dy = { -1, -1, 0, 1, 1, 1, 0, -1 };

        public static int DCol(this Dir d) => Dx[(int)d];
        public static int DRow(this Dir d) => Dy[(int)d];
        public static Dir Opposite(this Dir d) => (Dir)(((int)d + 4) & 7);

        /// <summary>Turn clockwise by a number of 90 degree steps (may be negative).</summary>
        public static Dir Turn(this Dir d, int quarterTurns) => (Dir)(((int)d + quarterTurns * 2) & 7);
        public static bool IsDiagonal(this Dir d) => ((int)d & 1) == 1;
    }
}
