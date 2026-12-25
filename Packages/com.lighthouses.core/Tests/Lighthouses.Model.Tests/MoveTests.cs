using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    public class MoveTests
    {
        // Each entry is a different move: other parameters, or another kind with the same parameters.
        private static readonly Func<Move>[] _distinct =
        {
            () => new Move.Ignite(Cell(3), Cards(9, 17)),
            () => new Move.Ignite(Cell(4), Cards(9, 17)),
            () => new Move.Ignite(Cell(3), Cards(9, 18)),
            () => new Move.Ignite(Cell(3), Cards(9)),
            () => new Move.PlayStorm(Card(41), Cell(3)),
            () => new Move.PlayStorm(Card(42), Cell(3)),
            () => new Move.PlayStorm(Card(41), Cell(4)),
            () => new Move.PlayBoat(Card(41), Cell(3)),
            () => new Move.PlayBoat(Card(42), Cell(3)),
            () => new Move.PlayBoat(Card(41), Cell(4)),
            () => new Move.PlaySpyglass(Card(41), Cell(3), LighthouseId.None),
            () => new Move.PlaySpyglass(Card(41), Cell(3), Cell(5)),
            () => new Move.PlaySpyglass(Card(41), Cell(4), Cell(5)),
            () => new Move.PlaySpyglass(Card(41), Cell(3), Cell(6)),
            () => new Move.PlaySpyglass(Card(42), Cell(3), Cell(5)),
            () => new Move.Exchange(Cards(9, 17)),
            () => new Move.Exchange(Cards(9)),
            () => new Move.PlayShutters(Card(41)),
            () => new Move.PlayShutters(Card(42)),
            () => new Move.PlayAnchor(Card(41)),
            () => new Move.PlayAnchor(Card(42)),
            () => Move.Pass.Instance,
        };

        private static readonly Dictionary<string, Func<Move>> _malformed = new Dictionary<string, Func<Move>>
        {
            ["Ignite without lighthouse"] = () => new Move.Ignite(LighthouseId.None, Cards(1)),
            ["Ignite without cards"] = () => new Move.Ignite(Cell(0), Cards()),
            ["Ignite with a repeated card"] = () => new Move.Ignite(Cell(0), Cards(2, 1, 2)),
            ["Ignite with a None card"] = () => new Move.Ignite(Cell(0), new[] { Card(1), CardId.None }),
            ["PlayStorm without card"] = () => new Move.PlayStorm(CardId.None, Cell(0)),
            ["PlayStorm without lighthouse"] = () => new Move.PlayStorm(Card(1), LighthouseId.None),
            ["PlayBoat without card"] = () => new Move.PlayBoat(CardId.None, Cell(0)),
            ["PlayBoat without lighthouse"] = () => new Move.PlayBoat(Card(1), LighthouseId.None),
            ["PlaySpyglass without card"] = () => new Move.PlaySpyglass(CardId.None, Cell(0), Cell(1)),
            ["PlaySpyglass with None first"] = () => new Move.PlaySpyglass(Card(1), LighthouseId.None, Cell(1)),
            ["PlaySpyglass with None twice"] = () => new Move.PlaySpyglass(Card(1), LighthouseId.None, LighthouseId.None),
            ["PlaySpyglass on the same lighthouse"] = () => new Move.PlaySpyglass(Card(1), Cell(1), Cell(1)),
            ["Exchange without cards"] = () => new Move.Exchange(Cards()),
            ["Exchange with a repeated card"] = () => new Move.Exchange(Cards(3, 3)),
            ["Exchange with a None card"] = () => new Move.Exchange(new[] { CardId.None }),
            ["PlayShutters without card"] = () => new Move.PlayShutters(CardId.None),
            ["PlayAnchor without card"] = () => new Move.PlayAnchor(CardId.None),
        };

        private static IEnumerable<string> MalformedCases => _malformed.Keys;

        [Test]
        public void Moves_AreEqualExactlyWhenKindAndParametersAre()
        {
            for (int i = 0; i < _distinct.Length; i++)
            {
                for (int j = 0; j < _distinct.Length; j++)
                {
                    Move left = _distinct[i]();
                    Move right = _distinct[j]();
                    string pair = left + " and " + right;

                    Assert.That(left.Equals(right), Is.EqualTo(i == j), pair);
                    Assert.That(left.Equals((object)right), Is.EqualTo(i == j), pair);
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
        public void Move_IsNotEqualToNull()
        {
            Move move = Move.Pass.Instance;
            Move? nothing = null;

            Assert.That(move.Equals(nothing), Is.False);
            Assert.That(move == nothing, Is.False);
            Assert.That(nothing == move, Is.False);
            Assert.That(nothing == null, Is.True);
        }

        [Test]
        public void CardOrder_DoesNotMatter()
        {
            var ignite = new Move.Ignite(Cell(3), Cards(17, 2, 9));
            var exchange = new Move.Exchange(Cards(17, 2, 9));

            Assert.That(ignite.Cards, Is.EqualTo(Cards(2, 9, 17)));
            Assert.That(exchange.Cards, Is.EqualTo(Cards(2, 9, 17)));
            Assert.That(ignite, Is.EqualTo(new Move.Ignite(Cell(3), Cards(9, 17, 2))));
            Assert.That(exchange, Is.EqualTo(new Move.Exchange(Cards(9, 17, 2))));
            Assert.That(ignite.GetHashCode(), Is.EqualTo(new Move.Ignite(Cell(3), Cards(9, 17, 2)).GetHashCode()));
        }

        [Test]
        public void SpyglassLighthouseOrder_DoesNotMatter()
        {
            var move = new Move.PlaySpyglass(Card(1), Cell(7), Cell(2));

            Assert.That(move.First, Is.EqualTo(Cell(2)));
            Assert.That(move.Second, Is.EqualTo(Cell(7)));
            Assert.That(move, Is.EqualTo(new Move.PlaySpyglass(Card(1), Cell(2), Cell(7))));
        }

        [Test]
        public void SpyglassOnTheLastDarkLighthouse_KeepsNoneSecond()
        {
            var move = new Move.PlaySpyglass(Card(1), Cell(7), LighthouseId.None);

            Assert.That(move.First, Is.EqualTo(Cell(7)));
            Assert.That(move.Second, Is.EqualTo(LighthouseId.None));
        }

        [TestCaseSource(nameof(MalformedCases))]
        public void Constructor_RejectsMalformedMove(string name)
        {
            Assert.Throws<ArgumentException>(() => _malformed[name]());
        }

        [Test]
        public void Constructor_RejectsNullCards()
        {
            Assert.Throws<ArgumentNullException>(() => new Move.Ignite(Cell(0), null!));
            Assert.Throws<ArgumentNullException>(() => new Move.Exchange(null!));
        }

        [Test]
        public void Move_DoesNotShareCardsWithTheCaller()
        {
            CardId[] cards = Cards(5, 1);
            var move = new Move.Exchange(cards);

            Assert.That(cards, Is.EqualTo(Cards(5, 1)), "the constructor must not sort the array of the caller");
            cards[0] = Card(30);

            Assert.That(move.Cards, Is.EqualTo(Cards(1, 5)));
            Assert.That(move.Cards, Is.Not.InstanceOf<CardId[]>());
        }

        [Test]
        public void MoveKinds_FollowTheTableOfAdr0003()
        {
            // The order defines legal move indices, which are action labels in recorded logs.
            Assert.That(Enum.GetValues(typeof(MoveKind)).Cast<MoveKind>().Select(kind => (int)kind), Is.EqualTo(Enumerable.Range(0, 8)));
            Assert.That(Enum.GetNames(typeof(MoveKind)), Is.EqualTo(new[]
            {
                "Ignite", "PlayStorm", "PlayBoat", "PlaySpyglass", "Exchange", "PlayShutters", "PlayAnchor", "Pass",
            }));
        }

        [Test]
        public void EveryKind_IsTheClassOfTheSameName()
        {
            Assert.That(_distinct.Select(create => create().Kind).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(MoveKind))));
            foreach (Func<Move> create in _distinct)
            {
                Move move = create();
                Assert.That(move.GetType().Name, Is.EqualTo(move.Kind.ToString()));
            }
        }

        [Test]
        public void ToString_NamesTheKindAndParameters()
        {
            Assert.That(_distinct[0]().ToString(), Is.EqualTo("Ignite Lighthouse 3 with Card 9, Card 17"));
            Assert.That(_distinct[4]().ToString(), Is.EqualTo("PlayStorm Card 41 on Lighthouse 3"));
            Assert.That(_distinct[10]().ToString(), Is.EqualTo("PlaySpyglass Card 41 on Lighthouse 3"));
            Assert.That(_distinct[11]().ToString(), Is.EqualTo("PlaySpyglass Card 41 on Lighthouse 3, Lighthouse 5"));
            Assert.That(Move.Pass.Instance.ToString(), Is.EqualTo("Pass"));
        }

        private static CardId Card(int number) => new CardId(number);

        private static LighthouseId Cell(int number) => new LighthouseId(number);

        private static CardId[] Cards(params int[] numbers) => numbers.Select(Card).ToArray();
    }
}
