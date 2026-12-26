using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PrismPulse.Core.Board;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    /// <summary>
    /// Two steps. "pool" makes many candidates per chapter and appends them to a working file.
    /// "pick" chooses 36 per chapter that follow the difficulty curve and differ from each other.
    /// </summary>
    internal static class Campaign
    {
        private static readonly double[] Low = { 18, 22, 26, 29, 33, 36, 39, 41, 44, 48 };
        private static readonly double[] High = { 42, 46, 50, 54, 59, 63, 67, 70, 74, 80 };
        private static readonly double[] Wave = { -2, 0, 1.5, 3, 5, -4 };

        /// <summary>The wanted difficulty: rising, in waves of six with a breather at the end of each.</summary>
        public static int Curve(int chapter, int number)
        {
            int teach = chapter == 1 ? 4 : 2;
            double t = (number - teach - 1) / (double)(35 - teach);
            double lo = Low[chapter - 1], hi = High[chapter - 1];
            if (number == 36) return (int)hi + 4;
            return (int)Math.Round(Math.Max(lo, lo + (hi - lo) * t + Wave[(number - 1) % 6]));
        }

        // How much may be new or big at once. Hard comes from thought, so size and moves grow slowly.
        private readonly struct Limits
        {
            public readonly int Lamps, Cells, Par, Colors;
            public Limits(int chapter, int number)
            {
                int i = number - (chapter == 1 ? 5 : 3);
                Lamps = chapter == 1 ? i < 8 ? 1 : i < 24 ? 2 : 3 : chapter == 2 ? i < 10 ? 1 : 2 : i < 6 ? 2 : 3;
                Colors = chapter == 1 && i < 14 ? 1 : 3;
                Cells = i < 4 ? 36 : i < (chapter == 1 ? 8 : 10) ? 49 : 63;
                Par = (chapter == 1 ? 5 : 6) + i / 6 + (chapter == 10 ? 1 : 0) + (number == 36 ? 2 : 0);
            }

            public bool Allow(LevelData l)
            {
                int lamps = 0, colors = 0;
                foreach (var c in l.Start.Cells) if (c.Kind == PieceKind.Source) { lamps++; colors |= 1 << (int)c.Color; }
                return lamps <= Lamps && l.Start.Count <= Cells && l.Par <= Par && (Colors > 1 || (colors & colors - 1) == 0);
            }

            public void Apply(LevelSpec s, Rng rng)
            {
                s.MaxLamps = Math.Min(s.MaxLamps, Lamps);
                s.MinLamps = Math.Min(s.MinLamps, Lamps);
                if (s.Chapter == 1)
                {
                    if (Lamps > 1 && s.MaxLamps == 1 && rng.Chance(70)) s.MaxLamps = 2;
                    s.MinLamps = s.MinTargets = s.MaxTargets = s.MaxLamps;
                    if (Colors == 1) s.LampColors = new[] { s.LampColors[0] };
                }
                s.MaxPar = Math.Min(s.MaxPar, Par);
                s.MinPar = Math.Min(s.MinPar, Par);
                if (s.Width * s.Height <= Cells) return;
                int[][] small = Cells == 36 ? new[] { new[] { 5, 5 }, new[] { 5, 6 }, new[] { 5, 7 }, new[] { 6, 6 } }
                    : new[] { new[] { 5, 7 }, new[] { 6, 7 }, new[] { 6, 8 }, new[] { 7, 7 } };
                var size = small[rng.Below(4)];
                s.Width = size[0];
                s.Height = size[1];
                if (Cells == 36) s.Layout = LevelLayout.Free;
            }
        }

        // ---- Pool

        private static string PoolFile(string folder, int chapter) => Path.Combine(folder, $"pool{chapter:00}.txt");

        public static void Pool(string folder, int chapter, int perLevel, int round, int threads)
        {
            Directory.CreateDirectory(folder);
            int teach = chapter == 1 ? 4 : 2;
            var jobs = new List<(int number, int k)>();
            for (int k = 0; k < perLevel; k++)
                for (int n = teach + 1; n <= 36; n++)
                    for (int extra = 0; extra < (n == 36 ? 4 : 1); extra++) jobs.Add((n, k * 10 + extra));
            var gate = new object();
            int made = 0;
            using var file = new StreamWriter(PoolFile(folder, chapter), true);
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = threads }, job =>
            {
                ulong seed = Rng.Hash((ulong)(chapter * 1000000 + job.number * 10000 + job.k) + (ulong)round * 7919000000UL);
                int want = Curve(chapter, job.number);
                var spec = LevelSpec.ForTheme(chapter, want, new Rng(seed));
                new Limits(chapter, job.number).Apply(spec, new Rng(seed ^ 0xA5A5));
                spec.Number = job.number;
                spec.Steps = 900;
                spec.RateLimit = 1500 + want * want * 4;
                spec.WorkLimit = 1200000 + want * 20000;
                spec.GoodEnough = -20;
                if (job.number == 36)
                {
                    if (spec.Symmetry == LevelSymmetry.None) spec.Symmetry = chapter == 8 ? LevelSymmetry.HalfTurn : LevelSymmetry.Mirror;
                    spec.WorkLimit *= 2;
                }
                var w = new Workshop(spec, seed);
                var level = w.Run();
                if (level == null) return;
                int quality = w.Fit + (int)Math.Abs(level.Difficulty * 10 - want * 10);
                level.Tag = job.number == 36 ? "finale" : "";
                var report = Report.For(level);
                lock (gate)
                {
                    made++;
                    file.WriteLine($"{quality};{(int)spec.Layout};{(int)spec.Symmetry};{report.Passes};{report.TapperPercent};{LevelCodec.Write(level)}");
                    file.Flush();
                }
            });
            Console.WriteLine($"chapter {chapter}: {made} of {jobs.Count}");
        }

        // ---- Pick

        private sealed class Candidate
        {
            public int Quality, Layout, Symmetry, Passes, Tapper, Solutions, Lamps, Targets;
            public bool Carry;
            public LevelData Level;
            public string Shape;
            public string[] Pictures;
        }

        public static void Pick(string pool, string output)
        {
            var taken = new List<Candidate>();
            for (int c = 1; c <= 10; c++)
            {
                if (!File.Exists(PoolFile(pool, c))) continue;
                var all = File.ReadAllLines(PoolFile(pool, c)).AsParallel().AsOrdered().WithDegreeOfParallelism(7).Select(Parse)
                    .Where(x => x.Level.Par >= 4 && x.Passes >= 10 && x.Tapper <= 50 && x.Solutions <= 3).ToList();
                var levels = Teaching.For(c);
                var mine = new List<Candidate>();
                for (int n = levels.Count + 1; n <= 36; n++)
                {
                    int want = Curve(c, n);
                    var limits = new Limits(c, n);
                    Candidate best = null;
                    double top = double.MinValue;
                    foreach (var x in all)
                    {
                        if (x.Level.Tag == "finale" != (n == 36) || !limits.Allow(x.Level)) continue;
                        double score = x.Quality - 18 * Math.Abs(x.Level.Difficulty - want);
                        for (int back = 1; back <= 5 && back <= mine.Count; back++)
                        {
                            var y = mine[mine.Count - back];
                            double near = 12.0 / back;
                            if (y.Shape == x.Shape) score -= 3 * near;
                            if (y.Layout == x.Layout) score -= 3 * near;
                            if (y.Lamps == x.Lamps && y.Targets == x.Targets) score -= 2 * near;
                        }
                        // From chapter 6 on, about four in ten levels are about carrying.
                        if (c > 5 && x.Carry && mine.Count(y => y.Carry) < 0.42 * (mine.Count + 1)) score += 60;
                        score -= 4 * mine.Count(y => y.Shape == x.Shape && y.Layout == x.Layout);
                        if (score <= top || taken.Any(y => Alike(x, y))) continue;
                        best = x;
                        top = score;
                    }
                    if (best == null) throw new Exception($"No candidate for {c}-{n}");
                    mine.Add(best);
                    taken.Add(best);
                    levels.Add(best.Level);
                }
                if (c <= 2) Recolor(levels, teach: c == 1 ? 4 : 2);
                for (int i = 0; i < 36; i++)
                {
                    levels[i].Chapter = c;
                    levels[i].Number = i + 1;
                    levels[i].Id = $"c{c:00}-{i + 1:000}";
                }
                if (c == 1)
                {
                    // Where two colours first share a board, one line explains it.
                    var first = levels.FirstOrDefault(l => l.Tag == "" && l.Start.Cells.Where(x => x.Kind == PieceKind.Source).Select(x => x.Color).Distinct().Count() > 1);
                    if (first != null) first.Tag = "note:color";
                }
                File.WriteAllText(Path.Combine(output, $"chapter{c:00}.txt"), string.Concat(levels.Select(l => LevelCodec.Write(l) + "\n")));
                Console.WriteLine($"{c,2} ({all.Count}): " + string.Join(" ", levels.Select(l => $"{l.Difficulty:0}")));
            }
        }

        // Mirrors and splitters treat all colours alike, so the first chapters may wear any colours.
        private static void Recolor(List<LevelData> levels, int teach)
        {
            LightColor[] single = { LightColor.White, LightColor.Cyan, LightColor.Yellow, LightColor.Magenta, LightColor.Green, LightColor.Red, LightColor.Blue };
            LightColor[] primary = { LightColor.Red, LightColor.Green, LightColor.Blue };
            for (int i = teach; i < levels.Count; i++)
            {
                var cells = levels[i].Start.Cells;
                var used = cells.Where(x => x.Kind == PieceKind.Source).Select(x => x.Color).Distinct().ToList();
                for (int k = 0; k < cells.Length; k++)
                {
                    if (cells[k].Kind != PieceKind.Source && cells[k].Kind != PieceKind.Target) continue;
                    int which = used.IndexOf(cells[k].Color);
                    cells[k].Color = used.Count == 1 ? single[i % 7] : primary[(which + i) % 3];
                }
            }
        }

        private static Candidate Parse(string line)
        {
            var p = line.Split(';', 6);
            var x = new Candidate { Quality = Int(p[0]), Layout = Int(p[1]), Symmetry = Int(p[2]), Passes = Int(p[3]), Tapper = Int(p[4]), Level = LevelCodec.Read(p[5]) };
            var b = x.Level.Start;
            x.Shape = b.Width + "x" + b.Height;
            x.Lamps = b.Cells.Count(k => k.Kind == PieceKind.Source);
            x.Targets = b.Cells.Count(k => k.Kind == PieceKind.Target);
            x.Pictures = Pictures(b);
            var rating = new LevelRater().Rate(b, 400000);
            x.Solutions = rating.Solutions;
            x.Carry = rating.NeedsCarry;
            return x;
        }

        private static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);

        // The kinds on the board as seen in all eight orientations.
        internal static string[] Pictures(BoardState b)
        {
            var all = new string[8];
            for (int o = 0; o < 8; o++)
            {
                bool swap = o >= 4;
                int w = swap ? b.Height : b.Width, h = swap ? b.Width : b.Height;
                var chars = new char[w * h];
                for (int i = 0; i < b.Count; i++)
                {
                    int c = b.Col(i), r = b.Row(i);
                    if ((o & 1) != 0) c = b.Width - 1 - c;
                    if ((o & 2) != 0) r = b.Height - 1 - r;
                    chars[swap ? c * w + r : r * w + c] = (char)('a' + (int)b.Cells[i].Kind);
                }
                all[o] = w + ":" + new string(chars);
            }
            return all;
        }

        /// <summary>More than half of the pieces stand in the same places, in some orientation.</summary>
        private static bool Alike(Candidate x, Candidate y)
        {
            foreach (var picture in y.Pictures) if (Overlap(x.Pictures[0], picture) > 0.55) return true;
            return false;
        }

        internal static double Overlap(string a, string b)
        {
            if (a.Length != b.Length || a[0] != b[0]) return 0;
            int same = 0, any = 0;
            for (int i = 2; i < a.Length; i++)
            {
                if (a[i] == 'a' && b[i] == 'a') continue;
                any++;
                if (a[i] == b[i]) same++;
            }
            return same / (double)Math.Max(1, any);
        }
    }
}
