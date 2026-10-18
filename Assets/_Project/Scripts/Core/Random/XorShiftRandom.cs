using System;

namespace BlockLeague.Core
{
    /// <summary>xorshift32. Chosen over System.Random because its sequence is identical on every runtime.</summary>
    public sealed class XorShiftRandom : IRandom
    {
        private const uint ZeroSeedReplacement = 0x9E3779B9u;

        private uint _state;

        public uint State
        {
            get => _state;
            set => _state = value == 0 ? ZeroSeedReplacement : value;
        }

        public XorShiftRandom(uint seed)
        {
            State = seed;
        }

        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return (int)(NextUInt() % (uint)maxExclusive);
        }

        public double NextDouble() => NextUInt() / 4294967296.0;

        private uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }
    }
}
