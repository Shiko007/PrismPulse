using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.LevelForge
{
    /// <summary>
    /// "pick" makes chapters of one idea each. "mix" deals the same 360 levels out again: new ideas come early, one after
    /// the other, and from then on every chapter mixes all of them, with its own idea in the spotlight.
    /// </summary>
    internal static class Mix
    {
        private const int Slots = 360, Look = 4;

        // Where each lesson stands. No piece may appear before its lesson.
        private static readonly (int chapter, int number, string tag)[] Lessons =
        {
            (1, 1, "turn"), (1, 2, "mirror"), (1, 3, "path"), (1, 4, "splitter"), (1, 5, "branches"), (1, 6, "choice"),
            (1, 10, "mixing"), (1, 11, "lamp"), (1, 18, "filter"), (1, 19, "filter-mix"), (1, 24, "carry"), (1, 25, "swap"),
            (2, 1, "prism"), (2, 2, "prism-join"), (2, 12, "dichroic"), (2, 13, "dichroic-chain"), (2, 24, "wedge"), (2, 25, "diagonal"),
            (3, 6, "fiber"), (3, 7, "fiber-ends"), (3, 18, "spectrum"), (3, 19, "journey")
        };

        private static readonly double[] Low = { 17, 30, 34, 38, 41, 44, 47, 50, 53, 57 };
        private static readonly double[] High = { 38, 45, 49, 53, 57, 61, 65, 69, 73, 79 };
        private static readonly double[] Wave = { -2, 0, 1.5, 3, 5, -4 };

        private static LevelData[] _levels;
        private static int[] _idea, _needs;     // chapter whose idea a level was made for; ideas that must be known, as bits
        private static double[] _want;
        private static int[] _at;               // slot -> level
        private static int[] _known;            // slot -> ideas known there
        private static bool[] _fixed;

        public static void Run(string input, string output, string table)
        {
            _levels = Enumerable.Range(1, 10).SelectMany(c => LevelCodec.ReadAll(File.ReadAllText(Path.Combine(input, $"chapter{c:00}.txt")))).ToArray();
            var first = _levels.Select(l => l.Id).ToArray();
            _idea = _levels.Select(l => l.Chapter).ToArray();
            _needs = _levels.Select(Needs).ToArray();
            Prepare();
            Improve(new Rng(2027));

            var map = new int[Slots];
            var chapters = new List<string>();
            LevelData note = null;
            foreach (var l in _levels) if (l.Tag == "note:color") l.Tag = "";
            for (int s = 0; s < Slots; s++)
            {
                map[_at[s]] = s;
                var l = _levels[_at[s]];
                l.Chapter = s / 36 + 1;
                l.Number = s % 36 + 1;
                l.Id = $"c{l.Chapter:00}-{l.Number:000}";
                if (note == null && l.Tag == "" && l.Start.Cells.Where(x => x.Kind == PieceKind.Source).Select(x => x.Color).Distinct().Count() > 1) (note = l).Tag = "note:color";
            }
            for (int c = 0; c < 10; c++)
            {
                var mine = Enumerable.Range(c * 36, 36).ToArray();
                File.WriteAllText(Path.Combine(output, $"chapter{c + 1:00}.txt"), string.Concat(mine.Select(s => LevelCodec.Write(_levels[_at[s]]) + "\n")));
                Console.WriteLine($"{c + 1,2} idea       " + string.Join(" ", mine.Select(s => (Lesson(s) ? "*" : " ") + (_idea[_at[s]] % 10))));
                Console.WriteLine("   difficulty " + string.Join(" ", mine.Select(s => $"{_levels[_at[s]].Difficulty:00}")));
            }
            var text = new StringBuilder("namespace PrismPulse.Meta\n{\n    /// <summary>Made by LevelForge mix. Where each level of saves from version 1 is now, counted from 0.</summary>\n    internal static class LevelMoves\n    {\n        public static readonly short[] FromVersion1 =\n        {\n");
            for (int i = 0; i < Slots; i += 18) text.Append("            ").Append(string.Join(", ", map.Skip(i).Take(18))).Append(i + 18 < Slots ? ",\n" : "\n");
            File.WriteAllText(table, text.Append("        };\n    }\n}\n").ToString());
            if (first.Distinct().Count() != Slots || map.Distinct().Count() != Slots) throw new Exception("a level got lost");
        }

        private static bool Lesson(int slot) => _levels[_at[slot]].Tag.StartsWith("teach:", StringComparison.Ordinal);

        private static int Needs(LevelData l)
        {
            return 1 << 1 | 1 << l.Chapter | Shown(l);
        }

        /// <summary>The ideas a player sees on the board, as bits numbered like the chapters that once taught them.</summary>
        public static int Shown(LevelData l)
        {
            int needs = 0;
            foreach (var c in l.Start.Cells)
                needs |= c.Kind switch
                {
                    PieceKind.Mirror => 1 << 1, PieceKind.Splitter => 1 << 2, PieceKind.Filter => 1 << 4, PieceKind.Prism => 1 << 6, PieceKind.Dichroic => 1 << 7,
                    PieceKind.Wedge => 1 << 8, PieceKind.FlatMirror => 1 << 8, PieceKind.Fiber => 1 << 9, _ => 0
                };
            if (l.Start.Sockets.Any(x => x)) needs |= 1 << 5;
            if (l.Start.Cells.Any(c => c.Kind == PieceKind.Source && c.CanTurn)) needs |= 1 << 3;
            return needs;
        }

        private static void Prepare()
        {
            _at = Enumerable.Repeat(-1, Slots).ToArray();
            _fixed = new bool[Slots];
            void Pin(int slot, int level) { _at[slot] = level; _fixed[slot] = true; }
            foreach (var (chapter, number, tag) in Lessons) Pin((chapter - 1) * 36 + number - 1, Array.FindIndex(_levels, l => l.Tag == "teach:" + tag));
            for (int i = 0; i < Slots; i++) if (_levels[i].Tag == "finale") Pin((_idea[i] - 1) * 36 + 35, i);
            if (_fixed.Count(f => f) != 32) throw new Exception("lessons and finales");

            _known = new int[Slots];
            int known = 1 << 1;
            for (int s = 0; s < Slots; s++)
            {
                if (_at[s] >= 0 && _levels[_at[s]].Tag.StartsWith("teach:", StringComparison.Ordinal)) known |= 1 << _idea[_at[s]];
                _known[s] = known;
            }

            // The curve gives the order of difficulty; the levels themselves give the numbers.
            var free = Enumerable.Range(0, Slots).Where(s => !_fixed[s]).ToArray();
            var rest = Enumerable.Range(0, Slots).Where(i => !_at.Contains(i)).OrderBy(i => _levels[i].Difficulty).ToArray();
            _want = new double[Slots];
            int k = 0;
            foreach (int s in free.OrderBy(Curve)) { _at[s] = rest[k++]; _want[s] = _levels[_at[s]].Difficulty; }
        }

        private static double Curve(int slot)
        {
            int c = slot / 36, n = slot % 36;
            return Low[c] + (High[c] - Low[c]) * n / 34.0 + Wave[n % 6];
        }

        private static double SlotCost(int s)
        {
            var l = _levels[_at[s]];
            if (_fixed[s]) return 0;
            double off = l.Difficulty - _want[s];
            double cost = off * off * 0.5;
            if ((_needs[_at[s]] & ~_known[s]) != 0) cost += 2000;
            int number = s % 36 + 1, idea = _idea[_at[s]];
            // A breather is easier than the level before it.
            if (number >= 12 && number < 36 && number % 6 == 0 && l.Difficulty >= _levels[_at[s - 1]].Difficulty - 0.5) cost += 300;
            for (int back = 1; back <= Look && s - back >= 0; back++)
            {
                var o = _levels[_at[s - back]];
                if (_idea[_at[s - back]] == idea) cost += back == 1 ? 60 : back == 2 ? 18 : 5;
                if (o.Start.Width == l.Start.Width && o.Start.Height == l.Start.Height) cost += 6.0 / back;
            }
            // Right after a lesson its idea comes back soon.
            for (int back = 1; back <= 3 && s - back >= 0; back++)
                if (_fixed[s - back] && Lesson(s - back) && _idea[_at[s - back]] == idea) cost -= 90;
            if (s < 14 && l.Start.Count > 49) cost += 40;
            return cost;
        }

        private static double ChapterCost(int chapter)
        {
            var count = new int[11];
            double sum = 0, wanted = 0;
            for (int s = chapter * 36; s < chapter * 36 + 35; s++)
            {
                if (_fixed[s]) continue;
                count[_idea[_at[s]]]++;
                sum += _levels[_at[s]].Difficulty;
                wanted += _want[s];
            }
            double cost = Math.Pow((sum - wanted) / 10, 2);
            int spot = chapter + 1;
            if (chapter > 0 && count[spot] < 9) cost += 60 * (9 - count[spot]);
            // The pieces that came last in the old order are what makes the early chapters lively.
            int late = count[6] + count[7] + count[8] + count[9];
            if (chapter >= 1 && chapter <= 3 && late < 10 + chapter) cost += 60 * (10 + chapter - late);
            for (int i = 1; i <= 10; i++) if (count[i] > (i == spot ? 10 : 7)) cost += 25 * (count[i] - (i == spot ? 10 : 7));
            return cost;
        }

        private static void Improve(Rng rng)
        {
            var free = Enumerable.Range(0, Slots).Where(s => !_fixed[s]).ToArray();
            const int steps = 6000000;
            double Around(int a, int b)
            {
                double c = ChapterCost(a / 36);
                if (b / 36 != a / 36) c += ChapterCost(b / 36);
                for (int s = a; s <= Math.Min(Slots - 1, a + Look); s++) c += SlotCost(s);
                for (int s = Math.Max(b, a + Look + 1); s <= Math.Min(Slots - 1, b + Look); s++) c += SlotCost(s);
                return c;
            }
            for (int i = 0; i < steps; i++)
            {
                double heat = 60 * Math.Pow(0.005, i / (double)steps);
                int a = free[rng.Below(free.Length)], b = free[rng.Below(free.Length)];
                if (a == b || Math.Abs(_levels[_at[a]].Difficulty - _levels[_at[b]].Difficulty) > 16) continue;
                if (a > b) (a, b) = (b, a);
                double before = Around(a, b);
                (_at[a], _at[b]) = (_at[b], _at[a]);
                double change = Around(a, b) - before;
                if (change > 0 && rng.Below(1000000) >= Math.Exp(-change / heat) * 1000000) (_at[a], _at[b]) = (_at[b], _at[a]);
            }
            foreach (int s in free) if ((_needs[_at[s]] & ~_known[s]) != 0) throw new Exception($"slot {s} shows a piece before its lesson");
        }
    }
}
