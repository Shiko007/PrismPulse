using System.Collections;
using System.Reflection;
using NUnit.Framework;
using PrismPulse.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace PrismPulse.App.Tests
{
    public class TutorialTests
    {
        private TouchRig _rig;

        [TearDown] public void TearDown() { _rig?.Stop(); _rig = null; }

        private object Board(string field) => typeof(BoardView).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Object.FindAnyObjectByType<BoardView>());

        private IEnumerator Marked(Move move)
        {
            yield return TouchRig.Until(() => (bool)Board("_hasHint"), "the mark for " + move);
            Assert.AreEqual(move, (Move)Board("_hint"));
            Assert.AreEqual(0, _rig.Session.HintsUsed, "a guided step is not a hint");
        }

        [UnityTest]
        public IEnumerator TheFirstLessonsShowEveryTap()
        {
            _rig = new TouchRig();
            yield return _rig.Start(null, 1179, 2556);
            for (int level = 1; level <= 2; level++)
            {
                yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Play && _rig.Session.Level.Number == level && !_rig.Session.Solved, "level " + level);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return _rig.Settle("start");
                Assert.AreEqual(level == 2 ? MarkFocus.Dots : MarkFocus.None, (MarkFocus)Board("_focus"));
                foreach (var move in _rig.Session.Level.Solution)
                {
                    yield return Marked(move);
                    Assert.AreEqual(ChapterCatalog.Step(_rig.Session.Level.Tag, _rig.Session.Moves), _rig.Find<Label>("lesson").text);
                    yield return _rig.Tap(_rig.At(move.From));
                }
                Assert.IsTrue(_rig.Session.Solved);
                yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "solved");
                yield return new WaitForSecondsRealtime(0.4f);
                TouchRig.Raise(_rig.Ui, "NextPressed");
            }
            // The third lesson explains the curves and is for trying alone.
            yield return TouchRig.Until(() => _rig.Session.Level.Number == 3, "level 3");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse((bool)Board("_hasHint"));
            StringAssert.Contains("curves", _rig.Find<Label>("lesson").text);
            Assert.AreEqual(MarkFocus.Curves, (MarkFocus)Board("_focus"));
            foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(Object.FindAnyObjectByType<BoardView>(), "MoveRequested", move);
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "solved");
            TouchRig.Raise(_rig.Ui, "NextPressed");
            yield return TouchRig.Until(() => _rig.Session.Level.Number == 4, "level 4");
            Assert.AreEqual(MarkFocus.None, (MarkFocus)Board("_focus"), "only the lesson has brighter marks");
        }

        [Test]
        public void TheLegendHasTheColoursOfTheBoard()
        {
            for (int i = 1; i < 8; i++)
                Assert.Less(Vector4.Distance(Palette.Display((LightColor)i), Recipe.Shown((LightColor)i)), 0.01f, ((LightColor)i).ToString());
        }

        [UnityTest]
        public IEnumerator WithoutTheMarksNoLessonTalksAboutThem()
        {
            var p = new PlayerProgress();
            p.RecordSolve(new LevelRef(1, 1), 1, 1);
            p.Settings.LightGuides = false;
            _rig = new TouchRig();
            yield return _rig.Start(p, 1179, 2556);
            for (int level = 2; level <= 3; level++)
            {
                TouchRig.Raise(_rig.Ui, "LevelChosen", new LevelRef(1, level));
                yield return new WaitForSecondsRealtime(0.5f);
                string line = _rig.Find<Label>("lesson").text.ToLowerInvariant();
                Assert.AreNotEqual("", line);
                StringAssert.DoesNotContain("dots", line);
                StringAssert.DoesNotContain("curves", line);
                foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(Object.FindAnyObjectByType<BoardView>(), "MoveRequested", move);
                yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "solved");
            }
        }

        [UnityTest]
        public IEnumerator HowToPlayStartsTheFirstLevelsAgain()
        {
            var p = new PlayerProgress();
            for (int n = 1; n <= 12; n++) p.RecordSolve(new LevelRef(1, n), 9, 1);
            _rig = new TouchRig();
            yield return _rig.Start(p, 1179, 2556);
            _rig.Ui.ShowSettings();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return _rig.Tap(_rig.At("tutorial"));
            for (int n = 1; n <= 10; n++)
            {
                Assert.AreEqual(new LevelRef(1, n).Id, _rig.Session.Level.Id);
                foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(Object.FindAnyObjectByType<BoardView>(), "MoveRequested", move);
                yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "solved");
                TouchRig.Raise(_rig.Ui, "NextPressed");
                yield return null;
            }
            Assert.AreEqual("c01-013", _rig.Session.Level.Id, "back to where the player was");
        }
    }
}
