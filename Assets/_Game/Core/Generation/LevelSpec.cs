using System;
using System.Globalization;
using PrismPulse.Core.Light;

namespace PrismPulse.Core.Generation
{
    public enum LevelSymmetry : byte { None, Mirror, HalfTurn }

    /// <summary>Pattern of cells where things may stand.</summary>
    public enum LevelLayout : byte { Free, Lattice, Checker, Columns, Rows, Diamond, Hourglass, Frame, Cross }

    /// <summary>What a level should be like. The generator treats it as a wish list with a few hard rules.</summary>
    public sealed class LevelSpec
    {
        public string Id = "level";
        public int Chapter;
        public int Number;
        public string Tag = "";

        public int Width = 5;
        public int Height = 7;
        /// <summary>Wanted difficulty, 0 to 100.</summary>
        public int Difficulty = 40;
        public int MinPar = 4;
        public int MaxPar = 10;

        /// <summary>Kinds that every solution must use.</summary>
        public PieceKind[] Required = new PieceKind[0];
        /// <summary>At least <see cref="MinExtraKinds"/> of these must also be used by every solution.</summary>
        public PieceKind[] ExtraKinds = new PieceKind[0];
        public int MinExtraKinds;
        public bool RequireCarry;
        /// <summary>For the first levels: following the light may be enough.</summary>
        public bool Plain;
        /// <summary>Some crystal must need beams of different colours arriving from different sides.</summary>
        public bool RequireMixing;

        /// <summary>How often each PieceKind is tried when adding a piece.</summary>
        public int[] KindWeights = new int[12];
        /// <summary>Lamp colours to draw from. One colour means the level has a single colour.</summary>
        public LightColor[] LampColors = { LightColor.White };
        public int MinLamps = 1, MaxLamps = 1;
        /// <summary>No crystal wants a mixture that no lamp has (before mixing is taught).</summary>
        public bool PureColors;
        public int MinTargets = 1, MaxTargets = 3;
        public int LampsTurnPercent;
        /// <summary>Everything except lamps, crystals and walls.</summary>
        public int MaxPieces = 14;
        public int MaxWalls = 3;
        public int MaxSockets;
        public LevelSymmetry Symmetry;
        public LevelLayout Layout;

        /// <summary>Improvement steps per attempt, and how many positions rating a board may look at.</summary>
        public int Steps = 260;
        public int RateLimit = 1200;
        /// <summary>Total work in positions before the best result so far is returned.</summary>
        public int WorkLimit = 110000;
        /// <summary>The work is shared by at least this many fresh starts.</summary>
        public int Attempts = 2;
        /// <summary>Stop trying again once the fit is this good (0 is about perfect).</summary>
        public int GoodEnough = -120;

        /// <summary>The seed to use with <see cref="ForDaily"/>, so everyone gets the same puzzle that day.</summary>
        public static ulong DailySeed(DateTime utcDate) =>
            Rng.Hash((ulong)(utcDate.Year * 10000 + utcDate.Month * 100 + utcDate.Day) ^ 0x5052_4953_4D44_4159UL);

        /// <summary>
        /// The daily puzzle of a UTC date: a different optic every day of a nine-day round, medium to hard.
        /// Any seed gives the same board; use <see cref="DailySeed"/> all the same.
        /// </summary>
        public static LevelSpec ForDaily(DateTime utcDate)
        {
            int day = (int)(utcDate.Date - new DateTime(2025, 1, 1)).TotalDays;
            int round = day / 9, place = day % 9;
            if (place < 0) { place += 9; round--; }
            int[] themes = { 2, 6, 4, 8, 5, 7, 3, 9, 10 };
            var good = SeedBank.Find(themes[place], 36, 60);
            int pick = good.Length == 0 ? -1 : good[(round % good.Length + good.Length) % good.Length];
            var spec = pick >= 0 ? SeedBank.Spec(pick) : Quick(ForTheme(themes[place], 40, new Rng(DailySeed(utcDate))));
            if (pick >= 0) spec.Recipes = new[] { pick };
            spec.Id = "daily-" + utcDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            spec.Tag = "daily";
            return spec;
        }

        /// <summary>Endless mode: step 0, 1, 2... climbs in waves of six and changes its optic every step.</summary>
        public static LevelSpec ForEndless(int step)
        {
            if (step < 0) step = 0;
            int wave = step / 6, place = step % 6;
            int difficulty = Math.Min(28 + wave * 3 + place * 2 - (place == 5 ? 6 : 0), 62 - (place == 5 ? 6 : 0));
            int theme = 2 + (step < 9 ? step : (step + step / 9 * 2) % 9);
            var spec = Quick(ForTheme(theme, difficulty, new Rng(Rng.Hash((ulong)step + 77))));
            for (int slack = 3; slack <= 24 && (spec.Recipes == null || spec.Recipes.Length < 20); slack += 3)
                spec.Recipes = SeedBank.Find(theme, difficulty - slack, difficulty + Math.Min(slack, 6));
            spec.Id = "endless-" + step.ToString(CultureInfo.InvariantCulture);
            spec.Number = step + 1;
            spec.Tag = "endless";
            return spec;
        }

        /// <summary>Limits the work to what a phone does in well under a second.</summary>
        internal static LevelSpec Quick(LevelSpec spec)
        {
            spec.Chapter = 0;
            // Very regular patterns need a longer search than a phone should do.
            if (spec.Layout == LevelLayout.Columns || spec.Layout == LevelLayout.Rows) spec.Layout = LevelLayout.Free;
            spec.Steps = 900;
            spec.RateLimit = 2500;
            spec.WorkLimit = 260000;
            spec.Attempts = 1;
            spec.GoodEnough = -60;
            return spec;
        }

        /// <summary>Tried and tested seeds to choose from (indices into <see cref="SeedBank"/>), or null.</summary>
        internal int[] Recipes;

        /// <summary>A spec in the style of a chapter (1 to 10) for a wanted difficulty.</summary>
        public static LevelSpec ForTheme(int chapter, int difficulty, Rng rng)
        {
            var s = new LevelSpec { Chapter = chapter, Difficulty = difficulty };
            s.Layout = (LevelLayout)rng.Below(9);
            int[,] sizes = { { 5, 5 }, { 5, 6 }, { 5, 7 }, { 6, 6 }, { 6, 7 }, { 7, 7 }, { 6, 8 }, { 7, 8 }, { 7, 9 } };
            int pick = Math.Min(8, Math.Min(5, difficulty / 12) + rng.Below(4));
            s.Width = sizes[pick, 0];
            s.Height = sizes[pick, 1];
            switch (s.Layout)
            {
                // Patterns that need room, and a middle row and column.
                case LevelLayout.Lattice: case LevelLayout.Diamond:
                    s.Width = 7;
                    s.Height = pick < 5 ? 7 : 9;
                    break;
                case LevelLayout.Checker: case LevelLayout.Cross: case LevelLayout.Hourglass: case LevelLayout.Columns: case LevelLayout.Rows:
                    s.Width = pick < 3 ? 5 : 7;
                    s.Height = Math.Max(s.Width, s.Height | 1);
                    break;
            }
            s.Symmetry = rng.Chance(55) ? chapter == 8 || rng.Chance(35) ? LevelSymmetry.HalfTurn : LevelSymmetry.Mirror : LevelSymmetry.None;
            int area = s.Width * s.Height;
            s.MaxPieces = Math.Min(area * 45 / 100, chapter == 1 ? 10 + difficulty / 3 : 9 + difficulty / 5);
            s.MaxWalls = 1 + rng.Below(4);
            s.MaxPar = 6 + difficulty / 10;
            s.MinPar = difficulty >= 45 ? 6 : difficulty >= 30 ? 5 : 4;

            var red = LightColor.Red;
            var green = LightColor.Green;
            var blue = LightColor.Blue;
            var white = LightColor.White;
            var one = new[] { white, LightColor.Cyan, LightColor.Yellow, LightColor.Magenta, green, red, blue };
            var primaries = new[] { red, green, blue };
            var rich = new[] { white, white, LightColor.Yellow, LightColor.Magenta, LightColor.Cyan };
            Weight(s, PieceKind.Mirror, 60);
            Weight(s, PieceKind.Wall, 8);

            switch (chapter)
            {
                case 1:
                    // One lamp first; later two or three, each crystal with its own lamp's colour.
                    s.LampColors = difficulty >= 26 && rng.Chance(75) ? primaries : new[] { one[rng.Below(one.Length)] };
                    s.MaxLamps = s.MaxTargets = difficulty < 24 ? 1 : 2 + rng.Below(difficulty > 32 ? 2 : 1);
                    s.MinLamps = s.MinTargets = s.MaxLamps;
                    s.PureColors = true;
                    s.Required = new[] { PieceKind.Mirror };
                    break;
                case 2:
                    s.LampColors = new[] { one[rng.Below(one.Length)] };
                    s.MaxLamps = 1 + rng.Below(difficulty > 30 ? 2 : 1);
                    s.PureColors = true;
                    if (s.MaxLamps > 1 && rng.Chance(60)) s.LampColors = primaries;
                    s.MinTargets = 2;
                    s.MaxTargets = 3 + rng.Below(2);
                    s.Required = new[] { PieceKind.Splitter };
                    Weight(s, PieceKind.Splitter, 30);
                    break;
                case 3:
                    s.LampColors = primaries;
                    s.MinLamps = 2;
                    s.MaxLamps = 2 + rng.Below(2);
                    s.MinTargets = 1 + rng.Below(2);
                    s.MaxTargets = 3;
                    s.RequireMixing = true;
                    s.LampsTurnPercent = 45;
                    Weight(s, PieceKind.Splitter, 22);
                    break;
                case 4:
                    s.LampColors = rich;
                    s.MaxLamps = 2;
                    s.MinTargets = 2;
                    s.MaxTargets = 4;
                    s.LampsTurnPercent = 20;
                    s.Required = new[] { PieceKind.Filter };
                    Weight(s, PieceKind.Filter, 30);
                    Weight(s, PieceKind.Splitter, 26);
                    break;
                case 5:
                    s.LampColors = rng.Chance(50) ? primaries : rich;
                    s.MinLamps = 1 + rng.Below(2);
                    s.MaxLamps = 2;
                    s.MinTargets = 2;
                    s.MaxTargets = 3;
                    s.RequireCarry = true;
                    s.MaxSockets = 3 + Math.Min(4, difficulty / 15);
                    Weight(s, PieceKind.Filter, 20);
                    Weight(s, PieceKind.Splitter, 24);
                    break;
                case 6:
                    Optic(s, PieceKind.Prism, rich, rng);
                    break;
                case 7:
                    Optic(s, PieceKind.Dichroic, rich, rng);
                    break;
                case 8:
                    Optic(s, PieceKind.Wedge, rng.Chance(60) ? rich : primaries, rng);
                    Weight(s, PieceKind.FlatMirror, 34);
                    Weight(s, PieceKind.Mirror, 40);
                    break;
                case 9:
                    Optic(s, PieceKind.Fiber, rng.Chance(50) ? rich : primaries, rng);
                    break;
                default:
                {
                    Optic(s, PieceKind.Splitter, rich, rng);
                    s.Required = new PieceKind[0];
                    s.ExtraKinds = new[] { PieceKind.Prism, PieceKind.Dichroic, PieceKind.Wedge, PieceKind.Fiber };
                    s.MinExtraKinds = difficulty > 58 ? 3 : 2;
                    s.MaxLamps = 3;
                    foreach (var k in s.ExtraKinds) Weight(s, k, 22);
                    Weight(s, PieceKind.FlatMirror, 8);
                    break;
                }
            }
            return s;
        }

        private static void Optic(LevelSpec s, PieceKind kind, LightColor[] lamps, Rng rng)
        {
            s.LampColors = lamps;
            s.MinLamps = 1;
            s.MaxLamps = 2 + rng.Below(2);
            s.MinTargets = 2;
            s.MaxTargets = 4;
            s.LampsTurnPercent = 15;
            s.Required = new[] { kind };
            Weight(s, PieceKind.Splitter, 14);
            Weight(s, PieceKind.Filter, 10);
            if (s.Chapter > 6) Weight(s, PieceKind.Prism, 8);
            if (s.Chapter > 7) Weight(s, PieceKind.Dichroic, 8);
            Weight(s, kind, 40);
            if (rng.Chance(45))
            {
                s.RequireCarry = true;
                s.MaxSockets = 3 + rng.Below(3);
            }
        }

        private static void Weight(LevelSpec s, PieceKind kind, int weight) => s.KindWeights[(int)kind] = weight;
    }
}
