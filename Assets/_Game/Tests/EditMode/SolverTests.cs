using System;
using System.Collections.Generic;
using NUnit.Framework;
using PrismPulse.Core.Board;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.Tests
{
    public class SolverTests
    {
        private static BoardState RandomBoard(Rng rng, int width, int height, int pieces, int sockets)
        {
            var b = new BoardState(width, height);
            byte link = 0;
            void Put(PieceKind kind)
            {
                int i;
                do i = rng.Below(b.Count); while (!b.Cells[i].IsEmpty);
                b.Cells[i] = new Cell
                {
                    Kind = kind, Rotation = (byte)rng.Below(OpticCatalog.Period(kind)), Color = (LightColor)(1 + rng.Below(7)),
                    CanTurn = rng.Chance(60), Link = link
                };
            }
            Put(PieceKind.Source);
            Put(PieceKind.Source);
            for (int k = 0; k < pieces; k++) Put((PieceKind)(4 + rng.Below(7)));
            if (rng.Chance(40)) { link = 1; Put(PieceKind.Fiber); Put(PieceKind.Fiber); link = 0; }
            for (int k = 0; k < sockets; k++)
            {
                int i = rng.Below(b.Count);
                if (b.Cells[i].Kind != PieceKind.Source || rng.Chance(20)) b.Sockets[i] = true;
            }
            // Crystals want what reaches them in some reachable arrangement.
            var solved = b.Clone();
            for (int i = 0; i < b.Count; i++) if (solved.CanTurn(i)) solved.Turn(i, rng.Below(4));
            for (int i = 0; i < b.Count; i++)
                for (int j = 0; j < i; j++)
                    if (b.Sockets[i] && b.Sockets[j] && rng.Chance(40)) solved.Swap(i, j);
            var map = new LightMap();
            for (int k = 0; k < 2; k++)
            {
                new LightTracer().Trace(solved, map);
                for (int tries = 0; tries < 30; tries++)
                {
                    int i = rng.Below(b.Count);
                    if (!solved.Cells[i].IsEmpty || !b.Cells[i].IsEmpty || b.Sockets[i] || map.Arriving[i] == LightColor.None) continue;
                    var crystal = new Cell { Kind = PieceKind.Target, Color = map.Arriving[i] };
                    b.Cells[i] = solved.Cells[i] = crystal;
                    break;
                }
            }
            return b;
        }

        private static string Key(BoardState b)
        {
            var sb = new System.Text.StringBuilder();
            LevelCodec.WriteBoard(b, sb, "/");
            return sb.ToString();
        }

        // Plain breadth-first search over real moves: slow, simple, and surely right.
        private static int Shortest(BoardState start, int deepest)
        {
            var tracer = new LightTracer();
            var map = new LightMap();
            var seen = new HashSet<string> { Key(start) };
            var now = new List<BoardState> { start };
            for (int depth = 0; depth <= deepest; depth++)
            {
                var next = new List<BoardState>();
                foreach (var b in now)
                {
                    tracer.Trace(b, map);
                    if (map.Solved) return depth;
                    if (depth == deepest) continue;
                    for (int i = 0; i < b.Count; i++)
                    {
                        if (b.CanTurn(i)) { var c = b.Clone(); c.Turn(i, 1); if (seen.Add(Key(c))) next.Add(c); }
                        if (!b.CanCarry(i)) continue;
                        for (int j = 0; j < b.Count; j++)
                            if (j != i && b.Sockets[j]) { var c = b.Clone(); c.Swap(i, j); if (seen.Add(Key(c))) next.Add(c); }
                    }
                }
                now = next;
            }
            return -1;
        }

        [Test]
        public void MatchesBruteForce()
        {
            var rng = new Rng(7);
            var solver = new LevelSolver();
            var tracer = new LightTracer();
            var map = new LightMap();
            int solvable = 0, deep = 0;
            for (int n = 0; n < 400; n++)
            {
                var b = RandomBoard(rng, 4, 4, 2 + rng.Below(3), rng.Below(5));
                tracer.Trace(b, map);
                if (map.TargetCount == 0) continue;
                int truth = Shortest(b, 4);
                var moves = solver.Solve(b);
                Assert.IsTrue(solver.Proven);
                if (truth >= 0) Assert.AreEqual(truth, moves == null ? -1 : moves.Length, Key(b));
                else Assert.IsTrue(moves == null || moves.Length > 4, Key(b));
                if (moves == null) continue;
                solvable++;
                if (moves.Length > 2) deep++;
                foreach (var m in moves)
                    if (m.Kind == MoveKind.Turn) { Assert.IsTrue(b.CanTurn(m.From)); b.Turn(m.From, 1); }
                    else { Assert.IsTrue(b.CanCarry(m.From) && b.Sockets[m.To]); b.Swap(m.From, m.To); }
                tracer.Trace(b, map);
                Assert.IsTrue(map.Solved);
            }
            Assert.Greater(solvable, 100);
            Assert.Greater(deep, 20);
        }

        [Test]
        public void CodecKeepsEverything()
        {
            var rng = new Rng(3);
            for (int n = 0; n < 200; n++)
            {
                var b = RandomBoard(rng, 5, 4, 6, 4);
                var level = new LevelData { Id = "x-1", Chapter = 3, Number = 7, Tag = "t", Start = b, Difficulty = 12.5f, Solution = new[] { Move.Turn(3), Move.Carry(1, 12) }, Par = 2 };
                var back = LevelCodec.Read(LevelCodec.Write(level));
                Assert.AreEqual(LevelCodec.Write(level), LevelCodec.Write(back));
                Assert.AreEqual(2, back.Par);
                for (int i = 0; i < b.Count; i++)
                {
                    var want = b.Cells[i];
                    if (want.IsEmpty) want = default;
                    Assert.AreEqual(want, back.Start.Cells[i]);
                    Assert.AreEqual(b.Sockets[i], back.Start.Sockets[i]);
                }
            }
            Assert.Throws<FormatException>(() => LevelCodec.Read("nonsense"));
        }
    }
}
