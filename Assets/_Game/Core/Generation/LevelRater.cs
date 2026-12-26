using System;
using System.Collections.Generic;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.Core.Generation
{
    /// <summary>What simulated players made of a board. All decisions use integers, so every device agrees.</summary>
    public struct LevelRating
    {
        /// <summary>The whole space of sensible states was searched within the limit.</summary>
        public bool Complete;
        /// <summary>Different ways to light everything, counting only pieces that do useful work.</summary>
        public int Solutions;
        /// <summary>Fewest moves among them (LevelSolver gives the same number).</summary>
        public int Par;
        /// <summary>Positions a careful player who drops hopeless lines would still have to look at.</summary>
        public int Positions;
        /// <summary>Dead ends that already light at least one crystal.</summary>
        public int Traps;
        /// <summary>1/256 bits: how unlikely it is that following the light with sensible random choices works first time.</summary>
        public int LuckBits;
        /// <summary>A bot that follows the beam and takes the first (or the crystal-hitting) sensible option solved it.</summary>
        public bool FollowerSolves;
        /// <summary>Bit per PieceKind that does useful work in every solution.</summary>
        public int NeededKinds;
        public bool NeedsCarry, NeedsMixing;
        /// <summary>In the shortest solution: pieces doing work, and those used by two or more beams.</summary>
        public int Used, Shared, UsedMovable;
        /// <summary>Movable pieces, walls and sockets no sensible line of play ever lights.</summary>
        public int Idle;
        /// <summary>0 to 1000.</summary>
        public int Score;
        /// <summary>0 to 100.</summary>
        public float Difficulty => Score / 10f;
    }

    /// <summary>
    /// Rates a start position by exploring every sensible line of play in the order light reaches the pieces.
    /// Reuse one instance per thread.
    /// </summary>
    public sealed class LevelRater
    {
        private const ulong One = 1UL << 48;
        private readonly LightSearch _s = new LightSearch();
        private int[] _options = new int[512];
        private int[] _weights = new int[512];
        private readonly HashSet<ulong> _solutions = new HashSet<ulong>();
        private ulong[] _visit = new ulong[0];
        private int _limit;
        private ulong _luck;
        private LevelRating _r;

        /// <summary>After Rate: how likely a sensible first pass meets each cell, scaled so 2^48 is certain.</summary>
        public ulong[] Visits => _visit;

        public LevelRating Rate(BoardState board, int limit)
        {
            _limit = limit;
            _r = new LevelRating { Par = int.MaxValue, NeededKinds = -1, NeedsCarry = true, NeedsMixing = true };
            _luck = 0;
            _solutions.Clear();
            if (_visit.Length != board.Count) _visit = new ulong[board.Count];
            else Array.Clear(_visit, 0, _visit.Length);

            _s.Load(board);
            if (!_s.Conflict) Explore(One, 0, 0);
            _r.Complete = _r.Positions <= limit;
            _r.Solutions = _solutions.Count;
            if (_r.Solutions == 0) { _r.NeededKinds = 0; _r.NeedsCarry = _r.NeedsMixing = false; return _r; }
            _r.LuckBits = 48 * 256 - Log2(Math.Max(1, _luck));

            for (int i = 0; i < board.Count; i++)
                if ((_s.Socket[i] || !_s.Decided[i]) && _visit[i] < One >> 9) _r.Idle++;
            if (_r.Complete) _r.FollowerSolves = Follow(false) || Follow(true);
            _r.Score = Combine(_r);
            return _r;
        }

        /// <summary>
        /// Four things make a board hard: the chance that sensible play just works, how much there is to
        /// think through, dead ends that look like progress, and pieces that must serve two beams.
        /// </summary>
        private static int Combine(in LevelRating r)
        {
            int luck = Math.Min(r.LuckBits, 20 * 256);
            int think = Log2((ulong)Math.Max(1, r.Positions));
            int traps = Log2((ulong)(1 + r.Traps));
            int raw = luck * 26 + think * 26 + traps * 12 + Math.Min(r.Shared, 4) * 15 * 256 + r.Par * 8 * 256;
            int score = raw / 256 - 170;
            return score < 0 ? 0 : score > 1000 ? 1000 : score;
        }

        private void Explore(ulong chance, int depth, int top)
        {
            if (++_r.Positions > _limit) return;
            var s = _s;
            int open = s.NextOpen();
            if (open == int.MinValue)
            {
                if (s.AllLit()) Found(chance);
                else if (s.LitCount() > 0) _r.Traps++;
                return;
            }
            if (open >= 0) _visit[open] += chance;
            if (!s.CanStillSolve())
            {
                if (s.LitCount() > 0) _r.Traps++;
                return;
            }

            int end = ListOptions(open, top);
            int total = 0;
            for (int i = top; i < end; i++) total += _weights[i] = Weigh(_options[i]);
            if (total == 0) return;
            for (int i = top; i < end; i++)
            {
                if (_weights[i] == 0) continue;
                LevelSolver.Unpack(_options[i], out int cell, out int piece, out int rot);
                var mark = s.Save();
                s.Decide(cell, piece, rot);
                Explore(chance * (ulong)_weights[i] / (ulong)total, depth + 1, end);
                s.Undo(cell, mark);
                if (_r.Positions > _limit) return;
            }
        }

        // Sensible: the light goes on to something. Pointing it at nothing is unlikely, spoiling a crystal is out.
        private int Weigh(int option)
        {
            LevelSolver.Unpack(option, out int cell, out int piece, out int rot);
            var mark = _s.Save();
            _s.Decide(cell, piece, rot);
            int weight = _s.Conflict ? 0 : _s.Hits > 0 ? 8 : 1;
            _s.Undo(cell, mark);
            return weight;
        }

        private void Found(ulong chance)
        {
            var s = _s;
            _luck += chance;
            var use = s.Trace();
            _solutions.Add(use.Signature);
            _r.NeededKinds &= use.Kinds;
            _r.NeedsMixing &= use.Mixes;
            int carries = s.CarryCost();
            _r.NeedsCarry &= carries > 0;
            int cost = carries;
            for (int p = 0; p < s.PieceCount; p++)
                if (s.Pos[p] >= 0 && s.CanTurn[p]) cost += s.TurnCost(p, s.Rot[p]);
            if (cost >= _r.Par) return;
            _r.Par = cost;
            _r.Used = use.Used;
            _r.Shared = use.Shared;
            _r.UsedMovable = use.UsedTurnable;
        }

        private int ListOptions(int open, int top)
        {
            var s = _s;
            if (open < 0)
            {
                for (int i = 0; i < s.SocketCount; i++)
                    if (!s.Decided[s.SocketCells[i]]) top = AddTurns(top, s.SocketCells[i], ~open);
                return top;
            }
            int home = s.HomePiece[open];
            if (!s.Socket[open]) return AddTurns(top, open, home);
            if (home >= 0 && s.Pos[home] < 0) top = AddTurns(top, open, home);
            for (int p = 0; p < s.PieceCount; p++)
                if (p != home && s.Carried[p] && s.Pos[p] < 0 && !SameAsEarlier(p, home)) top = AddTurns(top, open, p);
            if (s.FreeEmpties > 0) top = Add(top, open, -1, 0);
            return top;
        }

        private bool SameAsEarlier(int p, int home)
        {
            for (int q = 0; q < _s.PieceCount; q++)
            {
                if (q >= p && q != home) continue;
                if (q == p || !_s.Carried[q] || _s.Pos[q] >= 0 || _s.Kind[q] != _s.Kind[p] || _s.Color[q] != _s.Color[p]) continue;
                if (_s.Link[p] != 0 || _s.CanTurn[q] != _s.CanTurn[p]) continue;
                if (_s.CanTurn[p] || _s.StartRot[q] == _s.StartRot[p]) return true;
            }
            return false;
        }

        private int AddTurns(int top, int cell, int piece)
        {
            int turns = _s.CanTurn[piece] ? _s.Period[piece] : 1;
            for (int t = 0; t < turns; t++) top = Add(top, cell, piece, (_s.StartRot[piece] + t) % _s.Period[piece]);
            return top;
        }

        private int Add(int top, int cell, int piece, int rot)
        {
            if (top == _options.Length)
            {
                Array.Resize(ref _options, top * 2);
                Array.Resize(ref _weights, top * 2);
            }
            _options[top] = LevelSolver.Pack(cell, piece, rot);
            return top + 1;
        }

        // One straight pass from the lamps: turn each piece clockwise until the light goes somewhere sensible.
        private bool Follow(bool preferCrystals)
        {
            var s = _s;
            var start = s.Save();
            var undo = new Stack<KeyValuePair<int, LightSearch.Mark>>();
            while (true)
            {
                int open = s.NextOpen();
                if (open == int.MinValue) break;
                int end = ListOptions(open, 0), pick = 0, best = -1;
                for (int i = 0; i < end; i++)
                {
                    int w = Weigh(_options[i]);
                    if (preferCrystals && w == 8 && s.TargetHits > 0) w = 9;
                    if (w > best) { best = w; pick = i; }
                }
                LevelSolver.Unpack(_options[pick], out int cell, out int piece, out int rot);
                undo.Push(new KeyValuePair<int, LightSearch.Mark>(cell, s.Save()));
                s.Decide(cell, piece, rot);
            }
            bool solved = !s.Conflict && s.AllLit();
            while (undo.Count > 0) { var u = undo.Pop(); s.Undo(u.Key, u.Value); }
            return solved;
        }

        /// <summary>log2 in 1/256 steps, integers only.</summary>
        internal static int Log2(ulong v)
        {
            int whole = 0;
            for (ulong t = v; t > 1; t >>= 1) whole++;
            ulong m = whole >= 31 ? v >> (whole - 31) : v << (31 - whole); // 1.0 to 2.0 as 31-bit fixed point
            int bits = whole;
            for (int i = 0; i < 8; i++)
            {
                m = m * m >> 31;
                bits <<= 1;
                if (m >= 1UL << 32) { bits |= 1; m >>= 1; }
            }
            return bits;
        }
    }
}
