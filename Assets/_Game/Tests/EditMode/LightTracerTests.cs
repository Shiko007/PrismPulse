using NUnit.Framework;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;

namespace PrismPulse.Tests
{
    public class LightTracerTests
    {
        private static LightMap Trace(BoardState b)
        {
            var map = new LightMap();
            new LightTracer().Trace(b, map);
            return map;
        }

        private static void Put(BoardState b, int col, int row, PieceKind kind, int rot = 0, LightColor color = LightColor.None, byte link = 0) =>
            b.Cells[b.Index(col, row)] = new Cell { Kind = kind, Rotation = (byte)rot, Color = color, Link = link };

        // Light enters the centre of a 5x5 board from below, travelling north.
        private static BoardState Centre(PieceKind kind, int rot, LightColor lamp, LightColor own = LightColor.None)
        {
            var b = new BoardState(5, 5);
            Put(b, 2, 4, PieceKind.Source, 0, lamp);
            Put(b, 2, 2, kind, rot, own);
            return b;
        }

        private static LightColor At(BoardState b, int col, int row) => Trace(b).Arriving[b.Index(col, row)];

        [Test] public void MirrorTurnsNorthToEast() => Assert.AreEqual(LightColor.Red, At(Centre(PieceKind.Mirror, 0, LightColor.Red), 4, 2));
        [Test] public void TurnedMirrorSendsNorthToWest() => Assert.AreEqual(LightColor.Red, At(Centre(PieceKind.Mirror, 1, LightColor.Red), 0, 2));

        [Test]
        public void SplitterPassesAndReflects()
        {
            var b = Centre(PieceKind.Splitter, 0, LightColor.Blue);
            Assert.AreEqual(LightColor.Blue, At(b, 4, 2));
            Assert.AreEqual(LightColor.Blue, At(b, 2, 0));
            Assert.AreEqual(LightColor.None, At(b, 0, 2));
        }

        [Test]
        public void PrismSpreadsWhite()
        {
            var b = Centre(PieceKind.Prism, 0, LightColor.White);
            Assert.AreEqual(LightColor.Red, At(b, 0, 2));
            Assert.AreEqual(LightColor.Green, At(b, 2, 0));
            Assert.AreEqual(LightColor.Blue, At(b, 4, 2));
        }

        [Test]
        public void PrismJoinsColoursInReverse()
        {
            var b = new BoardState(5, 5);
            Put(b, 2, 2, PieceKind.Prism);
            Put(b, 0, 2, PieceKind.Source, 1, LightColor.Red);
            Put(b, 2, 0, PieceKind.Source, 2, LightColor.Green);
            Put(b, 4, 2, PieceKind.Source, 3, LightColor.Blue);
            Put(b, 2, 4, PieceKind.Target, 0, LightColor.White);
            Assert.IsTrue(Trace(b).Solved);
        }

        [Test]
        public void DichroicReflectsOwnAndPassesTheRest()
        {
            var b = Centre(PieceKind.Dichroic, 0, LightColor.White, LightColor.Red);
            Assert.AreEqual(LightColor.Red, At(b, 4, 2));
            Assert.AreEqual(LightColor.Cyan, At(b, 2, 0));
        }

        [Test] public void FilterKeepsItsColour() => Assert.AreEqual(LightColor.Green, At(Centre(PieceKind.Filter, 0, LightColor.Yellow, LightColor.Green), 2, 0));
        [Test] public void WedgeBendsToDiagonal() => Assert.AreEqual(LightColor.Red, At(Centre(PieceKind.Wedge, 0, LightColor.Red), 4, 0));

        [Test]
        public void FiberCarriesLightToItsPartner()
        {
            var b = new BoardState(5, 5);
            Put(b, 0, 4, PieceKind.Source, 0, LightColor.Red);
            Put(b, 0, 2, PieceKind.Fiber, 2, LightColor.None, 1);
            Put(b, 4, 0, PieceKind.Fiber, 2, LightColor.None, 1);
            Assert.AreEqual(LightColor.Red, At(b, 4, 4));
        }

        [Test]
        public void TargetRejectsExtraColour()
        {
            var b = new BoardState(3, 1);
            Put(b, 0, 0, PieceKind.Source, 1, LightColor.Red);
            Put(b, 1, 0, PieceKind.Target, 0, LightColor.Red);
            Assert.IsTrue(Trace(b).Solved);
            Put(b, 2, 0, PieceKind.Source, 3, LightColor.Blue);
            Assert.IsFalse(Trace(b).Solved);
        }

        [Test]
        public void EveryRuleIsReversible()
        {
            for (int k = 0; k < 12; k++)
                for (int d = 0; d < 8; d++)
                    foreach (var r in OpticCatalog.For((PieceKind)k, (Dir)d))
                    {
                        bool found = false;
                        foreach (var back in OpticCatalog.For((PieceKind)k, r.Out.Opposite()))
                            found |= back.Out == r.In.Opposite() && back.Gate == r.Gate;
                        Assert.IsTrue(found, $"{(PieceKind)k} {r.In}->{r.Out}");
                    }
        }

        [TestCase(PieceKind.Mirror, LightColor.None)]
        [TestCase(PieceKind.FlatMirror, LightColor.None)]
        [TestCase(PieceKind.Splitter, LightColor.None)]
        [TestCase(PieceKind.Prism, LightColor.None)]
        [TestCase(PieceKind.Dichroic, LightColor.Red)]
        [TestCase(PieceKind.Wedge, LightColor.None)]
        public void ThePreviewShowsWhatATurnReallyDoes(PieceKind kind, LightColor own)
        {
            for (int rot = 0; rot < OpticCatalog.Period(kind); rot++)
            {
                var b = Centre(kind, rot, LightColor.White, own);
                int at = b.Index(2, 2);
                var before = Trace(b);
                var after = Trace(Centre(kind, (rot + 1) % OpticCatalog.Period(kind), LightColor.White, own));
                for (int d = 0; d < 8; d++) Assert.AreEqual(after.Out[at * 8 + d], LightTracer.AfterTurn(b, before, at, (Dir)d), $"{kind} {rot} {(Dir)d}");
            }
        }

        [Test]
        public void ThePreviewOfALampIsItsNextDirection()
        {
            var b = Centre(PieceKind.Mirror, 0, LightColor.Red);
            Assert.AreEqual(LightColor.Red, LightTracer.AfterTurn(b, Trace(b), b.Index(2, 4), Dir.E));
            Assert.AreEqual(LightColor.None, LightTracer.AfterTurn(b, Trace(b), b.Index(2, 4), Dir.N));
        }
    }
}
