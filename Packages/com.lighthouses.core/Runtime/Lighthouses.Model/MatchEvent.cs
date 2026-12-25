using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lighthouses.Model
{
    /// <summary>
    /// What happened in a match (ADR 0006): an immutable value with everything an animation needs. The nested classes
    /// are the only kinds.
    /// </summary>
    /// <remarks>
    /// The core emits full events; <see cref="EventFilter"/> hides from a viewer what they must not see. Only the
    /// fields it can hide accept <c>None</c>.
    /// </remarks>
    public abstract class MatchEvent : IEquatable<MatchEvent>
    {
        private MatchEvent()
        {
        }

        public abstract MatchEventKind Kind { get; }

        public static bool operator ==(MatchEvent? left, MatchEvent? right) => left is null ? right is null : left.Equals(right);

        public static bool operator !=(MatchEvent? left, MatchEvent? right) => !(left == right);

        public abstract bool Equals(MatchEvent? other);

        public sealed override bool Equals(object? obj) => Equals(obj as MatchEvent);

        public abstract override int GetHashCode();

        public abstract override string ToString();

        private static LighthouseId Require(LighthouseId lighthouse, string parameter) =>
            lighthouse.IsNone ? throw new ArgumentException("The event needs a lighthouse.", parameter) : lighthouse;

        private static KeeperId Require(KeeperId keeper, string parameter) =>
            keeper.IsNone ? throw new ArgumentException("The event needs a keeper.", parameter) : keeper;

        private static Seat Require(Seat seat, string parameter) =>
            seat.IsNone ? throw new ArgumentException("The event needs a seat.", parameter) : seat;

        /// <summary>Only a hand belongs to a seat.</summary>
        private static Seat RequireFor(Zone zone, Seat seat, string parameter) =>
            seat.IsNone == (zone == Zone.Hand)
                ? throw new ArgumentException(zone == Zone.Hand ? "A hand needs a seat." : zone + " has no seat.", parameter)
                : seat;

        private static int RequireAtLeast(int minimum, int value, string parameter) =>
            value < minimum
                ? throw new ArgumentOutOfRangeException(parameter, value, "The value must be at least " + minimum + ".")
                : value;

        private static int HashItems<T>(IReadOnlyList<T> items)
        {
            var hash = new HashCode();
            foreach (T item in items)
            {
                hash.Add(item);
            }

            return hash.ToHashCode();
        }

        /// <summary>The setup has begun.</summary>
        public sealed class MatchStarted : MatchEvent
        {
            /// <exception cref="ArgumentException">There are no players or no version.</exception>
            public MatchStarted(int playerCount, string rulesVersion)
            {
                PlayerCount = RequireAtLeast(1, playerCount, nameof(playerCount));
                RulesVersion = string.IsNullOrEmpty(rulesVersion)
                    ? throw new ArgumentException("The event needs a rules version.", nameof(rulesVersion))
                    : rulesVersion;
            }

            public override MatchEventKind Kind => MatchEventKind.MatchStarted;

            public int PlayerCount { get; }

            /// <summary>The value of <see cref="RulesConfig.Version"/>.</summary>
            public string RulesVersion { get; }

            public override bool Equals(MatchEvent? other) =>
                other is MatchStarted e && PlayerCount == e.PlayerCount && RulesVersion == e.RulesVersion;

            public override int GetHashCode() => HashCode.Combine(Kind, PlayerCount, RulesVersion);

            public override string ToString() => $"{Kind}: {PlayerCount} players, rules {RulesVersion}";
        }

        /// <summary>A lighthouse was laid out face down.</summary>
        public sealed class LighthousePlaced : MatchEvent
        {
            /// <exception cref="ArgumentException">The lighthouse is <c>None</c>.</exception>
            public LighthousePlaced(LighthouseId lighthouse, Height height, KeeperId keeper)
            {
                Lighthouse = Require(lighthouse, nameof(lighthouse));
                Height = height;
                Keeper = keeper;
            }

            public override MatchEventKind Kind => MatchEventKind.LighthousePlaced;

            public LighthouseId Lighthouse { get; }

            public Height Height { get; }

            /// <summary><c>None</c> when hidden from the viewer.</summary>
            public KeeperId Keeper { get; }

            public override bool Equals(MatchEvent? other) =>
                other is LighthousePlaced e && Lighthouse == e.Lighthouse && Height == e.Height && Keeper == e.Keeper;

            public override int GetHashCode() => HashCode.Combine(Kind, Lighthouse, Height, Keeper);

            public override string ToString() => $"{Kind}: {Lighthouse}, {Height}, {Keeper}";

            internal LighthousePlaced WithoutKeeper() =>
                Keeper.IsNone ? this : new LighthousePlaced(Lighthouse, Height, KeeperId.None);
        }

        /// <summary>
        /// A zone was filled and shuffled: the cards came from nowhere during the setup, or the whole other zone
        /// moved here.
        /// </summary>
        public sealed class ZoneShuffled : MatchEvent
        {
            /// <exception cref="ArgumentException">
            /// The zones are the same, a card repeats, or only some of the cards are <c>None</c>.
            /// </exception>
            public ZoneShuffled(Zone zone, Zone? from, IEnumerable<CardId> cards)
            {
                if (cards == null)
                {
                    throw new ArgumentNullException(nameof(cards));
                }

                if (from == zone)
                {
                    throw new ArgumentException("The cards cannot come from the shuffled zone itself.", nameof(from));
                }

                CardId[] copy = cards.ToArray();
                int hidden = copy.Count(card => card.IsNone);
                if (hidden != 0 && hidden != copy.Length)
                {
                    throw new ArgumentException("The order is either known or hidden as a whole.", nameof(cards));
                }

                if (hidden == 0 && copy.Distinct().Count() != copy.Length)
                {
                    throw new ArgumentException("A card is listed twice.", nameof(cards));
                }

                Zone = zone;
                From = from;
                Cards = new ReadOnlyCollection<CardId>(copy);
            }

            public override MatchEventKind Kind => MatchEventKind.ZoneShuffled;

            public Zone Zone { get; }

            /// <summary>Where the cards came from; <c>null</c> during the setup.</summary>
            public Zone? From { get; }

            /// <summary>
            /// The new order, from the bottom to the top. When it is hidden from the viewer, every card is <c>None</c>,
            /// so the number of cards stays known.
            /// </summary>
            public IReadOnlyList<CardId> Cards { get; }

            public override bool Equals(MatchEvent? other) =>
                other is ZoneShuffled e && Zone == e.Zone && From == e.From && Cards.SequenceEqual(e.Cards);

            public override int GetHashCode() => HashCode.Combine(Kind, Zone, From, HashItems(Cards));

            public override string ToString() =>
                $"{Kind}: {Cards.Count} cards from {From?.ToString() ?? "nowhere"} to {Zone}: {string.Join(", ", Cards)}";

            internal ZoneShuffled WithoutOrder() =>
                Cards.All(card => card.IsNone) ? this : new ZoneShuffled(Zone, From, new CardId[Cards.Count]);
        }

        /// <summary>One card went from one zone to another: dealt, drawn, played or discarded.</summary>
        public sealed class CardMoved : MatchEvent
        {
            /// <exception cref="ArgumentException">A hand has no seat, or another zone has one.</exception>
            public CardMoved(CardId card, Zone from, Seat fromSeat, Zone to, Seat toSeat)
            {
                Card = card;
                From = from;
                FromSeat = RequireFor(from, fromSeat, nameof(fromSeat));
                To = to;
                ToSeat = RequireFor(to, toSeat, nameof(toSeat));
            }

            public override MatchEventKind Kind => MatchEventKind.CardMoved;

            /// <summary><c>None</c> when hidden from the viewer.</summary>
            public CardId Card { get; }

            public Zone From { get; }

            /// <summary>Whose hand the card left; <c>None</c> for other zones.</summary>
            public Seat FromSeat { get; }

            public Zone To { get; }

            /// <summary>Whose hand the card entered; <c>None</c> for other zones.</summary>
            public Seat ToSeat { get; }

            public override bool Equals(MatchEvent? other) =>
                other is CardMoved e
                && Card == e.Card
                && From == e.From
                && FromSeat == e.FromSeat
                && To == e.To
                && ToSeat == e.ToSeat;

            public override int GetHashCode() => HashCode.Combine(Kind, Card, From, FromSeat, To, ToSeat);

            public override string ToString() => $"{Kind}: {Card} from {Describe(From, FromSeat)} to {Describe(To, ToSeat)}";

            internal CardMoved WithoutCard() =>
                Card.IsNone ? this : new CardMoved(CardId.None, From, FromSeat, To, ToSeat);

            private static string Describe(Zone zone, Seat seat) => seat.IsNone ? zone.ToString() : $"{zone} of {seat}";
        }

        /// <summary>A player begins their turn.</summary>
        public sealed class TurnStarted : MatchEvent
        {
            /// <exception cref="ArgumentException">The seat is <c>None</c> or the turn is negative.</exception>
            public TurnStarted(Seat seat, int turn)
            {
                Seat = Require(seat, nameof(seat));
                Turn = RequireAtLeast(0, turn, nameof(turn));
            }

            public override MatchEventKind Kind => MatchEventKind.TurnStarted;

            public Seat Seat { get; }

            /// <summary>The number of turns completed before this one.</summary>
            public int Turn { get; }

            public override bool Equals(MatchEvent? other) => other is TurnStarted e && Seat == e.Seat && Turn == e.Turn;

            public override int GetHashCode() => HashCode.Combine(Kind, Seat, Turn);

            public override string ToString() => $"{Kind}: {Seat}, turn {Turn}";
        }

        /// <summary>A player made a decision: the first event of every applied move. All its parameters are open.</summary>
        public sealed class MovePlayed : MatchEvent
        {
            /// <exception cref="ArgumentException">The seat is <c>None</c> or there is no move.</exception>
            public MovePlayed(Seat seat, Move move)
            {
                Seat = Require(seat, nameof(seat));
                Move = move ?? throw new ArgumentNullException(nameof(move));
            }

            public override MatchEventKind Kind => MatchEventKind.MovePlayed;

            public Seat Seat { get; }

            public Move Move { get; }

            public override bool Equals(MatchEvent? other) => other is MovePlayed e && Seat == e.Seat && Move == e.Move;

            public override int GetHashCode() => HashCode.Combine(Kind, Seat, Move);

            public override string ToString() => $"{Kind}: {Seat}, {Move}";
        }

        /// <summary>A dark lighthouse was lit and turned face up.</summary>
        public sealed class LighthouseIgnited : MatchEvent
        {
            /// <exception cref="ArgumentException">An id is <c>None</c>.</exception>
            public LighthouseIgnited(LighthouseId lighthouse, Seat owner, KeeperId keeper)
            {
                Lighthouse = Require(lighthouse, nameof(lighthouse));
                Owner = Require(owner, nameof(owner));
                Keeper = Require(keeper, nameof(keeper));
            }

            public override MatchEventKind Kind => MatchEventKind.LighthouseIgnited;

            public LighthouseId Lighthouse { get; }

            public Seat Owner { get; }

            public KeeperId Keeper { get; }

            public override bool Equals(MatchEvent? other) =>
                other is LighthouseIgnited e && Lighthouse == e.Lighthouse && Owner == e.Owner && Keeper == e.Keeper;

            public override int GetHashCode() => HashCode.Combine(Kind, Lighthouse, Owner, Keeper);

            public override string ToString() => $"{Kind}: {Lighthouse} by {Owner}, {Keeper}";
        }

        /// <summary>A player secretly looked at a dark lighthouse.</summary>
        public sealed class LighthousePeeked : MatchEvent
        {
            /// <exception cref="ArgumentException">The seat or the lighthouse is <c>None</c>.</exception>
            public LighthousePeeked(Seat seat, LighthouseId lighthouse, KeeperId keeper)
            {
                Seat = Require(seat, nameof(seat));
                Lighthouse = Require(lighthouse, nameof(lighthouse));
                Keeper = keeper;
            }

            public override MatchEventKind Kind => MatchEventKind.LighthousePeeked;

            public Seat Seat { get; }

            public LighthouseId Lighthouse { get; }

            /// <summary><c>None</c> when hidden from the viewer.</summary>
            public KeeperId Keeper { get; }

            public override bool Equals(MatchEvent? other) =>
                other is LighthousePeeked e && Seat == e.Seat && Lighthouse == e.Lighthouse && Keeper == e.Keeper;

            public override int GetHashCode() => HashCode.Combine(Kind, Seat, Lighthouse, Keeper);

            public override string ToString() => $"{Kind}: {Lighthouse} by {Seat}, {Keeper}";

            internal LighthousePeeked WithoutKeeper() =>
                Keeper.IsNone ? this : new LighthousePeeked(Seat, Lighthouse, KeeperId.None);
        }

        /// <summary>A Storm or a Boat was played and waits for the answer of the defender.</summary>
        public sealed class AttackDeclared : MatchEvent
        {
            /// <exception cref="ArgumentException">
            /// An id is <c>None</c>, the card is not an attack, or the players are the same.
            /// </exception>
            public AttackDeclared(Seat attacker, CardKind card, LighthouseId lighthouse, Seat defender)
            {
                Attacker = Require(attacker, nameof(attacker));
                Card = card == CardKind.Storm || card == CardKind.Boat
                    ? card
                    : throw new ArgumentException(card + " is not an attack.", nameof(card));
                Lighthouse = Require(lighthouse, nameof(lighthouse));
                Defender = Require(defender, nameof(defender));
                if (attacker == defender)
                {
                    throw new ArgumentException(attacker + " cannot attack themselves.", nameof(defender));
                }
            }

            public override MatchEventKind Kind => MatchEventKind.AttackDeclared;

            public Seat Attacker { get; }

            /// <summary><see cref="CardKind.Storm"/> or <see cref="CardKind.Boat"/>.</summary>
            public CardKind Card { get; }

            public LighthouseId Lighthouse { get; }

            /// <summary>The owner of the lighthouse.</summary>
            public Seat Defender { get; }

            public override bool Equals(MatchEvent? other) =>
                other is AttackDeclared e
                && Attacker == e.Attacker
                && Card == e.Card
                && Lighthouse == e.Lighthouse
                && Defender == e.Defender;

            public override int GetHashCode() => HashCode.Combine(Kind, Attacker, Card, Lighthouse, Defender);

            public override string ToString() => $"{Kind}: {Card} of {Attacker} on {Lighthouse} of {Defender}";
        }

        /// <summary>The defender answered: nothing happens to the lighthouse.</summary>
        public sealed class AttackCancelled : MatchEvent
        {
            /// <exception cref="ArgumentException">The lighthouse is <c>None</c>.</exception>
            public AttackCancelled(LighthouseId lighthouse)
            {
                Lighthouse = Require(lighthouse, nameof(lighthouse));
            }

            public override MatchEventKind Kind => MatchEventKind.AttackCancelled;

            public LighthouseId Lighthouse { get; }

            public override bool Equals(MatchEvent? other) => other is AttackCancelled e && Lighthouse == e.Lighthouse;

            public override int GetHashCode() => HashCode.Combine(Kind, Lighthouse);

            public override string ToString() => $"{Kind}: {Lighthouse}";
        }

        /// <summary>A Storm put the lighthouse out: it is face down again.</summary>
        public sealed class LighthouseExtinguished : MatchEvent
        {
            /// <exception cref="ArgumentException">An id is <c>None</c>.</exception>
            public LighthouseExtinguished(LighthouseId lighthouse, Seat formerOwner)
            {
                Lighthouse = Require(lighthouse, nameof(lighthouse));
                FormerOwner = Require(formerOwner, nameof(formerOwner));
            }

            public override MatchEventKind Kind => MatchEventKind.LighthouseExtinguished;

            public LighthouseId Lighthouse { get; }

            public Seat FormerOwner { get; }

            public override bool Equals(MatchEvent? other) =>
                other is LighthouseExtinguished e && Lighthouse == e.Lighthouse && FormerOwner == e.FormerOwner;

            public override int GetHashCode() => HashCode.Combine(Kind, Lighthouse, FormerOwner);

            public override string ToString() => $"{Kind}: {Lighthouse} of {FormerOwner}";
        }

        /// <summary>A Boat lured the keeper away: the lighthouse has a new owner.</summary>
        public sealed class LighthouseCaptured : MatchEvent
        {
            /// <exception cref="ArgumentException">An id is <c>None</c>, or the owners are the same.</exception>
            public LighthouseCaptured(LighthouseId lighthouse, Seat formerOwner, Seat newOwner)
            {
                Lighthouse = Require(lighthouse, nameof(lighthouse));
                FormerOwner = Require(formerOwner, nameof(formerOwner));
                NewOwner = Require(newOwner, nameof(newOwner));
                if (formerOwner == newOwner)
                {
                    throw new ArgumentException(newOwner + " already owns the lighthouse.", nameof(newOwner));
                }
            }

            public override MatchEventKind Kind => MatchEventKind.LighthouseCaptured;

            public LighthouseId Lighthouse { get; }

            public Seat FormerOwner { get; }

            public Seat NewOwner { get; }

            public override bool Equals(MatchEvent? other) =>
                other is LighthouseCaptured e
                && Lighthouse == e.Lighthouse
                && FormerOwner == e.FormerOwner
                && NewOwner == e.NewOwner;

            public override int GetHashCode() => HashCode.Combine(Kind, Lighthouse, FormerOwner, NewOwner);

            public override string ToString() => $"{Kind}: {Lighthouse} from {FormerOwner} to {NewOwner}";
        }

        /// <summary>A turn is fully resolved, including the answer to an attack.</summary>
        public sealed class TurnCompleted : MatchEvent
        {
            /// <exception cref="ArgumentException">The turn is less than 1.</exception>
            public TurnCompleted(int turn)
            {
                Turn = RequireAtLeast(1, turn, nameof(turn));
            }

            public override MatchEventKind Kind => MatchEventKind.TurnCompleted;

            /// <summary>The number of completed turns, including this one.</summary>
            public int Turn { get; }

            public override bool Equals(MatchEvent? other) => other is TurnCompleted e && Turn == e.Turn;

            public override int GetHashCode() => HashCode.Combine(Kind, Turn);

            public override string ToString() => $"{Kind}: turn {Turn}";
        }

        /// <summary>The match is over.</summary>
        public sealed class MatchEnded : MatchEvent
        {
            /// <exception cref="ArgumentException">
            /// There are no winners, a winner repeats, or a winner has no score.
            /// </exception>
            public MatchEnded(EndReason reason, IEnumerable<Seat> winners, IEnumerable<int> scores)
            {
                if (winners == null)
                {
                    throw new ArgumentNullException(nameof(winners));
                }

                if (scores == null)
                {
                    throw new ArgumentNullException(nameof(scores));
                }

                int[] scoresCopy = scores.ToArray();
                Seat[] winnersCopy = winners.ToArray();
                Array.Sort(winnersCopy);
                if (winnersCopy.Length == 0)
                {
                    throw new ArgumentException("A match has at least one winner.", nameof(winners));
                }

                for (int i = 0; i < winnersCopy.Length; i++)
                {
                    Seat winner = Require(winnersCopy[i], nameof(winners));
                    if (winner.Number >= scoresCopy.Length)
                    {
                        throw new ArgumentException(winner + " has no score.", nameof(winners));
                    }

                    if (i > 0 && winner == winnersCopy[i - 1])
                    {
                        throw new ArgumentException(winner + " is listed twice.", nameof(winners));
                    }
                }

                Reason = reason;
                Winners = new ReadOnlyCollection<Seat>(winnersCopy);
                Scores = new ReadOnlyCollection<int>(scoresCopy);
            }

            public override MatchEventKind Kind => MatchEventKind.MatchEnded;

            public EndReason Reason { get; }

            /// <summary>In seat order; several when the win is shared.</summary>
            public IReadOnlyList<Seat> Winners { get; }

            /// <summary>The score of every player, indexed by the seat number.</summary>
            public IReadOnlyList<int> Scores { get; }

            public override bool Equals(MatchEvent? other) =>
                other is MatchEnded e
                && Reason == e.Reason
                && Winners.SequenceEqual(e.Winners)
                && Scores.SequenceEqual(e.Scores);

            public override int GetHashCode() => HashCode.Combine(Kind, Reason, HashItems(Winners), HashItems(Scores));

            public override string ToString() =>
                $"{Kind}: {Reason}, won by {string.Join(", ", Winners)}, scores {string.Join(", ", Scores)}";
        }
    }
}
