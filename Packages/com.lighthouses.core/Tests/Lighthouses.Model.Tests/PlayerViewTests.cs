using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model.Components;
using Lighthouses.Testing;
using NUnit.Framework;
using static Lighthouses.Testing.Cards;

namespace Lighthouses.Model.Tests
{
    /// <remarks>
    /// Cards by id: Oil 1 is 0–7, Oil 5 is 32–39, Storm 40, Shutters 44, Boat 48, Anchor 52, Spyglass 56. Keeper
    /// <c>i</c> is on cell <c>i</c>; the tall ones are 2, 5, 8 and 11.
    /// </remarks>
    public class PlayerViewTests
    {
        private static readonly Seat _seat0 = new Seat(0);
        private static readonly Seat _seat1 = new Seat(1);
        private static readonly Seat _seat2 = new Seat(2);

        private static readonly Viewer[] _viewers =
        {
            Viewer.Player(_seat0), Viewer.Player(_seat1), Viewer.Player(_seat2), Viewer.Spectator, Viewer.Omniscient,
        };

        /// <summary>A bit of everything: hands, a pile, lit lighthouses, private and public knowledge.</summary>
        private static Scenario Middle() => Scenario.ForPlayers(3)
            .Hand(0, Storm, Oil(1)).Hand(1, Boat, Anchor, Oil(5)).Hand(2, Spyglass)
            .Discard(Shutters, Oil(3)).DeckTop(Oil(4))
            .Lit(0, 1).Lit(1, 1).Lit(5, 2)
            .Known(0, 2, 3).Known(1, 3).KnownToAll(8)
            .Turn(1).TurnNumber(7);

        [TestCaseSource(nameof(_viewers))]
        public void OpenInformation_IsTheSameForEverybody(Viewer viewer)
        {
            PlayerView view = View(Middle(), viewer);

            Assert.That(view.Viewer, Is.EqualTo(viewer));
            Assert.That(view.PlayerCount, Is.EqualTo(3));
            Assert.That(view.RulesVersion, Is.EqualTo(RulesConfig.Standard.Version));
            Assert.That(view.Phase, Is.EqualTo(Phase.Action));
            Assert.That(view.CurrentSeat, Is.EqualTo(_seat1));
            Assert.That(view.DecidingSeat, Is.EqualTo(_seat1));
            Assert.That(view.TurnNumber, Is.EqualTo(7));
            Assert.That(view.Attack, Is.Null);
            Assert.That(view.Outcome, Is.Null);
            Assert.That(view.Players.Select(player => player.HandSize), Is.EqualTo(new[] { 2, 3, 1 }));
            Assert.That(view.Players.Select(player => player.LitLighthouses), Is.EqualTo(new[] { 0, 2, 1 }));

            // Keepers 2 + 3 and a pair of neighbors; keeper 5 gives 4.
            Assert.That(view.Players.Select(player => player.Score), Is.EqualTo(new[] { 0, 6, 4 }));
            Assert.That(view.DeckSize, Is.EqualTo(52));
            Assert.That(view.DiscardPile, Is.EqualTo(Ids(16, 44)));
            Assert.That(view.Lighthouses.Select(lighthouse => lighthouse.Owner), Is.EqualTo(Cells(Seat.None, (0, _seat1), (1, _seat1), (5, _seat2))));
            Assert.That(
                Enumerable.Range(0, 12).Where(cell => view.Lighthouses[cell].Height == Height.Tall),
                Is.EqualTo(new[] { 2, 5, 8, 11 }));
        }

        [Test]
        public void Hands_AreSeenByTheirPlayersAndTheOmniscientViewer()
        {
            CardId[] none = Ids();
            CardId[] hand0 = Ids(40, 0);
            CardId[] hand1 = Ids(48, 52, 32);
            CardId[] hand2 = Ids(56);

            Assert.That(_viewers.Select(viewer => View(Middle(), viewer).Players.Select(player => player.Hand)), Is.EqualTo(new[]
            {
                new[] { hand0, none, none },
                new[] { none, hand1, none },
                new[] { none, none, hand2 },
                new[] { none, none, none },
                new[] { hand0, hand1, hand2 },
            }));
        }

        [Test]
        public void Keepers_AreSeenWhenLitOrKnown()
        {
            int[][] seen =
            {
                new[] { 0, 1, 2, 3, 5, 8 },
                new[] { 0, 1, 3, 5, 8 },
                new[] { 0, 1, 5, 8 },
                new[] { 0, 1, 5, 8 },
                Enumerable.Range(0, 12).ToArray(),
            };

            for (int i = 0; i < _viewers.Length; i++)
            {
                IEnumerable<KeeperId> expected = Cells(KeeperId.None, seen[i].Select(cell => (cell, new KeeperId(cell))).ToArray());

                Assert.That(View(Middle(), _viewers[i]).Lighthouses.Select(lighthouse => lighthouse.Keeper), Is.EqualTo(expected), _viewers[i].ToString());
            }
        }

        [TestCaseSource(nameof(_viewers))]
        public void KnownBy_IsOpen_AndEmptyForALitLighthouse(Viewer viewer)
        {
            // The mark of a lit lighthouse means nothing, whoever has looked at it before.
            PlayerView view = View(Middle().Known(0, 0), viewer);

            Assert.That(view.Lighthouses.Select(lighthouse => lighthouse.KnownBy), Is.EqualTo(Cells(
                Array.Empty<Seat>(), (2, new[] { _seat0 }), (3, new[] { _seat0, _seat1 }), (8, new[] { _seat0, _seat1, _seat2 }))));
        }

        [Test]
        public void KnownByEveryPlayer_DoesNotTellTheSpectator()
        {
            PlayerView view = View(Scenario.ForPlayers(2).Known(0, 4).Known(1, 4), Viewer.Spectator);

            Assert.That(view.Lighthouses[4].KnownBy, Is.EqualTo(new[] { _seat0, _seat1 }));
            Assert.That(view.Lighthouses[4].Keeper, Is.EqualTo(KeeperId.None));
        }

        [Test]
        public void Deck_IsSeenOnlyByTheOmniscientViewer()
        {
            Assert.That(_viewers.Take(4).Select(viewer => View(Middle(), viewer).Deck), Is.All.Empty);

            IReadOnlyList<CardId> deck = View(Middle(), Viewer.Omniscient).Deck;
            Assert.That(deck, Has.Count.EqualTo(52));
            Assert.That(deck.Last(), Is.EqualTo(new CardId(24)));
            Assert.That(deck.First(), Is.EqualTo(new CardId(59)));
        }

        [Test]
        public void HiddenCards_AreAllThatTheViewerDoesNotSee()
        {
            CardId[] visible = Ids(16, 44);
            CardId[][] hands = { Ids(40, 0), Ids(48, 52, 32), Ids(56), Ids() };
            CardPlaces[] places =
            {
                CardPlaces.Deck | CardPlaces.HandOfSeat1 | CardPlaces.HandOfSeat2,
                CardPlaces.Deck | CardPlaces.HandOfSeat0 | CardPlaces.HandOfSeat2,
                CardPlaces.Deck | CardPlaces.HandOfSeat0 | CardPlaces.HandOfSeat1,
                CardPlaces.Deck | CardPlaces.HandOfSeat0 | CardPlaces.HandOfSeat1 | CardPlaces.HandOfSeat2,
            };

            for (int i = 0; i < hands.Length; i++)
            {
                IEnumerable<HiddenCard> expected = Enumerable.Range(0, 60).Select(number => new CardId(number))
                    .Except(visible.Concat(hands[i]))
                    .Select(card => new HiddenCard(card, places[i]));

                Assert.That(View(Middle(), _viewers[i]).HiddenCards, Is.EqualTo(expected), _viewers[i].ToString());
            }

            Assert.That(View(Middle(), Viewer.Omniscient).HiddenCards, Is.Empty);
        }

        [TestCaseSource(nameof(_viewers))]
        public void Attack_IsOpen(Viewer viewer)
        {
            PlayerView view = View(Scenario.ForPlayers(3).Turn(2).Lit(3, 0).Attack(Boat, 3), viewer);

            Assert.That(view.Attack, Is.EqualTo(new AttackView(_seat2, new CardId(48), new LighthouseId(3), _seat0)));
            Assert.That(view.Phase, Is.EqualTo(Phase.Reaction));
            Assert.That(view.CurrentSeat, Is.EqualTo(_seat2));
            Assert.That(view.DecidingSeat, Is.EqualTo(_seat0));
        }

        [TestCaseSource(nameof(_viewers))]
        public void Outcome_IsOpen(Viewer viewer)
        {
            // The turn limit with nothing lit: everybody shares the win.
            MatchSnapshot source = Scenario.ForPlayers(3).Build();
            var state = new MatchState(_seat0, source.Rules.MaxTurns, source.State.NextPosition, Phase.Ended);
            MatchSnapshot ended = Copy(source, state, new MatchResult(EndReason.TurnLimit, 0b111), source.Lighthouses, source.Cards);

            var view = PlayerView.FromSnapshot(ended, viewer);

            Assert.That(view.Outcome!.Reason, Is.EqualTo(EndReason.TurnLimit));
            Assert.That(view.Outcome.Winners, Is.EqualTo(new[] { _seat0, _seat1, _seat2 }));
            Assert.That(view.DecidingSeat, Is.EqualTo(Seat.None));
        }

        /// <summary>Card 1 lies in the deck, 40 with seat 0, 48 with seat 1, 56 with seat 2.</summary>
        [TestCase(48, 1, new[] { 0, 2, 3 })]
        [TestCase(48, 56, new[] { 0, 3 })]
        [TestCase(40, 48, new[] { 2, 3 })]
        [TestCase(1, 2, new[] { 0, 1, 2, 3 })]
        public void SwappingCards_ChangesOnlyTheViewsOfThoseWhoSeeThem(int first, int second, int[] blind)
        {
            MatchSnapshot source = Middle().Build();
            CardSnapshot[] cards = source.Cards.ToArray();
            (cards[first], cards[second]) = (cards[second], cards[first]);

            AssertOnlyTheseSeeNoChange(source, Copy(source, source.State, null, source.Lighthouses, cards), blind);
        }

        /// <summary>Seat 0 knows cells 2 and 3, seat 1 knows 3, and everybody knows 8.</summary>
        [TestCase(4, 6, new[] { 0, 1, 2, 3 })]
        [TestCase(3, 4, new[] { 2, 3 })]
        [TestCase(2, 11, new[] { 1, 2, 3 })]
        [TestCase(8, 11, new int[0])]
        public void SwappingKeepers_ChangesOnlyTheViewsOfThoseWhoKnowThem(int first, int second, int[] blind)
        {
            MatchSnapshot source = Middle().Build();
            LighthouseSnapshot[] lighthouses = source.Lighthouses.ToArray();
            (lighthouses[first], lighthouses[second]) = (lighthouses[second], lighthouses[first]);

            AssertOnlyTheseSeeNoChange(source, Copy(source, source.State, null, lighthouses, source.Cards), blind);
        }

        [Test]
        public void KeeperOfAnotherHeight_IsNoticedByEverybody()
        {
            Assert.That(View(Middle().Keeper(4, 11), Viewer.Spectator), Is.Not.EqualTo(View(Middle(), Viewer.Spectator)));
        }

        [Test]
        public void RandomStateAndPositions_AreNotInTheView()
        {
            MatchSnapshot source = Middle().Build();
            var state = new MatchState(source.State.CurrentSeat, source.State.TurnNumber, source.State.NextPosition + 100, source.State.Phase);
            IEnumerable<CardSnapshot> moved = source.Cards.Select(card =>
                new CardSnapshot(new CardLocation(card.Location.Zone, card.Location.Owner, card.Location.Position + 100), card.Knowledge));
            var other = new MatchSnapshot(
                source.Rules, source.RulesVersion, state, RandomState.FromSeed(7), source.PublicKnowledge, null, null, source.Players, source.Lighthouses, moved);

            AssertOnlyTheseSeeNoChange(source, other, new[] { 0, 1, 2, 3, 4 });
        }

        [Test]
        public void KnowledgeOfTheViewer_ChangesTheView()
        {
            // Only the mask differs: the card is now known to be in the deck.
            MatchSnapshot source = Middle().Build();
            CardSnapshot[] cards = source.Cards.ToArray();
            cards[1] = new CardSnapshot(cards[1].Location, cards[1].Knowledge.With(Viewer.Player(_seat0), CardPlaces.Deck));

            AssertOnlyTheseSeeNoChange(source, Copy(source, source.State, null, source.Lighthouses, cards), new[] { 1, 2, 3, 4 });
        }

        [Test]
        public void BadArguments_AreRejected()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Build();

            Assert.That(() => PlayerView.FromSnapshot(null!, Viewer.Spectator), Throws.ArgumentNullException);
            Assert.That(() => PlayerView.FromSnapshot(snapshot, Viewer.Player(_seat2)), Throws.ArgumentException);
        }

        /// <param name="source">A state.</param>
        /// <param name="other">Another state a match can be in.</param>
        /// <param name="blind">The indexes in <see cref="_viewers"/> of those who cannot tell them apart.</param>
        private static void AssertOnlyTheseSeeNoChange(MatchSnapshot source, MatchSnapshot other, int[] blind)
        {
            Assert.That(SnapshotValidator.FindProblems(other), Is.Empty);
            for (int i = 0; i < _viewers.Length; i++)
            {
                var before = PlayerView.FromSnapshot(source, _viewers[i]);
                var after = PlayerView.FromSnapshot(other, _viewers[i]);

                Assert.That(after == before, Is.EqualTo(blind.Contains(i)), _viewers[i].ToString());
                if (blind.Contains(i))
                {
                    Assert.That(after.GetHashCode(), Is.EqualTo(before.GetHashCode()));
                }
            }
        }

        private static MatchSnapshot Copy(
            MatchSnapshot source, MatchState state, MatchResult? result, IEnumerable<LighthouseSnapshot> lighthouses, IEnumerable<CardSnapshot> cards) =>
            new MatchSnapshot(
                source.Rules, source.RulesVersion, state, source.Random, source.PublicKnowledge, source.PendingAttack, result, source.Players, lighthouses, cards);

        private static PlayerView View(Scenario scenario, Viewer viewer) => PlayerView.FromSnapshot(scenario.Build(), viewer);

        /// <summary>One value for each of the 12 cells: the listed ones and the default for the rest.</summary>
        private static T[] Cells<T>(T byDefault, params (int Cell, T Value)[] values)
        {
            T[] cells = Enumerable.Repeat(byDefault, 12).ToArray();
            foreach ((int cell, T value) in values)
            {
                cells[cell] = value;
            }

            return cells;
        }

        private static CardId[] Ids(params int[] numbers) => numbers.Select(number => new CardId(number)).ToArray();
    }
}
