using System;
using System.Collections.Generic;

namespace Tirt.Core
{
    /// <summary>
    /// Small platform-stable xorshift32 PRNG independent of <c>UnityEngine.Random</c> and <c>System.Random</c>.
    /// </summary>
    public sealed class SeededRandomSource : IRandomSource
    {
        private const uint ZeroSeedReplacement = 0xA341316Cu;
        private uint state;

        public SeededRandomSource(int seed)
            : this(unchecked((uint)seed)) { }

        public SeededRandomSource(uint seed)
        {
            state = seed != 0u ? seed : ZeroSeedReplacement;
        }

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxExclusive),
                    maxExclusive,
                    "Maximum must be greater than minimum."
                );
            }

            uint range = unchecked((uint)((long)maxExclusive - minInclusive));
            uint threshold = unchecked(0u - range) % range;
            uint value;
            do
            {
                value = NextUInt();
            } while (value < threshold);

            return unchecked((int)(minInclusive + (long)(value % range)));
        }

        public float Range(float minInclusive, float maxInclusive)
        {
            if (float.IsNaN(minInclusive) || float.IsNaN(maxInclusive) || maxInclusive < minInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxInclusive), "Maximum must be at least minimum.");

            if (minInclusive == maxInclusive)
                return minInclusive;

            return minInclusive + ((maxInclusive - minInclusive) * NextUnitFloat());
        }

        public bool Chance(float probability)
        {
            if (probability <= 0f)
                return false;
            if (probability >= 1f)
                return true;

            return NextUnitFloat() < probability;
        }

        public void Shuffle<T>(IList<T> values)
        {
            if (values == null)
                throw new ArgumentNullException(nameof(values));

            for (int i = values.Count - 1; i > 0; i--)
            {
                int swapIndex = Range(0, i + 1);
                (values[i], values[swapIndex]) = (values[swapIndex], values[i]);
            }
        }

        private float NextUnitFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        private uint NextUInt()
        {
            uint value = state;
            value ^= value << 13;
            value ^= value >> 17;
            value ^= value << 5;
            state = value;
            return value;
        }
    }
}
