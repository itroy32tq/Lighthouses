using System;
using System.IO;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Replay;
using NUnit.Framework;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>Matches of random players on every pull request (ADR 0008). The seeds never change.</summary>
    public class RandomRunTests
    {
        private const int BatchSize = 50;

#if UNITY_EDITOR
        // The editor is some twenty times slower. It checks that the runs work there; all of them run on dotnet.
        private const int BatchCount = 1;
#else
        private const int BatchCount = 4;
#endif

        [Test]
        public void StandardMatches_KeepTheRules([Values(2, 3, 4)] int playerCount, [Range(0, BatchCount - 1)] int batch)
        {
            var coverage = new RunCoverage();
            for (int i = 0; i < BatchSize; i++)
            {
                FailedRuns.Play(new MatchConfig(RulesConfig.Standard, playerCount, (ulong)((batch * BatchSize) + i)), coverage);
            }

            AssertEverythingHappened(coverage);
            Assert.That(coverage.Reshuffles, Is.Positive);
        }

        /// <summary>Random players never get this far by the standard rules.</summary>
        [TestCase(12, EndReason.TurnLimit)]
        [TestCase(1000, EndReason.AllLit)]
        public void MatchesWithoutAnEarlyWin_KeepTheRules(int maxTurns, EndReason end)
        {
            var coverage = new RunCoverage();
            RulesConfig rules = WithoutAnEarlyWin(maxTurns);
            for (int i = 0; i < 20; i++)
            {
                FailedRuns.Play(new MatchConfig(rules, 2 + (i % 3), (ulong)i), coverage);
            }

            AssertEverythingHappened(coverage);
            Assert.That(coverage.Ends, Is.EqualTo(new[] { end }));
        }

        [Test]
        public void BrokenState_IsFound_AndTheMessageRepeatsTheMatch()
        {
            var config = new MatchConfig(RulesConfig.Standard, 3, 17);

            RandomRunException? error = Assert.Throws<RandomRunException>(() => RandomRun.Play(config, new RunCoverage(), (match, moves) =>
            {
                if (moves == 5)
                {
                    match.World.World.Get<CardKnowledge>(match.World.Find(new CardId(0))).Masks = 0;
                }
            }));

            Assert.That(error!.Message, Does.Match("^Match of 3 players with seed 17, player seeds \\d+, \\d+, \\d+, rules [0-9a-f]{64}, after move 5, playing .+: .*card 0"));
            Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void FailedMatch_LeavesALogThatIsReplayed_AndTheMessage()
        {
            string folder = Path.Combine(Path.GetTempPath(), "lighthouses-" + Guid.NewGuid());
            try
            {
                var config = new MatchConfig(RulesConfig.Standard, 2, 3);
                RandomRunException? error = Assert.Throws<RandomRunException>(() => RandomRun.Play(config, new RunCoverage(), (_, moves) =>
                {
                    if (moves == 4)
                    {
                        throw new InvalidOperationException("Planted.");
                    }
                }));

                string path = FailedRuns.Save(error!, folder);

                MatchLog log = MatchLogReader.Read(new StringReader(File.ReadAllText(path + ".jsonl")));
                Assert.That(path, Does.EndWith("2-players-seed-3"));
                Assert.That(log.Header.Seed, Is.EqualTo(3));
                Assert.That(log.Moves.Count, Is.EqualTo(4));
                Assert.That(() => MatchReplay.Verify(log), Throws.Nothing);
                Assert.That(File.ReadAllText(path + ".txt"), Does.Contain(error!.Message));
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Test]
        public void EndlessMatch_IsFound()
        {
            var config = new MatchConfig(WithoutAnEarlyWin(12), 2, 1);

            Assert.That(
                () => RandomRun.Play(config, new RunCoverage(), (match, _) => match.World.World.Get<MatchState>(match.World.Match).TurnNumber = 0),
                Throws.TypeOf<RandomRunException>().With.Message.Contains("after move 24: The match does not end"));
        }

        private static void AssertEverythingHappened(RunCoverage coverage)
        {
            Assert.That(coverage.Moves, Is.EquivalentTo(Enum.GetValues(typeof(MoveKind))));
            Assert.That(coverage.Events, Is.EquivalentTo(Enum.GetValues(typeof(MatchEventKind))));
            Assert.That(coverage.Flaws, Is.EquivalentTo(Enum.GetValues(typeof(Flaw))));
            Assert.That(coverage.IndistinguishableStates, Is.Positive);
        }

        /// <summary>The standard rules, but only all lighthouses at once win before the end.</summary>
        internal static RulesConfig WithoutAnEarlyWin(int maxTurns)
        {
            RulesConfig rules = RulesConfig.Standard;
            return new RulesConfig(
                rules.GridWidth,
                rules.GridHeight,
                rules.Keepers,
                rules.IgnitionCost(Height.Low),
                rules.IgnitionCost(Height.Tall),
                rules.Deck,
                rules.HandSize,
                rules.WinThresholds.Select(threshold => new WinThreshold(threshold.PlayerCount, rules.CellCount)).ToArray(),
                rules.NeighborBonus,
                rules.CrewSize,
                rules.CrewBonus,
                maxTurns);
        }
    }
}
