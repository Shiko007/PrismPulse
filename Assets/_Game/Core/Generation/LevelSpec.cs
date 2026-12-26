using System;
using System.Globalization;
using PrismPulse.Core.Light;

namespace PrismPulse.Core.Generation
{
    public enum LevelSymmetry : byte { None, Mirror, HalfTurn }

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
        /// <summary>Some crystal must need beams of different colours arriving from different sides.</summary>
        public bool RequireMixing;

        /// <summary>How often each PieceKind is tried when adding a piece.</summary>
        public int[] KindWeights = new int[12];
        /// <summary>Lamp colours to draw from. One colour means the level has a single colour.</summary>
        public LightColor[] LampColors = { LightColor.White };
        public int MinLamps = 1, MaxLamps = 1;
        public int MinTargets = 1, MaxTargets = 3;
        public int LampsTurnPercent;
        /// <summary>Everything except lamps, crystals and walls.</summary>
        public int MaxPieces = 14;
        public int MaxWalls = 3;
        public int MaxSockets;
        public LevelSymmetry Symmetry;

        /// <summary>Improvement steps per attempt, and how many positions rating a board may look at.</summary>
        public int Steps = 260;
        public int RateLimit = 1200;
        /// <summary>Total work in positions before the best result so far is returned.</summary>
        public int WorkLimit = 110000;

        /// <summary>The seed to use with <see cref="ForDaily"/>, so everyone gets the same puzzle that day.</summary>
        public static ulong DailySeed(DateTime utcDate) =>
            Rng.Hash((ulong)(utcDate.Year * 10000 + utcDate.Month * 100 + utcDate.Day) ^ 0x5052_4953_4D44_4159UL);

        /// <summary>The daily puzzle of a UTC date: a different optic every day of a ten-day cycle, medium to hard.</summary>
        public static LevelSpec ForDaily(DateTime utcDate)
        {
            int day = (int)(utcDate.Date - new DateTime(2025, 1, 1)).TotalDays;
            int turn = (day % 9 + 9) % 9;
            int[] themes = { 2, 6, 4, 8, 5, 7, 3, 9, 10 };
            int[] levels = { 34, 44, 40, 38, 48, 42, 46, 40, 50 };
            var spec = ForTheme(themes[turn], levels[turn], new Rng(DailySeed(utcDate)));
            spec.Id = "daily-" + utcDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            spec.Tag = "daily";
            return Quick(spec);
        }

        /// <summary>Endless mode: step 0, 1, 2... climbs in waves of six and changes its optic every step.</summary>
        public static LevelSpec ForEndless(int step)
        {
            if (step < 0) step = 0;
            int wave = step / 6, place = step % 6;
            int difficulty = Math.Min(30 + wave * 3 + place * 3 - (place == 5 ? 8 : 0), 62);
            var rng = new Rng(Rng.Hash((ulong)step + 77));
            int theme = step < 9 ? 2 + step : 2 + (step + wave) % 9;
            var spec = ForTheme(theme, difficulty, rng);
            spec.Id = "endless-" + step.ToString(CultureInfo.InvariantCulture);
            spec.Number = step + 1;
            spec.Tag = "endless";
            return Quick(spec);
        }

        private static LevelSpec Quick(LevelSpec spec)
        {
            spec.Chapter = 0;
            spec.Symmetry = LevelSymmetry.None;
            return spec;
        }

        /// <summary>A spec in the style of a chapter (1 to 10) for a wanted difficulty.</summary>
        public static LevelSpec ForTheme(int chapter, int difficulty, Rng rng)
        {
            var s = new LevelSpec { Chapter = chapter, Difficulty = difficulty };
            int size = Math.Min(4, difficulty / 14 + rng.Below(2));
            int[,] sizes = { { 5, 5 }, { 5, 6 }, { 5, 7 }, { 6, 7 }, { 6, 8 }, { 7, 8 }, { 7, 9 } };
            int pick = Math.Min(6, size + rng.Below(3));
            s.Width = sizes[pick, 0];
            s.Height = sizes[pick, 1];
            int area = s.Width * s.Height;
            s.MaxPieces = Math.Min(area * 2 / 5, 8 + difficulty / 7);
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
                    s.LampColors = new[] { one[rng.Below(one.Length)] };
                    s.MaxLamps = s.MaxTargets = difficulty < 24 ? 1 : 1 + rng.Below(difficulty > 32 ? 3 : 2);
                    s.MinLamps = s.MinTargets = s.MaxLamps;
                    s.Required = new[] { PieceKind.Mirror };
                    break;
                case 2:
                    s.LampColors = new[] { one[rng.Below(one.Length)] };
                    s.MaxLamps = 1 + rng.Below(difficulty > 34 ? 2 : 1);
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
                    Weight(s, PieceKind.FlatMirror, 26);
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
