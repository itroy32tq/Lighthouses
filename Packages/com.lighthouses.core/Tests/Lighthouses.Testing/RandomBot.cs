using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Testing
{
    /// <summary>
    /// A random player (ADR 0008). It chooses the kind of the move first and then a move of this kind: a hand gives
    /// dozens of exchanges, so among all moves attacks and answers would be rare.
    /// </summary>
    public sealed class RandomBot
    {
        /// <summary>Far more than any match needs. An endless one must fail a test, not take all the memory.</summary>
        private const int MaxChoices = 10000;

        private RandomState _random;
        private int _choices;

        public RandomBot(ulong seed)
        {
            _random = RandomState.FromSeed(seed);
        }

        /// <summary>The index of the chosen move in the list.</summary>
        /// <exception cref="ArgumentException">There is nothing to choose from.</exception>
        /// <exception cref="InvalidOperationException">The match does not end.</exception>
        public int Choose(IReadOnlyList<Move> legalMoves)
        {
            if (legalMoves is null)
            {
                throw new ArgumentNullException(nameof(legalMoves));
            }

            if (legalMoves.Count == 0)
            {
                throw new ArgumentException("There are no moves to choose from.", nameof(legalMoves));
            }

            if (++_choices > MaxChoices)
            {
                throw new InvalidOperationException("The match does not end: the bot has already made " + MaxChoices + " moves.");
            }

            MoveKind[] kinds = legalMoves.Select(move => move.Kind).Distinct().ToArray();
            MoveKind kind = kinds[_random.NextInt(kinds.Length)];
            int[] indexes = Enumerable.Range(0, legalMoves.Count).Where(index => legalMoves[index].Kind == kind).ToArray();
            return indexes[_random.NextInt(indexes.Length)];
        }
    }
}
