using System;
using System.Collections.Generic;
using PrismPulse.Core.Light;

namespace PrismPulse.Core.Board
{
    /// <summary>Where light is after tracing. Reused between traces.</summary>
    public sealed class LightMap
    {
        /// <summary>Light leaving a cell, indexed cell * 8 + direction. Includes light that leaves the board.</summary>
        public LightColor[] Out = new LightColor[0];
        /// <summary>Light arriving in a cell, indexed cell * 8 + travel direction.</summary>
        public LightColor[] In = new LightColor[0];
        /// <summary>All light arriving in a cell, mixed.</summary>
        public LightColor[] Arriving = new LightColor[0];
        public int TargetCount;
        public int LitTargets;
        public bool Solved => TargetCount > 0 && LitTargets == TargetCount;

        internal void Reset(int cells)
        {
            if (Arriving.Length != cells)
            {
                Out = new LightColor[cells * 8];
                In = new LightColor[cells * 8];
                Arriving = new LightColor[cells];
            }
            else
            {
                Array.Clear(Out, 0, Out.Length);
                Array.Clear(In, 0, In.Length);
                Array.Clear(Arriving, 0, Arriving.Length);
            }
            TargetCount = LitTargets = 0;
        }
    }

    /// <summary>
    /// Follows light until nothing changes. Every piece treats each colour component on its own, so colours
    /// only ever add up. That makes the result independent of order, and loops always end.
    /// </summary>
    public sealed class LightTracer
    {
        private readonly Queue<int> _queue = new Queue<int>();

        public void Trace(BoardState board, LightMap map)
        {
            map.Reset(board.Count);
            _queue.Clear();

            for (int i = 0; i < board.Count; i++)
                if (board.Cells[i].Kind == PieceKind.Source)
                    Emit(board, map, i, Dir.N.Turn(board.Cells[i].Rotation), board.Cells[i].Color);

            while (_queue.Count > 0)
            {
                int key = _queue.Dequeue();
                int index = key >> 3;
                var dir = (Dir)(key & 7);
                var light = map.In[key];
                ref var cell = ref board.Cells[index];

                if (cell.Kind == PieceKind.Fiber)
                {
                    if (dir != Dir.S.Turn(cell.Rotation)) continue;
                    int end = board.FiberPartner(index);
                    if (end >= 0) Emit(board, map, end, Dir.N.Turn(board.Cells[end].Rotation), light);
                    continue;
                }

                var rules = OpticCatalog.For(cell.Kind, dir.Turn(-cell.Rotation));
                for (int r = 0; r < rules.Length; r++)
                {
                    var part = OpticCatalog.Apply(rules[r].Gate, light, cell.Color);
                    Emit(board, map, index, rules[r].Out.Turn(cell.Rotation), part);
                }
            }

            for (int i = 0; i < board.Count; i++)
            {
                if (board.Cells[i].Kind != PieceKind.Target) continue;
                map.TargetCount++;
                if (map.Arriving[i] == board.Cells[i].Color) map.LitTargets++;
            }
        }

        /// <summary>
        /// Light that would leave a piece in a direction if it were turned once more, for the light that reaches it now.
        /// Fibres are left out, because their light leaves somewhere else.
        /// </summary>
        public static LightColor AfterTurn(BoardState board, LightMap map, int index, Dir dir)
        {
            var cell = board.Cells[index];
            int rotation = cell.Rotation + 1;
            if (cell.Kind == PieceKind.Source) return Dir.N.Turn(rotation) == dir ? cell.Color : LightColor.None;
            var light = LightColor.None;
            for (int d = 0; d < 8; d++)
            {
                var arriving = map.In[index * 8 + d];
                if (arriving == LightColor.None) continue;
                var rules = OpticCatalog.For(cell.Kind, ((Dir)d).Turn(-rotation));
                for (int r = 0; r < rules.Length; r++)
                    if (rules[r].Out.Turn(rotation) == dir) light |= OpticCatalog.Apply(rules[r].Gate, arriving, cell.Color);
            }
            return light;
        }

        private void Emit(BoardState board, LightMap map, int from, Dir dir, LightColor light)
        {
            int outKey = from * 8 + (int)dir;
            if ((light & ~map.Out[outKey]) == 0) return;
            map.Out[outKey] |= light;

            int to = board.Step(from, dir);
            if (to < 0) return;
            int inKey = to * 8 + (int)dir;
            map.In[inKey] |= light;
            map.Arriving[to] |= light;
            _queue.Enqueue(inKey);
        }
    }
}
