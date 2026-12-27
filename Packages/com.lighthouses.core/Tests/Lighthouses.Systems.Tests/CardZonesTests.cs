using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Testing;
using NUnit.Framework;
using static Lighthouses.Testing.Cards;

namespace Lighthouses.Systems.Tests
{
    /// <remarks>
    /// Standard deck by id: Oil 1 is 0–7, Oil 2 is 8–15, Oil 3 is 16–23, Oil 4 is 24–31, Oil 5 is 32–39, then four of
    /// each: Storm 40, Shutters 44, Boat 48, Anchor 52, Spyglass 56.
    /// </remarks>
    public class CardZonesTests
    {
        private const CardPlaces Deck = CardPlaces.Deck;
        private const CardPlaces Hand0 = CardPlaces.HandOfSeat0;
        private const CardPlaces Hand1 = CardPlaces.HandOfSeat1;
        private const CardPlaces Hand2 = CardPlaces.HandOfSeat2;

        private static readonly Seat _seat0 = new Seat(0);
        private static readonly Seat _seat1 = new Seat(1);

        private MatchWorld? _world;
        private List<MatchEvent> _events = new List<MatchEvent>();

        [TearDown]
        public void DestroyWorld() => _world?.Dispose();

        [Test]
        public void Hand_IsInTheOrderOfArrival()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm, Oil(1)).Hand(1, Boat).DeckTop(Oil(3)));

            CardZones.Draw(world, _seat0, _events);

            Assert.That(CardZones.Hand(world, _seat0), Is.EqualTo(Ids(40, 0, 16)));
            Assert.That(CardZones.Hand(world, _seat1), Is.EqualTo(Ids(48)));
        }

        [Test]
        public void Discard_PutsTheCardOnTop_AndWritesTheEvent()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(1, Storm, Oil(1)).Discard(Boat));

            CardZones.Discard(world, new CardId(40), _events);

            Assert.That(CardZones.Pile(world, Zone.DiscardPile), Is.EqualTo(Ids(48, 40)));
            Assert.That(CardZones.Hand(world, _seat1), Is.EqualTo(Ids(0)));
            Assert.That(_events, Is.EqualTo(new MatchEvent[] { new MatchEvent.CardMoved(new CardId(40), Zone.Hand, _seat1, Zone.DiscardPile, Seat.None) }));
            AssertValid(world);
        }

        [TestCase(48, "DiscardPile")]
        [TestCase(5, "Deck")]
        public void Discard_OfACardNotInAHand_IsRejected(int card, string zone)
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Discard(Boat));

            Assert.That(() => CardZones.Discard(world, new CardId(card), _events), Throws.InvalidOperationException.With.Message.Contains(zone));
            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void Draw_TakesTheTopCard_AndWritesTheEvent()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).DeckTop(Anchor, Oil(5)));

            CardZones.Draw(world, _seat1, _events);

            Assert.That(CardZones.Hand(world, _seat1), Is.EqualTo(Ids(52)));
            Assert.That(CardZones.Pile(world, Zone.Deck).Last(), Is.EqualTo(new CardId(32)));
            Assert.That(_events, Is.EqualTo(new MatchEvent[] { Drawn(52, _seat1) }));
            AssertValid(world);
        }

        [Test]
        public void Draw_FromAnEmptyDeck_ShufflesTheDiscardPileFirst()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(1, Storm).RestInDiscard());

            CardZones.Draw(world, _seat0, _events);

            Assert.That(_events, Has.Count.EqualTo(2));
            var shuffled = (MatchEvent.ZoneShuffled)_events[0];
            Assert.That(shuffled.Zone, Is.EqualTo(Zone.Deck));
            Assert.That(shuffled.From, Is.EqualTo(Zone.DiscardPile));
            Assert.That(shuffled.Cards, Is.EquivalentTo(Ids(Enumerable.Range(0, 60).Where(card => card != 40).ToArray())));
            Assert.That(shuffled.Cards, Is.Not.Ordered);
            Assert.That(_events[1], Is.EqualTo(Drawn(shuffled.Cards.Last().Number, _seat0)));
            Assert.That(CardZones.Pile(world, Zone.Deck), Is.EqualTo(shuffled.Cards.Take(58)));
            Assert.That(CardZones.Pile(world, Zone.DiscardPile), Is.Empty);
            AssertValid(world);
        }

        [Test]
        public void Draw_WithoutAnyPile_IsRejected()
        {
            var rules = new RulesConfig(
                2, 1, RulesConfig.Standard.Keepers.Take(2).ToArray(), 5, 8, new[] { new DeckEntry(CardKind.Oil, 1, 3) }, 1, new[] { new WinThreshold(2, 2) }, 1, 3, 3, 10);
            MatchWorld world = Create(Scenario.ForPlayers(2, rules));
            CardZones.DrawUpTo(world, _seat0, 3, _events);
            _events.Clear();

            Assert.That(() => CardZones.Draw(world, _seat1, _events), Throws.InvalidOperationException);
            Assert.That(_events, Is.Empty);
        }

        [TestCase(-1)]
        [TestCase(2)]
        [TestCase(6)]
        public void Draw_ToASeatOutsideTheMatch_IsRejectedBeforeAnyChange(int number)
        {
            Seat seat = number < 0 ? Seat.None : new Seat(number);
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm).RestInDiscard());
            MatchSnapshot before = world.ExportSnapshot();

            Assert.That(() => CardZones.Draw(world, seat, _events), Throws.InvalidOperationException);
            Assert.That(() => CardZones.DrawUpTo(world, seat, 0, _events), Throws.InvalidOperationException);
            Assert.That(_events, Is.Empty);
            Assert.That(world.ExportSnapshot(), Is.EqualTo(before));
        }

        [Test]
        public void DrawUpTo_ShufflesInTheMiddle_WhenTheDeckRunsOut()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm, Storm).DeckTop(Boat).RestInDiscard());

            CardZones.DrawUpTo(world, _seat0, 5, _events);

            Assert.That(_events.Select(e => e.Kind), Is.EqualTo(new[]
            {
                MatchEventKind.CardMoved, MatchEventKind.ZoneShuffled, MatchEventKind.CardMoved, MatchEventKind.CardMoved,
            }));
            Assert.That(_events[0], Is.EqualTo(Drawn(48, _seat0)));
            Assert.That(CardZones.Hand(world, _seat0), Has.Count.EqualTo(5));
            AssertValid(world);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void DrawUpTo_DoesNothing_WhenTheHandIsLargeEnough(int handSize)
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm, Storm));

            CardZones.DrawUpTo(world, _seat0, handSize, _events);

            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void ShuffleDeck_KeepsKnowledge_AndGivesNewPositions()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm).Discard(Boat));
            MatchSnapshot before = world.ExportSnapshot();

            CardZones.ShuffleDeck(world, _events);

            MatchSnapshot after = world.ExportSnapshot();
            Assert.That(_events, Is.EqualTo(new MatchEvent[] { new MatchEvent.ZoneShuffled(Zone.Deck, null, CardZones.Pile(world, Zone.Deck)) }));
            Assert.That(CardZones.Pile(world, Zone.Deck), Is.Not.Ordered);
            Assert.That(after.State.NextPosition, Is.EqualTo(before.State.NextPosition + 58));
            Assert.That(after.Cards.Select(card => card.Knowledge), Is.EqualTo(before.Cards.Select(card => card.Knowledge)));
            Assert.That(CardZones.Hand(world, _seat0), Is.EqualTo(Ids(40)));
            Assert.That(CardZones.Pile(world, Zone.DiscardPile), Is.EqualTo(Ids(48)));
            AssertValid(world);
        }

        [Test]
        public void Shuffle_DoesNotDependOnTheFormerOrder()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2));
            CardZones.ShuffleDeck(world, _events);
            using (var other = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).DeckTop(Spyglass, Storm, Oil(4)).Build()))
            {
                CardZones.ShuffleDeck(other, new List<MatchEvent>());

                Assert.That(CardZones.Pile(other, Zone.Deck), Is.EqualTo(CardZones.Pile(world, Zone.Deck)));
            }
        }

        [Test]
        public void Knowledge_Draw_HidesTheCardAmongThoseThatCouldBeInTheDeck()
        {
            MatchWorld world = Create(KnownDeck(3));

            CardZones.Draw(world, _seat1, _events);

            CardId drawn = CardZones.Hand(world, _seat1).Single();
            CardPlaces hidden = Deck | Hand1;
            Assert.That(Places(world, drawn), Is.EqualTo(new[] { hidden, Hand1, hidden, hidden }));
            Assert.That(Places(world, new CardId(30)), Is.EqualTo(new[] { hidden, Deck, hidden, hidden }));
            AssertValid(world);
        }

        [Test]
        public void Knowledge_SecondDraw_AddsAnotherHand()
        {
            MatchWorld world = Create(KnownDeck(3));

            CardZones.Draw(world, _seat1, _events);
            CardZones.Draw(world, _seat0, _events);

            CardId first = CardZones.Hand(world, _seat1).Single();
            CardId second = CardZones.Hand(world, _seat0).Single();
            CardPlaces all = Deck | Hand0 | Hand1;
            Assert.That(Places(world, first), Is.EqualTo(new[] { Deck | Hand1, Hand1, all, all }));
            Assert.That(Places(world, second), Is.EqualTo(new[] { Hand0, Deck | Hand0, all, all }));
            Assert.That(Places(world, new CardId(30)), Is.EqualTo(new[] { Deck | Hand1, Deck | Hand0, all, all }));
            AssertValid(world);
        }

        [Test]
        public void Knowledge_Draw_DoesNotTouchCardsKnownToBeOutsideTheDeck()
        {
            // After the shuffle everybody knows that the Storm is not in the deck.
            MatchWorld world = Create(Scenario.ForPlayers(3).Hand(0, Storm).RestInDiscard());
            CardZones.Draw(world, _seat1, _events);
            CardPlaces[] before = Places(world, new CardId(40));

            CardZones.Draw(world, _seat1, _events);

            Assert.That(before, Is.EqualTo(new[] { Hand0, Hand0 | Hand2, Hand0 | Hand1, Hand0 | Hand1 | Hand2 }));
            Assert.That(Places(world, new CardId(40)), Is.EqualTo(before));
        }

        [Test]
        public void Knowledge_Discard_ShowsTheCardToEverybody_AndChangesNoOther()
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Hand(1, Storm, Boat));
            CardPlaces[] boat = Places(world, new CardId(48));

            CardZones.Discard(world, new CardId(40), _events);

            Assert.That(Places(world, new CardId(40)), Is.All.EqualTo(CardPlaces.DiscardPile));
            Assert.That(Places(world, new CardId(48)), Is.EqualTo(boat));
        }

        [Test]
        public void Knowledge_Reshuffle_RevealsTheHandOfTheOnlyOpponent()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm).Hand(1, Boat).RestInDiscard());

            CardZones.Draw(world, _seat1, _events);

            // The old hands are certain for the players; the card drawn from the new deck is not.
            Assert.That(Places(world, new CardId(40)), Is.EqualTo(new[] { Hand0, Hand0, Hand0 | Hand1 }));
            Assert.That(Places(world, new CardId(48)), Is.EqualTo(new[] { Hand1, Hand1, Hand0 | Hand1 }));
            CardId drawn = CardZones.Hand(world, _seat1).Last();
            Assert.That(Places(world, drawn), Is.EqualTo(new[] { Deck | Hand1, Hand1, Deck | Hand1 }));
            AssertValid(world);
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void RandomDrawsAndDiscards_KeepTheSnapshotValid(int playerCount)
        {
            MatchWorld world = Create(KnownDeck(playerCount));
            var random = RandomState.FromSeed(7);
            int shuffles = 0;
            for (int step = 0; step < 600; step++)
            {
                var seat = new Seat(random.NextInt(playerCount));
                List<CardId> hand = CardZones.Hand(world, seat);
                _events.Clear();
                if (hand.Count == 0 || (hand.Count < world.Rules.HandSize && random.NextInt(2) == 0))
                {
                    CardZones.Draw(world, seat, _events);
                }
                else
                {
                    CardZones.Discard(world, hand[random.NextInt(hand.Count)], _events);
                }

                shuffles += _events.Count(e => e.Kind == MatchEventKind.ZoneShuffled);
                Assert.That(SnapshotValidator.FindProblems(world.ExportSnapshot()), Is.Empty, "Step " + step);
            }

            Assert.That(shuffles, Is.GreaterThan(1));
        }

        private MatchWorld Create(Scenario scenario) => Create(scenario.Build());

        private MatchWorld Create(MatchSnapshot snapshot)
        {
            _events = new List<MatchEvent>();
            _world = MatchWorld.FromSnapshot(snapshot);
            return _world;
        }

        /// <summary>As at the start of the setup: everybody knows that every card is in the deck.</summary>
        private static MatchSnapshot KnownDeck(int playerCount)
        {
            MatchSnapshot source = Scenario.ForPlayers(playerCount).Build();
            var knowledge = default(CardKnowledge);
            foreach (Viewer viewer in Viewers(playerCount))
            {
                knowledge = knowledge.With(viewer, Deck);
            }

            return new MatchSnapshot(
                source.Rules, source.RulesVersion, source.State, source.Random, source.PublicKnowledge, null, null, source.Players, source.Lighthouses,
                source.Cards.Select(card => new CardSnapshot(card.Location, knowledge)));
        }

        /// <summary>What each player and then the spectator know about the card.</summary>
        private static CardPlaces[] Places(MatchWorld world, CardId card)
        {
            CardKnowledge knowledge = world.World.Get<CardKnowledge>(world.Find(card));
            return Viewers(world.PlayerCount).Select(viewer => knowledge.For(viewer)).ToArray();
        }

        private static IEnumerable<Viewer> Viewers(int playerCount) =>
            Enumerable.Range(0, playerCount).Select(number => Viewer.Player(new Seat(number))).Append(Viewer.Spectator);

        private static MatchEvent Drawn(int card, Seat seat) => new MatchEvent.CardMoved(new CardId(card), Zone.Deck, Seat.None, Zone.Hand, seat);

        private static CardId[] Ids(params int[] numbers) => numbers.Select(number => new CardId(number)).ToArray();

        private static void AssertValid(MatchWorld world) => Assert.That(SnapshotValidator.FindProblems(world.ExportSnapshot()), Is.Empty);
    }
}
