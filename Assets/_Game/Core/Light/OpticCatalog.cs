using System.Collections.Generic;

namespace PrismPulse.Core.Light
{
    /// <summary>Which part of the incoming light a rule carries.</summary>
    public enum ColorGate : byte { All, Red, Green, Blue, Own, NotOwn }

    /// <summary>One way light can leave a piece, in the piece's own frame (rotation 0).</summary>
    public readonly struct OpticRule
    {
        public readonly Dir In;
        public readonly Dir Out;
        public readonly ColorGate Gate;
        public OpticRule(Dir input, Dir output, ColorGate gate) { In = input; Out = output; Gate = gate; }
    }

    /// <summary>All optics as data. Add a piece by adding rules, not by changing the tracer.</summary>
    public static class OpticCatalog
    {
        private const int KindCount = 12;
        private static readonly OpticRule[][] Rules = new OpticRule[KindCount * 8][];
        private static readonly byte[] Periods = new byte[KindCount];
        private static readonly OpticRule[] None = new OpticRule[0];

        static OpticCatalog()
        {
            for (int i = 0; i < Rules.Length; i++) Rules[i] = None;
            for (int i = 0; i < KindCount; i++) Periods[i] = 1;

            var pass = new List<OpticRule>();
            var filter = new List<OpticRule>();
            for (int d = 0; d < 8; d++)
            {
                pass.Add(new OpticRule((Dir)d, (Dir)d, ColorGate.All));
                filter.Add(new OpticRule((Dir)d, (Dir)d, ColorGate.Own));
            }
            Define(PieceKind.Empty, 1, pass);
            Define(PieceKind.Filter, 1, filter);
            Define(PieceKind.Mirror, 2, Reflect(2, ColorGate.All));
            Define(PieceKind.FlatMirror, 2, Reflect(4, ColorGate.All));
            Define(PieceKind.Splitter, 2, Reflect(2, ColorGate.All, true, ColorGate.All));
            Define(PieceKind.Dichroic, 2, Reflect(2, ColorGate.Own, true, ColorGate.NotOwn));
            Define(PieceKind.Prism, 4, new List<OpticRule>
            {
                new OpticRule(Dir.N, Dir.W, ColorGate.Red),
                new OpticRule(Dir.N, Dir.N, ColorGate.Green),
                new OpticRule(Dir.N, Dir.E, ColorGate.Blue),
                new OpticRule(Dir.E, Dir.S, ColorGate.Red),
                new OpticRule(Dir.S, Dir.S, ColorGate.Green),
                new OpticRule(Dir.W, Dir.S, ColorGate.Blue)
            });
            Define(PieceKind.Wedge, 4, new List<OpticRule>
            {
                new OpticRule(Dir.N, Dir.NE, ColorGate.All),
                new OpticRule(Dir.SW, Dir.S, ColorGate.All)
            });
            Periods[(int)PieceKind.Source] = 4;
            Periods[(int)PieceKind.Fiber] = 4;
        }

        /// <summary>How many quarter turns give a different piece (1 = turning does nothing).</summary>
        public static int Period(PieceKind kind) => Periods[(int)kind];

        /// <summary>Rules for light travelling <paramref name="localIn"/> in the piece's own frame.</summary>
        public static OpticRule[] For(PieceKind kind, Dir localIn) => Rules[(int)kind * 8 + (int)localIn];

        public static LightColor Apply(ColorGate gate, LightColor light, LightColor own)
        {
            switch (gate)
            {
                case ColorGate.All: return light;
                case ColorGate.Red: return light & LightColor.Red;
                case ColorGate.Green: return light & LightColor.Green;
                case ColorGate.Blue: return light & LightColor.Blue;
                case ColorGate.Own: return light & own;
                default: return light & ~own;
            }
        }

        // A mirror whose surface direction is k/2 sends direction d to k - d. Light along the surface is blocked.
        private static List<OpticRule> Reflect(int k, ColorGate reflect, bool transmits = false, ColorGate transmit = ColorGate.All)
        {
            var rules = new List<OpticRule>();
            for (int d = 0; d < 8; d++)
            {
                int o = (k - d) & 7;
                if (o == d) continue;
                rules.Add(new OpticRule((Dir)d, (Dir)o, reflect));
                if (transmits) rules.Add(new OpticRule((Dir)d, (Dir)d, transmit));
            }
            return rules;
        }

        private static void Define(PieceKind kind, byte period, List<OpticRule> rules)
        {
            Periods[(int)kind] = period;
            for (int d = 0; d < 8; d++)
                Rules[(int)kind * 8 + d] = rules.FindAll(r => (int)r.In == d).ToArray();
        }
    }
}
