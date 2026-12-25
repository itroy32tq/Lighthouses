using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    public class MatchEventTests
    {
        // Each entry is a different event: every field of every kind differs from the first entry of the kind once.
        private static readonly Func<MatchEvent>[] _distinct =
        {
            () => new MatchEvent.MatchStarted(2, "v1"),
            () => new MatchEvent.MatchStarted(3, "v1"),
            () => new MatchEvent.MatchStarted(2, "v2"),
            () => new MatchEvent.LighthousePlaced(Cell(0), Height.Low, Keeper(6)),
            () => new MatchEvent.LighthousePlaced(Cell(1), Height.Low, Keeper(6)),
            () => new MatchEvent.LighthousePlaced(Cell(0), Height.Tall, Keeper(6)),
            () => new MatchEvent.LighthousePlaced(Cell(0), Height.Low, KeeperId.None),
            () => new MatchEvent.ZoneShuffled(Zone.Deck, null, Cards(2, 0, 1)),
            () => new MatchEvent.ZoneShuffled(Zone.Hand, null, Cards(2, 0, 1)),
            () => new MatchEvent.ZoneShuffled(Zone.Deck, Zone.DiscardPile, Cards(2, 0, 1)),
            () => new MatchEvent.ZoneShuffled(Zone.Deck, null, Cards(0, 1, 2)),
            () => new MatchEvent.ZoneShuffled(Zone.Deck, null, new CardId[3]),
            () => new MatchEvent.ZoneShuffled(Zone.Deck, null, new CardId[2]),
            () => new MatchEvent.CardMoved(Card(9), Zone.Hand, Seat(0), Zone.DiscardPile, Model.Seat.None),
            () => new MatchEvent.CardMoved(CardId.None, Zone.Hand, Seat(0), Zone.DiscardPile, Model.Seat.None),
            () => new MatchEvent.CardMoved(Card(9), Zone.Hand, Seat(1), Zone.DiscardPile, Model.Seat.None),
            () => new MatchEvent.CardMoved(Card(9), Zone.Hand, Seat(0), Zone.Deck, Model.Seat.None),
            () => new MatchEvent.CardMoved(Card(9), Zone.Deck, Model.Seat.None, Zone.Hand, Seat(0)),
            () => new MatchEvent.CardMoved(Card(9), Zone.Deck, Model.Seat.None, Zone.Hand, Seat(1)),
            () => new MatchEvent.CardMoved(Card(9), Zone.DiscardPile, Model.Seat.None, Zone.Hand, Seat(1)),
            () => new MatchEvent.TurnStarted(Seat(0), 0),
            () => new MatchEvent.TurnStarted(Seat(1), 0),
            () => new MatchEvent.TurnStarted(Seat(0), 1),
            () => new MatchEvent.MovePlayed(Seat(0), new Move.Exchange(Cards(1))),
            () => new MatchEvent.MovePlayed(Seat(1), new Move.Exchange(Cards(1))),
            () => new MatchEvent.MovePlayed(Seat(0), Move.Pass.Instance),
            () => new MatchEvent.LighthouseIgnited(Cell(3), Seat(0), Keeper(4)),
            () => new MatchEvent.LighthouseIgnited(Cell(4), Seat(0), Keeper(4)),
            () => new MatchEvent.LighthouseIgnited(Cell(3), Seat(1), Keeper(4)),
            () => new MatchEvent.LighthouseIgnited(Cell(3), Seat(0), Keeper(5)),
            () => new MatchEvent.LighthousePeeked(Seat(0), Cell(3), Keeper(4)),
            () => new MatchEvent.LighthousePeeked(Seat(1), Cell(3), Keeper(4)),
            () => new MatchEvent.LighthousePeeked(Seat(0), Cell(4), Keeper(4)),
            () => new MatchEvent.LighthousePeeked(Seat(0), Cell(3), KeeperId.None),
            () => new MatchEvent.AttackDeclared(Seat(1), CardKind.Storm, Cell(3), Seat(0)),
            () => new MatchEvent.AttackDeclared(Seat(2), CardKind.Storm, Cell(3), Seat(0)),
            () => new MatchEvent.AttackDeclared(Seat(1), CardKind.Boat, Cell(3), Seat(0)),
            () => new MatchEvent.AttackDeclared(Seat(1), CardKind.Storm, Cell(4), Seat(0)),
            () => new MatchEvent.AttackDeclared(Seat(1), CardKind.Storm, Cell(3), Seat(2)),
            () => new MatchEvent.AttackCancelled(Cell(3)),
            () => new MatchEvent.AttackCancelled(Cell(4)),
            () => new MatchEvent.LighthouseExtinguished(Cell(3), Seat(0)),
            () => new MatchEvent.LighthouseExtinguished(Cell(4), Seat(0)),
            () => new MatchEvent.LighthouseExtinguished(Cell(3), Seat(1)),
            () => new MatchEvent.LighthouseCaptured(Cell(3), Seat(0), Seat(1)),
            () => new MatchEvent.LighthouseCaptured(Cell(4), Seat(0), Seat(1)),
            () => new MatchEvent.LighthouseCaptured(Cell(3), Seat(2), Seat(1)),
            () => new MatchEvent.LighthouseCaptured(Cell(3), Seat(0), Seat(2)),
            () => new MatchEvent.TurnCompleted(1),
            () => new MatchEvent.TurnCompleted(2),
            () => new MatchEvent.MatchEnded(EndReason.AllLit, new[] { Seat(0) }, new[] { 7, 7 }),
            () => new MatchEvent.MatchEnded(EndReason.TurnLimit, new[] { Seat(0) }, new[] { 7, 7 }),
            () => new MatchEvent.MatchEnded(EndReason.AllLit, new[] { Seat(0), Seat(1) }, new[] { 7, 7 }),
            () => new MatchEvent.MatchEnded(EndReason.AllLit, new[] { Seat(0) }, new[] { 7, 6 }),
        };

        private static readonly Dictionary<string, Func<MatchEvent>> _malformed = new Dictionary<string, Func<MatchEvent>>
        {
            ["MatchStarted without players"] = () => new MatchEvent.MatchStarted(0, "v1"),
            ["MatchStarted without version"] = () => new MatchEvent.MatchStarted(2, ""),
            ["LighthousePlaced without lighthouse"] = () => new MatchEvent.LighthousePlaced(LighthouseId.None, Height.Low, Keeper(0)),
            ["ZoneShuffled without cards"] = () => new MatchEvent.ZoneShuffled(Zone.Deck, null, null!),
            ["ZoneShuffled from itself"] = () => new MatchEvent.ZoneShuffled(Zone.Deck, Zone.Deck, Cards(1)),
            ["ZoneShuffled with a repeated card"] = () => new MatchEvent.ZoneShuffled(Zone.Deck, null, Cards(1, 2, 1)),
            ["ZoneShuffled with a partly hidden order"] = () => new MatchEvent.ZoneShuffled(Zone.Deck, null, new[] { Card(1), CardId.None }),
            ["CardMoved from a hand without seat"] = () => new MatchEvent.CardMoved(Card(1), Zone.Hand, Model.Seat.None, Zone.DiscardPile, Model.Seat.None),
            ["CardMoved from the deck with seat"] = () => new MatchEvent.CardMoved(Card(1), Zone.Deck, Seat(0), Zone.Hand, Seat(0)),
            ["CardMoved to a hand without seat"] = () => new MatchEvent.CardMoved(Card(1), Zone.Deck, Model.Seat.None, Zone.Hand, Model.Seat.None),
            ["CardMoved to the discard pile with seat"] = () => new MatchEvent.CardMoved(Card(1), Zone.Hand, Seat(0), Zone.DiscardPile, Seat(0)),
            ["TurnStarted without seat"] = () => new MatchEvent.TurnStarted(Model.Seat.None, 0),
            ["TurnStarted with a negative turn"] = () => new MatchEvent.TurnStarted(Seat(0), -1),
            ["MovePlayed without seat"] = () => new MatchEvent.MovePlayed(Model.Seat.None, Move.Pass.Instance),
            ["MovePlayed without move"] = () => new MatchEvent.MovePlayed(Seat(0), null!),
            ["LighthouseIgnited without lighthouse"] = () => new MatchEvent.LighthouseIgnited(LighthouseId.None, Seat(0), Keeper(0)),
            ["LighthouseIgnited without owner"] = () => new MatchEvent.LighthouseIgnited(Cell(0), Model.Seat.None, Keeper(0)),
            ["LighthouseIgnited without keeper"] = () => new MatchEvent.LighthouseIgnited(Cell(0), Seat(0), KeeperId.None),
            ["LighthousePeeked without seat"] = () => new MatchEvent.LighthousePeeked(Model.Seat.None, Cell(0), Keeper(0)),
            ["LighthousePeeked without lighthouse"] = () => new MatchEvent.LighthousePeeked(Seat(0), LighthouseId.None, Keeper(0)),
            ["AttackDeclared without attacker"] = () => new MatchEvent.AttackDeclared(Model.Seat.None, CardKind.Storm, Cell(0), Seat(0)),
            ["AttackDeclared with another card"] = () => new MatchEvent.AttackDeclared(Seat(1), CardKind.Oil, Cell(0), Seat(0)),
            ["AttackDeclared without lighthouse"] = () => new MatchEvent.AttackDeclared(Seat(1), CardKind.Storm, LighthouseId.None, Seat(0)),
            ["AttackDeclared without defender"] = () => new MatchEvent.AttackDeclared(Seat(1), CardKind.Storm, Cell(0), Model.Seat.None),
            ["AttackDeclared on themselves"] = () => new MatchEvent.AttackDeclared(Seat(1), CardKind.Storm, Cell(0), Seat(1)),
            ["AttackCancelled without lighthouse"] = () => new MatchEvent.AttackCancelled(LighthouseId.None),
            ["LighthouseExtinguished without lighthouse"] = () => new MatchEvent.LighthouseExtinguished(LighthouseId.None, Seat(0)),
            ["LighthouseExtinguished without owner"] = () => new MatchEvent.LighthouseExtinguished(Cell(0), Model.Seat.None),
            ["LighthouseCaptured without lighthouse"] = () => new MatchEvent.LighthouseCaptured(LighthouseId.None, Seat(0), Seat(1)),
            ["LighthouseCaptured without former owner"] = () => new MatchEvent.LighthouseCaptured(Cell(0), Model.Seat.None, Seat(1)),
            ["LighthouseCaptured without new owner"] = () => new MatchEvent.LighthouseCaptured(Cell(0), Seat(0), Model.Seat.None),
            ["LighthouseCaptured from themselves"] = () => new MatchEvent.LighthouseCaptured(Cell(0), Seat(0), Seat(0)),
            ["TurnCompleted before the first turn"] = () => new MatchEvent.TurnCompleted(0),
            ["MatchEnded with null winners"] = () => new MatchEvent.MatchEnded(EndReason.AllLit, null!, new[] { 1, 2 }),
            ["MatchEnded with null scores"] = () => new MatchEvent.MatchEnded(EndReason.AllLit, new[] { Seat(0) }, null!),
            ["MatchEnded without winners"] = () => new MatchEvent.MatchEnded(EndReason.AllLit, new Seat[0], new[] { 1, 2 }),
            ["MatchEnded with a None winner"] = () => new MatchEvent.MatchEnded(EndReason.AllLit, new[] { Model.Seat.None }, new[] { 1, 2 }),
            ["MatchEnded with a repeated winner"] = () => new MatchEvent.MatchEnded(EndReason.AllLit, new[] { Seat(0), Seat(0) }, new[] { 1, 2 }),
            ["MatchEnded with a winner without score"] = () => new MatchEvent.MatchEnded(EndReason.AllLit, new[] { Seat(2) }, new[] { 1, 2 }),
        };

        /// <summary>Full and already redacted events of every kind.</summary>
        internal static IEnumerable<MatchEvent> Samples => _distinct.Select(create => create());

        private static IEnumerable<string> MalformedCases => _malformed.Keys;

        [Test]
        public void Events_AreEqualExactlyWhenKindAndFieldsAre()
        {
            for (int i = 0; i < _distinct.Length; i++)
            {
                for (int j = 0; j < _distinct.Length; j++)
                {
                    MatchEvent left = _distinct[i]();
                    MatchEvent right = _distinct[j]();
                    string pair = left + " and " + right;

                    Assert.That(left.Equals(right), Is.EqualTo(i == j), pair);
                    Assert.That(left == right, Is.EqualTo(i == j), pair);
                    Assert.That(left != right, Is.EqualTo(i != j), pair);
                    if (i == j)
                    {
                        Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()), pair);
                    }
                }
            }
        }

        [Test]
        public void Samples_CoverEveryKind()
        {
            Assert.That(
                Samples.Select(sample => sample.Kind).Distinct(),
                Is.EquivalentTo(Enum.GetValues(typeof(MatchEventKind)).Cast<MatchEventKind>()));
        }

        [Test]
        public void Kind_IsNamedAfterTheClass()
        {
            foreach (MatchEvent sample in Samples)
            {
                Assert.That(sample.Kind.ToString(), Is.EqualTo(sample.GetType().Name));
            }
        }

        [TestCaseSource(nameof(MalformedCases))]
        public void Constructor_RejectsMalformedEvent(string name)
        {
            Assert.That(() => _malformed[name](), Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void ZoneShuffled_CopiesCardsAndKeepsTheirOrder()
        {
            CardId[] cards = { Card(2), Card(0), Card(1) };
            var shuffled = new MatchEvent.ZoneShuffled(Zone.Deck, null, cards);
            cards[0] = Card(9);

            Assert.That(shuffled.Cards, Is.EqualTo(Cards(2, 0, 1)));
        }

        [Test]
        public void MatchEnded_OrdersWinnersAndCopiesScores()
        {
            int[] scores = { 5, 9, 9 };
            var ended = new MatchEvent.MatchEnded(EndReason.TurnLimit, new[] { Seat(2), Seat(1) }, scores);
            scores[0] = 100;

            Assert.That(ended.Winners, Is.EqualTo(new[] { Seat(1), Seat(2) }));
            Assert.That(ended.Scores, Is.EqualTo(new[] { 5, 9, 9 }));
        }

        private static CardId Card(int number) => new CardId(number);

        private static CardId[] Cards(params int[] numbers) => numbers.Select(Card).ToArray();

        private static LighthouseId Cell(int number) => new LighthouseId(number);

        private static KeeperId Keeper(int number) => new KeeperId(number);

        private static Seat Seat(int number) => new Seat(number);
    }
}
