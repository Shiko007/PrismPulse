using System;
using NUnit.Framework;
using PrismPulse.Meta;

namespace PrismPulse.Tests
{
    public sealed class MetaProgressTests
    {
        private static LevelRef L(int c, int n) => new LevelRef(c, n);
        private static PlayerProgress Solved(int chapter, int count)
        {
            var p = new PlayerProgress();
            for (int c = 1; c < chapter; c++) for (int n = 1; n <= 24; n++) p.RecordSolve(L(c, n), 5, 3);
            for (int n = 1; n <= count; n++) p.RecordSolve(L(chapter, n), 5, 3);
            return p;
        }

        [Test]
        public void ThreeLevelsAreOpenAtOnce()
        {
            var p = new PlayerProgress();
            Assert.AreEqual(LevelStatus.Open, p.Status(L(1, 3)));
            Assert.AreEqual(LevelStatus.Locked, p.Status(L(1, 4)));
            p.RecordSolve(L(1, 2), 4, 2);
            Assert.AreEqual(LevelStatus.Open, p.Status(L(1, 4)));
            Assert.AreEqual(LevelStatus.Locked, p.Status(L(1, 5)));
        }

        [Test]
        public void LeavingALevelOpensAnotherAndKeepsItPlayable()
        {
            var p = new PlayerProgress();
            Assert.IsTrue(p.LeaveForLater(L(1, 1)));
            Assert.AreEqual(LevelStatus.LeftForLater, p.Status(L(1, 1)));
            Assert.IsTrue(p.CanPlay(L(1, 1)));
            Assert.AreEqual(LevelStatus.Open, p.Status(L(1, 4)));
            Assert.IsFalse(p.LeaveForLater(L(1, 9)), "a closed level can't be left");
            p.RecordSolve(L(1, 1), 3, 3);
            Assert.AreEqual(LevelStatus.Solved, p.Status(L(1, 1)));
            Assert.IsFalse(p.IsLeftForLater(L(1, 1)));
        }

        [Test]
        public void NobodyIsStuckEvenIfEveryLevelIsLeft()
        {
            var p = new PlayerProgress();
            for (int n = 1; n <= 36; n++) Assert.IsTrue(p.LeaveForLater(L(1, n)), "level " + n);
            Assert.IsTrue(p.TryNextLevel(out var next));
            Assert.IsTrue(p.CanPlay(next));
        }

        [Test]
        public void ChapterOpensAt24()
        {
            var p = Solved(1, 23);
            Assert.IsFalse(p.IsChapterOpen(2));
            Assert.AreEqual(LevelStatus.Locked, p.Status(L(2, 1)));
            Assert.AreEqual(GoalKind.NextChapter, p.NextGoal(1).Kind);
            Assert.AreEqual(1, p.NextGoal(1).Remaining);
            Assert.AreEqual(2, p.RecordSolve(L(1, 24), 5, 3).OpenedChapter);
            Assert.AreEqual(LevelStatus.Open, p.Status(L(2, 1)));
        }

        [Test]
        public void GainsArriveAtTheRightLevels()
        {
            var p = Solved(1, 2);
            var gain = p.RecordSolve(L(1, 3), 9, 2);
            Assert.AreEqual((1, 0), (gain.Shard, gain.Story));
            Assert.AreEqual(GoalKind.Story, p.NextGoal(1).Kind);
            Assert.AreEqual(3, p.NextGoal(1).Remaining);
            p.RecordSolve(L(1, 4), 9, 2);
            p.RecordSolve(L(1, 5), 9, 2);
            gain = p.RecordSolve(L(1, 6), 9, 2);
            Assert.AreEqual((2, 1), (gain.Shard, gain.Story));
            Assert.IsTrue(p.IsStoryRevealed(1, 1));
            Assert.AreEqual(1, p.UnreadStories);
            p.MarkSeen(PlayerProgress.StoryKey(1, 1));
            Assert.AreEqual(0, p.UnreadStories);
        }

        [Test]
        public void ReplayKeepsTheBestAndGivesNoShard()
        {
            var p = Solved(1, 3);
            p.RecordSolve(L(1, 4), 9, 1);
            var gain = p.RecordSolve(L(1, 4), 7, 3);
            Assert.AreEqual(2, gain.NewStars);
            Assert.IsTrue(gain.BetterMoves);
            Assert.IsFalse(gain.FirstSolve);
            Assert.AreEqual(0, gain.Shard);
            p.RecordSolve(L(1, 4), 20, 1);
            Assert.AreEqual(3, p.Record(L(1, 4)).Stars);
            Assert.AreEqual(7, p.Record(L(1, 4)).BestMoves);
            Assert.AreEqual(12, p.TotalStars);
            Assert.AreEqual(12, p.StarsIn(1));
        }

        [Test]
        public void FinishingAChapter()
        {
            var p = Solved(1, 35);
            Assert.AreEqual(GoalKind.Sculpture, p.NextGoal(1).Kind);
            var gain = p.RecordSolve(L(1, 36), 5, 3);
            Assert.IsTrue(gain.FinishedChapter);
            Assert.AreEqual(12, gain.Shard);
            Assert.AreEqual(GoalKind.Done, p.NextGoal(1).Kind);
            Assert.IsTrue(p.TryNextLevel(out var next));
            Assert.AreEqual(L(2, 1), next);
        }

        [Test]
        public void NextLevelGoesForwardFirst()
        {
            var p = new PlayerProgress();
            p.RecordSolve(L(1, 2), 4, 3);
            p.TryNextLevel(L(1, 2), out var next);
            Assert.AreEqual(L(1, 3), next);
            p.RecordSolve(L(1, 3), 4, 3); p.RecordSolve(L(1, 4), 4, 3); p.RecordSolve(L(1, 5), 4, 3);
            p.LeaveForLater(L(1, 6));
            p.TryNextLevel(L(1, 6), out next);
            Assert.AreEqual(L(1, 7), next);
            p.TryNextLevel(out next);
            Assert.AreEqual(L(1, 1), next, "Continue starts with the first open level");
        }

        [Test]
        public void EverythingSolvedHasNoNext()
        {
            var p = new PlayerProgress();
            for (int c = 1; c <= 10; c++) for (int n = 1; n <= 36; n++) p.RecordSolve(L(c, n), 5, 3);
            Assert.IsTrue(p.AllSolved);
            Assert.AreEqual(1080, p.TotalStars);
            Assert.AreEqual(60, p.StoriesTotal);
            Assert.IsFalse(p.TryNextLevel(L(10, 36), out _));
        }

        [Test]
        public void AlwaysSomethingToPlayInARandomLife()
        {
            var random = new Random(7);
            var p = new PlayerProgress();
            var at = L(1, 1);
            for (int i = 0; i < 4000 && !p.AllSolved; i++)
            {
                Assert.IsTrue(p.CanPlay(at), at.Label);
                if (random.Next(3) == 0) p.LeaveForLater(at); else p.RecordSolve(at, 5, 1 + random.Next(3));
                if (!p.TryNextLevel(at, out at)) break;
            }
            Assert.IsTrue(p.AllSolved);
        }

        [Test]
        public void DailyWindowIsSevenDays()
        {
            var today = new DateTime(2026, 12, 26);
            Assert.IsTrue(PlayerProgress.IsDailyPlayable(today, today));
            Assert.IsTrue(PlayerProgress.IsDailyPlayable(today.AddDays(-6), today));
            Assert.IsFalse(PlayerProgress.IsDailyPlayable(today.AddDays(-7), today));
            Assert.IsFalse(PlayerProgress.IsDailyPlayable(today.AddDays(1), today));
        }

        [Test]
        public void LevelIdsMatchTheLevelFiles()
        {
            Assert.AreEqual("c03-012", L(3, 12).Id);
            Assert.IsTrue(LevelRef.TryParse("c10-036", out var level));
            Assert.AreEqual(L(10, 36), level);
            Assert.IsFalse(LevelRef.TryParse("c11-001", out _));
            Assert.IsFalse(LevelRef.TryParse("c01-037", out _));
            Assert.IsFalse(LevelRef.TryParse("daily-20261226", out _));
        }
    }
}
