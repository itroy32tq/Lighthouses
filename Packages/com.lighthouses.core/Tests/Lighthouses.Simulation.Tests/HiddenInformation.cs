using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Testing;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>
    /// What a viewer must not see (ADR 0006, ADR 0007). Repeats the rules of <see cref="PlayerView"/> and
    /// <see cref="EventFilter"/> on purpose, so that they check each other.
    /// </summary>
    internal static class HiddenInformation
    {
        private const int CardSwaps = 8;

        /// <summary>The first difference between the view and what the viewer may see; <c>null</c> when it is honest.</summary>
        public static string? FindLeak(PlayerView view, MatchSnapshot state)
        {
            Viewer viewer = view.Viewer;
            bool all = viewer.Kind == ViewerKind.Omniscient;
            if (!view.Deck.SequenceEqual(all ? CardsIn(state, Zone.Deck, Seat.None) : Enumerable.Empty<CardId>()))
            {
                return "the deck";
            }

            if (!view.DiscardPile.SequenceEqual(CardsIn(state, Zone.DiscardPile, Seat.None)))
            {
                return "the discard pile";
            }

            for (int number = 0; number < state.PlayerCount; number++)
            {
                var seat = new Seat(number);
                CardId[] hand = CardsIn(state, Zone.Hand, seat).ToArray();
                bool sees = all || viewer == Viewer.Player(seat);
                if (view.Players[number].HandSize != hand.Length || !view.Players[number].Hand.SequenceEqual(sees ? hand : Enumerable.Empty<CardId>()))
                {
                    return "the hand of " + seat;
                }
            }

            for (int cell = 0; cell < state.Lighthouses.Count; cell++)
            {
                LighthouseSnapshot lighthouse = state.Lighthouses[cell];
                bool knows = all || !lighthouse.Owner.IsNone || Knows(state, viewer, cell);
                if (view.Lighthouses[cell].Keeper != (knows ? lighthouse.Keeper : KeeperId.None))
                {
                    return "the keeper of " + new LighthouseId(cell);
                }
            }

            IEnumerable<HiddenCard> hidden = HiddenCards(state, viewer)
                .Select(number => new HiddenCard(new CardId(number), state.Cards[number].Knowledge.For(viewer)));
            return view.HiddenCards.SequenceEqual(hidden) ? null : "the hidden cards";
        }

        /// <summary>The event with everything hidden from the viewer replaced with <c>None</c>.</summary>
        public static MatchEvent Expected(MatchEvent matchEvent, Viewer viewer)
        {
            if (viewer.Kind == ViewerKind.Omniscient)
            {
                return matchEvent;
            }

            switch (matchEvent)
            {
                case MatchEvent.LighthousePlaced e:
                    return new MatchEvent.LighthousePlaced(e.Lighthouse, e.Height, KeeperId.None);
                case MatchEvent.ZoneShuffled e:
                    return new MatchEvent.ZoneShuffled(e.Zone, e.From, e.Cards.Select(_ => CardId.None));
                case MatchEvent.CardMoved e when e.From == Zone.Deck && e.To == Zone.Hand && viewer != Viewer.Player(e.ToSeat):
                    return new MatchEvent.CardMoved(CardId.None, e.From, e.FromSeat, e.To, e.ToSeat);
                case MatchEvent.LighthousePeeked e when viewer != Viewer.Player(e.Seat):
                    return new MatchEvent.LighthousePeeked(e.Seat, e.Lighthouse, KeeperId.None);
                default:
                    return matchEvent;
            }
        }

        /// <summary>
        /// Another state that the viewer cannot tell from this one: hidden cards and unknown keepers change places within
        /// what the viewer knows, and the random numbers are different.
        /// </summary>
        public static MatchSnapshot Rearrange(MatchSnapshot state, Viewer viewer, ref RandomState random)
        {
            CardSnapshot[] cards = state.Cards.ToArray();
            int[] hidden = HiddenCards(state, viewer).ToArray();
            for (int i = 0; i < CardSwaps; i++)
            {
                int first = SpoiledMove.Pick(hidden, ref random);
                int[] partners = hidden.Where(card => card != first && CanLie(cards, first, card, viewer) && CanLie(cards, card, first, viewer)).ToArray();
                if (partners.Length > 0)
                {
                    int second = SpoiledMove.Pick(partners, ref random);
                    CardLocation location = cards[first].Location;
                    cards[first] = Move(cards[first], cards[second].Location, viewer, state.PlayerCount);
                    cards[second] = Move(cards[second], location, viewer, state.PlayerCount);
                }
            }

            LighthouseSnapshot[] lighthouses = state.Lighthouses.ToArray();
            foreach (IGrouping<Height, int> cells in Enumerable.Range(0, lighthouses.Length)
                .Where(cell => state.Lighthouses[cell].Owner.IsNone && !Knows(state, viewer, cell))
                .GroupBy(cell => state.Rules.Keeper(state.Lighthouses[cell].Keeper).Height))
            {
                KeeperId[] keepers = cells.Select(cell => state.Lighthouses[cell].Keeper).ToArray();
                random.Shuffle(keepers);
                foreach ((int cell, KeeperId keeper) in cells.Zip(keepers, (cell, keeper) => (cell, keeper)))
                {
                    lighthouses[cell] = new LighthouseSnapshot(keeper, Seat.None);
                }
            }

            return new MatchSnapshot(
                state.Rules,
                state.RulesVersion,
                state.State,
                RandomState.FromSeed(random.NextUInt64()),
                state.PublicKnowledge,
                state.PendingAttack,
                state.Result,
                state.Players,
                lighthouses,
                cards);
        }

        private static CardSnapshot Move(CardSnapshot card, CardLocation to, Viewer viewer, int playerCount) =>
            new CardSnapshot(to, WidestKnowledge.Of(to.Zone, to.Owner, playerCount).With(viewer, card.Knowledge.For(viewer)));

        /// <summary>Whether the viewer thinks that the card may lie where the other one lies.</summary>
        private static bool CanLie(CardSnapshot[] cards, int card, int other, Viewer viewer) =>
            (cards[card].Knowledge.For(viewer) & CardKnowledge.PlaceOf(cards[other].Location.Zone, cards[other].Location.Owner)) != 0;

        private static bool Knows(MatchSnapshot state, Viewer viewer, int cell)
        {
            KnownLighthouses known = viewer.Kind == ViewerKind.Player ? state.Players[viewer.Seat.Number] : state.PublicKnowledge;
            return (known.CellMask & (1u << cell)) != 0;
        }

        private static IEnumerable<int> HiddenCards(MatchSnapshot state, Viewer viewer) =>
            viewer.Kind == ViewerKind.Omniscient
                ? Enumerable.Empty<int>()
                : Enumerable.Range(0, state.Cards.Count).Where(number =>
                {
                    CardLocation location = state.Cards[number].Location;
                    return location.Zone == Zone.Deck || (location.Zone == Zone.Hand && viewer != Viewer.Player(location.Owner));
                });

        private static IEnumerable<CardId> CardsIn(MatchSnapshot state, Zone zone, Seat owner) =>
            Enumerable.Range(0, state.Cards.Count)
                .Where(number => state.Cards[number].Location.Zone == zone && state.Cards[number].Location.Owner == owner)
                .OrderBy(number => state.Cards[number].Location.Position)
                .Select(number => new CardId(number));
    }
}
