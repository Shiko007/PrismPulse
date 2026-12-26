using System;
using System.Collections.Generic;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.Core.Generation
{
    /// <summary>
    /// Builds a solved board, scrambles it, and improves it step by step: change something, rate the result
    /// with simulated players, keep it if it is closer to the wish list. Integer decisions and a work
    /// budget instead of a clock, so the same spec and seed give the same level on every device.
    /// </summary>
    public static class LevelGenerator
    {
        public static LevelData Generate(LevelSpec spec, ulong seed)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (spec.Recipes == null || spec.Recipes.Length == 0) return new Workshop(spec, seed).Run() ?? Fallback(spec, seed);

            // Daily and endless puzzles use seeds that were tried before release and gave good boards quickly.
            ulong pick = Rng.Hash(seed ^ Rng.Hash((ulong)spec.Number + 0x5EEDUL));
            int recipe = spec.Recipes[(int)(pick % (ulong)spec.Recipes.Length)];
            var real = SeedBank.Spec(recipe);
            real.Id = spec.Id; real.Number = spec.Number; real.Tag = spec.Tag;
            var level = new Workshop(real, SeedBank.Seed(recipe)).Run() ?? Fallback(spec, seed);
            return pick >> 63 == 0 ? level : HalfTurn(level, real.RateLimit * 4);
        }

        // The same puzzle seen from the other side of the table. Every optic works the same way after a half turn.
        private static LevelData HalfTurn(LevelData level, int rateLimit)
        {
            var from = level.Start;
            var to = new BoardState(from.Width, from.Height);
            int last = from.Count - 1;
            for (int i = 0; i <= last; i++)
            {
                to.Cells[last - i] = from.Cells[i];
                to.Sockets[last - i] = from.Sockets[i];
                if (!from.Cells[i].IsEmpty) to.Turn(last - i, 2);
            }
            // The simulated players take lamps in reading order, so they get to judge it afresh.
            var rating = new LevelRater().Rate(to, rateLimit);
            if (!rating.Complete || rating.FollowerSolves || rating.Difficulty < level.Difficulty - 1) return level;
            level.Difficulty = rating.Difficulty;
            for (int m = 0; m < level.Solution.Length; m++)
            {
                var move = level.Solution[m];
                level.Solution[m] = move.Kind == MoveKind.Turn ? Move.Turn(last - move.From) : Move.Carry(last - move.From, last - move.To);
            }
            level.Start = to;
            return level;
        }

        // Proven once and for all; only used if the search finds nothing at all.
        private const string Spare = "spare|0|0||25.3|6x6|L1w _ M1* M1*_ . ./D1g* . . . . ./. . . . . D0r*/D1b* L2w* _ . . O3&2*/. . Tb . . ./O3&2* . . . . .|c3>20 t19 t18 t20 t30";

        private static LevelData Fallback(LevelSpec spec, ulong seed)
        {
            // Loosen the wishes and try again with small, plain boards before using a spare.
            for (int i = 1; i <= 4; i++)
            {
                var plain = LevelSpec.ForTheme(1, 26, new Rng(seed + (ulong)i));
                plain.Id = spec.Id; plain.Chapter = spec.Chapter; plain.Number = spec.Number; plain.Tag = spec.Tag;
                var level = new Workshop(plain, seed + (ulong)i).Run();
                if (level != null) return level;
            }
            var spare = LevelCodec.Read(Spare);
            spare.Id = spec.Id; spare.Chapter = spec.Chapter; spare.Number = spec.Number; spare.Tag = spec.Tag ?? "";
            return spare;
        }
    }

    /// <summary>One generation run. Public so that the offline forge can look at the ratings.</summary>
    public sealed class Workshop
    {
        private const int Bad = -1000000;

        private sealed class Draft
        {
            public BoardState Solved;
            public ulong Scramble;
            public BoardState Start;
            public LevelRating Rating;
            public int Score = Bad; public int[] Terms;
            public Draft Clone() => new Draft { Solved = Solved.Clone(), Scramble = Scramble };
        }

        private readonly LevelSpec _spec;
        private readonly Rng _rng;
        private readonly LevelRater _rater = new LevelRater();
        private readonly LevelSolver _solver = new LevelSolver();
        private readonly LightTracer _tracer = new LightTracer();
        private readonly LightMap _map = new LightMap();
        private readonly List<int> _cells = new List<int>();
        private readonly int _requiredMask;
        private readonly int _extraMask;
        private readonly bool[] _allowed;
        private readonly int _allowedCount;
        private int _work;

        /// <summary>The rating of the level that Run returned.</summary>
        public LevelRating Rating { get; private set; }
        public int Work => _work;
        /// <summary>How well the result fits the wish list; higher is better, 0 is about perfect.</summary>
        public int[] Terms;
        public int Fit { get; private set; }

        public Workshop(LevelSpec spec, ulong seed)
        {
            _spec = spec;
            _rng = new Rng(seed);
            foreach (var k in spec.Required) _requiredMask |= 1 << (int)k;
            foreach (var k in spec.ExtraKinds) _extraMask |= 1 << (int)k;
            _allowed = Floor(spec);
            foreach (bool a in _allowed) if (a) _allowedCount++;
        }

        // Where things may stand. A clear pattern makes a board look designed and lines pieces up.
        private static bool[] Floor(LevelSpec spec)
        {
            int w = spec.Width, h = spec.Height;
            var floor = new bool[w * h];
            for (int i = 0; i < floor.Length; i++)
            {
                int c = i % w, r = i / w;
                int dx = Math.Abs(2 * c - (w - 1)), dy = Math.Abs(2 * r - (h - 1)); // twice the distance from the middle
                bool rim = c == 0 || r == 0 || c == w - 1 || r == h - 1;
                switch (spec.Layout)
                {
                    case LevelLayout.Lattice: floor[i] = c % 2 == 0 && r % 2 == 0; break;
                    case LevelLayout.Checker: floor[i] = (c + r) % 2 == 0; break;
                    case LevelLayout.Columns: floor[i] = c % 2 == 0; break;
                    case LevelLayout.Rows: floor[i] = r % 2 == 0; break;
                    case LevelLayout.Diamond: floor[i] = dx * h + dy * w <= w * h + Math.Max(w, h); break;
                    case LevelLayout.Hourglass: floor[i] = dx * h <= dy * w + 2 * h; break;
                    case LevelLayout.Frame: floor[i] = rim || dx <= 1 && dy <= 3 || dy <= 1 && dx <= 3; break;
                    case LevelLayout.Cross: floor[i] = dx <= 2 || dy <= 2 || rim && (c + r) % 2 == 0; break;
                    default: floor[i] = true; break;
                }
            }
            return floor;
        }

        /// <summary>The best level found, or null if nothing met the hard rules.</summary>
        public LevelData Run()
        {
            Draft best = null;
            while (_work < _spec.WorkLimit)
            {
                var d = Improve();
                if (d == null) continue;
                if (IsSound(d) && (best == null || d.Score > best.Score)) best = d;
                if (best != null && best.Score > _spec.GoodEnough) break;
            }
            return best == null ? null : Finish(best);
        }

        /// <summary>Hard rules, checked again at the end.</summary>
        private bool IsSound(Draft d)
        {
            var r = d.Rating;
            return d.Score > Bad && r.Complete && r.Solutions > 0 && (_spec.Plain || !r.FollowerSolves) && r.Par >= Math.Min(4, _spec.MinPar)
                   && MissingWishes(r) == 0;
        }

        private int MissingWishes(in LevelRating r)
        {
            int missing = Bits(_requiredMask & ~r.NeededKinds);
            missing += Math.Max(0, _spec.MinExtraKinds - Bits(_extraMask & r.NeededKinds));
            if (_spec.RequireCarry && !r.NeedsCarry) missing++;
            if (_spec.RequireMixing && !r.NeedsMixing) missing++;
            return missing;
        }

        private static int Bits(int v)
        {
            int n = 0;
            for (; v != 0; v &= v - 1) n++;
            return n;
        }

        private LevelData Finish(Draft d)
        {
            var solution = _solver.Solve(d.Start, 400000);
            if (solution == null || solution.Length < Math.Min(4, _spec.MinPar)) return null;
            Rating = d.Rating;
            Fit = d.Score; Terms = d.Terms;
            return new LevelData
            {
                Id = _spec.Id, Chapter = _spec.Chapter, Number = _spec.Number, Tag = _spec.Tag ?? "",
                Start = d.Start, Solution = solution, Par = solution.Length, Difficulty = d.Rating.Difficulty
            };
        }

        private Draft Improve()
        {
            _work += 50;
            var now = Sketch();
            if (now == null) return null;
            Judge(now);
            var best = now;
            int steps = _spec.Steps, i = 0;
            int began = _work, share = Math.Max(1, _spec.WorkLimit / Math.Max(1, _spec.Attempts));
            while (true)
            {
                // How far this attempt is, in 1/1000: by steps or by work, whichever is used up first.
                int done = Math.Max(1000 * i++ / steps, (int)(1000L * (_work - began) / share));
                if (done >= 1000) break;
                var next = now.Clone();
                if (!Change(next)) { _work += 2; continue; }
                if (_rng.Chance(25)) Change(next);
                Judge(next);
                if (next.Score <= Bad) continue;
                int heat = 120 * (1000 - done) / 1000 + 1;
                if (next.Score > now.Score - _rng.Below(heat)) now = next;
                if (now.Score > best.Score) best = now;
                if (done > 333 && best.Score > -25) break;
            }
            return Tidy(best);
        }

        // Whatever can go without making the level worse, goes.
        private Draft Tidy(Draft best)
        {
            for (int c = 0; c < best.Solved.Count && _work < _spec.WorkLimit; c++)
            {
                var kind = best.Solved.Cells[c].Kind;
                if (kind == PieceKind.Empty ? !best.Solved.Sockets[c] : kind == PieceKind.Source || kind == PieceKind.Target) continue;
                var next = best.Clone();
                if (kind == PieceKind.Empty) next.Solved.Sockets[c] = next.Solved.Sockets[Twin(next.Solved, c)] = false;
                else Remove(next.Solved, c);
                Judge(next);
                if (next.Score >= best.Score) best = next;
            }
            return best;
        }

        // ---- Judging

        private void Judge(Draft d)
        {
            d.Score = Bad;
            _work += 12;
            var b = d.Solved;
            if (!Retarget(b)) return;
            if (!Inventory(b, out int clutter, out int lamps)) return;
            d.Start = ScrambleBoard(b, d.Scramble);
            _tracer.Trace(d.Start, _map);
            if (_map.Solved) return;
            int litAtStart = _map.LitTargets, targets = _map.TargetCount;

            var r = _rater.Rate(d.Start, _spec.RateLimit);
            _work += Math.Min(r.Positions, _spec.RateLimit);
            d.Rating = r;
            if (!r.Complete || r.Solutions == 0) return;

            int score = -Math.Abs(r.Score - _spec.Difficulty * 10);
            score -= MissingWishes(r) * 900;
            if (r.FollowerSolves && !_spec.Plain) score -= 700;
            score -= Math.Max(0, _spec.MinPar - r.Par) * 160;
            score -= Math.Max(0, r.Par - _spec.MaxPar) * 90;
            score -= Math.Min(r.Solutions - 1, 6) * 28;
            score -= r.Idle * 60;
            score -= clutter;
            score += Math.Min(r.Shared, 3) * 18;
            if (litAtStart * 2 > targets) score -= 60;
            score -= r.FreeCrystals * 150 + (lamps - r.UsedLamps) * 30;
            // Taps that only finish a long turn are busywork.
            score -= Math.Max(0, r.Par - r.UsedMovable - 1) * 22;
            d.Score = score;
            d.Terms = new[] { r.Score - _spec.Difficulty * 10, MissingWishes(r), r.FollowerSolves ? 1 : 0, r.Par, r.Solutions, r.Idle, clutter, litAtStart * 2 > targets ? 1 : 0, r.FreeCrystals, lamps - r.UsedLamps, Math.Max(0, r.Par - r.UsedMovable - 1), r.Shared };
        }

        // Crystals want what they get in the solved board. False if one stays dark.
        private bool Retarget(BoardState b)
        {
            _tracer.Trace(b, _map);
            for (int i = 0; i < b.Count; i++)
                if (b.Cells[i].Kind == PieceKind.Target)
                {
                    if (_map.Arriving[i] == LightColor.None) return false;
                    b.Cells[i].Color = _map.Arriving[i];
                }
            return true;
        }

        // Counts against the wish list, and a price for things that make the board look careless.
        private bool Inventory(BoardState b, out int clutter, out int lamps)
        {
            lamps = 0;
            int targets = 0, pieces = 0, walls = 0, sockets = 0, colors = 0, carried = 0, still = 0;
            clutter = 0;
            for (int i = 0; i < b.Count; i++)
            {
                if (b.Sockets[i]) sockets++;
                var c = b.Cells[i];
                if (c.IsEmpty) continue;
                if (b.Sockets[i]) { if (!IsOptic(c.Kind)) return false; carried++; }
                switch (c.Kind)
                {
                    case PieceKind.Source: lamps++; break;
                    case PieceKind.Target: targets++; colors |= 1 << (int)c.Color; break;
                    case PieceKind.Wall: walls++; break;
                    default:
                        pieces++;
                        if (!c.CanTurn && !b.Sockets[i] && c.Kind != PieceKind.Filter) still++;
                        break;
                }
            }
            if (lamps < _spec.MinLamps || lamps > _spec.MaxLamps || targets < _spec.MinTargets || targets > _spec.MaxTargets) return false;
            if (pieces > _spec.MaxPieces || walls > _spec.MaxWalls || sockets > _spec.MaxSockets) return false;
            if (sockets > 0 && (carried == 0 || carried == sockets)) return false;
            clutter = walls * 7 + Math.Max(0, still - 2) * 20;
            if (_spec.PureColors)
                foreach (var t in b.Cells)
                    if (t.Kind == PieceKind.Target && !Array.Exists(b.Cells, l => l.Kind == PieceKind.Source && l.Color == t.Color)) return false;
            if (_spec.LampColors.Length > 1 && targets > 1 && Bits(colors) == 1) clutter += 60;

            // Bare rows make a board look unfinished.
            for (int row = 0; row < b.Height; row++)
                if (IsBare(b, row * b.Width, 1, b.Width)) clutter += row == 0 || row == b.Height - 1 ? 60 : 25;
            for (int col = 0; col < b.Width; col++)
                if (IsBare(b, col, b.Width, b.Height)) clutter += col == 0 || col == b.Width - 1 ? 60 : 25;
            int occupied = 0;
            for (int i = 0; i < b.Count; i++) if (!b.Cells[i].IsEmpty || b.Sockets[i]) occupied++;
            clutter += Math.Max(0, Math.Min(b.Count * 30, _allowedCount * 55) / 100 - occupied) * 14;
            return true;
        }

        // The twin cell on a symmetrical board, or the cell itself. Twins hold the same kind of thing at all times;
        // only their colours and rotations may differ, so the solution is not simply mirrored.
        private int Twin(BoardState b, int i) =>
            _spec.Symmetry == LevelSymmetry.None ? i : _spec.Symmetry == LevelSymmetry.HalfTurn ? b.Count - 1 - i : b.Index(b.Width - 1 - b.Col(i), b.Row(i));

        private static bool IsBare(BoardState b, int start, int step, int count)
        {
            for (int k = 0; k < count; k++)
                if (!b.Cells[start + k * step].IsEmpty || b.Sockets[start + k * step]) return false;
            return true;
        }

        // The mess depends only on the draft's scramble number and the cell, so small changes stay small.
        private static BoardState ScrambleBoard(BoardState solved, ulong scramble)
        {
            var b = solved.Clone();
            for (int i = 0; i < b.Count; i++)
            {
                if (!b.CanTurn(i)) continue;
                int h = (int)(Rng.Hash(scramble + (ulong)i * 0x9E37UL) >> 40) % 100;
                int period = OpticCatalog.Period(b.Cells[i].Kind);
                if (period == 2) { if (h < 72) b.Turn(i, 1); }
                else b.Turn(i, h < 50 ? 3 : h < 78 ? 2 : h < 84 ? 1 : 0); // turned back by 1, 2 or 3 taps
            }
            int last = -1;
            for (int i = 0; i < b.Count; i++)
            {
                if (!b.Sockets[i]) continue;
                if (last >= 0 && (Rng.Hash(scramble ^ (ulong)i * 0xC2B2AE35UL) >> 40) % 100 < 70) b.Swap(i, last);
                last = i;
            }
            return b;
        }

        // ---- Drawing

        private Draft Sketch()
        {
            var b = new BoardState(_spec.Width, _spec.Height);
            int lamps = _rng.Range(_spec.MinLamps, _spec.MaxLamps);
            for (int k = 0, tries = 0; k < lamps; tries++)
            {
                if (tries > 200) return null;
                int cell = _rng.Below(b.Count), twin = Twin(b, cell);
                if (!b.Cells[cell].IsEmpty || !_allowed[cell] || twin != cell && k + 2 > lamps) continue;
                b.Cells[cell] = Lamp(b, cell);
                k++;
                if (twin == cell) continue;
                b.Cells[twin] = Lamp(b, twin);
                k++;
            }
            foreach (var kind in _spec.Required) Put(b, LitCell(b), kind);
            for (int k = 0; k < _spec.MinExtraKinds; k++) Put(b, LitCell(b), _spec.ExtraKinds[_rng.Below(_spec.ExtraKinds.Length)]);
            int pieces = Math.Max(3, _spec.MaxPieces / 2);
            for (int k = 0; k < pieces; k++) Put(b, _rng.Chance(75) ? LitCell(b) : AnyCell(b), RandomKind());
            if (_spec.MaxSockets > 0)
                for (int k = 0; k < 3; k++) ToggleSocket(b, k > 0);
            int targets = _rng.Range(_spec.MinTargets, _spec.MaxTargets);
            for (int k = 0; k < targets; k++)
            {
                int cell = LitCell(b);
                if (cell < 0) return null;
                AddCrystal(b, cell);
            }
            // A later crystal may stand in the way of an earlier one.
            _tracer.Trace(b, _map);
            int kept = 0;
            for (int i = 0; i < b.Count; i++)
                if (b.Cells[i].Kind == PieceKind.Target)
                {
                    if (_map.Arriving[i] == LightColor.None || _map.Arriving[Twin(b, i)] == LightColor.None) b.Cells[i] = b.Cells[Twin(b, i)] = default;
                    else kept++;
                }
            for (int guard = 0; kept < _spec.MinTargets && guard < 6; guard++)
            {
                int cell = LitCell(b);
                if (cell < 0) return null;
                AddCrystal(b, cell);
                if (Retarget(b)) kept += Twin(b, cell) == cell ? 1 : 2;
                else b.Cells[cell] = b.Cells[Twin(b, cell)] = default;
            }
            return kept < _spec.MinTargets ? null : new Draft { Solved = b, Scramble = _rng.Next() };
        }

        private Cell Lamp(BoardState b, int cell)
        {
            int rot = 0;
            for (int tries = 0; tries < 6; tries++)
            {
                rot = _rng.Below(4);
                int next = b.Step(cell, Dir.N.Turn(rot));
                if (next >= 0 && b.Step(next, Dir.N.Turn(rot)) >= 0) break;
            }
            return new Cell
            {
                Kind = PieceKind.Source, Rotation = (byte)rot,
                Color = _spec.LampColors[_rng.Below(_spec.LampColors.Length)], CanTurn = _rng.Chance(_spec.LampsTurnPercent)
            };
        }

        private PieceKind RandomKind()
        {
            int total = 0;
            foreach (int w in _spec.KindWeights) total += w;
            int pick = _rng.Below(total);
            for (int k = 0; k < _spec.KindWeights.Length; k++)
                if ((pick -= _spec.KindWeights[k]) < 0) return (PieceKind)k;
            return PieceKind.Mirror;
        }

        private bool Put(BoardState b, int cell, PieceKind kind)
        {
            if (cell < 0 || !b.Cells[cell].IsEmpty) return false;
            int twin = Twin(b, cell);
            if (twin != cell && !b.Cells[twin].IsEmpty) return false;
            if (kind == PieceKind.Fiber)
            {
                int other = _spec.Symmetry == LevelSymmetry.None ? AnyCell(b) : twin;
                if (other < 0 || other == cell) return false;
                byte link = 1;
                for (int i = 0; i < b.Count; i++)
                    if (b.Cells[i].Kind == PieceKind.Fiber && b.Cells[i].Link == link) { link++; i = -1; }
                if (link > 3) return false;
                b.Cells[cell] = Piece(kind);
                b.Cells[other] = Piece(kind);
                b.Cells[cell].Link = b.Cells[other].Link = link;
                return true;
            }
            b.Cells[cell] = Piece(kind);
            if (twin != cell) b.Cells[twin] = Piece(kind);
            return true;
        }

        private void AddCrystal(BoardState b, int cell)
        {
            int twin = Twin(b, cell);
            if (!b.Cells[twin].IsEmpty) return;
            b.Cells[cell] = b.Cells[twin] = new Cell { Kind = PieceKind.Target, Color = LightColor.White };
        }

        private Cell Piece(PieceKind kind)
        {
            int period = OpticCatalog.Period(kind);
            var c = new Cell { Kind = kind, Rotation = (byte)_rng.Below(period), CanTurn = period > 1 && !_rng.Chance(8) };
            if (kind == PieceKind.Filter || kind == PieceKind.Dichroic) c.Color = GlassColor();
            return c;
        }

        private LightColor GlassColor() =>
            _rng.Chance(80) ? (LightColor)(1 << _rng.Below(3)) : (LightColor)(7 ^ 1 << _rng.Below(3));

        private int LitCell(BoardState b)
        {
            _tracer.Trace(b, _map);
            _cells.Clear();
            for (int i = 0; i < b.Count; i++)
                if (_allowed[i] && b.Cells[i].IsEmpty && _map.Arriving[i] != LightColor.None) _cells.Add(i);
            return _cells.Count == 0 ? -1 : _cells[_rng.Below(_cells.Count)];
        }

        // A free cell in sight of some piece, so that what stands there can matter.
        private int AnyCell(BoardState b)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                int from = _rng.Below(b.Count);
                if (b.Cells[from].IsEmpty || b.Cells[from].Kind == PieceKind.Target) continue;
                bool bends = b.Cells[from].Kind == PieceKind.Wedge || b.Cells[from].Kind == PieceKind.FlatMirror;
                var dir = (Dir)(bends ? _rng.Below(8) : _rng.Below(4) * 2);
                _cells.Clear();
                for (int c = b.Step(from, dir); c >= 0 && b.Cells[c].IsEmpty; c = b.Step(c, dir)) if (_allowed[c]) _cells.Add(c);
                if (_cells.Count > 0) return _cells[_rng.Below(_cells.Count)];
            }
            for (int tries = 0; tries < 20; tries++)
            {
                int c = _rng.Below(b.Count);
                if (_allowed[c] && b.Cells[c].IsEmpty) return c;
            }
            return -1;
        }

        private int RandomPiece(BoardState b)
        {
            _cells.Clear();
            for (int i = 0; i < b.Count; i++) if (!b.Cells[i].IsEmpty) _cells.Add(i);
            return _cells.Count == 0 ? -1 : _cells[_rng.Below(_cells.Count)];
        }

        private static bool IsOptic(PieceKind k) => k >= PieceKind.Mirror;

        private void ToggleSocket(BoardState b, bool onPiece)
        {
            int cell = onPiece ? RandomPiece(b) : _rng.Chance(50) ? LitCell(b) : AnyCell(b);
            if (cell < 0 || onPiece && !IsOptic(b.Cells[cell].Kind)) return;
            b.Sockets[cell] = !b.Sockets[cell];
            b.Sockets[Twin(b, cell)] = b.Sockets[cell];
        }

        private bool Change(Draft d)
        {
            var b = d.Solved;
            int pick = _rng.Below(_spec.MaxSockets > 0 ? 116 : 100);
            if (pick < 22) return Put(b, _rng.Chance(50) ? LitCell(b) : AnyCell(b), RandomKind());
            if (pick < 34) // remove
            {
                int c = RandomPiece(b);
                if (c < 0 || b.Cells[c].Kind == PieceKind.Source) return false;
                Remove(b, c);
                return true;
            }
            if (pick < 58) // move, mostly along its row or column
            {
                int from = RandomPiece(b);
                if (from < 0) return false;
                int to = from;
                if (_rng.Chance(65))
                {
                    var dir = (Dir)(_rng.Below(4) * 2);
                    int n = 1 + _rng.Below(3);
                    for (int next = b.Step(from, dir); n > 0 && next >= 0 && b.Cells[next].IsEmpty; next = b.Step(next, dir))
                        if (_allowed[next]) { to = next; n--; }
                }
                else to = _rng.Chance(50) ? LitCell(b) : AnyCell(b);
                if (to < 0 || to == from || !b.Cells[to].IsEmpty) return false;
                int from2 = Twin(b, from), to2 = Twin(b, to);
                if (from2 == from != (to2 == to) || to == from2 || to2 != to && !b.Cells[to2].IsEmpty) return false;
                MovePlace(b, from, to);
                if (from2 != from) MovePlace(b, from2, to2);
                return true;
            }
            if (pick < 70) // turn in the solved board
            {
                int c = RandomPiece(b);
                if (c < 0 || OpticCatalog.Period(b.Cells[c].Kind) < 2) return false;
                b.Turn(c, 1 + _rng.Below(3));
                return true;
            }
            if (pick < 78) // another kind, colour or right to turn
            {
                int c = RandomPiece(b);
                if (c < 0) return false;
                switch (b.Cells[c].Kind)
                {
                    case PieceKind.Source: b.Cells[c] = Lamp(b, c); return true;
                    case PieceKind.Target: case PieceKind.Fiber: return false;
                    default:
                    {
                        var kind = RandomKind();
                        if (kind == PieceKind.Fiber || kind == PieceKind.Wall && b.Sockets[c]) return false;
                        bool alone = b.Cells[c].Kind == kind;
                        b.Cells[c] = Piece(kind);
                        if (!alone && Twin(b, c) != c) b.Cells[Twin(b, c)] = Piece(kind);
                        return true;
                    }
                }
            }
            if (pick < 90) // crystals
            {
                int cell = LitCell(b);
                if (cell < 0) return false;
                if (!b.Cells[Twin(b, cell)].IsEmpty) return false;
                AddCrystal(b, cell);
                if (_rng.Chance(70))
                {
                    _cells.Clear();
                    for (int i = 0; i < b.Count; i++) if (b.Cells[i].Kind == PieceKind.Target && i != cell && i != Twin(b, cell)) _cells.Add(i);
                    if (_cells.Count > 0) Remove(b, _cells[_rng.Below(_cells.Count)]);
                }
                return true;
            }
            if (pick < 100) { d.Scramble = _rng.Next(); return true; }
            ToggleSocket(b, _rng.Chance(60));
            return true;
        }

        private static void MovePlace(BoardState b, int from, int to)
        {
            b.Swap(from, to);
            bool socket = b.Sockets[from];
            b.Sockets[from] = b.Sockets[to];
            b.Sockets[to] = socket;
        }

        private void Remove(BoardState b, int c)
        {
            int twin = Twin(b, c);
            if (twin != c) RemoveOne(b, twin);
            RemoveOne(b, c);
        }

        private static void RemoveOne(BoardState b, int c)
        {
            if (b.Cells[c].Kind == PieceKind.Fiber)
            {
                int other = b.FiberPartner(c);
                if (other >= 0) { b.Cells[other] = default; b.Sockets[other] = false; }
            }
            b.Cells[c] = default;
            b.Sockets[c] = false;
        }
    }
}
