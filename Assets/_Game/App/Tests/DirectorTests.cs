using System;
using System.Collections;
using NUnit.Framework;
using PrismPulse.Board;
using PrismPulse.Audio;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace PrismPulse.App.Tests
{
    /// <summary>Moments where two things happen at once, and the ends of chapters and of the game.</summary>
    public class DirectorTests
    {
        private TouchRig _rig;

        [SetUp]
        public void SetUp() => _rig = new TouchRig();

        [TearDown]
        public void TearDown() => _rig.Stop();

        private static PlayerProgress Solved(int levels, LevelRef except = default)
        {
            var progress = new PlayerProgress();
            for (int i = 0; i < levels; i++)
            {
                var level = new LevelRef(i / PlayerProgress.LevelsPerChapter + 1, i % PlayerProgress.LevelsPerChapter + 1);
                if (level != except) progress.RecordSolve(level, 9, 2);
            }
            return progress;
        }

        // Older days are never made ahead, so making one takes a while.
        private static DateTime OldDay => new DateTime(2025, 3, 4);

        [UnityTest]
        public IEnumerator APuzzleThatIsReadyTooLateDoesNotInterruptTheMenus()
        {
            yield return _rig.Start(Solved(8));
            yield return _rig.Tap(_rig.At("homeDaily"));
            Assert.AreEqual(UiScreen.Daily, _rig.Ui.Screen);
            TouchRig.Raise(_rig.Ui, "DailyChosen", OldDay);
            Assert.IsNull(_rig.Session);
            _rig.Ui.GoBack();
            yield return TouchRig.Wait(4);
            Assert.AreEqual(UiScreen.Home, _rig.Ui.Screen);
            Assert.IsNull(_rig.Session);
        }

        [UnityTest]
        public IEnumerator MakingAPuzzleIsVisible()
        {
            yield return _rig.Start(Solved(8));
            yield return _rig.Tap(_rig.At("homeDaily"));
            _rig.Ui.UtcToday = () => OldDay;
            _rig.Ui.ShowDaily();
            yield return TouchRig.Wait(0.4f);
            var row = _rig.Find<VisualElement>("dailyList")[2];
            yield return _rig.Tap(_rig.At(row));
            Assert.AreEqual(Strings.Making, row.Q<Label>(className: "day-date").text);
            yield return TouchRig.Until(() => _rig.Session != null, "the daily puzzle");
            Assert.AreEqual(Strings.Date(OldDay.AddDays(-2)), _rig.Find<Label>("playSub").text);
        }

        [UnityTest]
        public IEnumerator EndlessStartsAtOnceFromHome()
        {
            yield return _rig.Start(Solved(8));
            yield return TouchRig.Wait(5);
            yield return _rig.Tap(_rig.At("homeEndless"));
            yield return TouchRig.Frames(2);
            Assert.AreEqual(UiScreen.Play, _rig.Ui.Screen);
            Assert.AreEqual("endless", _rig.Session.Level.Tag);
        }

        [UnityTest]
        public IEnumerator RestartDoesNotRingTheCrystalsAgain()
        {
            yield return _rig.Start();
            _rig.Begin(TouchRig.OneTurn(3));
            yield return TouchRig.Wait(1);
            TouchRig.Raise(_rig.Board, "MoveRequested", _rig.Session.Level.Solution[0]);
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet");
            var audio = TouchRig.Get<AudioDirector>(_rig.Game, "_audio");
            double before = TouchRig.Get<double>(audio, "_nextPhraseNote");
            Assert.Greater(before, 0);
            TouchRig.Raise(_rig.Ui, "RestartPressed");
            yield return TouchRig.Wait(1);
            _rig.AssertBoardMatches("after Replay");
            Assert.AreEqual(before, TouchRig.Get<double>(audio, "_nextPhraseNote"), "a crystal rang although all went dark");
        }

        [UnityTest]
        public IEnumerator TheLessonComesBackWithARestart()
        {
            yield return _rig.Start();
            var lesson = _rig.Find<Label>("lesson");
            Assert.IsTrue(lesson.ClassListContains("on"), "the first level explains something");
            string line = lesson.text;
            _rig.Ui.ShowLesson("Something else");
            TouchRig.Raise(_rig.Ui, "RestartPressed");
            Assert.AreEqual(line, lesson.text);

            foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(_rig.Board, "MoveRequested", move);
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet");
            TouchRig.Raise(_rig.Ui, "RestartPressed");
            Assert.IsTrue(lesson.ClassListContains("on"));
            Assert.AreEqual(line, lesson.text);
        }

        [UnityTest]
        public IEnumerator TheLastLevelOfTheGame()
        {
            var last = new LevelRef(10, 36);
            yield return _rig.Start(Solved(360, last));
            yield return _rig.Tap(_rig.At("homePlay"));
            Assert.AreEqual(last.Id, _rig.Session.Level.Id);

            // Nothing else is left, so leaving it leads home and does not start it again.
            _rig.Ui.OfferLeave();
            yield return TouchRig.Wait(0.4f);
            yield return _rig.Tap(_rig.At("offerYes"));
            Assert.AreEqual(UiScreen.Home, _rig.Ui.Screen);
            yield return TouchRig.Wait(0.4f);
            yield return _rig.Tap(_rig.At("homePlay"));
            Assert.AreEqual(last.Id, _rig.Session.Level.Id);

            foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(_rig.Board, "MoveRequested", move);
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet");
            yield return TouchRig.Wait(1.5f);
            Assert.IsTrue(_rig.Game.Progress.AllSolved);
            yield return _rig.Tap(_rig.At("solvedNext"));
            Assert.AreEqual(UiScreen.ChapterFinished, _rig.Ui.Screen);
            yield return TouchRig.Wait(0.5f);
            yield return _rig.Tap(_rig.At("finishedNext"));
            Assert.AreEqual(UiScreen.Home, _rig.Ui.Screen);

            // With everything solved, the big button starts endless puzzles, and any level can be played again.
            yield return TouchRig.Wait(0.5f);
            yield return _rig.Tap(_rig.At("homePlay"));
            yield return TouchRig.Until(() => _rig.Session != null, "an endless puzzle");
            Assert.AreEqual("endless", _rig.Session.Level.Tag);
            TouchRig.Raise(_rig.Ui, "LevelChosen", new LevelRef(3, 7));
            foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(_rig.Board, "MoveRequested", move);
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet");
            yield return TouchRig.Wait(1);
            yield return _rig.Tap(_rig.At("solvedNext"));
            Assert.AreEqual(UiScreen.Home, _rig.Ui.Screen);
        }

        [UnityTest]
        public IEnumerator EveryNewLevelShowsTheSculptureAndAReplayDoesNot()
        {
            yield return _rig.Start(Solved(13));
            var monument = _rig.Board._stage.GetComponentInChildren<MonumentView>(true);
            int arrived = 0;
            monument.LightArrived += () => arrived++;
            yield return _rig.Tap(_rig.At("homePlay"));
            Assert.IsFalse(Seen());
            foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(_rig.Board, "MoveRequested", move);
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet");
            Assert.IsTrue(Seen());
            yield return TouchRig.Wait(1.5f);
            Assert.AreEqual(1, arrived);
            TouchRig.Raise(_rig.Ui, "RestartPressed");
            Assert.IsFalse(Seen(), "a replay needs the board");
            yield return _rig.Settle("replay");
            _rig.AssertBoardMatches("replay");
            foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(_rig.Board, "MoveRequested", move);
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet again");
            yield return TouchRig.Wait(1.5f);
            Assert.IsFalse(Seen(), "nothing new was built");
            Assert.AreEqual(1, arrived);

            bool Seen() => monument.GetComponentsInChildren<MeshRenderer>(false).Length > 0;
        }

        [UnityTest]
        public IEnumerator TheLastLevelOfAChapterLeadsToTheNext()
        {
            yield return _rig.Start(Solved(35));
            yield return _rig.Tap(_rig.At("homePlay"));
            Assert.AreEqual("c01-036", _rig.Session.Level.Id);
            foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(_rig.Board, "MoveRequested", move);
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet");
            yield return TouchRig.Wait(1.5f);
            yield return _rig.Tap(_rig.At("solvedNext"));
            Assert.AreEqual(UiScreen.ChapterFinished, _rig.Ui.Screen);
            yield return TouchRig.Wait(0.5f);
            yield return _rig.Tap(_rig.At("finishedNext"));
            Assert.AreEqual("c02-001", _rig.Session.Level.Id);
        }

        [UnityTest]
        public IEnumerator ANewDayShowsWhenTheAppComesBack()
        {
            var day = new DateTime(2025, 3, 4);
            var progress = Solved(8);
            progress.RecordDaily(day, 5, 3);
            yield return _rig.Start(progress);
            _rig.Ui.UtcToday = () => day;
            _rig.Ui.ShowHome();
            var sub = _rig.Find<Label>("homeDailySub");
            Assert.AreEqual(Strings.DailySub(progress, day), sub.text);
            _rig.Ui.UtcToday = () => day.AddDays(1);
            _rig.Ui.SendMessage("OnApplicationPause", false);
            Assert.AreEqual(Strings.DailySub(progress, day.AddDays(1)), sub.text);
        }

        [UnityTest, Explicit("Prints how long puzzles take to make")]
        public IEnumerator MakingTimes()
        {
            yield return _rig.Start();
            var maker = new PuzzleMaker();
            var watch = new System.Diagnostics.Stopwatch();
            string line = "MAKING endless:";
            for (int i = 1; i <= 24; i++) { watch.Restart(); maker.Endless(i).Wait(); line += " " + watch.ElapsedMilliseconds; }
            line += " daily:";
            for (int i = 0; i < 18; i++) { watch.Restart(); maker.Daily(OldDay.AddDays(i)).Wait(); line += " " + watch.ElapsedMilliseconds; }
            var campaign = new Campaign();
            line += " hint:";
            for (int c = 1; c <= 10; c++) { var start = campaign.Get(new LevelRef(c, 36)).Start; watch.Restart(); maker.Hint(start).Wait(); line += " " + watch.ElapsedMilliseconds; }
            Debug.Log(line);
        }
    }
}
