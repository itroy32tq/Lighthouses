using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Lighthouses.Model;

namespace Lighthouses.Replay
{
    /// <summary>A line of a log: one move and what came out of it (ADR 0006).</summary>
    public sealed class LoggedMove
    {
        /// <exception cref="ArgumentException">There is no sender, or the index is negative.</exception>
        public LoggedMove(Seat seat, Move move, int? legalIndex, IEnumerable<MatchEvent> events)
        {
            if (seat.IsNone)
            {
                throw new ArgumentException("A move needs a sender.", nameof(seat));
            }

            if (legalIndex < 0)
            {
                throw new ArgumentException("Only legal moves are logged, but the index is " + legalIndex + ".", nameof(legalIndex));
            }

            Seat = seat;
            Move = move ?? throw new ArgumentNullException(nameof(move));
            LegalIndex = legalIndex;
            Events = new ReadOnlyCollection<MatchEvent>((events ?? throw new ArgumentNullException(nameof(events))).ToArray());
        }

        /// <summary>Who sent the move.</summary>
        public Seat Seat { get; }

        public Move Move { get; }

        /// <summary>
        /// The index in the legal moves before this one: a ready action label for a model. <c>null</c> when hidden from
        /// the viewer: the list depends on the hand.
        /// </summary>
        public int? LegalIndex { get; }

        public IReadOnlyList<MatchEvent> Events { get; }

        internal LoggedMove For(Viewer viewer) => new LoggedMove(
            Seat,
            Move,
            viewer.SeesSecretsOf(Seat) ? LegalIndex : null,
            Events.Select(e => EventFilter.Redact(e, viewer)));
    }
}
