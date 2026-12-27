using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>
    /// Every movement of cards in the game (ADR 0002, ADR 0004). Nothing else changes <see cref="CardLocation"/> and
    /// <see cref="CardKnowledge"/>, so each movement gets its event and updates what the viewers know (ADR 0007).
    /// </summary>
    /// <remarks>
    /// Cards are visited through the index in the order of <see cref="CardId"/>, so the result cannot depend on the
    /// order of a query.
    /// </remarks>
    internal static class CardZones
    {
        /// <summary>The hand of a player in the order the cards came.</summary>
        public static List<CardId> Hand(MatchWorld world, Seat seat) => InOrder(world, Zone.Hand, seat);

        /// <summary>The cards of the deck or the discard pile, from the bottom to the top.</summary>
        public static List<CardId> Pile(MatchWorld world, Zone zone) => InOrder(world, zone, Seat.None);

        /// <summary>Moves a card from a hand to the top of the discard pile, where everybody sees it.</summary>
        /// <exception cref="InvalidOperationException">The card is not in a hand.</exception>
        public static void Discard(MatchWorld world, CardId card, List<MatchEvent> events)
        {
            CardLocation from = Location(world, card);
            if (from.Zone != Zone.Hand)
            {
                throw new InvalidOperationException(card + " cannot be discarded from " + from.Zone + ".");
            }

            PutOnTop(world, card, Zone.DiscardPile, Seat.None);
            SetPlacesForAll(world, card, CardPlaces.DiscardPile);
            events.Add(new MatchEvent.CardMoved(card, Zone.Hand, from.Owner, Zone.DiscardPile, Seat.None));
        }

        /// <summary>Moves the top card of the deck to a hand; an empty deck first takes the shuffled discard pile.</summary>
        /// <exception cref="InvalidOperationException">
        /// The seat is not in the match, or both piles are empty; the rules config makes the latter impossible.
        /// </exception>
        public static void Draw(MatchWorld world, Seat seat, List<MatchEvent> events)
        {
            CheckSeat(world, seat);
            List<CardId> deck = Pile(world, Zone.Deck);
            if (deck.Count == 0)
            {
                deck = ReshuffleDiscardPile(world, events);
            }

            CardId card = deck[deck.Count - 1];
            PutOnTop(world, card, Zone.Hand, seat);
            LearnDraw(world, card, seat);
            events.Add(new MatchEvent.CardMoved(card, Zone.Deck, Seat.None, Zone.Hand, seat));
        }

        /// <summary>Draws one card at a time until the hand has this size; a larger hand stays as it is.</summary>
        /// <exception cref="InvalidOperationException">The same as for <see cref="Draw"/>.</exception>
        public static void DrawUpTo(MatchWorld world, Seat seat, int handSize, List<MatchEvent> events)
        {
            CheckSeat(world, seat);
            for (int size = Hand(world, seat).Count; size < handSize; size++)
            {
                Draw(world, seat, events);
            }
        }

        /// <summary>Shuffles the deck during the setup. Nobody learns or forgets anything.</summary>
        public static void ShuffleDeck(MatchWorld world, List<MatchEvent> events) =>
            ShuffleIntoDeck(world, Pile(world, Zone.Deck), null, events);

        /// <summary>Must come before any change: a failed operation leaves the world as it was.</summary>
        private static void CheckSeat(MatchWorld world, Seat seat)
        {
            if (seat.IsNone || seat.Number >= world.PlayerCount)
            {
                throw new InvalidOperationException(seat + " is not in the match and cannot draw cards.");
            }
        }

        private static List<CardId> ReshuffleDiscardPile(MatchWorld world, List<MatchEvent> events)
        {
            List<CardId> cards = Pile(world, Zone.DiscardPile);
            if (cards.Count == 0)
            {
                throw new InvalidOperationException("There are no cards to draw: the deck and the discard pile are empty.");
            }

            // The deck was empty, so a card that could be there is in some hand, and the new deck is known to everybody.
            foreach (CardId card in AllCards(world))
            {
                if (Location(world, card).Zone == Zone.DiscardPile)
                {
                    SetPlacesForAll(world, card, CardPlaces.Deck);
                }
                else
                {
                    ref CardKnowledge knowledge = ref Knowledge(world, card);
                    foreach (Viewer viewer in world.Viewers)
                    {
                        knowledge = knowledge.With(viewer, knowledge.For(viewer) & ~CardPlaces.Deck);
                    }
                }
            }

            return ShuffleIntoDeck(world, cards, Zone.DiscardPile, events);
        }

        /// <summary>Returns the new order from the bottom to the top.</summary>
        private static List<CardId> ShuffleIntoDeck(MatchWorld world, List<CardId> cards, Zone? from, List<MatchEvent> events)
        {
            // By id, so the result depends on the seed and the set of cards, but not on their former order.
            cards.Sort();
            world.World.Get<RandomState>(world.Match).Shuffle(cards);
            foreach (CardId card in cards)
            {
                PutOnTop(world, card, Zone.Deck, Seat.None);
            }

            events.Add(new MatchEvent.ZoneShuffled(Zone.Deck, from, cards));
            return cards;
        }

        /// <summary>
        /// The player learns the card. For the others any card that could be in the deck could be the drawn one.
        /// </summary>
        private static void LearnDraw(MatchWorld world, CardId drawn, Seat seat)
        {
            CardPlaces hand = CardKnowledge.PlaceOf(Zone.Hand, seat);
            foreach (Viewer viewer in world.Viewers)
            {
                if (viewer.SeesSecretsOf(seat))
                {
                    ref CardKnowledge knowledge = ref Knowledge(world, drawn);
                    knowledge = knowledge.With(viewer, hand);
                    continue;
                }

                foreach (CardId card in AllCards(world))
                {
                    ref CardKnowledge knowledge = ref Knowledge(world, card);
                    CardPlaces places = knowledge.For(viewer);
                    if ((places & CardPlaces.Deck) != 0)
                    {
                        knowledge = knowledge.With(viewer, places | hand);
                    }
                }
            }
        }

        private static void SetPlacesForAll(MatchWorld world, CardId card, CardPlaces places)
        {
            ref CardKnowledge knowledge = ref Knowledge(world, card);
            foreach (Viewer viewer in world.Viewers)
            {
                knowledge = knowledge.With(viewer, places);
            }
        }

        private static void PutOnTop(MatchWorld world, CardId card, Zone zone, Seat owner)
        {
            ref MatchState state = ref world.World.Get<MatchState>(world.Match);
            Location(world, card) = new CardLocation(zone, owner, state.NextPosition);
            state.NextPosition++;
        }

        private static List<CardId> InOrder(MatchWorld world, Zone zone, Seat owner) =>
            AllCards(world)
                .Where(card => Location(world, card).Zone == zone && Location(world, card).Owner == owner)
                .OrderBy(card => Location(world, card).Position)
                .ToList();

        private static IEnumerable<CardId> AllCards(MatchWorld world) =>
            Enumerable.Range(0, world.Rules.Cards.Count).Select(number => new CardId(number));

        private static ref CardLocation Location(MatchWorld world, CardId card) => ref world.World.Get<CardLocation>(world.Find(card));

        private static ref CardKnowledge Knowledge(MatchWorld world, CardId card) => ref world.World.Get<CardKnowledge>(world.Find(card));
    }
}
