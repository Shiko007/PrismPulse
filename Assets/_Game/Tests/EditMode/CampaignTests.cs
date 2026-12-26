using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PrismPulse.Core.Board;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.Tests
{
    public class CampaignTests
    {
        private static List<LevelData>[] _chapters;

        // Works from Unity (project folder) and from dotnet test (somewhere under Tools).
        private static string Folder()
        {
            foreach (var from in new[] { Directory.GetCurrentDirectory(), AppDomain.CurrentDomain.BaseDirectory })
                for (var d = new DirectoryInfo(from); d != null; d = d.Parent)
                {
                    var path = Path.Combine(d.FullName, "Assets", "_Game", "Resources", "Levels");
                    if (Directory.Exists(path)) return path;
                }
            throw new DirectoryNotFoundException("Resources/Levels");
        }

        private static List<LevelData>[] Chapters => _chapters ??= Enumerable.Range(1, 10)
            .Select(c => LevelCodec.ReadAll(File.ReadAllText(Path.Combine(Folder(), $"chapter{c:00}.txt")))).ToArray();

        private static IEnumerable<LevelData> All => Chapters.SelectMany(c => c);
        private static bool IsLesson(LevelData l) => l.Tag.StartsWith("teach:", StringComparison.Ordinal);

        [Test]
        public void ThereAreTenChaptersOfThirtySix()
        {
            for (int c = 0; c < 10; c++)
            {
                Assert.AreEqual(36, Chapters[c].Count);
                for (int n = 0; n < 36; n++)
                {
                    Assert.AreEqual(c + 1, Chapters[c][n].Chapter);
                    Assert.AreEqual(n + 1, Chapters[c][n].Number);
                    Assert.AreEqual($"c{c + 1:00}-{n + 1:000}", Chapters[c][n].Id);
                }
                Assert.AreEqual("finale", Chapters[c][35].Tag);
            }
            Assert.AreEqual(360, All.Select(l => l.Id).Distinct().Count());
            Assert.AreEqual(19, All.Count(IsLesson));
        }

        [Test]
        public void EveryLevelIsSolvedInExactlyParMovesAndNotFaster()
        {
            var solver = new LevelSolver();
            foreach (var l in All)
            {
                var session = new PuzzleSession(l);
                Assert.IsFalse(session.Solved, l.Id + " starts solved");
                foreach (var m in l.Solution) Assert.IsTrue(session.TryMove(m), $"{l.Id}: {m}");
                Assert.IsTrue(session.Solved, l.Id);
                Assert.AreEqual(l.Par, session.Moves, l.Id);
                Assert.AreEqual(3, session.Stars);
                Assert.AreEqual(l.Par, solver.Solve(l.Start).Length, l.Id + " has a shorter solution");
                Assert.IsTrue(solver.Proven, l.Id);
            }
        }

        [Test]
        public void TheHalfMirrorIsGone()
        {
            foreach (var l in All) Assert.IsFalse(l.Start.Cells.Any(c => (int)c.Kind == 6), l.Id);
            Assert.Throws<FormatException>(() => LevelCodec.ReadBoard(5, 1, ". S0* . . ."));
            Assert.IsFalse(Enum.IsDefined(typeof(PieceKind), (byte)6));
        }

        [Test]
        public void CellsAreLegal()
        {
            foreach (var l in All)
            {
                var b = l.Start;
                if (!IsLesson(l)) Assert.IsTrue(b.Width >= 5 && b.Width <= 7 && b.Height >= 5 && b.Height <= 9 && b.Height >= b.Width, l.Id);
                for (int i = 0; i < b.Count; i++)
                {
                    var c = b.Cells[i];
                    string at = $"{l.Id} cell {i}";
                    Assert.Less(c.Rotation, OpticCatalog.Period(c.Kind), at);
                    if (c.CanTurn) Assert.Greater(OpticCatalog.Period(c.Kind), 1, at);
                    if (b.Sockets[i] && !c.IsEmpty) Assert.GreaterOrEqual(c.Kind, PieceKind.Mirror, at);
                    bool colored = c.Kind == PieceKind.Source || c.Kind == PieceKind.Target || c.Kind == PieceKind.Filter || c.Kind == PieceKind.Dichroic;
                    Assert.AreEqual(colored, c.Color != LightColor.None, at);
                    if (c.Kind == PieceKind.Dichroic || c.Kind == PieceKind.Filter) Assert.AreNotEqual(LightColor.White, c.Color, at);
                    Assert.AreEqual(c.Kind == PieceKind.Fiber, c.Link != 0, at);
                    if (c.Kind == PieceKind.Fiber) Assert.AreEqual(2, b.Cells.Count(o => o.Kind == PieceKind.Fiber && o.Link == c.Link), at);
                }
            }
        }

        private static readonly PieceKind[] Taught = { PieceKind.Mirror, PieceKind.Filter, PieceKind.Prism, PieceKind.Dichroic, PieceKind.Wedge, PieceKind.FlatMirror, PieceKind.Fiber };
        private const int Carry = 1 << 20, Mixing = 1 << 21, TurningLamp = 1 << 22;

        // Everything a player must have been taught to read this board.
        private static int Shown(LevelData l)
        {
            int shown = l.Start.Sockets.Any(x => x) ? Carry : 0;
            foreach (var c in l.Start.Cells)
            {
                if (Taught.Contains(c.Kind)) shown |= 1 << (int)c.Kind;
                if (c.Kind == PieceKind.Source && c.CanTurn) shown |= TurningLamp;
            }
            return shown;
        }

        [Test]
        public void NothingAppearsBeforeItsLessonAndAllIsTaughtEarly()
        {
            int known = 0, count = 0, last = 0;
            foreach (var l in All)
            {
                count++;
                if (IsLesson(l))
                {
                    if ((Shown(l) & ~known) != 0) last = count;
                    known |= Shown(l);
                }
                Assert.AreEqual(0, Shown(l) & ~known, l.Id);
            }
            Assert.LessOrEqual(last, 72, "every idea comes in the first two chapters");
            Assert.IsTrue(Chapters[0].Take(10).Any(l => l.Tag == "teach:mixing"), "something new soon");
        }

        [Test]
        public void EveryLevelNeedsThoughtAndIdeasKeepChanging()
        {
            var rater = new LevelRater();
            var needed = new List<int>();
            foreach (var l in All)
            {
                var r = rater.Rate(l.Start, 400000);
                Assert.IsTrue(r.Complete, l.Id);
                int needs = r.NeededKinds & Taught.Aggregate(0, (bits, k) => bits | 1 << (int)k);
                if (r.NeedsCarry) needs |= Carry;
                if (r.NeedsMixing) needs |= Mixing;
                Assert.AreNotEqual(0, needs, l.Id);
                needed.Add(needs);
                if (IsLesson(l)) continue;
                if (l.Chapter > 1 || l.Number > 10) Assert.IsFalse(r.FollowerSolves, l.Id + " falls to the beam follower");
                Assert.GreaterOrEqual(l.Par, l.Chapter > 1 ? 4 : l.Number <= 6 ? 2 : 3, l.Id);
                Assert.AreEqual(l.Difficulty, r.Difficulty, 0.06f, l.Id);
            }
            int Ideas(IEnumerable<int> some) { int all = some.Aggregate(0, (x, y) => x | y), n = 0; for (; all != 0; all &= all - 1) n++; return n; }
            for (int i = 0; i + 6 <= needed.Count; i++)
                Assert.GreaterOrEqual(Ideas(needed.Skip(i).Take(6)), i < 12 ? 1 : i < 24 ? 2 : i < 108 ? 3 : 4, "six levels from " + All.ElementAt(i).Id);
            for (int c = 1; c < 10; c++) Assert.GreaterOrEqual(Ideas(needed.Skip(c * 36).Take(36)), 7, "chapter " + (c + 1));
        }

        [Test]
        public void DifficultyRisesInWaves()
        {
            float previous = 0;
            foreach (var chapter in Chapters)
            {
                var real = chapter.Where(l => !IsLesson(l)).ToList();
                float first = real.Take(8).Average(l => l.Difficulty), middle = real.Skip(12).Take(8).Average(l => l.Difficulty);
                float last = real.Skip(real.Count - 8).Average(l => l.Difficulty);
                string id = "chapter " + chapter[0].Chapter;
                Assert.Greater(middle, first + 3, id);
                Assert.Greater(last, middle + 3, id);
                Assert.Greater(real.Average(l => l.Difficulty), previous, id + " is easier than the one before");
                if (chapter[0].Chapter > 3) Assert.GreaterOrEqual(real.Min(l => l.Difficulty), 15f, id);
                previous = real.Average(l => l.Difficulty);
                // Every sixth level is a breather after the hardest of its wave (the finale is not).
                for (int n = chapter[0].Chapter == 1 ? 17 : 11; n < 35; n += 6) if (!IsLesson(chapter[n - 1])) Assert.Less(chapter[n].Difficulty, chapter[n - 1].Difficulty, chapter[n].Id);
            }
        }

        [Test]
        public void NothingIsTooEasyAfterTheFirstLessons()
        {
            foreach (var l in All.Skip(8)) if (!IsLesson(l)) Assert.GreaterOrEqual(l.Difficulty, l.Chapter == 1 ? 6f : l.Chapter == 2 ? 14f : 20f, l.Id);
            Assert.GreaterOrEqual(Chapters[0].Skip(18).Where(l => !IsLesson(l)).Average(l => l.Difficulty), 14f);
        }

        [Test]
        public void NeighboursDoNotLookAlike()
        {
            string Look(LevelData l) => l.Start.Width + "x" + l.Start.Height + " " + string.Join(",", l.Start.Cells.Where(c => !c.IsEmpty)
                .Select(c => (int)c.Kind * 10 + (c.Kind == PieceKind.Source || c.Kind == PieceKind.Target ? (int)c.Color : 0)).Distinct().OrderBy(x => x));
            var all = All.ToList();
            for (int i = 10; i < all.Count; i++)
                for (int back = 1; back <= 2; back++)
                    if (!IsLesson(all[i]) && !IsLesson(all[i - back])) Assert.AreNotEqual(Look(all[i - back]), Look(all[i]), all[i].Id + " repeats " + all[i - back].Id);
        }

        [Test]
        public void TheFirstChaptersStartWithFewPieces()
        {
            int Pieces(LevelData l) => Enumerable.Range(0, l.Start.Count).Count(i => l.Start.CanTurn(i) || l.Start.CanCarry(i));
            int[] most = { 8, 10, 12, 12, 14 };
            for (int c = 0; c < most.Length; c++)
                foreach (var l in Chapters[c]) Assert.LessOrEqual(Pieces(l), most[c], l.Id);
            foreach (var l in Chapters[0].Take(12)) Assert.LessOrEqual(Pieces(l), 5, l.Id);
        }

        [Test]
        public void FinalesAreSymmetrical()
        {
            foreach (var chapter in Chapters)
            {
                var b = chapter[35].Start;
                // A carried piece may be away from its socket at the start, so sockets count as one kind.
                int Kind(int i) => b.Sockets[i] ? 99 : (int)b.Cells[i].Kind;
                bool mirror = true, turn = true;
                for (int i = 0; i < b.Count; i++)
                {
                    mirror &= Kind(i) == Kind(b.Index(b.Width - 1 - b.Col(i), b.Row(i)));
                    turn &= Kind(i) == Kind(b.Count - 1 - i);
                }
                Assert.IsTrue(mirror || turn, chapter[35].Id);
            }
        }

        [Test]
        public void CarryingStaysImportant()
        {
            var rater = new LevelRater();
            for (int c = 2; c < 10; c++)
                Assert.GreaterOrEqual(Chapters[c].Count(l => rater.Rate(l.Start, 400000).NeedsCarry), 4, "chapter " + (c + 1));
        }

        [Test]
        public void NoTwoBoardsAreTheSame()
        {
            var seen = new Dictionary<string, string>();
            foreach (var l in All)
            {
                var b = l.Start;
                for (int turn = 0; turn < 2; turn++)
                {
                    var key = b.Width + ":" + string.Join(",", Enumerable.Range(0, b.Count).Select(i => (int)b.Cells[turn == 0 ? i : b.Count - 1 - i].Kind));
                    Assert.IsFalse(seen.TryGetValue(key, out var other) && other != l.Id, $"{l.Id} looks like {other}");
                    seen[key] = l.Id;
                }
            }
        }
    }
}
