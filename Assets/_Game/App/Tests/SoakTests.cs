using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PrismPulse.Board;
using PrismPulse.Core.Puzzle;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace PrismPulse.App.Tests
{
    /// <summary>
    /// Thousands of random touches, sensible and silly, on every screen. Any exception or error in the log fails the test.
    /// The seed is fixed, but puzzles made on other threads arrive when they are ready, so two runs are alike and not identical.
    /// </summary>
    public class SoakTests
    {
        private const int Steps = 4000, CheckEvery = 25, TourEvery = 400;
        private TouchRig _rig;
        private System.Random _random;
        private readonly Dictionary<UiScreen, int> _visits = new Dictionary<UiScreen, int>();

        [TearDown]
        public void TearDown() => _rig.Stop();

        [UnityTest, Timeout(600000)]
        public IEnumerator RandomTouchesNeverBreakTheGame()
        {
            _random = new System.Random(20251);
            var progress = new PlayerProgress();
            for (int c = 1; c <= 9; c++) for (int n = 1; n <= (c == 1 ? 36 : 25); n++) progress.RecordSolve(new LevelRef(c, n), 20, 1);
            _rig = new TouchRig();
            yield return _rig.Start(progress);
            // Time runs in fixed large steps, so animations settle in few frames.
            Time.captureDeltaTime = 1 / 30f;
            Application.targetFrameRate = -1;

            int solved = 0;
            (long bytes, int objects, int pieces) half = default;
            for (int step = 1; step <= Steps; step++)
            {
                if (step % TourEvery == 0) yield return Tour(step / TourEvery);
                else if (_rig.Session != null && _random.Next(60) == 0 && Solve()) solved++;
                else yield return Act();
                yield return TouchRig.Frames(_random.Next(4));
                _visits[_rig.Ui.Screen] = _visits.TryGetValue(_rig.Ui.Screen, out int n) ? n + 1 : 1;

                bool playing = _rig.Ui.Screen == UiScreen.Play || _rig.Ui.Screen == UiScreen.Solved;
                Assert.AreEqual(playing, _rig.Session != null, "step " + step + " on " + _rig.Ui.Screen);
                if (step % CheckEvery == 0)
                {
                    yield return _rig.Settle("step " + step);
                    _rig.AssertBoardMatches("step " + step);
                }
                if (step == Steps / 2) half = Weigh();
            }

            var end = Weigh();
            string visits = "";
            foreach (var pair in _visits) visits += " " + pair.Key + ":" + pair.Value;
            Debug.Log($"SOAK solved {solved}, screens{visits}, managed {half.bytes / 1024} to {end.bytes / 1024} KB, objects {half.objects} to {end.objects}, pieces {half.pieces} to {end.pieces}");
            Assert.Greater(solved, 10);
            foreach (UiScreen screen in Enum.GetValues(typeof(UiScreen)))
                if (screen != UiScreen.None) Assert.IsTrue(_visits.ContainsKey(screen), screen + " was never seen, only" + visits);
            Assert.Less(end.bytes - half.bytes, 6 << 20, "managed memory keeps growing");
            // The board keeps every piece it ever needed, about 16 objects each, for reuse. Nothing else may pile up.
            Assert.Less(end.pieces, 150, "pieces are not reused");
            Assert.LessOrEqual(end.objects - half.objects, (end.pieces - half.pieces) * 20 + 50, "engine objects keep growing");
            new ProgressStore(_rig.Save).Load(out var saved);
            Assert.AreEqual(_rig.Game.Progress.TotalSolved, saved.TotalSolved, "every solve is on the disk");
        }

        private (long bytes, int objects, int pieces) Weigh()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            int pieces = TouchRig.Get<List<PieceView>>(_rig.Board, "_active").Count;
            foreach (var spare in TouchRig.Get<Dictionary<int, Stack<PieceView>>>(_rig.Board, "_pool").Values) pieces += spare.Count;
            return (GC.GetTotalMemory(true), Resources.FindObjectsOfTypeAll<UnityEngine.Object>().Length, pieces);
        }

        /// <summary>Chance rarely leads to the end of a chapter or to a daily puzzle, so go there on purpose now and then.</summary>
        private IEnumerator Tour(int stop)
        {
            if (stop % 2 == 0) { _rig.Ui.ShowChapterFinished(1); yield break; }
            _rig.Ui.ShowDaily();
            _visits[UiScreen.Daily] = _visits.TryGetValue(UiScreen.Daily, out int n) ? n + 1 : 1;
            yield return new WaitForSecondsRealtime(0.5f); // screens fade in real time, and take no touches before
            yield return _rig.Tap(_rig.At(_rig.Find<VisualElement>("dailyList")[stop % PlayerProgress.DailyWindow]));
            yield return TouchRig.Until(() => _rig.Session != null, "a daily puzzle");
            Assert.AreEqual("daily", _rig.Session.Level.Tag);
        }

        /// <summary>Play the known solution, so that the screens after a solve come up too.</summary>
        private bool Solve()
        {
            if (_rig.Ui.Screen != UiScreen.Play || _rig.Session.Solved) return false;
            TouchRig.Raise(_rig.Ui, "RestartPressed");
            foreach (var move in _rig.Session.Level.Solution) TouchRig.Raise(_rig.Board, "MoveRequested", move);
            Assert.IsTrue(_rig.Session.Solved, _rig.Session.Level.Id);
            return true;
        }

        private IEnumerator Act()
        {
            int dice = _random.Next(100);
            bool board = _rig.Ui.Screen == UiScreen.Play;
            if (board && dice < 45) return _rig.Tap(_rig.At(AnyCell()), 1);
            if (board && dice < 60) return _rig.Drag(_rig.At(AnyCell(true)), _rig.At(AnyCell(true)));
            if (board && dice < 68) return TwoFingers();
            if (board && dice < 72) return Lost();
            if (board && dice < 75) { return OfferHelp(); }
            if (dice < 90 && AnyButton(out var at)) return _rig.Tap(at);
            if (dice < 92) return _rig.Click(AnyPlace());
            if (dice < 95) return _rig.Drag(AnyPlace(), AnyPlace());
            if (dice < 96) { _rig.Ui.GoBack(); return TouchRig.Frames(1); }
            if (dice < 97) { _rig.Game.SendMessage("OnApplicationPause", true); _rig.Board.SendMessage("OnApplicationPause", true); return TouchRig.Frames(1); }
            return _rig.Tap(AnyPlace());
        }

        private IEnumerator TwoFingers()
        {
            var from = _rig.At(AnyCell(true));
            var to = _rig.At(AnyCell(true));
            yield return _rig.Drag(from, to, 1, false);
            Vector2 other = _random.Next(2) == 0 && AnyButton(out var at) ? at : AnyPlace();
            yield return _rig.Tap(other, 2);
            _rig.Slide(1, to + Vector2.one * 30);
            yield return null;
            _rig.Up(1, to);
            yield return TouchRig.Frames(1);
        }

        private IEnumerator Lost()
        {
            var from = _rig.At(AnyCell(true));
            var to = _rig.At(AnyCell(true));
            yield return _rig.Drag(from, to, 1, false);
            _rig.Lose(1, to);
            yield return TouchRig.Frames(2);
        }

        private IEnumerator OfferHelp()
        {
            _rig.Ui.Offer(_random.Next(2) == 0 ? HelpOffer.Hint : HelpOffer.LeaveForLater);
            yield return TouchRig.Frames(2);
            if (_random.Next(2) == 0) yield return _rig.Tap(_rig.At("offerYes"));
        }

        private int AnyCell(bool carried = false)
        {
            var b = _rig.Session.Board;
            int cell = _random.Next(b.Count);
            for (int i = 0; carried && i < b.Count && !b.Sockets[cell]; i++) cell = (cell + 1) % b.Count;
            return cell;
        }

        private Vector2 AnyPlace() => new Vector2(_random.Next(Screen.width), _random.Next(Screen.height));

        private bool AnyButton(out Vector2 at)
        {
            var seen = new List<Vector2>();
            foreach (var button in _rig.Buttons())
            {
                if (button.resolvedStyle.visibility != Visibility.Visible || button.resolvedStyle.display == DisplayStyle.None) continue;
                var p = _rig.At(button);
                if (p.x > 0 && p.y > 0 && p.x < Screen.width && p.y < Screen.height && _rig.Ui.PointerOverUI(p)) seen.Add(p);
            }
            at = seen.Count > 0 ? seen[_random.Next(seen.Count)] : default;
            return seen.Count > 0;
        }
    }
}
