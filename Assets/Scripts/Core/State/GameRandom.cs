using System;

namespace GameJam.Core
{
    public sealed class GameRandom
    {
        private const uint ZeroSeedReplacement = 0x6D2B79F5u;

        public GameRandom(uint seed)
        {
            State = seed == 0 ? ZeroSeedReplacement : seed;
        }

        public uint State { get; private set; }

        public uint NextUInt()
        {
            uint value = State;
            value ^= value << 13;
            value ^= value >> 17;
            value ^= value << 5;
            State = value;
            return value;
        }

        public int NextInt(int exclusiveMax)
        {
            if (exclusiveMax <= 0)
                throw new ArgumentOutOfRangeException(nameof(exclusiveMax));

            uint bound = (uint)exclusiveMax;
            // Xorshift32 emits each nonzero uint once per period.
            uint limit = uint.MaxValue - uint.MaxValue % bound;
            uint value;
            do
            {
                value = NextUInt() - 1;
            } while (value >= limit);

            return (int)(value % bound);
        }
    }
}
