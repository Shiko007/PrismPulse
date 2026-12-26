using System;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;

namespace PrismPulse.Core.Puzzle
{
    /// <summary>
    /// Partly decided boards. A piece that may still turn or be carried is "undecided" and stops light.
    /// Light only ever adds up, so deciding one more piece just lets the light flow on from there, and
    /// taking the decision back restores a short trail. Shared by the solver and the difficulty rating.
    /// </summary>
    internal sealed class LightSearch
    {
        // Optics flattened per ((kind * 8 + own colour) * 4 + rotation) * 8 + travel direction.
        private static readonly byte[] RuleCount = new byte[12 * 8 * 4 * 8];
        private static readonly byte[] RuleOut = new byte[12 * 8 * 4 * 8 * 3];
        private static readonly byte[] RuleMask = new byte[12 * 8 * 4 * 8 * 3];
        // What any rotation could send where: ((kind * 8 + colour) * 8 + direction) * 8 + out.
        private static readonly byte[] AnyTurnMask = new byte[12 * 8 * 8 * 8];

        static LightSearch()
        {
            for (int kind = 0; kind < 12; kind++)
            for (int color = 0; color < 8; color++)
            for (int rot = 0; rot < 4; rot++)
            for (int dir = 0; dir < 8; dir++)
            {
                int e = ((kind * 8 + color) * 4 + rot) * 8 + dir;
                foreach (var rule in OpticCatalog.For((PieceKind)kind, ((Dir)dir).Turn(-rot)))
                {
                    int mask = (int)OpticCatalog.Apply(rule.Gate, LightColor.White, (LightColor)color);
                    if (mask == 0) continue;
                    int o = (int)rule.Out.Turn(rot);
                    RuleOut[e * 3 + RuleCount[e]] = (byte)o;
                    RuleMask[e * 3 + RuleCount[e]++] = (byte)mask;
                    AnyTurnMask[((kind * 8 + color) * 8 + dir) * 8 + o] |= (byte)mask;
                }
            }
        }

        public int Count, Width;
        private int[] _next = new int[0];

        // Pieces
        public int PieceCount;
        public PieceKind[] Kind = new PieceKind[0];
        public byte[] Color, Link, StartRot, Rot, Period;
        public bool[] CanTurn, Carried;
        public int[] Home, Pos, Partner; // Pos is -1 while undecided

        // Cells
        public bool[] Decided = new bool[0];
        public bool[] Socket;
        public int[] At;          // piece in a decided cell, or -1
        public int[] HomePiece;   // piece at the start, or -1
        public byte[] In, Arriving, Want;
        /// <summary>Pieces that light has touched since Load, in any line of play.</summary>
        public bool[] Touched;
        private bool[] _queued;

        public int SocketCount, FreeEmpties;
        public int[] SocketCells = new int[0];
        private int _maxCarried;
        private bool _diagonals;
        private int _step;

        // Trail and order of arrival
        private int[] _trailKey = new int[256];
        private int[] _trailOld = new int[256];
        public int TrailLength;
        public int[] Reached = new int[64]; // cell, or ~piece for a carried piece that must be placed somewhere
        public int ReachedLength;

        public bool Conflict;     // some crystal gets a colour it does not want
        public int Hits, TargetHits;

        public void Load(BoardState b)
        {
            if (Decided.Length != b.Count || Width != b.Width)
            {
                Count = b.Count;
                Width = b.Width;
                _next = new int[Count * 8];
                for (int i = 0; i < Count; i++)
                    for (int d = 0; d < 8; d++) _next[i * 8 + d] = b.Step(i, (Dir)d);
                Kind = new PieceKind[Count];
                Color = new byte[Count]; Link = new byte[Count]; StartRot = new byte[Count]; Rot = new byte[Count]; Period = new byte[Count];
                CanTurn = new bool[Count]; Carried = new bool[Count];
                Home = new int[Count]; Pos = new int[Count]; Partner = new int[Count];
                Decided = new bool[Count]; Socket = new bool[Count]; At = new int[Count]; HomePiece = new int[Count];
                In = new byte[Count * 8]; Arriving = new byte[Count]; Want = new byte[Count]; _queued = new bool[Count]; Touched = new bool[Count];
                SocketCells = new int[Count];
                _optIn = new byte[Count * 8]; _optArriving = new byte[Count]; _scatter = new byte[Count]; _optStack = new int[Count * 8 * 3 + 64];
                _simSocket = new int[Count]; _simPos = new int[Count];
            }
            Array.Clear(In, 0, In.Length);
            Array.Clear(Arriving, 0, Count);
            Array.Clear(Want, 0, Count);
            Array.Clear(_queued, 0, Count);
            Array.Clear(Touched, 0, Count);
            PieceCount = SocketCount = FreeEmpties = TrailLength = ReachedLength = 0;
            Conflict = _diagonals = false;

            int carried = 0;
            for (int i = 0; i < Count; i++)
            {
                Socket[i] = b.Sockets[i];
                At[i] = HomePiece[i] = -1;
                Decided[i] = !Socket[i];
                if (Socket[i]) SocketCells[SocketCount++] = i;
                if (b.Cells[i].IsEmpty) { if (Socket[i]) FreeEmpties++; continue; }
                var c = b.Cells[i];
                int p = PieceCount++;
                Kind[p] = c.Kind;
                Color[p] = (byte)c.Color;
                Link[p] = c.Link;
                StartRot[p] = Rot[p] = c.Rotation;
                Period[p] = (byte)OpticCatalog.Period(c.Kind);
                CanTurn[p] = c.CanTurn && Period[p] > 1;
                Carried[p] = Socket[i];
                Home[p] = i;
                HomePiece[i] = p;
                Pos[p] = -1;
                Partner[p] = -1;
                if (Carried[p]) carried++;
                else if (CanTurn[p]) Decided[i] = false;
                else { At[i] = p; Pos[p] = i; if (c.Kind == PieceKind.Target) Want[i] = Color[p]; }
                if (c.Kind == PieceKind.Wedge) _diagonals = true;
            }
            _step = _diagonals ? 1 : 2;
            _maxCarried = carried;
            for (int p = 0; p < PieceCount; p++)
                if (Kind[p] == PieceKind.Fiber)
                    for (int q = 0; q < PieceCount; q++)
                        if (q != p && Kind[q] == PieceKind.Fiber && Link[q] == Link[p]) { Partner[p] = q; break; }

            for (int p = 0; p < PieceCount; p++)
            {
                if (Kind[p] != PieceKind.Source && Kind[p] != PieceKind.Target) continue;
                if (Pos[p] >= 0) { if (Kind[p] == PieceKind.Source) Emit(Pos[p], Rot[p] * 2, Color[p]); }
                else Queue(p);
            }
        }

        private void Queue(int piece)
        {
            if (Carried[piece]) PushReached(~piece);
            else if (!_queued[Home[piece]]) { _queued[Home[piece]] = true; PushReached(Home[piece]); }
        }

        private void PushReached(int item)
        {
            if (ReachedLength == Reached.Length) Array.Resize(ref Reached, Reached.Length * 2);
            Reached[ReachedLength++] = item;
        }

        /// <summary>The first undecided thing light has reached (cell, or ~piece), or int.MinValue.</summary>
        public int NextOpen()
        {
            for (int i = 0; i < ReachedLength; i++)
            {
                int r = Reached[i];
                if (r >= 0 ? !Decided[r] : Pos[~r] < 0) return r;
            }
            return int.MinValue;
        }

        /// <summary>Decide a cell: which piece stands there (or -1) and how it is turned. Light flows on.</summary>
        public void Decide(int cell, int piece, int rot)
        {
            Hits = TargetHits = 0;
            Decided[cell] = true;
            At[cell] = piece;
            if (piece < 0) FreeEmpties--;
            else
            {
                Pos[piece] = cell;
                Rot[piece] = (byte)rot;
                switch (Kind[piece])
                {
                    case PieceKind.Source:
                        Emit(cell, rot * 2, Color[piece]);
                        return;
                    case PieceKind.Target:
                        Want[cell] = Color[piece];
                        if ((Arriving[cell] & ~Color[piece]) != 0) Conflict = true;
                        return;
                    case PieceKind.Fiber:
                    {
                        int q = Partner[piece];
                        if (q >= 0 && Pos[q] >= 0)
                        {
                            int light = In[Pos[q] * 8 + ((Rot[q] * 2 + 4) & 7)];
                            if (light != 0) Emit(cell, rot * 2, light);
                        }
                        break;
                    }
                }
            }
            int key = cell * 8;
            for (int d = 0; d < 8; d++)
                if (In[key + d] != 0) Process(cell, d, In[key + d]);
        }

        public readonly struct Mark
        {
            public readonly int Trail, Reached;
            public readonly bool Conflict;
            public Mark(int trail, int reached, bool conflict) { Trail = trail; Reached = reached; Conflict = conflict; }
        }

        public Mark Save() => new Mark(TrailLength, ReachedLength, Conflict);

        public void Undo(int cell, Mark mark)
        {
            int piece = At[cell];
            if (piece < 0) FreeEmpties++;
            else
            {
                Pos[piece] = -1;
                Rot[piece] = StartRot[piece];
                if (Kind[piece] == PieceKind.Target) Want[cell] = 0;
            }
            At[cell] = -1;
            Decided[cell] = false;
            while (TrailLength > mark.Trail)
            {
                TrailLength--;
                int key = _trailKey[TrailLength], old = _trailOld[TrailLength];
                In[key] = (byte)(old & 7);
                Arriving[key >> 3] = (byte)(old >> 3);
            }
            while (ReachedLength > mark.Reached)
            {
                int r = Reached[--ReachedLength];
                if (r >= 0) _queued[r] = false;
            }
            Conflict = mark.Conflict;
        }

        private void Emit(int from, int dir, int light)
        {
            while (true)
            {
                int to = _next[from * 8 + dir];
                if (to < 0) return;
                int key = to * 8 + dir;
                light &= ~In[key];
                if (light == 0) return;
                if (TrailLength == _trailKey.Length)
                {
                    Array.Resize(ref _trailKey, TrailLength * 2);
                    Array.Resize(ref _trailOld, TrailLength * 2);
                }
                _trailKey[TrailLength] = key;
                _trailOld[TrailLength++] = In[key] | Arriving[to] << 3;
                In[key] |= (byte)light;
                Arriving[to] |= (byte)light;
                if (!Decided[to])
                {
                    Hits++;
                    if (!_queued[to]) { _queued[to] = true; PushReached(to); }
                    return;
                }
                int piece = At[to];
                if (piece >= 0)
                {
                    Touched[to] = true;
                    if (Kind[piece] == PieceKind.Target)
                    {
                        if ((light & ~Want[to]) != 0) Conflict = true;
                        else { Hits++; TargetHits++; }
                    }
                    else Process(to, dir, light);
                    return;
                }
                from = to;
            }
        }

        private void Process(int cell, int dir, int light)
        {
            int piece = At[cell];
            if (piece < 0) { Emit(cell, dir, light); return; }
            if (Kind[piece] == PieceKind.Fiber)
            {
                if (dir != ((Rot[piece] * 2 + 4) & 7)) return;
                int q = Partner[piece];
                if (q < 0) return;
                if (Pos[q] >= 0) Emit(Pos[q], Rot[q] * 2, light);
                else { Hits++; Queue(q); }
                return;
            }
            int e = (((int)Kind[piece] * 8 + Color[piece]) * 4 + Rot[piece]) * 8 + dir;
            int n = RuleCount[e];
            for (int r = 0; r < n; r++)
            {
                int part = light & RuleMask[e * 3 + r];
                if (part != 0) Emit(cell, RuleOut[e * 3 + r], part);
            }
        }

        public bool AllLit()
        {
            for (int p = 0; p < PieceCount; p++)
                if (Kind[p] == PieceKind.Target && (Pos[p] < 0 || Arriving[Pos[p]] != Color[p])) return false;
            return true;
        }

        public int LitCount()
        {
            int lit = 0;
            for (int p = 0; p < PieceCount; p++)
                if (Kind[p] == PieceKind.Target && Pos[p] >= 0 && Arriving[Pos[p]] == Color[p]) lit++;
            return lit;
        }

        // ---- Could every crystal still get its colour, if undecided pieces did everything at once?

        private byte[] _optIn, _optArriving, _scatter;
        private int[] _optStack;
        private int _optTop;
        private readonly byte[] _fiberLight = new byte[256];

        public bool CanStillSolve()
        {
            bool missing = false;
            for (int p = 0; p < PieceCount && !missing; p++)
                missing = Kind[p] == PieceKind.Target && Pos[p] >= 0 && Arriving[Pos[p]] != Color[p];
            if (!missing) return true;

            Buffer.BlockCopy(In, 0, _optIn, 0, Count * 8);
            Buffer.BlockCopy(Arriving, 0, _optArriving, 0, Count);
            Array.Clear(_scatter, 0, Count);
            _optTop = 0;
            bool fibers = false;
            for (int p = 0; p < PieceCount; p++)
            {
                if (Kind[p] == PieceKind.Fiber) { _fiberLight[Link[p]] = 0; fibers = true; }
                if (Kind[p] == PieceKind.Source && Pos[p] < 0) ScatterFrom(p, Color[p]);
            }
            for (int i = 0; i < ReachedLength; i++)
            {
                int r = Reached[i];
                if (r < 0 || Decided[r]) continue;
                for (int d = 0; d < 8; d++)
                    if (In[r * 8 + d] != 0) OptArrive(r, d, In[r * 8 + d]);
            }
            if (fibers)
                for (int p = 0; p < PieceCount; p++)
                    if (Kind[p] == PieceKind.Fiber && Pos[p] >= 0)
                    {
                        int light = In[Pos[p] * 8 + ((Rot[p] * 2 + 4) & 7)];
                        if (light != 0) OptFiber(p, light);
                    }
            while (_optTop > 0)
            {
                int v = _optStack[--_optTop];
                OptArrive(v >> 6, v >> 3 & 7, v & 7);
            }
            for (int p = 0; p < PieceCount; p++)
                if (Kind[p] == PieceKind.Target && Pos[p] >= 0 && (Color[p] & ~_optArriving[Pos[p]]) != 0) return false;
            return true;
        }

        private void OptEmit(int from, int dir, int light)
        {
            while (true)
            {
                int to = _next[from * 8 + dir];
                if (to < 0) return;
                int key = to * 8 + dir;
                light &= ~_optIn[key];
                if (light == 0) return;
                _optIn[key] |= (byte)light;
                _optArriving[to] |= (byte)light;
                if (Decided[to] && At[to] < 0) { from = to; continue; }
                if (_optTop == _optStack.Length) Array.Resize(ref _optStack, _optTop * 2);
                _optStack[_optTop++] = to << 6 | dir << 3 | light;
                return;
            }
        }

        private void OptArrive(int cell, int dir, int light)
        {
            if (Decided[cell])
            {
                int piece = At[cell];
                if (Kind[piece] == PieceKind.Fiber)
                {
                    if (dir == ((Rot[piece] * 2 + 4) & 7)) OptFiber(piece, light);
                    return;
                }
                int e = (((int)Kind[piece] * 8 + Color[piece]) * 4 + Rot[piece]) * 8 + dir;
                for (int r = 0; r < RuleCount[e]; r++)
                {
                    int part = light & RuleMask[e * 3 + r];
                    if (part != 0) OptEmit(cell, RuleOut[e * 3 + r], part);
                }
                return;
            }
            if (Socket[cell])
            {
                Scatter(cell, light);
                for (int p = 0; p < PieceCount; p++)
                    if (Carried[p] && Pos[p] < 0 && Kind[p] == PieceKind.Fiber) OptFiber(p, light);
                return;
            }
            int h = HomePiece[cell];
            if (Kind[h] == PieceKind.Fiber) { OptFiber(h, light); return; }
            int u = (((int)Kind[h] * 8 + Color[h]) * 8 + dir) * 8;
            for (int o = 0; o < 8; o++)
            {
                int part = light & AnyTurnMask[u + o];
                if (part != 0) OptEmit(cell, o, part);
            }
        }

        private void OptFiber(int piece, int light)
        {
            // Both ends: light may come back out of either while they are undecided.
            light &= ~_fiberLight[Link[piece]];
            if (light == 0) return;
            _fiberLight[Link[piece]] |= (byte)light;
            ScatterFrom(piece, light);
            if (Partner[piece] >= 0) ScatterFrom(Partner[piece], light);
        }

        private void ScatterFrom(int piece, int light)
        {
            if (Pos[piece] >= 0)
            {
                OptEmit(Pos[piece], Rot[piece] * 2, light);
                return;
            }
            if (!Carried[piece]) { Scatter(Home[piece], light); return; }
            for (int s = 0; s < SocketCount; s++)
                if (!Decided[SocketCells[s]]) Scatter(SocketCells[s], light);
        }

        private void Scatter(int cell, int light)
        {
            light &= ~_scatter[cell];
            if (light == 0) return;
            _scatter[cell] |= (byte)light;
            for (int d = 0; d < 8; d += _step) OptEmit(cell, d, light);
        }

        // ---- Cost of the decisions so far

        private int[] _simSocket, _simPos;

        /// <summary>Fewest carries that bring decided sockets to their contents. Optionally lists them.</summary>
        public int CarryCost(Move[] into = null, int offset = 0)
        {
            if (_maxCarried == 0) return 0;
            for (int s = 0; s < SocketCount; s++)
            {
                int cell = SocketCells[s], p = HomePiece[cell];
                _simSocket[cell] = p;
                if (p >= 0) _simPos[p] = cell;
            }
            int cost = 0;
            for (int s = 0; s < SocketCount; s++)
            {
                int cell = SocketCells[s];
                if (!Decided[cell] || At[cell] < 0) continue;
                int p = At[cell], from = _simPos[p];
                if (from == cell) continue;
                SimSwap(from, cell);
                if (into != null) into[offset + cost] = Move.Carry(from, cell);
                cost++;
            }
            for (int s = 0; s < SocketCount; s++)
            {
                int cell = SocketCells[s];
                if (!Decided[cell] || At[cell] >= 0 || _simSocket[cell] < 0) continue;
                for (int f = 0; f < SocketCount; f++)
                {
                    int free = SocketCells[f];
                    if (Decided[free] || _simSocket[free] >= 0) continue;
                    SimSwap(cell, free);
                    if (into != null) into[offset + cost] = Move.Carry(cell, free);
                    cost++;
                    break;
                }
            }
            return cost;
        }

        private void SimSwap(int a, int b)
        {
            int pa = _simSocket[a], pb = _simSocket[b];
            _simSocket[a] = pb;
            _simSocket[b] = pa;
            if (pa >= 0) _simPos[pa] = b;
            if (pb >= 0) _simPos[pb] = a;
        }

        public int TurnCost(int piece, int rot) => (rot - StartRot[piece] + Period[piece]) % Period[piece];

        // ---- Which pieces did the work: follow the light back from every crystal

        public readonly struct Usage
        {
            public readonly int Kinds, Shared, Used, UsedTurnable;
            /// <summary>Groups of crystals that share no lamp and no piece: separate little puzzles.</summary>
            public readonly int Groups;
            public readonly ulong Signature;
            public readonly bool Mixes;
            public Usage(int kinds, int shared, int used, int usedTurnable, int groups, ulong signature, bool mixes)
            { Kinds = kinds; Shared = shared; Used = used; UsedTurnable = usedTurnable; Groups = groups; Signature = signature; Mixes = mixes; }
        }

        private byte[] _useful = new byte[0];
        private int[] _backStack = new int[256];
        private int _backTop;
        /// <summary>After <see cref="Trace"/>: how many directions of useful light each piece handled.</summary>
        public byte[] Beams = new byte[0];

        private int[] _group = new int[0];

        /// <param name="onlyLit">Look only at crystals that are already right.</param>
        public Usage Trace(bool onlyLit = false)
        {
            if (_group.Length < PieceCount) _group = new int[Count];
            for (int p = 0; p < PieceCount; p++) _group[p] = p;
            if (_useful.Length != Count * 8) { _useful = new byte[Count * 8]; Beams = new byte[Count]; }
            else { Array.Clear(_useful, 0, _useful.Length); Array.Clear(Beams, 0, Count); }
            _backTop = 0;
            bool mixes = false;
            for (int p = 0; p < PieceCount; p++)
            {
                if (Kind[p] != PieceKind.Target || Pos[p] < 0 || onlyLit && Arriving[Pos[p]] != Color[p]) continue;
                bool single = false;
                for (int d = 0; d < 8; d++)
                {
                    int key = Pos[p] * 8 + d;
                    if (In[key] == 0) continue;
                    if (In[key] == Color[p]) single = true;
                    Back(key, In[key], p);
                }
                if (!single) mixes = true;
            }
            while (_backTop > 0)
            {
                int v = _backStack[--_backTop];
                int light = v & 7, dir = v >> 3 & 7, to = v >> 6 & 1023, origin = v >> 16;
                int cell = _next[to * 8 + ((dir + 4) & 7)];
                if (cell < 0) continue;
                int piece = At[cell];
                if (piece < 0) { Back(cell * 8 + dir, light, origin); continue; }
                Join(origin, piece);
                if (Kind[piece] == PieceKind.Source) { Beams[piece] |= 1; continue; }
                if (Kind[piece] == PieceKind.Fiber)
                {
                    int q = Partner[piece];
                    if (q < 0 || Pos[q] < 0) continue;
                    int mouth = (Rot[q] * 2 + 4) & 7;
                    Beams[piece] |= 1;
                    Beams[q] |= (byte)(1 << mouth);
                    Join(piece, q);
                    Back(Pos[q] * 8 + mouth, light, q);
                    continue;
                }
                for (int d = 0; d < 8; d++)
                {
                    if (In[cell * 8 + d] == 0) continue;
                    int e = (((int)Kind[piece] * 8 + Color[piece]) * 4 + Rot[piece]) * 8 + d;
                    for (int r = 0; r < RuleCount[e]; r++)
                    {
                        int part = light & RuleMask[e * 3 + r] & In[cell * 8 + d];
                        if (RuleOut[e * 3 + r] != dir || part == 0) continue;
                        Beams[piece] |= (byte)(1 << d);
                        Back(cell * 8 + d, part, piece);
                    }
                }
            }

            int kinds = 0, shared = 0, used = 0, turnable = 0, groups = 0;
            ulong sum = 0;
            for (int p = 0; p < PieceCount; p++)
            {
                int beams = 0;
                for (int b = Beams[p]; b != 0; b &= b - 1) beams++;
                Beams[p] = (byte)beams;
                if (Kind[p] == PieceKind.Target || beams > 0) { if (Root(p) == p) groups++; }
                if (beams == 0) continue;
                kinds |= 1 << (int)Kind[p];
                used++;
                if (beams > 1) shared++;
                if (CanTurn[p] || Carried[p]) turnable++;
                // Order does not matter, and equal pieces look the same.
                ulong h = (ulong)(Pos[p] * 4 + Rot[p]) << 20 | (ulong)((int)Kind[p] * 8 + Color[p]) << 8 | Link[p];
                h = (h + 0x9E3779B97F4A7C15UL) * 0xBF58476D1CE4E5B9UL;
                h ^= h >> 29;
                sum += h * 0x94D049BB133111EBUL;
            }
            return new Usage(kinds, shared, used, turnable, groups, sum, mixes);
        }

        private int Root(int p)
        {
            while (_group[p] != p) p = _group[p] = _group[_group[p]];
            return p;
        }

        private void Join(int a, int b) => _group[Root(a)] = Root(b);

        private void Back(int key, int light, int origin)
        {
            light &= ~_useful[key];
            if (light == 0) return;
            _useful[key] |= (byte)light;
            if (_backTop == _backStack.Length) Array.Resize(ref _backStack, _backTop * 2);
            _backStack[_backTop++] = origin << 16 | key << 3 | light;
        }
    }
}
