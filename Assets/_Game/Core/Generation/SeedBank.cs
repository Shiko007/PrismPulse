using System.Collections.Generic;

namespace PrismPulse.Core.Generation
{
    /// <summary>
    /// Seeds for daily and endless puzzles that were tried by "LevelForge bank" and made good boards within the
    /// work limit of a phone. Make it again whenever the generator, the rating or LevelSpec.Quick changes.
    /// </summary>
    internal static partial class SeedBank
    {
        // Three numbers each: theme * 1000 + wanted difficulty, seed, reached difficulty * 10.
        public static int Count => Data.Length / 3;
        public static int Theme(int recipe) => Data[recipe * 3] / 1000;
        public static int Want(int recipe) => Data[recipe * 3] % 1000;
        public static ulong Seed(int recipe) => (ulong)Data[recipe * 3 + 1];
        public static int Reached(int recipe) => Data[recipe * 3 + 2];

        public static LevelSpec Spec(int recipe) => Spec(Theme(recipe), Data[recipe * 3] % 1000, Data[recipe * 3 + 1]);
        public static LevelSpec Spec(int theme, int difficulty, int seed) =>
            LevelSpec.Quick(LevelSpec.ForTheme(theme, difficulty, new Rng((ulong)seed)));

        /// <summary>Recipes of a theme whose level came out between two difficulties.</summary>
        public static int[] Find(int theme, int low, int high)
        {
            var found = new List<int>();
            for (int i = 0; i < Count; i++)
                if (Theme(i) == theme && Reached(i) >= low * 10 && Reached(i) <= high * 10) found.Add(i);
            return found.ToArray();
        }
    }
}
