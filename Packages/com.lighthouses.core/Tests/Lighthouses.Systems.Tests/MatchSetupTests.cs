using System;
using System.Collections.Generic;
using System.Linq;
using Arch.Core;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using NUnit.Framework;

namespace Lighthouses.Systems.Tests
{
    public class MatchSetupTests
    {
        private static readonly MatchDiagnostics _checked = new MatchDiagnostics(checkInvariants: true);

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void AnySeed_GivesAValidStart(int playerCount)
        {
            for (ulong seed = 0; seed < 50; seed++)
            {
                (MatchSnapshot snapshot, _) = Setup(playerCount, seed, _checked);

                Assert.That(SnapshotValidator.FindProblems(snapshot), Is.Empty, "Seed " + seed);
                Assert.That(snapshot.State.Phase, Is.EqualTo(Phase.Action));
                Assert.That(snapshot.State.CurrentSeat, Is.EqualTo(new Seat(0)));
                Assert.That(snapshot.State.TurnNumber, Is.Zero);
                Assert.That(snapshot.Lighthouses.Select(lighthouse => lighthouse.Owner), Is.All.EqualTo(Seat.None));
                for (int seat = 0; seat < playerCount; seat++)
                {
                    Assert.That(snapshot.Cards.Count(card => card.Location.Owner == new Seat(seat)), Is.EqualTo(5));
                }

                Assert.That(snapshot.Cards.Count(card => card.Location.Zone == Zone.Deck), Is.EqualTo(60 - (5 * playerCount)));
            }
        }

        [Test]
        public void Events_ComeInTheOrderOfTheSetup()
        {
            (_, List<MatchEvent> events) = Setup(3, 1);

            IEnumerable<MatchEventKind> expected = new[] { MatchEventKind.MatchStarted }
                .Concat(Enumerable.Repeat(MatchEventKind.LighthousePlaced, 12))
                .Append(MatchEventKind.ZoneShuffled)
                .Concat(Enumerable.Repeat(MatchEventKind.CardMoved, 15))
                .Append(MatchEventKind.TurnStarted);
            Assert.That(events.Select(e => e.Kind), Is.EqualTo(expected));
            Assert.That(events.First(), Is.EqualTo(new MatchEvent.MatchStarted(3, RulesConfig.Standard.Version)));
            Assert.That(events.Last(), Is.EqualTo(new MatchEvent.TurnStarted(new Seat(0), 0)));
        }

        [Test]
        public void Lighthouses_AreShuffled_AndMatchTheirEvents()
        {
            (MatchSnapshot snapshot, List<MatchEvent> events) = Setup(2, 1);

            IEnumerable<MatchEvent> expected = snapshot.Lighthouses.Select((lighthouse, cell) => new MatchEvent.LighthousePlaced(
                new LighthouseId(cell), RulesConfig.Standard.Keeper(lighthouse.Keeper).Height, lighthouse.Keeper));
            Assert.That(events.OfType<MatchEvent.LighthousePlaced>(), Is.EqualTo(expected));
            Assert.That(snapshot.Lighthouses.Select(lighthouse => lighthouse.Keeper), Is.Not.Ordered);
        }

        [Test]
        public void Cards_AreDealtFromTheTopAroundTheTable()
        {
            (MatchSnapshot snapshot, List<MatchEvent> events) = Setup(3, 1);

            MatchEvent.ZoneShuffled shuffled = events.OfType<MatchEvent.ZoneShuffled>().Single();
            Assert.That(shuffled.Zone, Is.EqualTo(Zone.Deck));
            Assert.That(shuffled.From, Is.Null);
            Assert.That(shuffled.Cards, Has.Count.EqualTo(60));
            IEnumerable<MatchEvent> expected = shuffled.Cards.Reverse().Take(15)
                .Select((card, i) => new MatchEvent.CardMoved(card, Zone.Deck, Seat.None, Zone.Hand, new Seat(i % 3)));
            Assert.That(events.OfType<MatchEvent.CardMoved>(), Is.EqualTo(expected));
            foreach (MatchEvent.CardMoved moved in events.OfType<MatchEvent.CardMoved>())
            {
                Assert.That(snapshot.Cards[moved.Card.Number].Location.Owner, Is.EqualTo(moved.ToSeat));
            }
        }

        [Test]
        public void SameSeed_GivesTheSameMatch_AndAnotherSeedAnother()
        {
            (MatchSnapshot snapshot, List<MatchEvent> events) = Setup(2, 1);
            (MatchSnapshot same, List<MatchEvent> sameEvents) = Setup(2, 1);
            (MatchSnapshot other, List<MatchEvent> otherEvents) = Setup(2, 2);

            Assert.That(same, Is.EqualTo(snapshot));
            Assert.That(sameEvents, Is.EqualTo(events));
            Assert.That(other.Cards, Is.Not.EqualTo(snapshot.Cards));
            Assert.That(other.Lighthouses, Is.Not.EqualTo(snapshot.Lighthouses));
            Assert.That(otherEvents, Is.Not.EqualTo(events));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void EntityOrder_ChangesTheWorld_ButNotTheMatch(int playerCount)
        {
            var events = new List<MatchEvent>();
            var shuffledEvents = new List<MatchEvent>();
            using (MatchWorld world = MatchSetup.Create(RulesConfig.Standard, playerCount, 1, events))
            using (MatchWorld shuffled = MatchSetup.Create(RulesConfig.Standard, playerCount, 1, shuffledEvents, new MatchDiagnostics(entityOrderSeed: 5)))
            {
                Assert.That(QueryOrder(shuffled), Is.Not.EqualTo(QueryOrder(world)));
                Assert.That(QueryOrder(shuffled), Is.EquivalentTo(QueryOrder(world)));

                Assert.That(shuffledEvents, Is.EqualTo(events));
                Assert.That(shuffled.ExportSnapshot(), Is.EqualTo(world.ExportSnapshot()));
            }
        }

        [Test]
        public void Players_KnowOnlyTheirOwnHand()
        {
            (MatchSnapshot snapshot, _) = Setup(3, 1);

            Assert.That(snapshot.PublicKnowledge.CellMask, Is.Zero);
            Assert.That(snapshot.Players.Select(player => player.CellMask), Is.All.Zero);
            CardPlaces[] hands = { CardPlaces.HandOfSeat0, CardPlaces.HandOfSeat1, CardPlaces.HandOfSeat2 };
            foreach (CardSnapshot card in snapshot.Cards)
            {
                for (int seat = 0; seat < 3; seat++)
                {
                    CardPlaces expected = card.Location.Owner == new Seat(seat)
                        ? hands[seat]
                        : CardPlaces.Deck | hands[(seat + 1) % 3] | hands[(seat + 2) % 3];
                    Assert.That(card.Knowledge.For(Viewer.Player(new Seat(seat))), Is.EqualTo(expected));
                }

                Assert.That(card.Knowledge.For(Viewer.Spectator), Is.EqualTo(CardPlaces.Deck | hands[0] | hands[1] | hands[2]));
            }
        }

        [Test]
        public void CustomRules_SetTheGridTheHandsAndThePlayers()
        {
            var rules = new RulesConfig(
                3, 1, RulesConfig.Standard.Keepers.Take(3).ToArray(), 5, 8, new[] { new DeckEntry(CardKind.Oil, 1, 13) }, 2, new[] { new WinThreshold(6, 2) }, 1, 3, 3, 10);
            var events = new List<MatchEvent>();

            using (MatchWorld world = MatchSetup.Create(rules, 6, 1, events, _checked))
            {
                MatchSnapshot snapshot = world.ExportSnapshot();
                Assert.That(snapshot.Rules, Is.EqualTo(rules));
                Assert.That(snapshot.PlayerCount, Is.EqualTo(6));
                Assert.That(snapshot.Lighthouses, Has.Count.EqualTo(3));
                Assert.That(snapshot.Cards.Count(card => card.Location.Zone == Zone.Deck), Is.EqualTo(1));
                Assert.That(events.Count(e => e.Kind == MatchEventKind.CardMoved), Is.EqualTo(12));
            }
        }

        [Test]
        public void UnsupportedPlayerCount_IsRejectedBeforeAnything()
        {
            var events = new List<MatchEvent>();
            int worlds = World.WorldSize;

            Assert.That(() => MatchSetup.Create(RulesConfig.Standard, 5, 1, events), Throws.ArgumentException);
            Assert.That(events, Is.Empty);
            Assert.That(World.WorldSize, Is.EqualTo(worlds));
        }

        private static (MatchSnapshot Snapshot, List<MatchEvent> Events) Setup(int playerCount, ulong seed, MatchDiagnostics? diagnostics = null)
        {
            var events = new List<MatchEvent>();
            using (MatchWorld world = MatchSetup.Create(RulesConfig.Standard, playerCount, seed, events, diagnostics))
            {
                return (world.ExportSnapshot(), events);
            }
        }

        /// <summary>The card ids in the order a query visits them.</summary>
        private static List<int> QueryOrder(MatchWorld world)
        {
            var order = new List<int>();
            QueryDescription cards = new QueryDescription().WithAll<Card>();
            world.World.Query(in cards, (ref Card card) => order.Add(card.Id.Number));
            return order;
        }
    }
}
