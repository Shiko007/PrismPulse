using System;
using System.IO;
using NUnit.Framework;
using PrismPulse.Meta;

namespace PrismPulse.Tests
{
    public sealed class MetaStoreTests
    {
        private string _folder;
        private string _path;

        [SetUp] public void SetUp() { _folder = Path.Combine(Path.GetTempPath(), "prism-" + Guid.NewGuid().ToString("N")); _path = Path.Combine(_folder, "progress.json"); }
        [TearDown] public void TearDown() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

        private static PlayerProgress Sample()
        {
            var p = new PlayerProgress();
            p.RecordSolve(new LevelRef(1, 1), 3, 3);
            p.RecordSolve(new LevelRef(1, 2), 8, 1);
            p.LeaveForLater(new LevelRef(1, 3));
            p.RecordDaily(new DateTime(2026, 12, 24), 11, 2);
            p.RecordEndless(1);
            p.MarkSeen("lesson:\"quoted\" \\ \n \u00e4");
            p.Settings.Music = 0.25f;
            p.Settings.ColorSymbols = true;
            p.Settings.Haptics = false;
            p.Settings.LightGuides = false;
            return p;
        }

        [Test]
        public void EverythingSurvivesARoundTrip()
        {
            var store = new ProgressStore(_path);
            Assert.AreEqual(LoadOutcome.New, store.Load(out _));
            Assert.IsTrue(store.Save(Sample()));
            Assert.AreEqual(LoadOutcome.Loaded, new ProgressStore(_path).Load(out var p));
            Assert.AreEqual(1, p.Record(new LevelRef(1, 2)).Stars);
            Assert.AreEqual(8, p.Record(new LevelRef(1, 2)).BestMoves);
            Assert.AreEqual(2, p.TotalSolved);
            Assert.AreEqual(4, p.TotalStars);
            Assert.IsTrue(p.IsLeftForLater(new LevelRef(1, 3)));
            Assert.AreEqual(2, p.Daily(new DateTime(2026, 12, 24)).Stars);
            Assert.AreEqual(2, p.EndlessStep);
            Assert.IsTrue(p.HasSeen("lesson:\"quoted\" \\ \n \u00e4"));
            Assert.AreEqual(0.25f, p.Settings.Music, 1e-5f);
            Assert.IsTrue(p.Settings.ColorSymbols);
            Assert.IsFalse(p.Settings.Haptics);
            Assert.IsFalse(p.Settings.LightGuides);
        }

        [Test]
        public void ADamagedFileFallsBackToTheBackup()
        {
            var store = new ProgressStore(_path);
            var p = Sample();
            store.Save(p);
            p.RecordSolve(new LevelRef(1, 4), 5, 3);
            store.Save(p);
            string text = File.ReadAllText(_path);
            File.WriteAllText(_path, text.Substring(0, text.Length / 2));

            var again = new ProgressStore(_path);
            Assert.AreEqual(LoadOutcome.Recovered, again.Load(out var old));
            Assert.AreEqual(2, old.TotalSolved);
            // Saving now must not replace the good backup with the damaged file.
            again.Save(old);
            File.WriteAllText(_path, "");
            Assert.AreEqual(LoadOutcome.Recovered, new ProgressStore(_path).Load(out old));
            Assert.AreEqual(2, old.TotalSolved);
        }

        [Test]
        public void ACrashBetweenTheMovesLosesNothing()
        {
            var store = new ProgressStore(_path);
            var p = Sample();
            store.Save(p);
            p.RecordSolve(new LevelRef(1, 4), 5, 3);
            store.Save(p);
            File.Move(_path, _path + ".new"); // the new file was written, but never reached its place
            Assert.AreEqual(LoadOutcome.Recovered, new ProgressStore(_path).Load(out var loaded));
            Assert.AreEqual(3, loaded.TotalSolved);
        }

        [Test]
        public void HopelessFilesAreKeptAndTheGameStarts()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(_path, "{\"version\":1,\"levels\":{");
            File.WriteAllText(_path + ".bak", "\0\0\0\0");
            Assert.AreEqual(LoadOutcome.Lost, new ProgressStore(_path).Load(out var p));
            Assert.IsTrue(p.IsNewPlayer);
            Assert.IsTrue(File.Exists(_path + ".damaged"));
        }

        [Test]
        public void OneBadEntryDoesNotCostTheSave()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(_path, "{\"version\":1,\"chapter\":9,\"levels\":{\"c01-001\":[3,2,0],\"c99-001\":[3,2,0],\"c01-002\":[7,2,0],\"c01-003\":\"x\"},\"settings\":{\"music\":5}}");
            Assert.AreEqual(LoadOutcome.Loaded, new ProgressStore(_path).Load(out var p));
            Assert.AreEqual(1, p.TotalSolved);
            Assert.AreEqual(1, p.CurrentChapter, "chapter 9 is closed");
            Assert.AreEqual(1f, p.Settings.Music);
        }

        [Test]
        public void StarsOfAnOldSaveMoveWithTheirLevels()
        {
            Directory.CreateDirectory(_folder);
            // Version 1: a lesson that is gone now was 2-1, the wedge lesson 8-1 and the last finale 10-36.
            File.WriteAllText(_path, "{\"version\":1,\"chapter\":8,\"levels\":{\"c01-001\":[3,1,0],\"c02-001\":[2,4,0],\"c08-001\":[1,9,0],\"c10-036\":[0,0,1]}}");
            Assert.AreEqual(LoadOutcome.Loaded, new ProgressStore(_path).Load(out var p));
            Assert.AreEqual(3, p.TotalSolved);
            Assert.AreEqual(3, p.Record(new LevelRef(1, 1)).Stars);
            Assert.AreEqual(4, p.Record(new LevelRef(1, 9)).BestMoves);
            Assert.AreEqual(9, p.Record(new LevelRef(3, 1)).BestMoves);
            Assert.IsTrue(p.IsLeftForLater(new LevelRef(10, 36)));
            Assert.IsFalse(p.IsChapterOpen(2), "its new pieces need their lessons first");
            Assert.AreEqual(1, p.CurrentChapter);
            // Saved again, nothing moves a second time.
            Assert.IsTrue(new ProgressStore(_path).Save(p));
            Assert.AreEqual(LoadOutcome.Loaded, new ProgressStore(_path).Load(out p));
            Assert.AreEqual(4, p.Record(new LevelRef(1, 9)).BestMoves);
            Assert.AreEqual(3, p.TotalSolved);
        }
    }
}
