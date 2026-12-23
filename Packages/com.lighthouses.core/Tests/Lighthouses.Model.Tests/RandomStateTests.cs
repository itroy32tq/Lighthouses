using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model.Components;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    /// <summary>
    /// Reference values come from a line-by-line Python transliteration of the authors' splitmix64.c and
    /// xoshiro256starstar.c (prng.di.unimi.it). The xoshiro outputs were also checked against the
    /// xoshiro256** inside .NET (System.Random+XoshiroImpl), and SplitMix64 against the published values
    /// for seed 1234567. NextInt and Shuffle references come from the same transliteration plus the
    /// 32-bit Lemire formula.
    /// </summary>
    public class RandomStateTests
    {
        private static readonly object[] _references =
        {
            new object[]
            {
                0UL,
                new[] { 16294208416658607535UL, 7960286522194355700UL, 487617019471545679UL, 17909611376780542444UL },
                new[] { 11091344671253066420UL, 13793997310169335082UL, 1900383378846508768UL, 7684712102626143532UL, 13521403990117723737UL, 18442103541295991498UL },
            },
            new object[]
            {
                1UL,
                new[] { 10451216379200822465UL, 13757245211066428519UL, 17911839290282890590UL, 8196980753821780235UL },
                new[] { 12966619160104079557UL, 9600361134598540522UL, 10590380919521690900UL, 7218738570589545383UL, 12860671823995680371UL, 2648436617965840162UL },
            },
            new object[]
            {
                42UL,
                new[] { 13679457532755275413UL, 2949826092126892291UL, 5139283748462763858UL, 6349198060258255764UL },
                new[] { 1546998764402558742UL, 6990951692964543102UL, 12544586762248559009UL, 17057574109182124193UL, 18295552978065317476UL, 14199186830065750584UL },
            },
            new object[]
            {
                ulong.MaxValue,
                new[] { 16490336266968443936UL, 16834447057089888969UL, 4048727598324417001UL, 7862637804313477842UL },
                new[] { 10328197420357168392UL, 14156678507024973869UL, 9357971779955476126UL, 13791585006304312367UL, 10463432026814718762UL, 13498236496097551653UL },
            },
        };

        [TestCaseSource(nameof(_references))]
        public void FromSeed_MatchesReferenceState(ulong seed, ulong[] state, ulong[] outputs)
        {
            var random = RandomState.FromSeed(seed);

            Assert.That(new[] { random.S0, random.S1, random.S2, random.S3 }, Is.EqualTo(state));
        }

        [TestCaseSource(nameof(_references))]
        public void NextUInt64_MatchesReferenceOutputs(ulong seed, ulong[] state, ulong[] outputs)
        {
            var random = new RandomState(state[0], state[1], state[2], state[3]);

            ulong[] actual = Enumerable.Range(0, outputs.Length).Select(_ => random.NextUInt64()).ToArray();

            Assert.That(actual, Is.EqualTo(outputs));
        }

        [Test]
        public void NextInt_MatchesReference()
        {
            var random = RandomState.FromSeed(42);

            int[] actual = Enumerable.Range(1, 10).Select(bound => random.NextInt(bound)).ToArray();

            Assert.That(actual, Is.EqualTo(new[] { 0, 0, 2, 3, 4, 4, 5, 6, 6, 5 }));
        }

        [Test]
        public void NextInt_LargestBound_MatchesReference()
        {
            var random = RandomState.FromSeed(42);

            int[] actual = Enumerable.Range(0, 4).Select(_ => random.NextInt(int.MaxValue)).ToArray();

            Assert.That(actual, Is.EqualTo(new[] { 180094358, 813853890, 1460382104, 1985762978 }));
        }

        [Test]
        public void Shuffle_MatchesReference()
        {
            var random = RandomState.FromSeed(7);
            var items = Enumerable.Range(0, 10).ToList();

            random.Shuffle(items);

            Assert.That(items, Is.EqualTo(new[] { 1, 8, 3, 0, 4, 5, 9, 6, 2, 7 }));
        }

        [Test]
        public void FromSeed_SameSeed_GivesSameSequence()
        {
            var first = RandomState.FromSeed(123);
            var second = RandomState.FromSeed(123);

            Assert.That(Enumerable.Range(0, 5).Select(_ => first.NextUInt64()), Is.EqualTo(Enumerable.Range(0, 5).Select(_ => second.NextUInt64())));
        }

        [TestCase(0UL)]
        [TestCase(1UL)]
        [TestCase(ulong.MaxValue)]
        [TestCase(0x61C8864680B583EBUL)]
        [TestCase(0x8722191A02D60FACUL)]
        public void FromSeed_NeverGivesZeroState(ulong seed)
        {
            // Not exhaustive: the proof is in FromSeed. The last two seeds make the counter zero for the first
            // and for the last word, so that word is zero, and the other three must not be.
            var random = RandomState.FromSeed(seed);

            Assert.That(random.S0 | random.S1 | random.S2 | random.S3, Is.Not.EqualTo(0UL));
        }

        [Test]
        public void FromSeed_ZeroCounter_GivesOneZeroWord()
        {
            var first = RandomState.FromSeed(0x61C8864680B583EBUL);
            var last = RandomState.FromSeed(0x8722191A02D60FACUL);

            Assert.That(first.S0, Is.EqualTo(0UL));
            Assert.That(last.S3, Is.EqualTo(0UL));
        }

        private static readonly RandomState[] _zeroStates = { default, new RandomState(0, 0, 0, 0) };

        [TestCaseSource(nameof(_zeroStates))]
        public void ZeroState_NextUInt64_Throws(RandomState random)
        {
            Assert.Throws<InvalidOperationException>(() => random.NextUInt64());
        }

        // 3 would loop forever in the rejection step, 4 would return 0 forever: both must fail instead.
        [TestCase(3)]
        [TestCase(4)]
        public void ZeroState_NextInt_Throws(int bound)
        {
            RandomState random = default;

            Assert.Throws<InvalidOperationException>(() => random.NextInt(bound));
        }

        [Test]
        public void ZeroState_Shuffle_Throws()
        {
            RandomState random = default;

            Assert.Throws<InvalidOperationException>(() => random.Shuffle(new[] { 1, 2, 3 }));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void NextInt_NonPositiveBound_Throws(int bound)
        {
            var random = RandomState.FromSeed(1);

            Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(bound));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(7)]
        [TestCase(int.MaxValue)]
        public void NextInt_StaysInRange(int bound)
        {
            var random = RandomState.FromSeed(2026);

            int[] values = Enumerable.Range(0, 10000).Select(_ => random.NextInt(bound)).ToArray();

            Assert.That(values, Is.All.InRange(0, bound - 1));
        }

        // Chi-square critical values at p = 0.001 by degrees of freedom: the seed is fixed, so the test never flickers.
        [TestCase(3, 13.816)]
        [TestCase(5, 18.467)]
        [TestCase(6, 20.515)]
        public void NextInt_SmallBound_HasNoBias(int bound, double critical)
        {
            const int SamplesPerValue = 20000;
            var random = RandomState.FromSeed(99);
            int[] counts = new int[bound];

            for (int i = 0; i < bound * SamplesPerValue; i++)
            {
                counts[random.NextInt(bound)]++;
            }

            Assert.That(ChiSquare(counts, SamplesPerValue), Is.LessThan(critical));
        }

        [Test]
        public void Shuffle_KeepsTheSameItems()
        {
            var random = RandomState.FromSeed(5);
            int[] items = Enumerable.Range(0, 60).ToArray();

            random.Shuffle(items);

            Assert.That(items, Is.EquivalentTo(Enumerable.Range(0, 60)));
            Assert.That(items, Is.Not.EqualTo(Enumerable.Range(0, 60)));
        }

        [Test]
        public void Shuffle_OfThree_GivesEveryPermutationEvenly()
        {
            const int SamplesPerPermutation = 10000;
            var random = RandomState.FromSeed(11);
            var counts = new Dictionary<string, int>();

            for (int i = 0; i < 6 * SamplesPerPermutation; i++)
            {
                char[] items = { 'a', 'b', 'c' };
                random.Shuffle(items);
                string key = new string(items);
                counts[key] = counts.TryGetValue(key, out int count) ? count + 1 : 1;
            }

            Assert.That(counts.Count, Is.EqualTo(6));
            Assert.That(ChiSquare(counts.Values.ToArray(), SamplesPerPermutation), Is.LessThan(20.515));
        }

        [Test]
        public void Shuffle_EmptyAndSingle_DoNotDrawNumbers()
        {
            var random = RandomState.FromSeed(3);
            RandomState untouched = random;

            random.Shuffle(new int[0]);
            random.Shuffle(new[] { 1 });

            Assert.That(random.NextUInt64(), Is.EqualTo(untouched.NextUInt64()));
        }

        private static double ChiSquare(int[] counts, int expected) =>
            counts.Sum(count => (count - expected) * (double)(count - expected) / expected);
    }
}
