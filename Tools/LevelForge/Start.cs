using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    /// <summary>
    /// "start" makes chapters 1 to 5 again: few pieces at first, one more now and then, and one new idea at a time.
    /// Players found the first version crowded. Chapters 6 to 10 stay as "mix" made them.
    /// </summary>
    internal static class Start
    {
        // Where each lesson stands. An idea is only used after its first lesson.
        private static readonly (int slot, int idea, string tag)[] Lessons =
        {
            (0, 1, "turn"), (1, 1, "mirror"), (2, 1, "path"), (5, 1, "choice"), (8, 2, "splitter"), (9, 2, "branches"),
            (16, 3, "mixing"), (17, 3, "lamp"), (25, 4, "filter"), (26, 4, "filter-mix"),
            (36, 5, "carry"), (37, 5, "swap"), (48, 6, "prism"), (49, 6, "prism-join"), (60, 7, "dichroic"), (61, 7, "dichroic-chain"),
            (72, 8, "wedge"), (73, 8, "diagonal"), (84, 9, "fiber"), (85, 9, "fiber-ends"), (96, 10, "spectrum"), (97, 10, "journey")
        };

        private static readonly PieceKind[] IdeaKinds = { PieceKind.Mirror, PieceKind.Splitter, PieceKind.Empty, PieceKind.Filter, PieceKind.Empty, PieceKind.Prism, PieceKind.Dichroic, PieceKind.Wedge, PieceKind.Fiber };

        private readonly struct Wish
        {
            public readonly int Idea, Difficulty, Pieces, Splitters, Par, Cells;
            public readonly bool Finale;
            public Wish(int slot, int idea)
            {
                Idea = idea;
                int c = slot / 36, n = slot % 36;
                double t = n / 35.0;
                Finale = n == 35;
                bool rest = n % 6 == 5 && !Finale; // every sixth is a breather
                Pieces = (int)Math.Round(new[] { 3.0, 4.0, 5.6, 7.6, 9.6 }[c] + new[] { 2.0, 2.4, 2.6, 2.4, 2.8 }[c] * t) - (rest && c > 0 ? 1 : 0) + (Finale ? 1 : 0);
                Difficulty = (int)Math.Round(new[] { 3.0, 12.0, 19.0, 26.0, 33.0 }[c] + new[] { 15.0, 13.0, 14.0, 15.0, 16.0 }[c] * t) - (rest ? 4 : 0) + (Finale ? 3 : 0);
                Splitters = new[] { 2, 2, 3, 3, 4 }[c];
                Par = c == 0 ? 3 + n / 12 : 4 + c + n / 18;
                Cells = c == 0 && n < 18 ? 25 : c == 0 || slot < 54 ? 30 : c == 1 ? 36 : c == 2 ? 42 : 49;
            }
        }

        public static void Run(string folder, int tries, int threads)
        {
            var lessons = Enumerable.Range(1, 10).SelectMany(Teaching.For).ToDictionary(l => l.Tag);
            var ideas = Plan();
            var slots = Enumerable.Range(0, 180).Where(s => ideas[s] > 0).ToArray();
            var found = slots.ToDictionary(s => s, s => new List<(double cost, LevelData level)>());
            var jobs = slots.SelectMany(s => Enumerable.Range(0, s % 36 == 35 ? tries * 3 : tries).Select(k => (s, k))).ToArray();
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = threads }, job =>
            {
                var wish = new Wish(job.s, ideas[job.s]);
                ulong seed = Rng.Hash((ulong)(job.s * 100000 + job.k) + 20261227UL);
                var level = new Workshop(Spec(wish, job.s, new Rng(seed)), seed).Run();
                if (level == null) return;
                var cells = level.Start.Cells;
                int movable = Enumerable.Range(0, cells.Length).Count(i => level.Start.CanTurn(i) || level.Start.CanCarry(i));
                if (cells.Count(c => c.Kind == PieceKind.Splitter) > wish.Splitters || movable > wish.Pieces + (job.s < 36 ? 0 : 1) || level.Par > wish.Par + 1) return;
                double cost = Math.Abs(level.Difficulty - wish.Difficulty) * 2 + new LevelRater().Rate(level.Start, 100000).Solutions * 2;
                lock (found) found[job.s].Add((cost, level));
            });

            var taken = new List<(LevelData level, string[] pictures)>();
            var all = new LevelData[180];
            foreach (var (slot, _, tag) in Lessons) all[slot] = lessons["teach:" + tag];
            foreach (int s in slots)
            {
                var ok = found[s].OrderBy(x => x.cost).ThenBy(x => LevelCodec.Write(x.level), StringComparer.Ordinal).Select(x => (x.level, pictures: Campaign.Pictures(x.level.Start)))
                    .Where(x => !taken.Any(t => t.pictures.Any(p => Campaign.Overlap(x.pictures[0], p) > 0.6))).ToList();
                if (ok.Count == 0) throw new Exception($"nothing for {s / 36 + 1}-{s % 36 + 1} (idea {ideas[s]}, {found[s].Count} candidates)");
                taken.Add(ok[0]);
                all[s] = ok[0].level;
                all[s].Tag = s % 36 == 35 ? "finale" : "";
            }
            // The breather is the easier one of its pair.
            for (int s = 5; s < 180; s += 6)
                if (s % 36 != 35 && ideas[s] > 0 && ideas[s - 1] > 0 && all[s].Difficulty >= all[s - 1].Difficulty) (all[s], all[s - 1]) = (all[s - 1], all[s]);
            var note = all.First(l => l.Tag == "" && l.Start.Cells.Where(x => x.Kind == PieceKind.Source).Select(x => x.Color).Distinct().Count() > 1);
            note.Tag = "note:color";
            for (int c = 0; c < 5; c++)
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
                Console.WriteLine($"{c + 1} idea       " + string.Join(" ", Enumerable.Range(c * 36, 36).Select(s => ideas[s] == 0 ? " *" : $"{ideas[s],2}")));
                Console.WriteLine("  difficulty " + string.Join(" ", mine.Select(l => $"{l.Difficulty,2:0}")));
                Console.WriteLine("  pieces     " + string.Join(" ", mine.Select(l => $"{Enumerable.Range(0, l.Start.Count).Count(i => l.Start.CanTurn(i) || l.Start.CanCarry(i)),2}")));
                Console.WriteLine("  par        " + string.Join(" ", mine.Select(l => $"{l.Par,2}")));
                Console.WriteLine("  choice     " + string.Join(" ", Enumerable.Range(c * 36, 36).Select(s => $"{(ideas[s] == 0 ? 0 : found[s].Count),2}")));
            }
        }

        /// <summary>The idea of every level: the newest one often, the others in turn, never the same twice unless there is no other.</summary>
        private static int[] Plan()
        {
            var ideas = new int[180];
            var last = new int[10];
            int newest = 1, since = 0;
            for (int s = 0; s < 180; s++)
            {
                var lesson = Lessons.FirstOrDefault(l => l.slot == s && l.tag != null);
                if (lesson.tag != null) { newest = Math.Min(9, lesson.idea); since = 0; last[newest] = s; continue; }
                bool isNew = since++ % 3 == 0;
                int star = s < 108 ? newest : s / 36 + 1; // later chapters have a spotlight
                int idea = isNew ? star : Enumerable.Range(1, newest).Where(i => i != star || newest == 1).OrderBy(i => last[i]).First();
                if (s % 36 == 35) idea = Math.Max(2, s / 36 + 1); // finales show their chapter's spotlight
                ideas[s] = idea;
                last[idea] = s;
            }
            return ideas;
        }

        private static LevelSpec Spec(Wish w, int slot, Rng rng)
        {
            var s = LevelSpec.ForTheme(w.Idea, w.Difficulty, rng);
            int[][] sizes = { new[] { 5, 5 }, new[] { 5, 6 }, new[] { 6, 6 }, new[] { 5, 7 }, new[] { 6, 7 }, new[] { 7, 7 }, new[] { 6, 8 } };
            var fit = sizes.Where(x => x[0] * x[1] <= w.Cells && x[0] * x[1] >= w.Cells - 7).ToArray();
            var size = fit[rng.Below(fit.Length)];
            s.Width = size[0];
            s.Height = size[1];
            s.Layout = LevelLayout.Free;
            if (w.Finale) s.Symmetry = LevelSymmetry.Mirror;
            else if (rng.Chance(60)) s.Symmetry = LevelSymmetry.None;
            s.Plain = slot < 72;
            s.MaxPieces = w.Pieces;
            s.MaxWalls = rng.Below(3);
            s.MinPar = slot < 12 ? 2 : slot < 72 ? 3 : slot < 108 ? 4 : 5;
            s.MaxPar = w.Par;
            s.MaxLamps = Math.Max(s.MinLamps, Math.Min(s.MaxLamps, slot < 108 ? 2 : 3));
            s.MinTargets = Math.Min(s.MinTargets, w.Idea == 2 ? 2 : 1);
            s.MaxTargets = Math.Max(s.MinTargets, slot < 36 ? 2 : 3);
            if (w.Idea == 1) { s.MaxLamps = s.MinLamps = s.MaxTargets = s.MinTargets = slot < 12 ? 1 : 2; if (slot >= 12) s.LampColors = new[] { LightColor.Red, LightColor.Green, LightColor.Blue }; }
            s.MaxSockets = Math.Min(s.MaxSockets, 3);
            int Known(int idea) => Lessons.First(l => l.idea == idea).slot;
            for (int i = 1; i <= 9; i++)
                if (Known(i) > slot && IdeaKinds[i - 1] != PieceKind.Empty) s.KindWeights[(int)IdeaKinds[i - 1]] = 0;
            if (Known(8) > slot) s.KindWeights[(int)PieceKind.FlatMirror] = 0;
            if (Known(3) + 1 > slot) s.LampsTurnPercent = 0;
            if (Known(5) > slot) { s.RequireCarry = false; s.MaxSockets = 0; }
            if (w.Idea != 2) s.KindWeights[(int)PieceKind.Splitter] = Math.Min(s.KindWeights[(int)PieceKind.Splitter], 10);
            s.Steps = 900;
            s.RateLimit = 6000;
            s.WorkLimit = 500000;
            s.GoodEnough = -20;
            return s;
        }
    }
}
