using System;
using System.Collections.Generic;
using PrismPulse.Core.Board;

namespace PrismPulse.Core.Puzzle
{
    /// <summary>One attempt at a level: applies moves by the rules, counts them, and keeps the light up to date.</summary>
    public sealed class PuzzleSession
    {
        private readonly LightTracer _tracer = new LightTracer();
        private readonly Stack<Move> _done = new Stack<Move>();

        public LevelData Level { get; }
        public BoardState Board { get; private set; }
        public LightMap Light { get; } = new LightMap();
        public int Moves => _done.Count;
        public bool Solved => Light.Solved;
        public bool CanUndo => _done.Count > 0 && !Solved;
        public int HintsUsed { get; private set; }

        public PuzzleSession(LevelData level)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            Restart();
        }

        public void Restart()
        {
            Board = Level.Start.Clone();
            _done.Clear();
            HintsUsed = 0;
            _tracer.Trace(Board, Light);
        }

        public bool IsLegal(Move move)
        {
            if (Solved) return false;
            if (move.Kind == MoveKind.Turn) return Board.CanTurn(move.From);
            return move.From != move.To && Board.CanCarry(move.From) && Board.Sockets[move.To];
        }

        /// <summary>Apply a move and retrace. Returns false and changes nothing if it is not allowed.</summary>
        public bool TryMove(Move move)
        {
            if (!IsLegal(move)) return false;
            if (move.Kind == MoveKind.Turn) Board.Turn(move.From, 1);
            else Board.Swap(move.From, move.To);
            _done.Push(move);
            _tracer.Trace(Board, Light);
            return true;
        }

        /// <summary>Take back the last move. The returned move is the one that was undone.</summary>
        public bool TryUndo(out Move undone)
        {
            undone = default;
            if (!CanUndo) return false;
            undone = _done.Pop();
            if (undone.Kind == MoveKind.Turn) Board.Turn(undone.From, -1);
            else Board.Swap(undone.From, undone.To);
            _tracer.Trace(Board, Light);
            return true;
        }

        public void CountHint() => HintsUsed++;

        /// <summary>3 at par or better, 2 within half as many again (at least two extra moves), otherwise 1.</summary>
        public int Stars => !Solved ? 0
            : Moves <= Level.Par ? 3
            : Moves <= Math.Max(Level.Par + 2, Level.Par * 3 / 2) ? 2 : 1;
    }
}
