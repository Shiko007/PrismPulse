using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PrismPulse.Core.Board;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    /// <summary>
    /// "campaign" makes all 360 levels: few pieces at first, one more now and then, one new idea at a time until the end of
    /// chapter 2, and from then on all ideas mixed, with one of them in the spotlight of each chapter.
    /// </summary>
    internal static class Campaign
    {
        private const int Slots = 360;

        // Where each lesson stands. An idea is only used after its first lesson. Ideas have the numbers of LevelSpec.ForTheme.
        private static readonly (int slot, int idea, string tag)[] Lessons =
        {
            (0, 1, "turn"), (1, 1, "mirror"), (2, 1, "path"), (4, 1, "choice"), (5, 3, "mixing"), (6, 3, "lamp"),
            (8, 4, "filter"), (13, 5, "carry"), (14, 5, "swap"),
            (20, 6, "prism"), (21, 6, "prism-join"), (36, 7, "dichroic"), (37, 7, "dichroic-chain"),
            (48, 8, "wedge"), (49, 8, "diagonal"), (60, 9, "fiber"), (61, 9, "fiber-ends"), (72, 10, "spectrum"), (73, 10, "journey")
        };

        private static readonly (int idea, PieceKind kind)[] IdeaKinds =
        {
            (4, PieceKind.Filter), (6, PieceKind.Prism), (7, PieceKind.Dichroic), (8, PieceKind.Wedge), (8, PieceKind.FlatMirror), (9, PieceKind.Fiber)
        };

        private static int Known(int idea) => Lessons.First(l => l.idea == idea).slot;

        private readonly struct Wish
        {
            private static readonly double[] FirstPieces = { 3.5, 6, 7.6, 9, 10, 11, 12, 13, 14, 15 };
            private static readonly double[] MorePieces = { 3, 2.6, 2.4, 2, 2, 2, 2, 2, 2, 2.4 };
            private static readonly double[] Low = { 7, 20, 28, 33, 37, 42, 45, 48, 51, 54 };
            private static readonly double[] Rise = { 15, 13, 13, 14, 16, 16, 17, 18, 18, 18 };

            public readonly int Idea, Difficulty, Pieces, Par, Cells;
            public readonly bool Finale;
            public Wish(int slot, int idea)
            {
                Idea = idea;
                int c = slot / 36, n = slot % 36;
                double t = n / 35.0;
                Finale = n == 35;
                bool rest = n % 6 == 5 && !Finale && slot > 12; // every sixth is a breather
                Pieces = (int)Math.Round(FirstPieces[c] + MorePieces[c] * t) - (rest && c > 0 ? 1 : 0) + (Finale ? 1 : 0);
                Difficulty = (int)Math.Round(Low[c] + Rise[c] * t) - (rest ? 4 : 0) + (Finale ? 3 : 0) - (idea == 1 && slot >= 18 ? 5 : idea == 3 && slot >= 180 ? 9 : idea == 3 && slot >= 18 ? 3 : idea == 8 && slot >= 108 ? 4 : 0);
                Par = c == 0 ? 3 + n / 9 : 4 + Math.Min(c, 6) + n / 18;
                Cells = slot < 6 ? 25 : slot < 18 ? 30 : slot < 36 ? 36 : c == 1 ? 42 : c < 6 ? 49 : c < 8 ? 56 : 63;
            }
        }

        public static void Run(string folder, int tries, int threads)
        {
            // Candidates are kept in this file, so a second run only makes what is new.
            string cache = Path.Combine(folder, "candidates.txt");
            var lessons = Enumerable.Range(1, 10).SelectMany(Teaching.For).ToDictionary(l => l.Tag);
            var ideas = Plan();
            var slots = Enumerable.Range(0, Slots).Where(s => ideas[s] > 0).ToArray();
            var found = slots.ToDictionary(s => s, s => new List<(double cost, LevelData level, string[] pictures)>());
            var done = new HashSet<string>();
            if (File.Exists(cache))
                foreach (string line in File.ReadAllLines(cache))
                {
                    var p = line.Split(';', 3);
                    int s = int.Parse(p[0].Split(' ')[0]);
                    if (!found.ContainsKey(s) || !p[0].StartsWith(Key(s, ideas[s]), StringComparison.Ordinal) || !done.Add(p[0]) || p[1] == "") continue;
                    var level = LevelCodec.Read(p[2]);
                    found[s].Add((double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), level, Pictures(level.Start)));
                }
            using var log = new StreamWriter(cache, true);
            // Levels that turn out hard to make get more rounds than the others.
            for (int round = 0; round < 8; round++)
            {
                var open = slots.Where(s => found[s].Count(x => x.cost < 18) < 3).ToArray();
                Console.WriteLine($"round {round + 1}: {open.Length} levels" + (open.Length > 40 ? "" : ": " + string.Join(" ", open.Select(s => $"{s / 36 + 1}-{s % 36 + 1}/{ideas[s]}({found[s].Count})"))));
                if (open.Length == 0) break;
                int from = round * 1000;
                var jobs = open.SelectMany(s => Enumerable.Range(from, s % 36 == 35 ? tries * 3 : tries).Select(k => (s, k))).OrderByDescending(j => j.s).ToArray();
                Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = threads }, job =>
                {
                    string key = Key(job.s, ideas[job.s]) + job.k;
                    if (done.Contains(key)) return;
                    var made = Try(job.s, ideas[job.s], job.k);
                    lock (found)
                    {
                        log.WriteLine(made.level == null ? key + ";;" : FormattableString.Invariant($"{key};{made.cost};{LevelCodec.Write(made.level)}"));
                        if (made.level != null) found[job.s].Add((made.cost, made.level, Pictures(made.level.Start)));
                    }
                });
            }

            log.Flush();
            var taken = new List<string[]>();
            var all = new LevelData[Slots];
            foreach (var (slot, _, tag) in Lessons) all[slot] = lessons["teach:" + tag];
            var missing = new List<string>();
            foreach (int s in slots)
            {
                // A level that looks like one of the last few costs extra, so neighbours differ.
                var ok = found[s].OrderBy(x => x.cost + Alike(all, s, x.level) + TooEasy(s, ideas[s], x.level)).ThenBy(x => LevelCodec.Write(x.level), StringComparer.Ordinal)
                    .Where(x => !taken.Any(t => t.Any(p => Overlap(x.pictures[0], p) > 0.5))).ToList();
                if (ok.Count == 0) { missing.Add($"{s / 36 + 1}-{s % 36 + 1} (idea {ideas[s]}, {found[s].Count} candidates)"); continue; }
                taken.Add(ok[0].pictures);
                all[s] = ok[0].level;
                all[s].Tag = s % 36 == 35 ? "finale" : "";
            }
            if (missing.Count > 0) throw new Exception("nothing for " + string.Join(", ", missing));
            // The breather is the easier one of its pair.
            for (int s = 5; s < Slots; s += 6)
                if (s % 36 != 35 && ideas[s] > 0 && ideas[s - 1] > 0 && all[s].Difficulty >= all[s - 1].Difficulty) (all[s], all[s - 1]) = (all[s - 1], all[s]);
            var note = all.First(l => l.Tag == "" && l.Start.Cells.Where(x => x.Kind == PieceKind.Source).Select(x => x.Color).Distinct().Count() > 1);
            note.Tag = "note:color";
            for (int c = 0; c < 10; c++)
            {
                for (int n = 0; n < 36; n++)
                {
                    var l = all[c * 36 + n];
                    l.Chapter = c + 1;
                    l.Number = n + 1;
                    l.Id = $"c{c + 1:00}-{n + 1:000}";
                }
                var mine = all.Skip(c * 36).Take(36).ToArray();
                File.WriteAllText(Path.Combine(folder, $"chapter{c + 1:00}.txt"), string.Concat(mine.Select(l => LevelCodec.Write(l) + "\n")));
                Console.WriteLine($"{c + 1,2} idea       " + string.Join(" ", Enumerable.Range(c * 36, 36).Select(s => ideas[s] == 0 ? " *" : $"{ideas[s],2}")));
                Console.WriteLine("   difficulty " + string.Join(" ", mine.Select(l => $"{l.Difficulty,2:0}")));
                Console.WriteLine("   wanted     " + string.Join(" ", Enumerable.Range(c * 36, 36).Select(s => $"{new Wish(s, ideas[s]).Difficulty,2}")));
                Console.WriteLine("   pieces     " + string.Join(" ", mine.Select(l => $"{Movable(l),2}")));
                Console.WriteLine("   par        " + string.Join(" ", mine.Select(l => $"{l.Par,2}")));
                Console.WriteLine("   choice     " + string.Join(" ", Enumerable.Range(c * 36, 36).Select(s => $"{(ideas[s] == 0 ? 0 : Math.Min(99, found[s].Count)),2}")));
            }
        }

        /// <summary>How hard each idea can get at some places of the campaign, to set the curve by.</summary>
        public static void Reach(int tries, int threads)
        {
            var jobs = (from slot in new[] { 130, 175, 250, 350 } from idea in new[] { 1, 3, 4, 5, 6, 7, 8, 9, 10 } select (slot, idea)).ToArray();
            var lines = new string[jobs.Length];
            Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = threads }, j =>
            {
                var (slot, idea) = jobs[j];
                var wish = new Wish(slot, idea);
                var got = new List<LevelData>();
                for (int k = 0; k < tries; k++)
                {
                    ulong seed = Rng.Hash((ulong)(slot * 100000 + k) + 7UL);
                    var l = new Workshop(Spec(wish, slot, new Rng(seed)), seed).Run();
                    if (l != null) got.Add(l);
                }
                lines[j] = $"{slot / 36 + 1}-{slot % 36 + 1} idea {idea,2} want {wish.Difficulty} pieces {wish.Pieces}: {got.Count,2} made, " + string.Join(" ", got.OrderByDescending(l => l.Difficulty).Select(l => $"{l.Difficulty:0}/{Movable(l)}/{l.Par}"));
            });
            foreach (string line in lines) Console.WriteLine(line);
        }

        /// <summary>How much a level repeats the ones just before it: the same kinds, the same lamps and crystals, the same board.</summary>
        private static double Alike(LevelData[] all, int slot, LevelData l)
        {
            double cost = 0;
            for (int back = 1; back <= 4 && slot - back >= 0; back++)
            {
                var o = all[slot - back];
                if (o == null) continue;
                double w = back == 1 ? 1 : 0.6;
                int kinds = Kinds(l), others = Kinds(o);
                if (kinds == others) cost += 9 * w;
                if (Look(l) == Look(o)) cost += 5 * w;
                if (l.Start.Width == o.Start.Width && l.Start.Height == o.Start.Height) cost += 3 * w;
                if (l.Par == o.Par) cost += 1.5 * w;
            }
            return cost;
        }

        /// <summary>In the first chapters a level below its wish is worse than one above it.</summary>
        private static double TooEasy(int slot, int idea, LevelData l) =>
            slot < 8 || slot >= 216 ? 0 : 3 * Math.Max(0, new Wish(slot, idea).Difficulty - 1 - l.Difficulty);

        private static int Kinds(LevelData l)
        {
            int kinds = l.Start.Sockets.Any(x => x) ? 1 << 20 : 0;
            foreach (var c in l.Start.Cells) if (c.Kind != PieceKind.Wall && !c.IsEmpty) kinds |= 1 << (int)c.Kind;
            if (l.Start.Cells.Any(c => c.Kind == PieceKind.Source && c.CanTurn)) kinds |= 1 << 21;
            return kinds;
        }

        // The colours of the lamps and of the crystals.
        private static string Look(LevelData l) => string.Join(",", l.Start.Cells.Where(c => c.Kind == PieceKind.Source || c.Kind == PieceKind.Target)
            .Select(c => (int)c.Kind * 10 + (int)c.Color).OrderBy(x => x));

        private static int Movable(LevelData l) => Enumerable.Range(0, l.Start.Count).Count(i => l.Start.CanTurn(i) || l.Start.CanCarry(i));

        private static string Key(int slot, int idea)
        {
            var w = new Wish(slot, idea);
            return $"{slot} {idea} {w.Difficulty} {w.Pieces} {w.Par} {w.Cells} ";
        }

        private static (double cost, LevelData level) Try(int slot, int idea, int k)
        {
            var wish = new Wish(slot, idea);
            ulong seed = Rng.Hash((ulong)(slot * 100000 + k) + 20261228UL);
            var level = new Workshop(Spec(wish, slot, new Rng(seed)), seed).Run();
            if (level == null || Movable(level) > wish.Pieces + (slot < 36 ? 0 : 1) || level.Par > wish.Par + 1) return default;
            double cost = Math.Abs(level.Difficulty - wish.Difficulty) * 2;
            if (cost > (slot < 72 ? 24 : 32)) return default;
            var report = Report.For(level);
            if (slot >= 108 && report.Passes < (slot < 180 ? 5 : 8) || report.Rating.Solutions > 3) return default;
            // Tapping about must not be enough after the first levels.
            int luck = slot < 8 ? 100 : slot < 36 ? 65 : slot < 72 ? 35 : 20;
            return (cost + report.Rating.Solutions * 2 + Math.Max(0, report.TapperPercent - luck) / 4.0, level);
        }

        /// <summary>The idea of every level: the newest or the chapter's own one often, the others in turn. 0 for lessons.</summary>
        private static int[] Plan()
        {
            var ideas = new int[Slots];
            var last = new int[11];
            var known = new List<int> { 1 };
            int since = 0;
            for (int s = 0; s < Slots; s++)
            {
                var lesson = Lessons.FirstOrDefault(l => l.tag != null && l.slot == s);
                if (lesson.tag != null)
                {
                    if (!known.Contains(lesson.idea)) known.Add(lesson.idea);
                    since = 0;
                    last[lesson.idea] = s;
                    continue;
                }
                int newest = known[known.Count - 1];
                int star = s < 108 ? newest : s / 36 + 1;
                int idea = since++ % 3 == 0 ? star : known.Where(i => (i != star || known.Count == 1) && (i != 1 || s < 8 || s >= 108 && s < 144)).OrderBy(i => last[i]).First();
                if (s % 36 == 35) idea = s < 36 ? 3 : s < 72 ? 7 : s < 108 ? 9 : s / 36 + 1; // finales show their chapter's spotlight
                ideas[s] = idea;
                last[idea] = s;
            }
            // From chapter 4 on, the ideas that make the hardest puzzles stand where each wave is hardest.
            int Strength(int idea) => idea == 3 ? 0 : idea == 8 ? 1 : idea == 9 ? 2 : idea == 4 ? 3 : 4;
            for (int wave = 108; wave < Slots; wave += 6)
            {
                int count = wave % 36 == 30 ? 5 : 6;
                var some = ideas.Skip(wave).Take(count).OrderBy(Strength).ThenBy(i => Rng.Hash((ulong)(wave * 16 + i))).ToList();
                if (count == 6) { some.Add(some[0]); some.RemoveAt(0); } // the breather
                for (int i = 0; i < count; i++)
                {
                    int before = i > 0 ? some[i - 1] : ideas[wave - 1];
                    int other = some.FindIndex(i, x => x != before);
                    if (some[i] == before && other > 0) (some[i], some[other]) = (some[other], some[i]);
                    ideas[wave + i] = some[i];
                }
            }
            return ideas;
        }

        private static LevelSpec Spec(Wish w, int slot, Rng rng)
        {
            var s = LevelSpec.ForTheme(w.Idea, w.Difficulty, rng);
            // Later chapters often keep the patterns of ForTheme; small boards are too small for them.
            if (slot < 72 || s.Width * s.Height > w.Cells || s.Width * s.Height < w.Cells - 14 || rng.Chance(40))
            {
                int[][] sizes = { new[] { 5, 5 }, new[] { 5, 6 }, new[] { 6, 6 }, new[] { 5, 7 }, new[] { 6, 7 }, new[] { 7, 7 }, new[] { 6, 8 }, new[] { 7, 8 }, new[] { 7, 9 } };
                var fit = sizes.Where(x => x[0] * x[1] <= w.Cells && x[0] * x[1] >= w.Cells - (slot < 108 ? 12 : 8)).ToArray();
                var size = fit[rng.Below(fit.Length)];
                s.Width = size[0];
                s.Height = size[1];
                s.Layout = LevelLayout.Free;
            }
            if (w.Finale) s.Symmetry = slot % 72 == 35 ? LevelSymmetry.Mirror : LevelSymmetry.HalfTurn;
            else if (rng.Chance(60)) s.Symmetry = LevelSymmetry.None;
            s.Plain = slot < 8;
            s.MaxPieces = w.Pieces;
            s.MaxWalls = rng.Below(slot < 180 ? 3 : 4);
            s.MinPar = slot < 6 ? 2 : slot < 18 ? 3 : slot < 108 ? 4 : 5;
            s.MaxPar = w.Par;
            s.MaxLamps = Math.Max(s.MinLamps, Math.Min(s.MaxLamps, slot < 108 ? 2 : 3));
            s.MinTargets = Math.Min(s.MinTargets, slot < 180 ? 1 : 2);
            s.MaxTargets = Math.Max(s.MinTargets, slot < 36 ? 2 : 3);
            if (w.Idea == 1)
            {
                s.MaxLamps = s.MinLamps = s.MaxTargets = s.MinTargets = slot < 12 ? 1 : slot < 144 ? 2 : 3;
                if (slot >= 12) s.LampColors = new[] { LightColor.Red, LightColor.Green, LightColor.Blue };
            }
            else if (slot >= 9)
                // Every idea may come up as a helper of the others.
                foreach (var (_, kind) in IdeaKinds) s.KindWeights[(int)kind] = Math.Max(s.KindWeights[(int)kind], kind == PieceKind.FlatMirror ? 2 : w.Idea == 3 && (kind == PieceKind.Prism || kind == PieceKind.Dichroic) ? 16 : 7);
            s.MaxSockets = Math.Min(s.MaxSockets, slot < 180 ? 3 : 5);
            foreach (var (idea, kind) in IdeaKinds) if (Known(idea) > slot) s.KindWeights[(int)kind] = 0;
            if (Known(3) + 1 > slot) s.LampsTurnPercent = 0;
            if (Known(5) > slot) { s.RequireCarry = false; s.MaxSockets = 0; }
            s.Steps = 900;
            s.RateLimit = slot < 180 ? 6000 : 6000 + w.Difficulty * 150;
            s.WorkLimit = slot < 180 ? 500000 : 900000;
            s.GoodEnough = -20;
            return s;
        }

        // The kinds on the board as seen in all eight orientations.
        private static string[] Pictures(BoardState b)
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

        /// <summary>How much of two boards is the same, 0 to 1.</summary>
        private static double Overlap(string a, string b)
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
