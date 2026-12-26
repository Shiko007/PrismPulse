namespace PrismPulse.Core.Generation
{
    /// <summary>xoshiro256** seeded by splitmix64. The same numbers on every device, for ever.</summary>
    public sealed class Rng
    {
        private ulong _a, _b, _c, _d;

        public Rng(ulong seed)
        {
            _a = Mix(ref seed);
            _b = Mix(ref seed);
            _c = Mix(ref seed);
            _d = Mix(ref seed);
        }

        public ulong Next()
        {
            ulong x = _b * 5;
            ulong result = (x << 7 | x >> 57) * 9;
            ulong t = _b << 17;
            _c ^= _a;
            _d ^= _b;
            _b ^= _c;
            _a ^= _d;
            _c ^= t;
            _d = _d << 45 | _d >> 19;
            return result;
        }

        /// <summary>0 to below - 1.</summary>
        public int Below(int below) => (int)((Next() >> 32) * (ulong)below >> 32);
        public int Range(int min, int max) => min + Below(max - min + 1);
        public bool Chance(int percent) => Below(100) < percent;

        public static ulong Mix(ref ulong state)
        {
            state += 0x9E3779B97F4A7C15UL;
            return Hash(state);
        }

        public static ulong Hash(ulong z)
        {
            z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ z >> 27) * 0x94D049BB133111EBUL;
            return z ^ z >> 31;
        }
    }
}
