using System;
using System.Collections.Generic;

namespace Lighthouses.Model.Components
{
    /// <summary>
    /// The random number generator of the match, and of bots and runners that need reproducible randomness
    /// (ADR 0001, ADR 0005): xoshiro256** seeded through SplitMix64, integer arithmetic only.
    /// </summary>
    /// <remarks>
    /// The methods change the struct itself. Keep it in a mutable field or access it by <c>ref</c>:
    /// through a <c>readonly</c> field or a copy every call works on a temporary, the state never advances,
    /// and the generator keeps returning the same number.
    /// </remarks>
    public struct RandomState
    {
        private const ulong GoldenGamma = 0x9E3779B97F4A7C15;

        public ulong S0;

        public ulong S1;

        public ulong S2;

        public ulong S3;

        public RandomState(ulong s0, ulong s1, ulong s2, ulong s3)
        {
            S0 = s0;
            S1 = s1;
            S2 = s2;
            S3 = s3;
        }

        /// <summary>
        /// Expands a 64-bit seed into the state with four outputs of SplitMix64, as the authors of xoshiro recommend.
        /// </summary>
        /// <remarks>
        /// The state is never all zero: SplitMix64 outputs are a bijection of four distinct counter values
        /// (the step is odd), so at most one of the four words can be zero.
        /// </remarks>
        public static RandomState FromSeed(ulong seed)
        {
            ulong counter = seed;
            return new RandomState(SplitMix64(ref counter), SplitMix64(ref counter), SplitMix64(ref counter), SplitMix64(ref counter));
        }

        /// <summary>The next 64 random bits (xoshiro256** 1.0).</summary>
        /// <exception cref="InvalidOperationException">
        /// The state is all zero, as in <c>default</c>: the generator would return 0 forever, and
        /// <see cref="NextInt"/> would never leave its rejection loop.
        /// </exception>
        public ulong NextUInt64()
        {
            if ((S0 | S1 | S2 | S3) == 0)
            {
                throw new InvalidOperationException("The random state is all zero: initialize it with RandomState.FromSeed.");
            }

            ulong result = RotateLeft(S1 * 5, 7) * 9;
            ulong t = S1 << 17;

            S2 ^= S0;
            S3 ^= S1;
            S1 ^= S2;
            S0 ^= S3;
            S2 ^= t;
            S3 = RotateLeft(S3, 45);

            return result;
        }

        /// <summary>
        /// A uniform number in <c>[0, bound)</c>: Lemire's multiply-and-shift with rejection, without modulo bias.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="bound"/> is not positive.</exception>
        /// <exception cref="InvalidOperationException">The state is all zero.</exception>
        public int NextInt(int bound)
        {
            if (bound <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bound), bound, "The bound must be positive.");
            }

            uint range = (uint)bound;
            ulong product = NextUInt32() * (ulong)range;
            uint low = (uint)product;
            if (low < range)
            {
                // (2^32 - range) % range: the count of low values that would make some results more likely.
                uint threshold = unchecked(0u - range) % range;
                while (low < threshold)
                {
                    product = NextUInt32() * (ulong)range;
                    low = (uint)product;
                }
            }

            return (int)(product >> 32);
        }

        /// <summary>
        /// Shuffles the items in place: Fisher–Yates from the last item to the first.
        /// </summary>
        public void Shuffle<T>(IList<T> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                T item = items[i];
                items[i] = items[j];
                items[j] = item;
            }
        }

        // The high half: the upper bits of xoshiro256** are its best ones.
        private uint NextUInt32() => (uint)(NextUInt64() >> 32);

        private static ulong SplitMix64(ref ulong counter)
        {
            counter += GoldenGamma;
            ulong z = counter;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }

        private static ulong RotateLeft(ulong value, int count) => (value << count) | (value >> (64 - count));
    }
}
