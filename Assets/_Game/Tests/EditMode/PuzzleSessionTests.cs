using NUnit.Framework;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.Tests
{
    public class PuzzleSessionTests
    {
        // A red lamp shines east at a wrongly turned mirror; the crystal is north of it. A spare socket sits at the end.
        private static LevelData Level()
        {
            var b = new BoardState(4, 2);
            b.Cells[4] = new Cell { Kind = PieceKind.Source, Rotation = 1, Color = LightColor.Red };
            b.Cells[7] = new Cell { Kind = PieceKind.Mirror, Rotation = 1, CanTurn = true };
            b.Cells[2] = new Cell { Kind = PieceKind.Target, Color = LightColor.Red };
            b.Sockets[6] = b.Sockets[7] = true;
            return new LevelData { Id = "t", Start = b, Par = 2, Solution = new[] { Move.Turn(7), Move.Carry(7, 6) } };
        }

        [Test]
        public void SolutionSolvesWithThreeStars()
        {
            var s = new PuzzleSession(Level());
            foreach (var m in s.Level.Solution) Assert.IsTrue(s.TryMove(m));
            Assert.IsTrue(s.Solved);
            Assert.AreEqual(3, s.Stars);
            Assert.IsFalse(s.TryMove(Move.Turn(6)), "a solved board is finished");
        }

        [Test]
        public void IllegalMovesChangeNothing()
        {
            var s = new PuzzleSession(Level());
            Assert.IsFalse(s.TryMove(Move.Turn(4)));
            Assert.IsFalse(s.TryMove(Move.Carry(7, 5)), "not a socket");
            Assert.IsFalse(s.TryMove(Move.Carry(6, 7)), "nothing to carry");
            Assert.AreEqual(0, s.Moves);
        }

        [Test]
        public void UndoTakesBackTurnsAndCarries()
        {
            var s = new PuzzleSession(Level());
            s.TryMove(Move.Carry(7, 6));
            s.TryMove(Move.Turn(6));
            Assert.IsTrue(s.Solved);
            Assert.IsFalse(s.CanUndo);

            s.Restart();
            s.TryMove(Move.Turn(7));
            s.TryMove(Move.Turn(7));
            Assert.IsTrue(s.TryUndo(out var m));
            Assert.AreEqual(MoveKind.Turn, m.Kind);
            Assert.AreEqual(0, s.Board.Cells[7].Rotation);
            s.TryUndo(out _);
            Assert.AreEqual(1, s.Board.Cells[7].Rotation);
            Assert.AreEqual(0, s.Moves);
        }

        [Test]
        public void PlayingNeverChangesTheLevel()
        {
            var level = Level();
            new PuzzleSession(level).TryMove(Move.Turn(7));
            Assert.AreEqual(1, level.Start.Cells[7].Rotation);
        }
    }
}
