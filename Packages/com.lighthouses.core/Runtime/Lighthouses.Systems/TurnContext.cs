using System.Collections.Generic;
using Lighthouses.Model;

namespace Lighthouses.Systems
{
    /// <summary>Everything that comes from outside when a move is applied (ADR 0004). The state itself is in the world.</summary>
    internal readonly struct TurnContext
    {
        public TurnContext(Seat seat, Move move, List<MatchEvent> events)
        {
            Seat = seat;
            Move = move;
            Events = events;
        }

        /// <summary>Who decided: the current player, or the defender who answers an attack.</summary>
        public Seat Seat { get; }

        /// <summary>The legal move as it was sent, with its own cards and not the canonical ones.</summary>
        public Move Move { get; }

        /// <summary>The systems append here in the order of their work.</summary>
        public List<MatchEvent> Events { get; }
    }
}
