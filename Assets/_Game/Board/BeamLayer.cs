using System;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>
    /// Turns a LightMap into drawn beams. Light between two pieces is one "run", keyed by the cell and direction it
    /// leaves. After a change, new runs start when the light that feeds them arrives, so light visibly travels.
    /// </summary>
    internal sealed class BeamLayer
    {
        public const float Speed = 25; // cells per second, also set on the beam material by BoardSetup
        public const float Height = 0.35f;
        public const float FiberDelay = 0.04f;
        private const float Forever = 1e6f;
        private const float FadeTime = 0.12f;
        private const float LaneOffset = 0.07f;

        private struct Run
        {
            public int Key;
            public LightColor Color;
            public int End;        // cell it hits, or -1 when it leaves the board
            public float Length;
            public float Start;
            public float Gone;     // when it was cut off, or Forever
            public bool Kept;      // the same light was already shown before this change
            public bool Eaten;     // replaced by another colour, whose front pushes this tail
            public float Lane;     // sideways shift when different light runs the other way
            public float Strength;
            public float Lands => Start + Length / Speed;
        }

        private readonly QuadMesh _mesh = new QuadMesh("Beams", 1024);
        private Run[] _live = new Run[256], _next = new Run[256], _old = new Run[256];
        private int _liveCount, _oldCount;
        private int[] _shown = new int[0], _new = new int[0]; // key -> index in _live and _next
        private float[] _arrival = new float[0];

        public Mesh Mesh => _mesh.Mesh;
        public int QuadCount => _mesh.Count;
        /// <summary>When every front has landed.</summary>
        public float SettledAt { get; private set; }
        /// <summary>When the light of the latest change reaches a cell.</summary>
        public float ArrivalAt(int cell) => _arrival[cell];

        public void Clear()
        {
            _liveCount = _oldCount = 0;
            SettledAt = 0;
            _mesh.Begin();
            _mesh.End();
        }

        /// <param name="begin">When light that the move itself released starts to run.</param>
        public void Set(BoardState board, LightMap map, float now, float begin)
        {
            if (_shown.Length != board.Count * 8)
            {
                _shown = new int[board.Count * 8];
                _new = new int[board.Count * 8];
                _arrival = new float[board.Count];
            }
            Forget(now);
            Array.Fill(_shown, -1);
            Array.Fill(_new, -1);
            for (int i = 0; i < _liveCount; i++) _shown[_live[i].Key] = i;

            int count = Collect(board, map, now);
            Spread(board, count, begin);
            Land(count, now, begin);
            Retire(now);

            var swap = _live;
            _live = _next;
            _next = swap;
            _liveCount = count;
            Fill(board);
        }

        private int Collect(BoardState board, LightMap map, float now)
        {
            int count = 0;
            for (int key = 0; key < map.Out.Length; key++)
            {
                if (map.Out[key] == LightColor.None || board.Cells[key >> 3].IsEmpty) continue;
                if (count == _next.Length) Array.Resize(ref _next, count * 2);
                var run = Follow(board, map, key);
                int before = _shown[key];
                if (before >= 0 && _live[before].Color == run.Color)
                {
                    // The same light. If a carried piece changed its length, the front carries on from where it was.
                    ref var old = ref _live[before];
                    run.Kept = true;
                    run.Start = old.End == run.End ? old.Start : Mathf.Max(old.Start, now - old.Length / Speed);
                }
                _new[key] = count;
                _next[count++] = run;
            }
            return count;
        }

        private static Run Follow(BoardState board, LightMap map, int key)
        {
            var dir = (Dir)(key & 7);
            int steps = 1;
            int cell = board.Step(key >> 3, dir);
            while (cell >= 0 && board.Cells[cell].IsEmpty)
            {
                cell = board.Step(cell, dir);
                steps++;
            }
            var run = new Run
            {
                Key = key, Color = map.Out[key], End = cell, Start = Forever, Gone = Forever, Strength = 1,
                Length = steps * (dir.IsDiagonal() ? 1.41421356f : 1f)
            };
            if (cell >= 0)
            {
                var against = map.Out[cell * 8 + (int)dir.Opposite()];
                if (against == run.Color) run.Strength = 0.6f;
                else if (against != LightColor.None) run.Lane = LaneOffset;
            }
            return run;
        }

        /// <summary>Give every changed run the moment its cause reaches it. Repeats because pieces can feed each other in any order.</summary>
        private void Spread(BoardState board, int count, float begin)
        {
            for (int i = 0; i < count; i++)
                if (!_next[i].Kept && board.Cells[_next[i].Key >> 3].Kind == PieceKind.Source) _next[i].Start = begin;

            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < count; i++)
                {
                    ref var run = ref _next[i];
                    if (run.End < 0 || run.Start >= Forever) continue;
                    ref var cell = ref board.Cells[run.End];
                    var dir = (Dir)(run.Key & 7);
                    if (cell.Kind == PieceKind.Fiber)
                    {
                        int end = dir == Dir.S.Turn(cell.Rotation) ? board.FiberPartner(run.End) : -1;
                        if (end >= 0) changed |= Feed(ref run, end * 8 + (int)Dir.N.Turn(board.Cells[end].Rotation), begin, FiberDelay);
                        continue;
                    }
                    var rules = OpticCatalog.For(cell.Kind, dir.Turn(-cell.Rotation));
                    for (int r = 0; r < rules.Length; r++)
                        if (OpticCatalog.Apply(rules[r].Gate, run.Color, cell.Color) != LightColor.None)
                            changed |= Feed(ref run, run.End * 8 + (int)rules[r].Out.Turn(cell.Rotation), begin, 0);
                }
            }
            for (int i = 0; i < count; i++)
                if (_next[i].Start >= Forever) _next[i].Start = begin;
        }

        private bool Feed(ref Run cause, int key, float begin, float delay)
        {
            int index = _new[key];
            if (index < 0) return false;
            ref var run = ref _next[index];
            // Light that was there before cannot be why another beam changed its colour.
            if (run.Kept || (cause.Kept && _shown[key] >= 0)) return false;
            float start = (cause.Kept ? Mathf.Max(begin, cause.Lands) : cause.Lands) + delay;
            if (start >= run.Start - 1e-4f) return false;
            run.Start = start;
            return true;
        }

        private void Land(int count, float now, float begin)
        {
            Array.Fill(_arrival, begin);
            SettledAt = begin;
            for (int i = 0; i < count; i++)
            {
                float lands = _next[i].Lands;
                if (lands <= now) continue;
                SettledAt = Mathf.Max(SettledAt, lands);
                if (_next[i].End >= 0) _arrival[_next[i].End] = Mathf.Max(_arrival[_next[i].End], lands);
            }
        }

        private void Retire(float now)
        {
            for (int i = 0; i < _liveCount; i++)
            {
                int successor = _new[_live[i].Key];
                if (successor >= 0 && _next[successor].Kept) continue;
                var gone = _live[i];
                gone.Eaten = successor >= 0;
                gone.Gone = successor >= 0 ? _next[successor].Start : now;
                if (_oldCount == _old.Length) Array.Resize(ref _old, _oldCount * 2);
                _old[_oldCount++] = gone;
            }
        }

        private void Forget(float now)
        {
            int kept = 0;
            for (int i = 0; i < _oldCount; i++)
                if (now < _old[i].Gone + (_old[i].Eaten ? _old[i].Length / Speed : FadeTime)) _old[kept++] = _old[i];
            _oldCount = kept;
        }

        private void Fill(BoardState board)
        {
            _mesh.Begin();
            for (int i = 0; i < _liveCount; i++) Add(board, ref _live[i]);
            for (int i = 0; i < _oldCount; i++) Add(board, ref _old[i]);
            _mesh.End();
        }

        private void Add(BoardState board, ref Run run)
        {
            var dir = (Dir)(run.Key & 7);
            var d = new Vector2(dir.DCol(), -dir.DRow());
            if (dir.IsDiagonal()) d *= 0.70710678f;
            var from = BoardSpace.Centre(board, run.Key >> 3);
            from += new Vector3(d.y, 0, -d.x) * run.Lane; // keep to the right, like traffic
            from.y = Height;
            float flags = (run.End < 0 ? 1 : 0) + (run.Eaten ? 2 : 0);
            _mesh.Add(from, 0, new Vector2(run.Length, flags), new Vector4(d.x, d.y, run.Start, run.Gone), Palette.Light(run.Color, 1, run.Strength));
        }

        public void Destroy() => _mesh.Destroy();
    }

    internal static class BoardSpace
    {
        public static Vector3 Centre(BoardState board, int cell) =>
            new Vector3(board.Col(cell) - (board.Width - 1) * 0.5f, 0, (board.Height - 1) * 0.5f - board.Row(cell));

        /// <summary>Nearest cell to a point on the board, clamped inside; also says how far outside its middle the point is.</summary>
        public static int Nearest(BoardState board, Vector3 point, out float distance)
        {
            int col = Mathf.Clamp(Mathf.RoundToInt(point.x + (board.Width - 1) * 0.5f), 0, board.Width - 1);
            int row = Mathf.Clamp(Mathf.RoundToInt((board.Height - 1) * 0.5f - point.z), 0, board.Height - 1);
            int cell = board.Index(col, row);
            var c = Centre(board, cell);
            distance = Mathf.Max(Mathf.Abs(point.x - c.x), Mathf.Abs(point.z - c.z));
            return cell;
        }
    }
}
