using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PrismPulse.Board;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PrismPulse.App.Tests
{
    /// <summary>Plays the real scene the way a player does: moves come from the board, buttons from the screens.</summary>
    public class PlayThroughTests
    {
        private string _save;
        private GameDirector _game;
        private BoardView _board;
        private GameUI _ui;

        [UnitySetUp]
        public IEnumerator Load()
        {
            _save = Path.Combine(Application.temporaryCachePath, "test-" + Guid.NewGuid().ToString("N"), "progress.json");
            Directory.CreateDirectory(Path.GetDirectoryName(_save));
            yield return Reload();
        }

        [TearDown]
        public void Clean()
        {
            Time.timeScale = 1;
            Directory.Delete(Path.GetDirectoryName(_save), true);
        }

        private IEnumerator Reload()
        {
            SceneManager.sceneLoaded += Prepare;
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            SceneManager.sceneLoaded -= Prepare;
            yield return null;
            yield return null;
        }

        // Runs between Awake and Start.
        private void Prepare(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out GameDirector game)) _game = game;
                _board = root.GetComponentInChildren<BoardView>(true) ?? _board;
                _ui = root.GetComponentInChildren<GameUI>(true) ?? _ui;
            }
            _game.SavePath = _save;
        }

        private static void Raise(object target, string name, params object[] args)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            ((Delegate)field.GetValue(target))?.DynamicInvoke(args);
        }

        private IEnumerator Until(Func<bool> done, string what, float seconds = 8)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Waited too long for: " + what);
                yield return null;
            }
        }

        private IEnumerator Solve()
        {
            var level = _game.Session.Level;
            foreach (var move in level.Solution)
            {
                Raise(_board, "MoveRequested", move);
                yield return null;
            }
            Assert.IsTrue(_game.Session.Solved, level.Id);
            Assert.AreEqual(3, _game.Session.Stars, level.Id);
            yield return Until(() => _ui.Screen == UiScreen.Solved, "solved screen of " + level.Id);
        }

        [UnityTest]
        public IEnumerator FirstLaunchStartsTheFirstPuzzle()
        {
            Assert.AreEqual(UiScreen.Play, _ui.Screen);
            Assert.AreEqual("c01-001", _game.Session.Level.Id);
            yield return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheFirstChapterCanBePlayedToItsEnd()
        {
            Time.timeScale = 4;
            for (int i = 1; i <= PlayerProgress.LevelsPerChapter; i++)
            {
                Assert.AreEqual(new LevelRef(1, i).Id, _game.Session.Level.Id);
                yield return Solve();
                Raise(_ui, "NextPressed");
                yield return null;
            }
            Assert.AreEqual(12, _game.Progress.ShardsIn(1));
            Assert.AreEqual(2, _game.Session.Level.Chapter);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryChapterShowsAndSolvesItsHardestLevel()
        {
            Time.timeScale = 4;
            var campaign = new Campaign();
            for (int chapter = 1; chapter <= PlayerProgress.ChapterCount; chapter++)
            {
                foreach (int number in new[] { 1, 20, 36 })
                {
                    var level = new LevelRef(chapter, number);
                    var data = campaign.Get(level);
                    var begin = typeof(GameDirector).GetMethod("Begin", BindingFlags.Instance | BindingFlags.NonPublic);
                    begin.Invoke(_game, new object[] { data, PlayInfo.ForLevel(level, data.Par, 0), chapter });
                    yield return null;
                    yield return Solve();
                }
            }
        }

        [UnityTest]
        public IEnumerator ProgressSurvivesARestart()
        {
            yield return Solve();
            yield return Reload();
            Assert.AreEqual(UiScreen.Home, _ui.Screen);
            Assert.IsTrue(_game.Progress.IsSolved(new LevelRef(1, 1)));
            Raise(_ui, "PlayPressed");
            yield return null;
            Assert.AreEqual("c01-002", _game.Session.Level.Id);
        }

        [UnityTest]
        public IEnumerator HintUndoAndRestartWork()
        {
            var first = _game.Session.Level.Solution[0];
            Raise(_ui, "HintPressed");
            yield return Until(() => _game.Session.HintsUsed == 1, "a hint");
            Assert.IsFalse(_game.Session.Solved);
            if (_game.Session.Level.Par > 1)
            {
                Raise(_board, "MoveRequested", first);
                Assert.AreEqual(1, _game.Session.Moves);
                Raise(_ui, "UndoPressed");
                Assert.AreEqual(0, _game.Session.Moves);
            }
            Raise(_ui, "RestartPressed");
            yield return Solve();
        }

        [UnityTest]
        public IEnumerator DailyAndEndlessCanBeSolved()
        {
            Time.timeScale = 4;
            Raise(_ui, "DailyChosen", DateTime.UtcNow.Date);
            yield return Until(() => _game.Session.Level.Chapter == 0, "the daily puzzle");
            yield return Solve();
            Assert.IsTrue(_game.Progress.IsDailySolved(DateTime.UtcNow.Date));

            var daily = _game.Session.Level;
            Raise(_ui, "EndlessChosen");
            yield return Until(() => _game.Session.Level != daily, "an endless puzzle");
            yield return Solve();
            Assert.AreEqual(2, _game.Progress.EndlessStep);
        }
    }
}
