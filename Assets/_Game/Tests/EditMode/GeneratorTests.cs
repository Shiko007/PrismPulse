using System;
using System.Collections.Generic;
using NUnit.Framework;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.Tests
{
    public class GeneratorTests
    {
        private static void CheckLevel(LevelData l, int minPar = 4)
        {
            var session = new PuzzleSession(l);
            Assert.IsFalse(session.Solved, l.Id);
            foreach (var m in l.Solution) Assert.IsTrue(session.TryMove(m), l.Id);
            Assert.IsTrue(session.Solved, l.Id);
            Assert.AreEqual(l.Par, session.Moves, l.Id);
            Assert.GreaterOrEqual(l.Par, minPar, l.Id);
            var r = new LevelRater().Rate(l.Start, 400000);
            Assert.IsTrue(r.Complete, l.Id);
            Assert.IsFalse(r.FollowerSolves, l.Id);
            Assert.AreEqual(l.Difficulty, r.Difficulty, 0.01f, l.Id);
            Assert.LessOrEqual(l.Par, r.Par, l.Id);
        }

        [Test]
        public void DailyPuzzlesAreGoodAndTheSameForEveryone()
        {
            var seen = new HashSet<string>();
            for (int d = 0; d < 27; d++)
            {
                var date = new DateTime(2026, 12, 26).AddDays(d);
                var a = LevelGenerator.Generate(LevelSpec.ForDaily(date), LevelSpec.DailySeed(date));
                Assert.AreEqual("daily-" + date.ToString("yyyyMMdd"), a.Id);
                CheckLevel(a);
                Assert.GreaterOrEqual(a.Difficulty, 35f, a.Id);
                Assert.IsTrue(seen.Add(LevelCodec.Write(a).Split('|')[6]), "same board twice");
                if (d < 5)
                {
                    var b = LevelGenerator.Generate(LevelSpec.ForDaily(date.AddHours(13)), LevelSpec.DailySeed(date.AddHours(13)));
                    Assert.AreEqual(LevelCodec.Write(a), LevelCodec.Write(b));
                }
            }
        }

        [Test]
        public void EndlessClimbsAndDependsOnTheSeed()
        {
            float early = 0, late = 0;
            int different = 0;
            for (int step = 0; step < 24; step++)
            {
                var a = LevelGenerator.Generate(LevelSpec.ForEndless(step), 1);
                var b = LevelGenerator.Generate(LevelSpec.ForEndless(step), 2);
                CheckLevel(a);
                Assert.AreEqual("endless-" + step, a.Id);
                Assert.GreaterOrEqual(a.Difficulty, 22f, a.Id);
                if (LevelCodec.Write(a) != LevelCodec.Write(b)) different++;
                if (step < 8) early += a.Difficulty;
                if (step >= 16) late += a.Difficulty;
            }
            Assert.Greater(late, early + 40);
            Assert.Greater(different, 18);
        }

        [Test]
        public void AnySeedStillGivesAValidLevel()
        {
            for (ulong seed = 0; seed < 20; seed++)
            {
                var spec = LevelSpec.ForTheme(1 + (int)seed % 10, 25 + (int)seed, new Rng(seed));
                spec.WorkLimit = 6000; // far too little time
                spec.Id = "any";
                CheckLevel(LevelGenerator.Generate(spec, seed));
            }
        }
    }
}
