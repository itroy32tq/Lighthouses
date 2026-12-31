using System;
using System.IO;
using System.Linq;
using System.Text;
using Lighthouses.Model;
using NUnit.Framework;
using static Lighthouses.Replay.Tests.TestLogs;

namespace Lighthouses.Replay.Tests
{
    /// <summary>
    /// Matches committed to the repository (ADR 0008). Any change in the behavior of the core or in the
    /// standard rules breaks them. When the change is intended, run <c>tools/update-golden-logs.sh</c> and review
    /// the difference.
    /// </summary>
    public class GoldenLogTests
    {
        // Without a byte order mark; broken bytes are an error.
        private static readonly UTF8Encoding _utf8 = new UTF8Encoding(false, true);

        /// <summary>
        /// Overwrites the logs with the current behavior of the core, only when the script asks. Not an explicit test:
        /// <c>dotnet test</c> never runs those and reports a success.
        /// </summary>
        [OneTimeSetUp]
        public void RewriteOnRequest()
        {
            if (Environment.GetEnvironmentVariable("LIGHTHOUSES_REWRITE_GOLDEN_LOGS") != "1")
            {
                return;
            }

            foreach (int playerCount in new[] { 2, 3, 4 })
            {
                string path = PathOf(playerCount);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, _utf8.GetBytes(Record(playerCount, SeedOf(playerCount))));
            }
        }

        [Test]
        public void GoldenLog_IsReplayedByteForByte([Values(2, 3, 4)] int playerCount)
        {
            string text = _utf8.GetString(File.ReadAllBytes(PathOf(playerCount)));
            MatchLog log = Read(text);

            // Names the line and the event; the texts can differ only when the format does.
            MatchReplay.Verify(log);
            Assert.That(PlayAgain(log), Is.EqualTo(text));
        }

        /// <summary>
        /// A log brings its own rules and is replayed by them, so without this check the logs would go on describing the
        /// former game.
        /// </summary>
        [Test]
        public void GoldenLog_HasTheStandardRules([Values(2, 3, 4)] int playerCount)
        {
            MatchLog log = Read(_utf8.GetString(File.ReadAllBytes(PathOf(playerCount))));

            Assert.That(
                log.Header.Rules,
                Is.EqualTo(RulesConfig.Standard),
                "The standard rules have changed: run tools/update-golden-logs.sh and review the difference.");
        }

        /// <summary>A rule that never works in the logs could change unnoticed.</summary>
        [Test]
        public void GoldenLog_HasEveryMoveAndEvent([Values(2, 3, 4)] int playerCount)
        {
            MatchLog log = Read(_utf8.GetString(File.ReadAllBytes(PathOf(playerCount))));

            MatchEvent[] events = log.Header.SetupEvents.Concat(log.Moves.SelectMany(move => move.Events)).ToArray();
            Assert.That(log.Header.PlayerCount, Is.EqualTo(playerCount));
            Assert.That(log.Moves.Select(move => move.Move.Kind).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(MoveKind))));
            Assert.That(events.Select(e => e.Kind).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(MatchEventKind))));
            Assert.That(events.OfType<MatchEvent.ZoneShuffled>().Any(shuffled => shuffled.From == Zone.DiscardPile), Is.True);
        }

        /// <summary>The first seeds with which everything happens in the match.</summary>
        private static ulong SeedOf(int playerCount) => playerCount switch
        {
            2 => 1,
            3 => 2,
            _ => 5,
        };

        private static string PathOf(int playerCount) =>
            Path.Combine(PackageFolder, "Tests", "Lighthouses.Replay.Tests", "GoldenLogs", playerCount + "-players.jsonl");
    }
}
