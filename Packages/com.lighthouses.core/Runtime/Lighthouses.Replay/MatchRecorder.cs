using System;
using System.Collections.Generic;
using System.IO;
using Lighthouses.Model;
using Lighthouses.Simulation;

namespace Lighthouses.Replay
{
    /// <summary>
    /// Plays a match and writes its full log as it goes. Every move must go through the recorder: one made directly
    /// through <see cref="Match"/> would be missing in the log.
    /// </summary>
    /// <remarks>
    /// A failed write breaks the recorder: the match is already one move ahead of the log, so no more moves are
    /// accepted. The match itself can still be read and exported. An output with a buffer may fail several moves later
    /// or only when it is closed; the last case is up to the caller.
    /// </remarks>
    public sealed class MatchRecorder : IDisposable
    {
        private readonly MatchLogWriter _writer;
        private Exception? _failure;

        /// <summary>Creates the match and writes the header.</summary>
        /// <param name="config">The match to play.</param>
        /// <param name="output">Stays open; the caller closes it.</param>
        /// <exception cref="ArgumentException">The rules do not allow this number of players.</exception>
        public MatchRecorder(MatchConfig config, TextWriter output)
        {
            Match = Match.Create(config);
            try
            {
                _writer = new MatchLogWriter(output, new MatchLogHeader(
                    EngineVersion.Current, config.Rules, config.PlayerCount, config.Seed, Viewer.Omniscient, Match.SetupEvents));
            }
            catch
            {
                Match.Dispose();
                throw;
            }
        }

        /// <summary>For reading the state and the legal moves. Disposed together with the recorder.</summary>
        public Match Match { get; }

        /// <summary>The same as <see cref="Match.Apply"/>. A rejected move is not logged.</summary>
        /// <exception cref="InvalidOperationException">An earlier move could not be written.</exception>
        public IReadOnlyList<MatchEvent> Apply(Seat seat, Move move)
        {
            RequireWorking();

            // After the move the legal moves belong to the next decision.
            int index = Match.LegalIndexOf(seat, move);
            IReadOnlyList<MatchEvent> events = Match.Apply(seat, move);
            Log(new LoggedMove(seat, move, index, events));
            return events;
        }

        /// <summary>The same as <see cref="Match.ApplyAt"/>. A rejected move is not logged.</summary>
        /// <exception cref="InvalidOperationException">An earlier move could not be written.</exception>
        public IReadOnlyList<MatchEvent> ApplyAt(Seat seat, int legalMoveIndex)
        {
            RequireWorking();
            IReadOnlyList<Move> moves = Match.LegalMoves;
            IReadOnlyList<MatchEvent> events = Match.ApplyAt(seat, legalMoveIndex);
            Log(new LoggedMove(seat, moves[legalMoveIndex], legalMoveIndex, events));
            return events;
        }

        public void Dispose() => Match.Dispose();

        private void RequireWorking()
        {
            if (_failure != null)
            {
                throw new InvalidOperationException("The log misses a move that could not be written, so it cannot be continued.", _failure);
            }
        }

        private void Log(LoggedMove move)
        {
            try
            {
                _writer.Write(move);
            }
            catch (Exception failure)
            {
                _failure = failure;
                throw;
            }
        }
    }
}
