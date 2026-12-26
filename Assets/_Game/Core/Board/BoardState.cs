using System;
using PrismPulse.Core.Light;

namespace PrismPulse.Core.Board
{
    /// <summary>
    /// The whole board. Cells are indexed row * Width + col, with row 0 at the top.
    /// A piece standing on a socket can be carried to any other socket; everything else stays put.
    /// </summary>
    public sealed class BoardState
    {
        public readonly int Width;
        public readonly int Height;
        public readonly Cell[] Cells;
        public readonly bool[] Sockets;

        public BoardState(int width, int height)
        {
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width;
            Height = height;
            Cells = new Cell[width * height];
            Sockets = new bool[width * height];
        }

        public int Count => Cells.Length;
        public int Index(int col, int row) => row * Width + col;
        public int Col(int index) => index % Width;
        public int Row(int index) => index / Width;

        /// <summary>The neighbour in a direction, or -1 outside the board.</summary>
        public int Step(int index, Dir dir)
        {
            int col = index % Width + dir.DCol();
            int row = index / Width + dir.DRow();
            return col < 0 || row < 0 || col >= Width || row >= Height ? -1 : row * Width + col;
        }

        public bool CanTurn(int index) => Cells[index].CanTurn && OpticCatalog.Period(Cells[index].Kind) > 1;
        public bool CanCarry(int index) => Sockets[index] && !Cells[index].IsEmpty;

        /// <summary>Turn a piece by quarter turns, ignoring who may turn it. Rules for players live in PuzzleSession.</summary>
        public void Turn(int index, int quarterTurns)
        {
            int period = OpticCatalog.Period(Cells[index].Kind);
            Cells[index].Rotation = (byte)(((Cells[index].Rotation + quarterTurns) % period + period) % period);
        }

        public void Swap(int a, int b)
        {
            var t = Cells[a];
            Cells[a] = Cells[b];
            Cells[b] = t;
        }

        /// <summary>The other end of a fibre, or -1.</summary>
        public int FiberPartner(int index)
        {
            byte link = Cells[index].Link;
            for (int i = 0; i < Cells.Length; i++)
                if (i != index && Cells[i].Kind == PieceKind.Fiber && Cells[i].Link == link) return i;
            return -1;
        }

        public BoardState Clone()
        {
            var copy = new BoardState(Width, Height);
            Array.Copy(Cells, copy.Cells, Cells.Length);
            Array.Copy(Sockets, copy.Sockets, Sockets.Length);
            return copy;
        }
    }
}
