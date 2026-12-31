using System.Threading.Tasks;
using NUnit.Framework;
using static Lighthouses.Replay.Tests.TestLogs;

namespace Lighthouses.Replay.Tests
{
    /// <summary>
    /// The seed and the moves define everything else (ADR 0008): whatever happens around, the log is the same byte for
    /// byte.
    /// </summary>
    public class DeterminismTests
    {
        [Test]
        public void Replay_GivesTheSameLog([Values(2, 3, 4)] int playerCount, [Range(1, 5)] int seed)
        {
            string log = Record(playerCount, (ulong)seed);

            AssertSame(log, PlayAgain(Read(log)));
        }

        /// <summary>A query visits the entities of such a world in another order (ADR 0004).</summary>
        [Test]
        public void WorldWithAnotherHistory_GivesTheSameLog([Values(2, 3, 4)] int playerCount, [Range(1, 5)] int entityOrderSeed)
        {
            string log = Record(playerCount, 7);

            AssertSame(log, PlayAgain(Read(log), entityOrderSeed: (ulong)entityOrderSeed));
        }

        /// <summary>One import in the middle of a match, several of them, and a new world for every move.</summary>
        [Test]
        public void ImportInTheMiddle_GivesTheSameLog([Values(2, 3, 4)] int playerCount, [Values(1, 5, 0)] int importPeriod)
        {
            string log = Record(playerCount, 8);
            MatchLog parsed = Read(log);

            AssertSame(log, PlayAgain(parsed, importPeriod: importPeriod > 0 ? importPeriod : (parsed.Moves.Count / 2) + 1));
        }

        [Test]
        public void ParallelMatches_GiveTheSameLogsAsSequentialOnes()
        {
            const int Count = 32;
            string[] parallel = new string[Count];
            Parallel.For(0, Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => parallel[i] = Record(2 + (i % 3), (ulong)i));

            for (int i = 0; i < Count; i++)
            {
                AssertSame(Record(2 + (i % 3), (ulong)i), parallel[i]);
            }
        }

        private static void AssertSame(string expected, string actual) => Assert.That(actual, Is.EqualTo(expected));
    }
}
