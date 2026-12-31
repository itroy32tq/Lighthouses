using System;
using System.Collections.Generic;
using Lighthouses.Model;

namespace Lighthouses.Systems
{
    /// <summary>The cards that leave the hand when a move is played.</summary>
    internal static class MoveCards
    {
        /// <summary>In the order of ids; empty for a pass.</summary>
        public static IReadOnlyList<CardId> Of(Move move)
        {
            switch (move)
            {
                case Move.Ignite ignite:
                    return ignite.Cards;
                case Move.PlayStorm storm:
                    return new[] { storm.Card };
                case Move.PlayBoat boat:
                    return new[] { boat.Card };
                case Move.PlaySpyglass spyglass:
                    return new[] { spyglass.Card };
                case Move.Exchange exchange:
                    return exchange.Cards;
                case Move.PlayShutters shutters:
                    return new[] { shutters.Card };
                case Move.PlayAnchor anchor:
                    return new[] { anchor.Card };
                case Move.Pass _:
                    return Array.Empty<CardId>();
                default:
                    throw new ArgumentException("Unknown move: " + move + ".", nameof(move));
            }
        }
    }
}
