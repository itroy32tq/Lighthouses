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
    /// Standard deck by id: Oil 1 is 0–7, Oil 2 is 8–15, Oil 3 is 16–23, Oil 4 is 24–31, Oil 5 is 32–39, then four of
    /// each: Storm 40, Shutters 44, Boat 48, Anchor 52, Spyglass 56.
    /// </remarks>
    public class ScenarioTests
    {
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void Default_IsAValidStartWithEverythingInTheDeck(int playerCount)
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(playerCount).Build();

            Assert.That(SnapshotValidator.FindProblems(snapshot), Is.Empty);
            Assert.That(snapshot.PlayerCount, Is.EqualTo(playerCount));
            Assert.That(snapshot.Rules, Is.EqualTo(RulesConfig.Standard));
            Assert.That(snapshot.State, Is.EqualTo(new MatchState(new Seat(0), 0, 60, Phase.Action)));
            Assert.That(snapshot.Random, Is.EqualTo(RandomState.FromSeed(42)));
            Assert.That(snapshot.PublicKnowledge.CellMask, Is.Zero);
            Assert.That(snapshot.Players.Select(player => player.CellMask), Is.All.Zero);
            Assert.That(Keepers(snapshot), Is.EqualTo(Enumerable.Range(0, 12)));
            Assert.That(snapshot.Lighthouses.Select(lighthouse => lighthouse.Owner), Is.All.EqualTo(Seat.None));
            Assert.That(FromTop(snapshot, Zone.Deck), Is.EqualTo(Enumerable.Range(0, 60)));
        }

        [Test]
        public void SameScenario_GivesEqualSnapshots()
        {
            Scenario scenario = Scenario.ForPlayers(2).Hand(0, Storm).Lit(3, 1).Attack(Boat, 3);

            Assert.That(scenario.Build(), Is.EqualTo(scenario.Build()));
        }

        [Test]
        public void OrderOfCalls_DoesNotMatter()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(3)
                .Hand(0, Oil(1), Storm).Hand(1, Oil(1)).Discard(Oil(1), Storm).DeckTop(Storm, Oil(1))
                .Lit(4, 2).Attack(Storm, 4).Turn(1).TurnNumber(7).Keeper(0, 1).Keeper(1, 2).Known(0, 5).KnownToAll(6)
                .Build();
            MatchSnapshot reversed = Scenario.ForPlayers(3)
                .KnownToAll(6).Known(0, 5).Keeper(1, 2).Keeper(0, 1).TurnNumber(7).Turn(1).Attack(Storm, 4).Lit(4, 2)
                .DeckTop(Storm, Oil(1)).Discard(Oil(1), Storm).Hand(1, Oil(1)).Hand(0, Oil(1), Storm)
                .Build();

            Assert.That(reversed, Is.EqualTo(snapshot));
        }

        [Test]
        public void Hand_TakesFreeCardsWithTheSmallestIds()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Hand(1, Shutters, Oil(3)).Hand(0, Oil(3), Oil(2), Storm, Oil(3)).Build();

            Assert.That(InHand(snapshot, 0), Is.EqualTo(new[] { 16, 8, 40, 17 }));
            Assert.That(InHand(snapshot, 1), Is.EqualTo(new[] { 44, 18 }));
        }

        [Test]
        public void DeckTop_ComesFirst_ThenTheRestById()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Hand(0, Oil(1)).DeckTop(Oil(5), Storm).Build();

            int[] rest = Enumerable.Range(1, 59).Where(card => card != 32 && card != 40).ToArray();
            Assert.That(FromTop(snapshot, Zone.Deck), Is.EqualTo(new[] { 32, 40 }.Concat(rest)));
        }

        [Test]
        public void Discard_ListsTheTopCardFirst()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Discard(Spyglass, Oil(1)).Build();

            Assert.That(FromTop(snapshot, Zone.DiscardPile), Is.EqualTo(new[] { 56, 0 }));
            Assert.That(FromTop(snapshot, Zone.Deck), Has.Length.EqualTo(58));
        }

        [Test]
        public void RestInDiscard_LeavesOnlyTheTopOfTheDeck()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Hand(0, Oil(1)).DeckTop(Oil(5)).Discard(Storm).RestInDiscard().Build();

            Assert.That(FromTop(snapshot, Zone.Deck), Is.EqualTo(new[] { 32 }));
            Assert.That(FromTop(snapshot, Zone.DiscardPile).Take(3), Is.EqualTo(new[] { 40, 1, 2 }));
            Assert.That(FromTop(snapshot, Zone.DiscardPile), Has.Length.EqualTo(58));
        }

        [Test]
        public void RestInDiscard_WithoutDeckTop_EmptiesTheDeck()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).RestInDiscard().Build();

            Assert.That(FromTop(snapshot, Zone.Deck), Is.Empty);
        }

        [Test]
        public void HiddenCards_CanBeInAnyPlaceHiddenFromTheViewer()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(3).Hand(1, Oil(1)).Discard(Storm).Build();

            CardPlaces[] inHand = PlacesOf(snapshot, 0);
            CardPlaces[] inDeck = PlacesOf(snapshot, 1);
            CardPlaces[] inDiscard = PlacesOf(snapshot, 40);

            CardPlaces fromSeat0 = CardPlaces.Deck | CardPlaces.HandOfSeat1 | CardPlaces.HandOfSeat2;
            CardPlaces fromSeat1 = CardPlaces.Deck | CardPlaces.HandOfSeat0 | CardPlaces.HandOfSeat2;
            CardPlaces fromSeat2 = CardPlaces.Deck | CardPlaces.HandOfSeat0 | CardPlaces.HandOfSeat1;
            CardPlaces fromSpectator = fromSeat0 | CardPlaces.HandOfSeat0;
            Assert.That(inHand, Is.EqualTo(new[] { fromSeat0, CardPlaces.HandOfSeat1, fromSeat2, fromSpectator }));
            Assert.That(inDeck, Is.EqualTo(new[] { fromSeat0, fromSeat1, fromSeat2, fromSpectator }));
            Assert.That(inDiscard, Is.All.EqualTo(CardPlaces.DiscardPile));
        }

        [Test]
        public void Keeper_SwapsWithTheKeeperOfTheCell()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Keeper(cell: 0, keeper: 11).Build();

            Assert.That(Keepers(snapshot), Is.EqualTo(new[] { 11, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 0 }));
        }

        [Test]
        public void Keeper_SeveralCalls_DisplacedKeepersFillFreeCellsInOrder()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Keeper(0, 5).Keeper(1, 4).Keeper(2, 2).Build();

            Assert.That(Keepers(snapshot), Is.EqualTo(new[] { 5, 4, 2, 3, 0, 1, 6, 7, 8, 9, 10, 11 }));
        }

        [Test]
        public void Lit_SetsTheOwner()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Lit(cell: 3, owner: 1).Lit(cell: 0, owner: 0).Build();

            Assert.That(snapshot.Lighthouses[3].Owner, Is.EqualTo(new Seat(1)));
            Assert.That(snapshot.Lighthouses[0].Owner, Is.EqualTo(new Seat(0)));
            Assert.That(snapshot.Lighthouses.Count(lighthouse => lighthouse.Owner.IsNone), Is.EqualTo(10));
        }

        [Test]
        public void KnownLighthouses_AddUp_AndPublicOnesAreKnownToEveryPlayer()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Known(0, 1).Known(0, 2, 3).KnownToAll(0).KnownToAll(4).Build();

            Assert.That(snapshot.PublicKnowledge.CellMask, Is.EqualTo(0b10001));
            Assert.That(snapshot.Players.Select(player => player.CellMask), Is.EqualTo(new[] { 0b11111, 0b10001 }));
        }

        [Test]
        public void Turn_And_TurnNumber_AreIndependent()
        {
            Assert.That(Scenario.ForPlayers(3).Turn(2).Build().State, Is.EqualTo(new MatchState(new Seat(2), 0, 60, Phase.Action)));
            Assert.That(Scenario.ForPlayers(3).TurnNumber(99).Build().State, Is.EqualTo(new MatchState(new Seat(0), 99, 60, Phase.Action)));
        }

        [Test]
        public void Attack_WaitsForAnAnswer_WithTheCardOnTopOfTheDiscardPile()
        {
            MatchSnapshot snapshot = Scenario.ForPlayers(2).Turn(1).Lit(3, 0).Discard(Oil(1)).Attack(Boat, cell: 3).RestInDiscard().Build();

            Assert.That(snapshot.State.Phase, Is.EqualTo(Phase.Reaction));
            Assert.That(snapshot.PendingAttack, Is.EqualTo(new PendingAttack(new CardId(48), new LighthouseId(3), new Seat(1))));
            Assert.That(FromTop(snapshot, Zone.DiscardPile).Take(3), Is.EqualTo(new[] { 48, 0, 1 }));
        }

        [Test]
        public void CustomRules_AreUsed()
        {
            RulesConfig standard = RulesConfig.Standard;
            var rules = new RulesConfig(
                2, 1, standard.Keepers.Take(2).ToArray(), 5, 8, new[] { new DeckEntry(CardKind.Oil, 9, 7) }, 1, new[] { new WinThreshold(6, 2) }, 1, 3, 3, 10);

            MatchSnapshot snapshot = Scenario.ForPlayers(6, rules).Hand(5, Oil(9)).Build();

            Assert.That(snapshot.Rules, Is.EqualTo(rules));
            Assert.That(snapshot.Lighthouses, Has.Count.EqualTo(2));
            Assert.That(InHand(snapshot, 5), Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void TooManyCardsOfOneKind_AreCountedOverAllPlaces()
        {
            Scenario scenario = Scenario.ForPlayers(2).Hand(0, Storm, Storm).DeckTop(Storm).Discard(Storm).Lit(3, 1).Attack(Storm, 3);

            Assert.That(() => scenario.Build(), Throws.ArgumentException.With.Message.EqualTo("The scenario needs 5 x Storm, but the deck has 4."));
        }

        [Test]
        public void MissingCards_AreAllReported()
        {
            Scenario scenario = Scenario.ForPlayers(2).Hand(0, Oil(6)).DeckTop(Boat, Boat, Boat, Boat, Boat);

            Assert.That(() => scenario.Build(), Throws.ArgumentException.With.Message.EqualTo(
                "The scenario needs 1 x Oil 6, but the deck has 0. The scenario needs 5 x Boat, but the deck has 4."));
        }

        private static IEnumerable<TestCaseData> ImpossibleStates()
        {
            yield return Case("TooLargeHand", scenario => scenario.Hand(0, Oil(1), Oil(1), Oil(1), Oil(1), Oil(1), Oil(1)), "holds 6 cards");
            yield return Case("AlreadyWon", scenario => scenario.Lit(0, 0).Lit(1, 0).Lit(2, 0).Lit(3, 0).Lit(4, 0), "must have ended");
            yield return Case("TurnLimit", scenario => scenario.TurnNumber(100), "must have ended");
            yield return Case("AttackOnDark", scenario => scenario.Attack(Storm, 3), "is dark");
            yield return Case("AttackOnOwn", scenario => scenario.Lit(3, 0).Attack(Storm, 3), "belongs to the attacker");
            yield return Case("AttackWithOil", scenario => scenario.Lit(3, 1).Attack(Oil(1), 3), "played with Oil");
        }

        [TestCaseSource(nameof(ImpossibleStates))]
        public void ImpossibleState_IsRejectedByBuild(Func<Scenario, Scenario> change, string message)
        {
            Scenario scenario = change(Scenario.ForPlayers(2));

            Assert.That(() => scenario.Build(), Throws.ArgumentException.With.Message.Contains(message));
        }

        private static IEnumerable<TestCaseData> Repeats()
        {
            yield return Case("Hand", scenario => scenario.Hand(0).Hand(0, Storm), "the hand of seat 0 twice");
            yield return Case("KeeperOfCell", scenario => scenario.Keeper(0, 1).Keeper(0, 2), "the keeper of cell 0 twice");
            yield return Case("CellOfKeeper", scenario => scenario.Keeper(0, 1).Keeper(2, 1), "the cell of keeper 1 twice");
            yield return Case("Lit", scenario => scenario.Lit(3, 0).Lit(3, 1), "the owner of cell 3 twice");
            yield return Case("DeckTop", scenario => scenario.DeckTop(Storm).DeckTop(Boat), "the top of the deck twice");
            yield return Case("Discard", scenario => scenario.Discard(Storm).Discard(Boat), "the discard pile twice");
            yield return Case("Turn", scenario => scenario.Turn(0).Turn(1), "the current seat twice");
            yield return Case("TurnNumber", scenario => scenario.TurnNumber(0).TurnNumber(1), "the turn number twice");
            yield return Case("Attack", scenario => scenario.Attack(Storm, 1).Attack(Boat, 1), "the attack twice");
        }

        [TestCaseSource(nameof(Repeats))]
        public void SettingTheSameThingTwice_IsRejected(Func<Scenario, Scenario> change, string message)
        {
            Assert.That(() => change(Scenario.ForPlayers(2)), Throws.ArgumentException.With.Message.Contains(message));
        }

        private static IEnumerable<TestCaseData> OutOfRange()
        {
            yield return Case("HandSeat", scenario => scenario.Hand(2, Storm), "The seat must be 0 to 1.");
            yield return Case("NegativeSeat", scenario => scenario.Turn(-1), "The seat must be 0 to 1.");
            yield return Case("LitOwner", scenario => scenario.Lit(0, 2), "The seat must be 0 to 1.");
            yield return Case("LitCell", scenario => scenario.Lit(12, 0), "The cell must be 0 to 11.");
            yield return Case("KeeperCell", scenario => scenario.Keeper(12, 0), "The cell must be 0 to 11.");
            yield return Case("Keeper", scenario => scenario.Keeper(0, 12), "The keeper must be 0 to 11.");
            yield return Case("KnownSeat", scenario => scenario.Known(2, 0), "The seat must be 0 to 1.");
            yield return Case("KnownCell", scenario => scenario.Known(0, 12), "The cell must be 0 to 11.");
            yield return Case("KnownToAllCell", scenario => scenario.KnownToAll(32), "The cell must be 0 to 11.");
            yield return Case("AttackCell", scenario => scenario.Attack(Storm, 12), "The cell must be 0 to 11.");
        }

        [TestCaseSource(nameof(OutOfRange))]
        public void NumbersOutOfRange_AreRejectedAtOnce(Func<Scenario, Scenario> change, string message)
        {
            Assert.That(() => change(Scenario.ForPlayers(2)), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(message));
        }

        [Test]
        public void UnsupportedPlayerCount_IsRejected()
        {
            Assert.That(() => Scenario.ForPlayers(5), Throws.ArgumentException);
        }

        private static TestCaseData Case(string name, Func<Scenario, Scenario> change, string message) =>
            new TestCaseData(change, message).SetName("{m}(" + name + ")");

        private static IEnumerable<int> Keepers(MatchSnapshot snapshot) => snapshot.Lighthouses.Select(lighthouse => lighthouse.Keeper.Number);

        private static int[] FromTop(MatchSnapshot snapshot, Zone zone) =>
            Enumerable.Range(0, snapshot.Cards.Count)
                .Where(card => snapshot.Cards[card].Location.Zone == zone)
                .OrderByDescending(card => snapshot.Cards[card].Location.Position)
                .ToArray();

        private static int[] InHand(MatchSnapshot snapshot, int seat) =>
            Enumerable.Range(0, snapshot.Cards.Count)
                .Where(card => snapshot.Cards[card].Location.Owner == new Seat(seat))
                .OrderBy(card => snapshot.Cards[card].Location.Position)
                .ToArray();

        /// <summary>What seats 0, 1 and 2 and the spectator know about the card.</summary>
        private static CardPlaces[] PlacesOf(MatchSnapshot snapshot, int card) =>
            Enumerable.Range(0, 3)
                .Select(seat => Viewer.Player(new Seat(seat)))
                .Append(Viewer.Spectator)
                .Select(viewer => snapshot.Cards[card].Knowledge.For(viewer))
                .ToArray();
    }
}
