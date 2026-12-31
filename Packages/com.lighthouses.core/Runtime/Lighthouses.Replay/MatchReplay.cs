using System;
using System.Collections.Generic;
using System.Globalization;
using Lighthouses.Model;
using Lighthouses.Simulation;

namespace Lighthouses.Replay
{
    /// <summary>Plays a logged match again (ADR 0006).</summary>
    public static class MatchReplay
    {
        /// <summary>
        /// Plays the moves of the log in a new match and compares the legal indexes and the events with the recorded
        /// ones.
        /// </summary>
        /// <exception cref="ReplayMismatchException">The first difference, with its line.</exception>
        /// <exception cref="ArgumentException">The log is not full, so the match cannot be repeated.</exception>
        public static void Verify(MatchLog log)
        {
            if (log is null)
            {
                throw new ArgumentNullException(nameof(log));
            }

            MatchLogHeader header = log.Header;
            if (!(header.Seed is ulong seed))
            {
                throw new ArgumentException("Only a full log can be replayed, but this one is for " + header.Viewer + ".", nameof(log));
            }

            using (var match = Match.Create(new MatchConfig(header.Rules, header.PlayerCount, seed)))
            {
                Compare(1, header.SetupEvents, match.SetupEvents);
                for (int i = 0; i < log.Moves.Count; i++)
                {
                    int line = i + 2;
                    LoggedMove logged = log.Moves[i];
                    int index = match.LegalIndexOf(logged.Seat, logged.Move);
                    if (index != logged.LegalIndex)
                    {
                        throw new ReplayMismatchException(
                            line,
                            "the legal index of " + logged.Move + " from " + logged.Seat,
                            logged.LegalIndex?.ToString(CultureInfo.InvariantCulture) ?? "null",
                            index < 0 ? "the move is illegal" : index.ToString(CultureInfo.InvariantCulture));
                    }

                    Compare(line, logged.Events, match.Apply(logged.Seat, logged.Move));
                }
            }
        }

        private static void Compare(int line, IReadOnlyList<MatchEvent> recorded, IReadOnlyList<MatchEvent> actual)
        {
            for (int i = 0; i < Math.Max(recorded.Count, actual.Count); i++)
            {
                MatchEvent? expected = i < recorded.Count ? recorded[i] : null;
                MatchEvent? given = i < actual.Count ? actual[i] : null;
                if (expected != given)
                {
                    throw new ReplayMismatchException(line, "event " + (i + 1), Describe(expected), Describe(given));
                }
            }
        }

        private static string Describe(MatchEvent? matchEvent) => matchEvent is null ? "no event" : LogJson.Write(matchEvent);
    }
}
