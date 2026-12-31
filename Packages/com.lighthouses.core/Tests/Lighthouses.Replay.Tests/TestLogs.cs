using System.Collections.Generic;
using System.IO;
using Lighthouses.Model;
using Lighthouses.Simulation;
using Lighthouses.Systems;
using Lighthouses.Testing;
using NUnit.Framework;

namespace Lighthouses.Replay.Tests
{
    /// <summary>Logs as text, the way they are compared: byte for byte.</summary>
    internal static class TestLogs
    {
        /// <summary>The root of the core package on the disk.</summary>
        public static string PackageFolder
        {
            get
            {
                string package = Path.Combine("Packages", "com.lighthouses.core");
                string? folder = TestContext.CurrentContext.TestDirectory;
                while (folder != null && !File.Exists(Path.Combine(folder, package, "package.json")))
                {
                    folder = Path.GetDirectoryName(folder);
                }

                Assert.That(folder, Is.Not.Null, "There is no core package above the test assembly.");
                return Path.Combine(folder!, package);
            }
        }

        /// <summary>The log of a match of random players by the standard rules. The seed defines the players too.</summary>
        public static string Record(int playerCount, ulong seed)
        {
            var output = new StringWriter();
            using (var recorder = new MatchRecorder(new MatchConfig(RulesConfig.Standard, playerCount, seed), output))
            {
                var bot = new RandomBot(seed);
                while (recorder.Match.Phase != Phase.Ended)
                {
                    recorder.ApplyAt(recorder.Match.DecidingSeat, bot.Choose(recorder.Match.LegalMoves));
                }
            }

            return output.ToString();
        }

        /// <summary>
        /// Plays the moves of a log again and writes what comes out. The indexes and the events come from the new match,
        /// so equal texts mean equal matches.
        /// </summary>
        /// <param name="log">A full log.</param>
        /// <param name="entityOrderSeed">See <see cref="MatchDiagnostics.EntityOrderSeed"/>.</param>
        /// <param name="importPeriod">After how many moves the match goes on in a new world, made from its snapshot.</param>
        public static string PlayAgain(MatchLog log, ulong? entityOrderSeed = null, int importPeriod = int.MaxValue)
        {
            MatchLogHeader header = log.Header;
            var output = new StringWriter();
            var match = Match.Create(
                new MatchConfig(header.Rules, header.PlayerCount, header.Seed!.Value), new MatchDiagnostics(entityOrderSeed, checkInvariants: true));
            try
            {
                var writer = new MatchLogWriter(output, new MatchLogHeader(
                    header.Engine, header.Rules, header.PlayerCount, header.Seed, header.Viewer, match.SetupEvents));
                for (int i = 0; i < log.Moves.Count; i++)
                {
                    if (i > 0 && i % importPeriod == 0)
                    {
                        Match imported = Import(match, (ulong)i);
                        match.Dispose();
                        match = imported;
                    }

                    LoggedMove logged = log.Moves[i];
                    int index = match.LegalIndexOf(logged.Seat, logged.Move);
                    IReadOnlyList<MatchEvent> events = match.Apply(logged.Seat, logged.Move);
                    writer.Write(new LoggedMove(logged.Seat, logged.Move, index, events));
                }
            }
            finally
            {
                match.Dispose();
            }

            return output.ToString();
        }

        public static MatchLog Read(string text) => MatchLogReader.Read(new StringReader(text));

        public static string Text(MatchLog log)
        {
            var output = new StringWriter();
            MatchLogWriter.Write(output, log);
            return output.ToString();
        }

        /// <summary>The same match in another world. The snapshot goes through JSON, as it would through a file.</summary>
        private static Match Import(Match match, ulong entityOrderSeed)
        {
            MatchSnapshot snapshot = match.ExportSnapshot();
            var imported = Match.FromSnapshot(
                SnapshotJson.Read(SnapshotJson.Write(snapshot)), new MatchDiagnostics(entityOrderSeed, checkInvariants: true));
            Assert.That(imported.ExportSnapshot(), Is.EqualTo(snapshot));
            return imported;
        }
    }
}
