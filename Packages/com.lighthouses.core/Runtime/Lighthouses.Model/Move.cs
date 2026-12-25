using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lighthouses.Model
{
    /// <summary>
    /// What a player decides to do (ADR 0003): an immutable value, normalized on creation, so moves with the same
    /// meaning are equal. The nested classes are the only kinds.
    /// </summary>
    /// <remarks>
    /// A move knows neither the match nor the rules: the constructors reject only what is malformed in any match.
    /// Whether a move is legal is up to the legal move generation (ADR 0004).
    /// </remarks>
    public abstract class Move : IEquatable<Move>
    {
        private Move()
        {
        }

        public abstract MoveKind Kind { get; }

        public static bool operator ==(Move? left, Move? right) => left is null ? right is null : left.Equals(right);

        public static bool operator !=(Move? left, Move? right) => !(left == right);

        public abstract bool Equals(Move? other);

        public sealed override bool Equals(object? obj) => Equals(obj as Move);

        public abstract override int GetHashCode();

        public abstract override string ToString();

        private static CardId Require(CardId card, string parameter) =>
            card.IsNone ? throw new ArgumentException("The move needs a card.", parameter) : card;

        private static LighthouseId Require(LighthouseId lighthouse, string parameter) =>
            lighthouse.IsNone ? throw new ArgumentException("The move needs a lighthouse.", parameter) : lighthouse;

        private static IReadOnlyList<CardId> NormalizeCards(IEnumerable<CardId> cards, string parameter)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(parameter);
            }

            CardId[] sorted = cards.ToArray();
            Array.Sort(sorted);
            if (sorted.Length == 0)
            {
                throw new ArgumentException("The move needs at least one card.", parameter);
            }

            for (int i = 0; i < sorted.Length; i++)
            {
                Require(sorted[i], parameter);
                if (i > 0 && sorted[i] == sorted[i - 1])
                {
                    throw new ArgumentException(sorted[i] + " is listed twice.", parameter);
                }
            }

            return new ReadOnlyCollection<CardId>(sorted);
        }

        private static int HashCards(IReadOnlyList<CardId> cards)
        {
            var hash = new HashCode();
            foreach (CardId card in cards)
            {
                hash.Add(card);
            }

            return hash.ToHashCode();
        }

        /// <summary>Lights a dark lighthouse with oil cards.</summary>
        public sealed class Ignite : Move
        {
            /// <exception cref="ArgumentException">An id is <c>None</c>, or the cards are empty or repeat.</exception>
            public Ignite(LighthouseId lighthouse, IEnumerable<CardId> cards)
            {
                Lighthouse = Require(lighthouse, nameof(lighthouse));
                Cards = NormalizeCards(cards, nameof(cards));
            }

            public override MoveKind Kind => MoveKind.Ignite;

            public LighthouseId Lighthouse { get; }

            /// <summary>The oil cards to pay with, ordered by id.</summary>
            public IReadOnlyList<CardId> Cards { get; }

            public override bool Equals(Move? other) =>
                other is Ignite move && Lighthouse == move.Lighthouse && Cards.SequenceEqual(move.Cards);

            public override int GetHashCode() => HashCode.Combine(Kind, Lighthouse, HashCards(Cards));

            public override string ToString() => $"{Kind} {Lighthouse} with {string.Join(", ", Cards)}";
        }

        /// <summary>Plays a Storm against a lit lighthouse of another player: it goes out unless the owner answers with Shutters.</summary>
        public sealed class PlayStorm : Move
        {
            /// <exception cref="ArgumentException">An id is <c>None</c>.</exception>
            public PlayStorm(CardId card, LighthouseId lighthouse)
            {
                Card = Require(card, nameof(card));
                Lighthouse = Require(lighthouse, nameof(lighthouse));
            }

            public override MoveKind Kind => MoveKind.PlayStorm;

            public CardId Card { get; }

            /// <summary>The attacked lighthouse.</summary>
            public LighthouseId Lighthouse { get; }

            public override bool Equals(Move? other) =>
                other is PlayStorm move && Card == move.Card && Lighthouse == move.Lighthouse;

            public override int GetHashCode() => HashCode.Combine(Kind, Card, Lighthouse);

            public override string ToString() => $"{Kind} {Card} on {Lighthouse}";
        }

        /// <summary>Plays a Boat against a lit lighthouse of another player: it changes the owner unless they answer with an Anchor.</summary>
        public sealed class PlayBoat : Move
        {
            /// <exception cref="ArgumentException">An id is <c>None</c>.</exception>
            public PlayBoat(CardId card, LighthouseId lighthouse)
            {
                Card = Require(card, nameof(card));
                Lighthouse = Require(lighthouse, nameof(lighthouse));
            }

            public override MoveKind Kind => MoveKind.PlayBoat;

            public CardId Card { get; }

            /// <summary>The attacked lighthouse.</summary>
            public LighthouseId Lighthouse { get; }

            public override bool Equals(Move? other) =>
                other is PlayBoat move && Card == move.Card && Lighthouse == move.Lighthouse;

            public override int GetHashCode() => HashCode.Combine(Kind, Card, Lighthouse);

            public override string ToString() => $"{Kind} {Card} on {Lighthouse}";
        }

        /// <summary>Plays a Spyglass: secretly looks at two dark lighthouses, or at the only one left.</summary>
        public sealed class PlaySpyglass : Move
        {
            /// <summary>
            /// The order of the two lighthouses does not matter; <paramref name="second"/> is <c>None</c> when only
            /// one dark lighthouse is left.
            /// </summary>
            /// <exception cref="ArgumentException">
            /// The card or the first lighthouse is <c>None</c>, or the lighthouses are the same.
            /// </exception>
            public PlaySpyglass(CardId card, LighthouseId first, LighthouseId second)
            {
                Card = Require(card, nameof(card));
                Require(first, nameof(first));
                if (first == second)
                {
                    throw new ArgumentException("The lighthouses must differ, both are " + first + ".", nameof(second));
                }

                bool swap = !second.IsNone && second.CompareTo(first) < 0;
                First = swap ? second : first;
                Second = swap ? first : second;
            }

            public override MoveKind Kind => MoveKind.PlaySpyglass;

            public CardId Card { get; }

            /// <summary>The lighthouse with the smaller id, never <c>None</c>.</summary>
            public LighthouseId First { get; }

            /// <summary>The lighthouse with the larger id, or <c>None</c>.</summary>
            public LighthouseId Second { get; }

            public override bool Equals(Move? other) =>
                other is PlaySpyglass move && Card == move.Card && First == move.First && Second == move.Second;

            public override int GetHashCode() => HashCode.Combine(Kind, Card, First, Second);

            public override string ToString() =>
                Second.IsNone ? $"{Kind} {Card} on {First}" : $"{Kind} {Card} on {First}, {Second}";
        }

        /// <summary>Discards cards and draws as many.</summary>
        public sealed class Exchange : Move
        {
            /// <exception cref="ArgumentException">The cards are empty, repeat or contain <c>None</c>.</exception>
            public Exchange(IEnumerable<CardId> cards)
            {
                Cards = NormalizeCards(cards, nameof(cards));
            }

            public override MoveKind Kind => MoveKind.Exchange;

            /// <summary>The cards to discard, ordered by id.</summary>
            public IReadOnlyList<CardId> Cards { get; }

            public override bool Equals(Move? other) => other is Exchange move && Cards.SequenceEqual(move.Cards);

            public override int GetHashCode() => HashCode.Combine(Kind, HashCards(Cards));

            public override string ToString() => $"{Kind} {string.Join(", ", Cards)}";
        }

        /// <summary>Answers an attack with Shutters: cancels a Storm.</summary>
        public sealed class PlayShutters : Move
        {
            /// <exception cref="ArgumentException">The card is <c>None</c>.</exception>
            public PlayShutters(CardId card)
            {
                Card = Require(card, nameof(card));
            }

            public override MoveKind Kind => MoveKind.PlayShutters;

            public CardId Card { get; }

            public override bool Equals(Move? other) => other is PlayShutters move && Card == move.Card;

            public override int GetHashCode() => HashCode.Combine(Kind, Card);

            public override string ToString() => $"{Kind} {Card}";
        }

        /// <summary>Answers an attack with an Anchor: cancels a Boat.</summary>
        public sealed class PlayAnchor : Move
        {
            /// <exception cref="ArgumentException">The card is <c>None</c>.</exception>
            public PlayAnchor(CardId card)
            {
                Card = Require(card, nameof(card));
            }

            public override MoveKind Kind => MoveKind.PlayAnchor;

            public CardId Card { get; }

            public override bool Equals(Move? other) => other is PlayAnchor move && Card == move.Card;

            public override int GetHashCode() => HashCode.Combine(Kind, Card);

            public override string ToString() => $"{Kind} {Card}";
        }

        /// <summary>Lets the attack through.</summary>
        public sealed class Pass : Move
        {
            private Pass()
            {
            }

            /// <summary>The only value: a pass has no parameters.</summary>
            public static Pass Instance { get; } = new Pass();

            public override MoveKind Kind => MoveKind.Pass;

            public override bool Equals(Move? other) => other is Pass;

            public override int GetHashCode() => HashCode.Combine(Kind);

            public override string ToString() => Kind.ToString();
        }
    }
}
