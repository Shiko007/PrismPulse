using System.Collections;
using NUnit.Framework;
using PrismPulse.Core.Light;
using PrismPulse.Meta;
using PrismPulse.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PrismPulse.App.Tests
{
    /// <summary>Real touches and clicks on the running game: a phone upright and on its side, and a tablet.</summary>
    [TestFixture(1179, 2556)]
    [TestFixture(2556, 1179)]
    [TestFixture(2048, 2732)]
    public class TouchTests
    {
        private readonly int _width, _height;
        private TouchRig _rig;

        public TouchTests(int width, int height) { _width = width; _height = height; }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _rig = new TouchRig();
            yield return _rig.Start(null, _width, _height);
            _rig.Begin(TouchRig.Everything());
            yield return TouchRig.Wait(1.2f);
        }

        [TearDown]
        public void TearDown() => _rig.Stop();

        private int Cell(int col, int row) => _rig.Session.Board.Index(col, row);
        private int Rotation(int cell) => _rig.Session.Board.Cells[cell].Rotation;

        private IEnumerator Settled(string when)
        {
            yield return TouchRig.Wait(0.8f);
            _rig.AssertBoardMatches(when);
        }

        [UnityTest]
        public IEnumerator EveryPieceAnswersATap()
        {
            var board = _rig.Session.Board;
            int moves = 0;
            for (int i = 0; i < board.Count; i++)
            {
                if (board.Cells[i].IsEmpty) continue;
                int before = Rotation(i);
                bool turns = board.CanTurn(i);
                yield return _rig.Tap(_rig.At(i));
                if (turns) moves++;
                Assert.AreEqual(moves, _rig.Session.Moves, "after a tap on " + board.Cells[i].Kind);
                Assert.AreEqual(turns ? (before + 1) % OpticCatalog.Period(board.Cells[i].Kind) : before, Rotation(i), board.Cells[i].Kind.ToString());
            }
            Assert.AreEqual(10, moves);
            yield return Settled("after tapping everything");
        }

        [UnityTest]
        public IEnumerator TheMouseWorksToo()
        {
            yield return _rig.Click(_rig.At(Cell(0, 0)));
            Assert.AreEqual(1, _rig.Session.Moves);
            yield return _rig.Click(_rig.At("playUndo"));
            Assert.AreEqual(0, _rig.Session.Moves);
            yield return Settled("after the mouse");
        }

        [UnityTest]
        public IEnumerator PiecesCanBeCarriedSwappedAndPutBack()
        {
            int a = Cell(0, 4), b = Cell(2, 4), empty = Cell(4, 4);
            yield return _rig.Drag(_rig.At(a), _rig.At(empty));
            Assert.AreEqual(PieceKind.Splitter, _rig.Session.Board.Cells[empty].Kind);
            yield return _rig.Drag(_rig.At(empty), _rig.At(b));
            Assert.AreEqual(PieceKind.Splitter, _rig.Session.Board.Cells[b].Kind);
            Assert.AreEqual(PieceKind.Filter, _rig.Session.Board.Cells[empty].Kind);
            Assert.AreEqual(2, _rig.Session.Moves);
            yield return Settled("after two carries");

            // No socket there, outside the board, and back on its own place: nothing happens.
            yield return _rig.Drag(_rig.At(b), _rig.At(Cell(2, 1)));
            yield return _rig.Drag(_rig.At(b), Vector2.one);
            yield return _rig.Drag(_rig.At(b), _rig.At(b) + 0.4f * (_rig.At(Cell(2, 3)) - _rig.At(b)));
            Assert.AreEqual(2, _rig.Session.Moves);
            yield return Settled("after dropping in wrong places");
        }

        [UnityTest]
        public IEnumerator AFixedPieceCannotBeDragged()
        {
            yield return _rig.Drag(_rig.At(Cell(0, 0)), _rig.At(Cell(4, 4)));
            yield return _rig.Drag(_rig.At(Cell(2, 2)), _rig.At(Cell(4, 4)));
            Assert.AreEqual(0, _rig.Session.Moves);
            yield return Settled("after dragging fixed pieces");
        }

        [UnityTest]
        public IEnumerator ASecondFingerDoesNotDisturbADrag()
        {
            int from = Cell(0, 4), to = Cell(4, 4);
            yield return _rig.Drag(_rig.At(from), _rig.At(to), 1, false);
            yield return _rig.Tap(_rig.At(Cell(0, 0)), 2);
            yield return _rig.Drag(_rig.At(Cell(2, 4)), _rig.At(Cell(2, 5)), 2);
            Assert.AreEqual(0, _rig.Session.Moves);
            _rig.Up(1, _rig.At(to));
            yield return TouchRig.Frames(2);
            Assert.AreEqual(1, _rig.Session.Moves);
            Assert.AreEqual(PieceKind.Splitter, _rig.Session.Board.Cells[to].Kind);
            yield return Settled("after two fingers");
        }

        [UnityTest]
        public IEnumerator ACancelledTouchPutsThePieceBack()
        {
            yield return _rig.Drag(_rig.At(Cell(0, 4)), _rig.At(Cell(4, 4)), 1, false);
            _rig.Lose(1, _rig.At(Cell(4, 4)));
            yield return TouchRig.Frames(2);
            Assert.AreEqual(0, _rig.Session.Moves);
            yield return Settled("after a cancelled drag");
            _rig.Down(1, _rig.At(Cell(0, 0)));
            yield return null;
            _rig.Lose(1, _rig.At(Cell(0, 0)));
            yield return TouchRig.Frames(2);
            Assert.AreEqual(0, _rig.Session.Moves);
            yield return _rig.Tap(_rig.At(Cell(0, 0)));
            Assert.AreEqual(1, _rig.Session.Moves, "the next tap still counts");
        }

        [UnityTest]
        public IEnumerator UndoDuringADrag()
        {
            int a = Cell(0, 4), b = Cell(4, 4), c = Cell(2, 5);
            yield return _rig.Drag(_rig.At(a), _rig.At(b));
            Assert.AreEqual(1, _rig.Session.Moves);

            // The piece in the hand is the one that Undo sends home.
            yield return _rig.Drag(_rig.At(b), _rig.At(c), 1, false);
            yield return _rig.Tap(_rig.At("playUndo"), 2);
            Assert.AreEqual(0, _rig.Session.Moves);
            _rig.Slide(1, _rig.At(Cell(2, 4)));
            yield return TouchRig.Frames(2);
            _rig.Up(1, _rig.At(c));
            yield return Settled("after undo during a drag");
            Assert.AreEqual(0, _rig.Session.Moves);
        }

        [UnityTest]
        public IEnumerator RestartAndBackDuringADrag()
        {
            int a = Cell(0, 4), b = Cell(4, 4);
            yield return _rig.Tap(_rig.At(Cell(0, 0)));
            yield return _rig.Drag(_rig.At(a), _rig.At(b), 1, false);
            yield return _rig.Tap(_rig.At("playRestart"), 2);
            _rig.Up(1, _rig.At(b));
            yield return Settled("after restart during a drag");
            Assert.AreEqual(0, _rig.Session.Moves);

            yield return _rig.Drag(_rig.At(a), _rig.At(b), 1, false);
            yield return _rig.Tap(_rig.At("playBack"), 2);
            Assert.AreEqual(UiScreen.Levels, _rig.Ui.Screen);
            _rig.Slide(1, Vector2.one * 50);
            _rig.Up(1, Vector2.one * 50);
            yield return Settled("after leaving during a drag");
        }

        [UnityTest]
        public IEnumerator FastTapsAreNotLost()
        {
            Vector2 mirror = _rig.At(Cell(0, 0)), splitter = _rig.At(Cell(2, 0));
            // Twelve complete taps inside three frames, then ten more on two pieces in turn.
            for (int i = 0; i < 12; i++)
            {
                _rig.Down(i + 1, mirror);
                _rig.Up(i + 1, mirror);
                if (i % 4 == 3) yield return null;
            }
            yield return null;
            Assert.AreEqual(12, _rig.Session.Moves);
            for (int i = 0; i < 10; i++)
            {
                _rig.Down(20 + i, i % 2 == 0 ? mirror : splitter);
                yield return null;
                _rig.Up(20 + i, i % 2 == 0 ? mirror : splitter);
            }
            yield return TouchRig.Frames(2);
            Assert.AreEqual(22, _rig.Session.Moves);
            yield return Settled("after fast taps");
        }

        [UnityTest]
        public IEnumerator ASloppyTapStillTurnsACarriedPiece()
        {
            int cell = Cell(0, 4);
            var at = _rig.At(cell);
            float size = _rig.At(Cell(1, 4)).x - at.x;
            _rig.Down(1, at);
            yield return null;
            _rig.Slide(1, at + new Vector2(size * 0.2f, 0));
            yield return null;
            _rig.Up(1, at + new Vector2(size * 0.22f, 0));
            yield return TouchRig.Frames(2);
            Assert.AreEqual(1, _rig.Session.Moves);
            yield return Settled("after a sloppy tap");
        }

        [UnityTest]
        public IEnumerator ButtonsTakeTheirTouches()
        {
            yield return _rig.Tap(_rig.At(Cell(0, 0)));
            yield return _rig.Tap(_rig.At("playHint"));
            yield return _rig.Tap(_rig.At("playUndo"));
            Assert.AreEqual(0, _rig.Session.Moves);
            yield return _rig.Tap(_rig.At("playUndo"));
            Assert.AreEqual(0, _rig.Session.Moves);
            yield return _rig.Tap(_rig.At(Cell(2, 0)));
            yield return _rig.Tap(_rig.At("playRestart"));
            Assert.AreEqual(0, _rig.Session.Moves);
            Assert.IsTrue(_rig.Ui.PointerOverUI(_rig.At("playUndo")));
            Assert.IsFalse(_rig.Ui.PointerOverUI(_rig.At(Cell(2, 2))));

            // With a piece right under a button, only the button may answer.
            var button = _rig.At("playUndo");
            _rig.Board.SetViewport(new Rect(0, 0, 1, 1));
            var camera = _rig.Board._stage.Camera;
            float depth = camera.WorldToScreenPoint(Board.BoardSpace.Centre(_rig.Session.Board, Cell(0, 0))).z;
            camera.transform.position += camera.ScreenToWorldPoint((Vector3)_rig.At(Cell(0, 0)) + Vector3.forward * depth) - camera.ScreenToWorldPoint((Vector3)button + Vector3.forward * depth);
            Assert.Less(Vector2.Distance(button, _rig.At(Cell(0, 0))), 60);
            yield return _rig.Tap(button);
            Assert.AreEqual(0, _rig.Session.Moves);
        }

        [UnityTest]
        public IEnumerator SolvingByTouchLeadsOn()
        {
            _rig.Begin(TouchRig.OneTurn());
            yield return TouchRig.Wait(1);
            yield return _rig.Tap(_rig.At(Cell(0, 1)));
            Assert.IsTrue(_rig.Session.Solved);
            yield return _rig.Tap(_rig.At(Cell(0, 1)));
            Assert.AreEqual(1, _rig.Session.Moves, "the board is closed during the wave");
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet");
            yield return TouchRig.Wait(0.8f);
            // Two quick taps on Next must not skip a level.
            var next = _rig.At("solvedNext");
            yield return _rig.Tap(next);
            yield return _rig.Tap(next);
            Assert.AreEqual(UiScreen.Play, _rig.Ui.Screen);
            Assert.AreEqual("c01-002", _rig.Session.Level.Id);
            yield return Settled("in the next level");
        }

        [UnityTest]
        public IEnumerator LeavingDuringTheWave()
        {
            _rig.Begin(TouchRig.OneTurn());
            yield return TouchRig.Wait(1);
            yield return _rig.Tap(_rig.At(Cell(0, 1)));
            yield return _rig.Tap(_rig.At("playBack"));
            Assert.AreEqual(UiScreen.Levels, _rig.Ui.Screen);
            yield return TouchRig.Wait(2);
            Assert.AreEqual(UiScreen.Levels, _rig.Ui.Screen, "the sheet of a level that was left must not come up");
            new ProgressStore(_rig.Save).Load(out var saved);
            Assert.AreEqual(1, saved.TotalSolved);
        }

        [UnityTest]
        public IEnumerator ReplayOpensTheBoardAgain()
        {
            _rig.Begin(TouchRig.OneTurn());
            yield return TouchRig.Wait(1);
            yield return _rig.Tap(_rig.At(Cell(0, 1)));
            yield return TouchRig.Until(() => _rig.Ui.Screen == UiScreen.Solved, "the solved sheet");
            yield return TouchRig.Wait(0.8f);
            yield return _rig.Tap(_rig.At("solvedReplay"));
            Assert.AreEqual(UiScreen.Play, _rig.Ui.Screen);
            Assert.IsFalse(_rig.Session.Solved);
            yield return Settled("after Replay");
            yield return _rig.Tap(_rig.At(Cell(0, 1)));
            Assert.IsTrue(_rig.Session.Solved);
        }
    }
}
