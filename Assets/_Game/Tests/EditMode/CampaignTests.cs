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
                    Assert.AreEqual(n < (c == 0 ? 4 : 2), IsLesson(Chapters[c][n]));
                }
                Assert.AreEqual("finale", Chapters[c][35].Tag);
            }
            Assert.AreEqual(360, All.Select(l => l.Id).Distinct().Count());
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

        [Test]
        public void EveryLevelNeedsItsChapterIdea()
        {
            var rater = new LevelRater();
            foreach (var l in All)
            {
                var r = rater.Rate(l.Start, 400000);
                Assert.IsTrue(r.Complete, l.Id);
                bool Needs(PieceKind k) => (r.NeededKinds & 1 << (int)k) != 0;
                bool ok = l.Chapter switch
                {
                    1 => Needs(PieceKind.Mirror),
                    2 => Needs(PieceKind.Splitter),
                    3 => r.NeedsMixing,
                    4 => Needs(PieceKind.Filter),
                    5 => r.NeedsCarry,
                    6 => Needs(PieceKind.Prism),
                    7 => Needs(PieceKind.Dichroic),
                    8 => Needs(PieceKind.Wedge),
                    9 => Needs(PieceKind.Fiber),
                    _ => new[] { PieceKind.Prism, PieceKind.Dichroic, PieceKind.Wedge, PieceKind.Fiber }.Count(Needs) >= (IsLesson(l) ? 1 : 2)
                };
                Assert.IsTrue(ok, l.Id);
                if (IsLesson(l)) continue;
                Assert.IsFalse(r.FollowerSolves, l.Id + " falls to the beam follower");
                Assert.GreaterOrEqual(l.Par, 4, l.Id);
                Assert.AreEqual(l.Difficulty, r.Difficulty, 0.06f, l.Id);
            }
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
                Assert.GreaterOrEqual(real.Min(l => l.Difficulty), 15f, id);
                previous = real.Average(l => l.Difficulty);
                // Every sixth level is a breather after the hardest of its wave (the finale is not).
                for (int n = 11; n < 35; n += 6) Assert.Less(chapter[n].Difficulty, chapter[n - 1].Difficulty, chapter[n].Id);
            }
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
            for (int c = 5; c < 10; c++)
                Assert.GreaterOrEqual(Chapters[c].Count(l => rater.Rate(l.Start, 400000).NeedsCarry), 9, "chapter " + (c + 1));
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
