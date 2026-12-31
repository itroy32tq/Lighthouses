using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Lighthouses.Model.Components;

namespace Lighthouses.Model
{
    /// <summary>
    /// All that one viewer sees and honestly knows now, with a perfect memory (ADR 0007): an immutable value. Bots
    /// decide by it, and the interface draws it.
    /// </summary>
    /// <remarks>
    /// This is the only place that hides the state of a match, as <see cref="EventFilter"/> does with events. Two
    /// states the viewer cannot tell apart give equal views. The view has no history, no legal moves, and no
    /// <see cref="CardLocation.Position"/>: the numbers would tell when a hidden card moved.
    /// </remarks>
    public sealed class PlayerView : IEquatable<PlayerView>
    {
        private PlayerView(MatchSnapshot snapshot, Viewer viewer)
        {
            MatchState state = snapshot.State;
            Viewer = viewer;
            RulesVersion = snapshot.RulesVersion;
            Phase = state.Phase;
            CurrentSeat = state.CurrentSeat;
            TurnNumber = state.TurnNumber;

            if (snapshot.PendingAttack is PendingAttack attack)
            {
                Seat defender = snapshot.Lighthouses[attack.Target.Number].Owner;
                Attack = new AttackView(attack.Attacker, attack.Card, attack.Target, defender);
            }

            DecidingSeat = Phase == Phase.Ended ? Seat.None : Attack?.Defender ?? CurrentSeat;

            ScoringCell[] cells = snapshot.Lighthouses.Select(lighthouse => new ScoringCell(lighthouse.Owner, lighthouse.Keeper)).ToArray();
            Outcome = Phase == Phase.Ended ? MatchOutcome.Determine(snapshot.Rules, snapshot.PlayerCount, cells, TurnNumber) : null;

            int[] scores = Scoring.Compute(snapshot.Rules, snapshot.PlayerCount, cells);
            Players = List(Enumerable.Range(0, snapshot.PlayerCount).Select(number => Player(snapshot, viewer, new Seat(number), scores[number])));
            Lighthouses = List(Enumerable.Range(0, snapshot.Lighthouses.Count).Select(cell => Lighthouse(snapshot, viewer, cell)));

            IReadOnlyList<CardId> deck = CardsIn(snapshot, Zone.Deck, Seat.None);
            DeckSize = deck.Count;
            Deck = viewer.Kind == ViewerKind.Omniscient ? deck : List(Enumerable.Empty<CardId>());
            DiscardPile = CardsIn(snapshot, Zone.DiscardPile, Seat.None);
            HiddenCards = List(Enumerable.Range(0, snapshot.Cards.Count)
                .Where(number => !IsVisible(snapshot.Cards[number].Location, viewer))
                .Select(number => new HiddenCard(new CardId(number), snapshot.Cards[number].Knowledge.For(viewer))));
        }

        public Viewer Viewer { get; }

        public int PlayerCount => Players.Count;

        /// <summary>The <see cref="RulesConfig.Version"/> that gives the ids their meaning.</summary>
        public string RulesVersion { get; }

        public Phase Phase { get; }

        /// <summary>Whose turn it is.</summary>
        public Seat CurrentSeat { get; }

        /// <summary>Who must move now; <c>None</c> when the match has ended.</summary>
        public Seat DecidingSeat { get; }

        /// <summary>The number of completed turns.</summary>
        public int TurnNumber { get; }

        /// <summary>Present only in <see cref="Phase.Reaction"/>.</summary>
        public AttackView? Attack { get; }

        /// <summary>Present only in <see cref="Phase.Ended"/>.</summary>
        public MatchOutcome? Outcome { get; }

        /// <summary>The index is the <see cref="Seat"/> number.</summary>
        public IReadOnlyList<PlayerInfo> Players { get; }

        /// <summary>The index is the <see cref="LighthouseId"/> number.</summary>
        public IReadOnlyList<LighthouseView> Lighthouses { get; }

        public int DeckSize { get; }

        /// <summary>From the bottom to the top for the omniscient viewer, empty for the others.</summary>
        public IReadOnlyList<CardId> Deck { get; }

        /// <summary>From the bottom to the top. The pile is open.</summary>
        public IReadOnlyList<CardId> DiscardPile { get; }

        /// <summary>Every card the viewer does not see, ordered by id.</summary>
        public IReadOnlyList<HiddenCard> HiddenCards { get; }

        public static bool operator ==(PlayerView? left, PlayerView? right) => left is null ? right is null : left.Equals(right);

        public static bool operator !=(PlayerView? left, PlayerView? right) => !(left == right);

        /// <summary>What this viewer knows about the match.</summary>
        /// <param name="snapshot">A state a match can be in, see <see cref="SnapshotValidator"/>.</param>
        /// <param name="viewer">Who looks.</param>
        /// <exception cref="ArgumentException">The viewer is a player who is not in the match.</exception>
        public static PlayerView FromSnapshot(MatchSnapshot snapshot, Viewer viewer)
        {
            if (snapshot is null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            CheckViewer(viewer, snapshot.PlayerCount);
            return new PlayerView(snapshot, viewer);
        }

        /// <summary>Rejects a player who is not in the match.</summary>
        /// <exception cref="ArgumentException">There is no such seat.</exception>
        public static void CheckViewer(Viewer viewer, int playerCount)
        {
            if (viewer.Kind == ViewerKind.Player && viewer.Seat.Number >= playerCount)
            {
                throw new ArgumentException(viewer + " is not in the match.", nameof(viewer));
            }
        }

        public bool Equals(PlayerView? other) =>
            other is not null
            && Viewer == other.Viewer
            && RulesVersion == other.RulesVersion
            && Phase == other.Phase
            && CurrentSeat == other.CurrentSeat
            && DecidingSeat == other.DecidingSeat
            && TurnNumber == other.TurnNumber
            && Nullable.Equals(Attack, other.Attack)
            && Equals(Outcome, other.Outcome)
            && Players.SequenceEqual(other.Players)
            && Lighthouses.SequenceEqual(other.Lighthouses)
            && DeckSize == other.DeckSize
            && Deck.SequenceEqual(other.Deck)
            && DiscardPile.SequenceEqual(other.DiscardPile)
            && HiddenCards.SequenceEqual(other.HiddenCards);

        public override bool Equals(object? obj) => Equals(obj as PlayerView);

        public override int GetHashCode() =>
            HashCode.Combine(Viewer, RulesVersion, Phase, CurrentSeat, TurnNumber, DeckSize, DiscardPile.Count);

        private static PlayerInfo Player(MatchSnapshot snapshot, Viewer viewer, Seat seat, int score)
        {
            IReadOnlyList<CardId> hand = CardsIn(snapshot, Zone.Hand, seat);
            return new PlayerInfo(
                hand.Count,
                viewer.SeesSecretsOf(seat) ? hand : List(Enumerable.Empty<CardId>()),
                snapshot.Lighthouses.Count(lighthouse => lighthouse.Owner == seat),
                score);
        }

        private static LighthouseView Lighthouse(MatchSnapshot snapshot, Viewer viewer, int cell)
        {
            LighthouseSnapshot lighthouse = snapshot.Lighthouses[cell];
            Height height = snapshot.Rules.Keeper(lighthouse.Keeper).Height;
            if (!lighthouse.Owner.IsNone)
            {
                return new LighthouseView(height, lighthouse.Owner, lighthouse.Keeper, List(Enumerable.Empty<Seat>()));
            }

            return new LighthouseView(
                height,
                Seat.None,
                Knows(snapshot, viewer, cell) ? lighthouse.Keeper : KeeperId.None,
                List(Enumerable.Range(0, snapshot.PlayerCount)
                    .Select(number => new Seat(number))
                    .Where(seat => Knows(snapshot, Viewer.Player(seat), cell))));
        }

        /// <summary>Whether the viewer knows the keeper of a dark lighthouse.</summary>
        private static bool Knows(MatchSnapshot snapshot, Viewer viewer, int cell)
        {
            switch (viewer.Kind)
            {
                case ViewerKind.Omniscient:
                    return true;
                case ViewerKind.Player:
                    return (snapshot.Players[viewer.Seat.Number].CellMask & (1u << cell)) != 0;
                default:
                    return (snapshot.PublicKnowledge.CellMask & (1u << cell)) != 0;
            }
        }

        private static bool IsVisible(CardLocation location, Viewer viewer) =>
            location.Zone == Zone.DiscardPile || viewer.SeesSecretsOf(location.Owner);

        private static IReadOnlyList<CardId> CardsIn(MatchSnapshot snapshot, Zone zone, Seat owner) =>
            List(Enumerable.Range(0, snapshot.Cards.Count)
                .Where(number => snapshot.Cards[number].Location.Zone == zone && snapshot.Cards[number].Location.Owner == owner)
                .OrderBy(number => snapshot.Cards[number].Location.Position)
                .Select(number => new CardId(number)));

        private static IReadOnlyList<T> List<T>(IEnumerable<T> items) => new ReadOnlyCollection<T>(items.ToArray());
    }
}
