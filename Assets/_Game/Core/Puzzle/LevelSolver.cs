using System;
using PrismPulse.Core.Board;

namespace PrismPulse.Core.Puzzle
{
    /// <summary>
    /// Finds the shortest solution from any state. It only branches on pieces that light actually reaches,
    /// cuts branches that cost too much, spoil a crystal, or can no longer reach one, and deepens the
    /// allowed cost step by step. Reuse one instance per thread.
    /// </summary>
    public sealed class LevelSolver
    {
        public const int DefaultEffort = 150000;

        private readonly LightSearch _search = new LightSearch();
        private int[] _options = new int[256];
        private int[] _costs = new int[256];
        private int[] _order = new int[64];
        private int _best, _limit, _nodes;
        private bool _cut;
        private Move[] _bestMoves;

        /// <summary>True if the last answer is proven: no shorter solution exists (or none at all for null).</summary>
        public bool Proven { get; private set; }
        /// <summary>Positions looked at by the last call.</summary>
        public int Effort => _nodes;

        /// <summary>
        /// The best moves from here, an empty array if already solved, or null if none was found.
        /// Never looks at more than about <paramref name="effortLimit"/> positions (0 = default).
        /// </summary>
        public Move[] Solve(BoardState board, int effortLimit = default)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            _limit = effortLimit > 0 ? effortLimit : DefaultEffort;
            _nodes = 0;
            _bestMoves = null;
            Proven = false;
            _search.Load(board);
            if (_search.Conflict) { Proven = true; return null; }

            for (int allowed = 3; ; allowed += 3)
            {
                _best = allowed + 1;
                _cut = false;
                Search(0, 0, 0);
                if (_bestMoves != null) { Proven = _nodes <= _limit; return _bestMoves; }
                if (_nodes > _limit) return null;
                if (!_cut) { Proven = true; return null; }
            }
        }

        private void Search(int depth, int turnCost, int top)
        {
            if (++_nodes > _limit) return;
            int open = _search.NextOpen();
            if (open == int.MinValue)
            {
                if (_search.AllLit()) Record(depth, turnCost);
                return;
            }
            if (!_search.CanStillSolve()) return;

            int end = ListOptions(open, top);
            // Cheapest first (few options, insertion sort).
            for (int i = top + 1; i < end; i++)
            {
                int o = _options[i], c = _costs[i], j = i - 1;
                for (; j >= top && _costs[j] > c; j--) { _options[j + 1] = _options[j]; _costs[j + 1] = _costs[j]; }
                _options[j + 1] = o;
                _costs[j + 1] = c;
            }
            if (depth == _order.Length) Array.Resize(ref _order, depth * 2);
            for (int i = top; i < end; i++)
            {
                int cost = turnCost + _costs[i];
                if (cost >= _best) { _cut = true; return; }
                Unpack(_options[i], out int cell, out int piece, out int rot);
                var mark = _search.Save();
                _search.Decide(cell, piece, rot);
                if (!_search.Conflict)
                {
                    if (cost + _search.CarryCost() >= _best) _cut = true;
                    else { _order[depth] = cell; Search(depth + 1, cost, end); }
                }
                _search.Undo(cell, mark);
                if (_nodes > _limit) return;
            }
        }

        private int ListOptions(int open, int top)
        {
            var s = _search;
            if (open < 0)
            {
                for (int i = 0; i < s.SocketCount; i++)
                    if (!s.Decided[s.SocketCells[i]]) top = AddTurns(top, s.SocketCells[i], ~open);
                return top;
            }
            if (!s.Socket[open]) return AddTurns(top, open, s.HomePiece[open]);
            if (s.FreeEmpties > 0) top = Add(top, open, -1, 0, 0);
            for (int p = 0; p < s.PieceCount; p++)
                if (s.Carried[p] && s.Pos[p] < 0) top = AddTurns(top, open, p);
            return top;
        }

        private int AddTurns(int top, int cell, int piece)
        {
            int rot = _search.StartRot[piece];
            int turns = _search.CanTurn[piece] ? _search.Period[piece] : 1;
            for (int t = 0; t < turns; t++) top = Add(top, cell, piece, (rot + t) % _search.Period[piece], t);
            return top;
        }

        private int Add(int top, int cell, int piece, int rot, int cost)
        {
            if (top == _options.Length)
            {
                Array.Resize(ref _options, top * 2);
                Array.Resize(ref _costs, top * 2);
            }
            _options[top] = Pack(cell, piece, rot);
            _costs[top] = cost;
            return top + 1;
        }

        internal static int Pack(int cell, int piece, int rot) => cell | (piece + 1) << 10 | rot << 20;
        internal static void Unpack(int option, out int cell, out int piece, out int rot)
        {
            cell = option & 1023;
            piece = (option >> 10 & 1023) - 1;
            rot = option >> 20;
        }

        // Moves follow the light: each piece is brought and turned in the order the light reaches it.
        private void Record(int depth, int turnCost)
        {
            var s = _search;
            int carries = s.CarryCost();
            int total = turnCost + carries;
            if (total >= _best) return;
            _best = total;
            var moves = new Move[total];
            var carryMoves = new Move[carries];
            s.CarryCost(carryMoves);
            int n = 0;
            // A chain of carries depends on its order, so they come first.
            for (int i = 0; i < carries; i++) moves[n++] = carryMoves[i];
            for (int i = 0; i < depth; i++)
            {
                int p = s.At[_order[i]];
                if (p < 0) continue;
                for (int t = s.TurnCost(p, s.Rot[p]); t > 0; t--) moves[n++] = Move.Turn(_order[i]);
            }
            _bestMoves = moves;
        }
    }
}
