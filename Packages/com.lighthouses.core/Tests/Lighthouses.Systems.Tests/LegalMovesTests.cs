using System;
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
    /// each: Storm 40, Shutters 44, Boat 48, Anchor 52, Spyglass 56. Keeper <c>i</c> is on cell <c>i</c>; 2, 5, 8 and
    /// 11 are tall and cost 8, the others are low and cost 5.
    /// </remarks>
    public class LegalMovesTests
    {
        [Test]
        public void Ignite_ListsEverySetThatPaysForTheLighthouse_WithOverpaying()
        {
            List<Move> moves = Generate(Scenario.ForPlayers(2).Hand(0, Oil(3), Oil(2), Oil(4), Storm));

            // 8 = 2, 16 = 3, 24 = 4.
            Assert.That(CardsToIgnite(moves, 0), Is.EqualTo(new[] { "8 16", "8 16 24", "8 24", "16 24" }));
            Assert.That(CardsToIgnite(moves, 2), Is.EqualTo(new[] { "8 16 24" }));
        }

        [Test]
        public void Ignite_IsOnlyForDarkLighthouses_InTheOrderOfCells()
        {
            List<Move> moves = Generate(Scenario.ForPlayers(2).Hand(0, Oil(5)).Lit(0, 0).Lit(4, 1));

            Assert.That(moves.OfType<Move.Ignite>().Select(move => move.Lighthouse.Number), Is.EqualTo(new[] { 1, 3, 6, 7, 9, 10 }));
        }

        [Test]
        public void SameCards_GiveOneSet_OfThoseThatCameFirst()
        {
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Hand(0, Oil(1), Oil(1), Storm).DeckTop(Oil(1)).Build()))
            {
                // Card 0 leaves and comes back last: now the order of arrival is 1, 40, 2, 0.
                CardZones.Discard(world, new CardId(0), new List<MatchEvent>());
                CardZones.Draw(world, new Seat(0), new List<MatchEvent>());
                ref CardLocation returned = ref world.World.Get<CardLocation>(world.Find(new CardId(0)));
                returned = new CardLocation(Zone.Hand, new Seat(0), 1000);

                IEnumerable<string> sets = LegalMoves.Generate(world).OfType<Move.Exchange>().Select(move => Text(move.Cards));

                Assert.That(sets, Is.EqualTo(new[] { "0 1 2", "0 1 2 40", "1", "1 2", "1 2 40", "1 40", "40" }));
            }
        }

        [Test]
        public void Attacks_AreOnlyOnLighthousesOfOthers()
        {
            List<Move> moves = Generate(Scenario.ForPlayers(3).Turn(1).Hand(1, Boat, Storm, Storm).Lit(1, 0).Lit(3, 1).Lit(7, 2));

            Assert.That(moves.Where(move => move.Kind != MoveKind.Exchange), Is.EqualTo(new Move[]
            {
                new Move.PlayStorm(new CardId(40), new LighthouseId(1)),
                new Move.PlayStorm(new CardId(40), new LighthouseId(7)),
                new Move.PlayBoat(new CardId(48), new LighthouseId(1)),
                new Move.PlayBoat(new CardId(48), new LighthouseId(7)),
            }));
        }

        [Test]
        public void Attacks_WithoutTargets_AreNotListed()
        {
            List<Move> moves = Generate(Scenario.ForPlayers(2).Hand(0, Boat, Storm).Lit(1, 0));

            Assert.That(moves.Select(move => move.Kind), Is.All.EqualTo(MoveKind.Exchange));
        }

        [Test]
        public void Spyglass_ListsEveryPairOfDarkLighthousesOnce()
        {
            List<Move> moves = Generate(Small(0, 1, 2).Hand(0, Spyglass));

            Assert.That(moves.OfType<Move.PlaySpyglass>(), Is.EqualTo(new[]
            {
                Peek(3, 4), Peek(3, 5), Peek(4, 5),
            }));
        }

        [Test]
        public void Spyglass_LooksAtTheOnlyDarkLighthouse()
        {
            List<Move> moves = Generate(Small(0, 1, 2, 4, 5).Hand(0, Spyglass));

            Assert.That(moves.OfType<Move.PlaySpyglass>(), Is.EqualTo(new[] { new Move.PlaySpyglass(new CardId(56), new LighthouseId(3), LighthouseId.None) }));
        }

        [Test]
        public void Spyglass_AtOneLighthouse_IsIllegal_WhenTwoAreDark()
        {
            using (var world = MatchWorld.FromSnapshot(Small(0, 1, 2, 4).Hand(0, Spyglass).Build()))
            {
                Assert.That(IndexOf(world, 0, new Move.PlaySpyglass(new CardId(56), new LighthouseId(3), LighthouseId.None)), Is.EqualTo(-1));
                Assert.That(IndexOf(world, 0, Peek(5, 3)), Is.GreaterThanOrEqualTo(0));
            }
        }

        [Test]
        public void Exchange_ListsEverySet()
        {
            List<Move> moves = Generate(Scenario.ForPlayers(2).Hand(0, Anchor, Shutters, Oil(1)));

            Assert.That(moves.Cast<Move.Exchange>().Select(move => Text(move.Cards)), Is.EqualTo(new[] { "0", "0 44", "0 44 52", "0 52", "44", "44 52", "52" }));
        }

        [Test]
        public void Reaction_ToStorm_IsShuttersOrPass_ByTheOwner()
        {
            using (var world = MatchWorld.FromSnapshot(
                Scenario.ForPlayers(3).Hand(0, Shutters).Hand(2, Anchor, Shutters, Shutters).Lit(3, 2).Attack(Storm, 3).Build()))
            {
                Assert.That(LegalMoves.DecidingSeat(world), Is.EqualTo(new Seat(2)));
                Assert.That(LegalMoves.Generate(world), Is.EqualTo(new Move[] { new Move.PlayShutters(new CardId(45)), Move.Pass.Instance }));
                Assert.That(IndexOf(world, 2, new Move.PlayShutters(new CardId(46))), Is.Zero);
                Assert.That(IndexOf(world, 0, new Move.PlayShutters(new CardId(44))), Is.EqualTo(-1));
                Assert.That(IndexOf(world, 0, Move.Pass.Instance), Is.EqualTo(-1));
            }
        }

        [Test]
        public void Reaction_ToBoat_IsAnchorOrPass()
        {
            Assert.That(
                Generate(Scenario.ForPlayers(2).Hand(1, Shutters, Anchor).Lit(3, 1).Attack(Boat, 3)),
                Is.EqualTo(new Move[] { new Move.PlayAnchor(new CardId(52)), Move.Pass.Instance }));
        }

        [Test]
        public void Reaction_WithoutTheCard_IsOnlyPass()
        {
            Assert.That(Generate(Scenario.ForPlayers(2).Hand(1, Anchor).Lit(3, 1).Attack(Storm, 3)), Is.EqualTo(new Move[] { Move.Pass.Instance }));
        }

        [Test]
        public void Action_WithAnEmptyHand_IsAnError()
        {
            Assert.That(
                () => Generate(Scenario.ForPlayers(2).Turn(1).Hand(0, Storm)),
                Throws.InvalidOperationException.With.Message.EqualTo("Seat 1 must act but has no cards."));
        }

        [Test]
        public void Reaction_WithAnEmptyHand_IsPass()
        {
            Assert.That(Generate(Scenario.ForPlayers(2).Lit(3, 1).Attack(Storm, 3)), Is.EqualTo(new Move[] { Move.Pass.Instance }));
        }

        [Test]
        public void EndedMatch_HasNoMovesAndNobodyDecides()
        {
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Hand(0, Storm).Build()))
            {
                world.World.Get<MatchState>(world.Match).Phase = Phase.Ended;

                Assert.That(LegalMoves.DecidingSeat(world), Is.EqualTo(Seat.None));
                Assert.That(LegalMoves.Generate(world), Is.Empty);
                Assert.That(IndexOf(world, 0, new Move.Exchange(new[] { new CardId(40) })), Is.EqualTo(-1));
                Assert.That(LegalMoves.IndexOf(world, new List<Move>(), Seat.None, Move.Pass.Instance), Is.EqualTo(-1));
            }
        }

        [Test]
        public void IndexOf_ReplacesCardsWithTheirRepresentatives()
        {
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Hand(0, Oil(5), Oil(1), Oil(5), Storm, Storm).Lit(3, 1).Build()))
            {
                List<Move> moves = LegalMoves.Generate(world);

                Assert.That(moves[IndexOf(world, 0, Ignite(0, 33))], Is.EqualTo(Ignite(0, 32)));
                Assert.That(moves[IndexOf(world, 0, Ignite(2, 33, 32))], Is.EqualTo(Ignite(2, 32, 33)));
                Assert.That(moves[IndexOf(world, 0, new Move.PlayStorm(new CardId(41), new LighthouseId(3)))], Is.EqualTo(new Move.PlayStorm(new CardId(40), new LighthouseId(3))));
                Assert.That(
                    moves[IndexOf(world, 0, new Move.Exchange(new[] { new CardId(33), new CardId(41) }))],
                    Is.EqualTo(new Move.Exchange(new[] { new CardId(32), new CardId(40) })));
            }
        }

        private static IEnumerable<TestCaseData> IllegalMoves()
        {
            yield return Illegal("CardOfAnotherPlayer", 0, Ignite(0, 33));
            yield return Illegal("CardInTheDeck", 0, Ignite(0, 32, 34));
            yield return Illegal("CardOutsideTheDeck", 0, new Move.Exchange(new[] { new CardId(500) }));
            yield return Illegal("NotEnoughOil", 0, Ignite(2, 32));
            yield return Illegal("StormInsteadOfOil", 0, Ignite(0, 32, 40));
            yield return Illegal("OilInsteadOfStorm", 0, new Move.PlayStorm(new CardId(32), new LighthouseId(3)));
            yield return Illegal("LitLighthouse", 0, Ignite(3, 32));
            yield return Illegal("StormOnDark", 0, new Move.PlayStorm(new CardId(40), new LighthouseId(0)));
            yield return Illegal("StormOnOwn", 0, new Move.PlayStorm(new CardId(40), new LighthouseId(4)));
            yield return Illegal("LighthouseOutsideTheGrid", 0, Ignite(12, 32));
            yield return Illegal("AnotherSender", 1, new Move.Exchange(new[] { new CardId(33) }));
            yield return Illegal("SenderOutsideTheMatch", 5, new Move.Exchange(new[] { new CardId(32) }));
            yield return Illegal("PassInAction", 0, Move.Pass.Instance);
        }

        [TestCaseSource(nameof(IllegalMoves))]
        public void IndexOf_IllegalMove_IsMinusOne(int seat, Move move)
        {
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Hand(0, Oil(5), Storm).Hand(1, Oil(5)).Lit(3, 1).Lit(4, 0).Build()))
            {
                Assert.That(IndexOf(world, seat, move), Is.EqualTo(-1));
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void AllPossibleMoves_AreLegalExactlyByTheTableOfTheRules(int playerCount)
        {
            int actions = 0;
            int reactions = 0;
            for (ulong seed = 0; seed < 30; seed++)
            {
                using (MatchWorld world = RandomState(playerCount, seed))
                {
                    MatchSnapshot snapshot = world.ExportSnapshot();
                    Seat seat = LegalMoves.DecidingSeat(world);
                    List<Move> legal = LegalMoves.Generate(world);
                    _ = snapshot.State.Phase == Phase.Action ? actions++ : reactions++;

                    Assert.That(legal, Is.Ordered.Using<Move>(CompareByContract));
                    Assert.That(legal.Select(move => LegalMoves.IndexOf(world, legal, seat, move)), Is.EqualTo(Enumerable.Range(0, legal.Count)));

                    // Moves with the same meaning, and only they, share an index, and every index is reached.
                    var meanings = new Dictionary<int, string>();
                    foreach (Move move in PossibleMoves(snapshot, seat))
                    {
                        int index = LegalMoves.IndexOf(world, legal, seat, move);
                        if (index >= 0 != IsLegalByTheTable(snapshot, seat, move))
                        {
                            Assert.Fail("Seed " + seed + ", " + move + ": the index is " + index + ".");
                        }

                        if (index >= 0)
                        {
                            string meaning = Meaning(snapshot.Rules, move);
                            if (!meanings.TryGetValue(index, out string? known))
                            {
                                meanings.Add(index, meaning);
                            }
                            else if (known != meaning)
                            {
                                Assert.Fail("Seed " + seed + ": " + known + " and " + meaning + " share the index " + index + ".");
                            }
                        }
                    }

                    Assert.That(meanings, Has.Count.EqualTo(legal.Count));
                    Assert.That(meanings.Values, Is.Unique);
                }
            }

            Assert.That(actions, Is.GreaterThan(3));
            Assert.That(reactions, Is.GreaterThan(3));
        }

        /// <summary>A dealt match with random lit lighthouses, under attack when seat 0 has a card for it.</summary>
        private static MatchWorld RandomState(int playerCount, ulong seed)
        {
            var events = new List<MatchEvent>();
            MatchWorld world = MatchSetup.Create(RulesConfig.Standard, playerCount, seed, events);
            var random = Model.Components.RandomState.FromSeed(seed);
            for (int seat = 0; seat < playerCount; seat++)
            {
                for (int i = 0; i < 2; i++)
                {
                    var target = new LighthouseId(random.NextInt(12));
                    if (!world.World.Has<Lit>(world.Find(target)))
                    {
                        world.World.Add(world.Find(target), new Lit(new Seat(seat)));
                    }
                }
            }

            var attack = LegalMoves.Generate(world).Where(move => move.Kind == MoveKind.PlayStorm || move.Kind == MoveKind.PlayBoat).ToList();
            if (attack.Count > 0 && random.NextInt(2) == 0)
            {
                Move move = attack[random.NextInt(attack.Count)];
                (CardId card, LighthouseId lighthouse) = move is Move.PlayStorm storm
                    ? (storm.Card, storm.Lighthouse)
                    : (((Move.PlayBoat)move).Card, ((Move.PlayBoat)move).Lighthouse);
                CardZones.Discard(world, card, events);
                world.World.Get<MatchState>(world.Match).Phase = Phase.Reaction;
                world.World.Add(world.Match, new PendingAttack(card, lighthouse, new Seat(0)));
            }

            world.CheckInvariants();
            return world;
        }

        /// <summary>Every well-formed move with the cards of the hand and one foreign card.</summary>
        private static IEnumerable<Move> PossibleMoves(MatchSnapshot snapshot, Seat seat)
        {
            int[] cards = Enumerable.Range(0, 60).Where(card => snapshot.Cards[card].Location.Owner == seat)
                .Append(Enumerable.Range(0, 60).First(card => snapshot.Cards[card].Location.Owner != seat))
                .ToArray();
            LighthouseId[] cells = Enumerable.Range(0, 12).Select(cell => new LighthouseId(cell)).ToArray();
            for (int mask = 1; mask < 1 << cards.Length; mask++)
            {
                CardId[] set = cards.Where((_, i) => (mask & (1 << i)) != 0).Select(card => new CardId(card)).ToArray();
                yield return new Move.Exchange(set);
                foreach (LighthouseId cell in cells)
                {
                    yield return new Move.Ignite(cell, set);
                }
            }

            foreach (CardId card in cards.Select(card => new CardId(card)))
            {
                yield return new Move.PlayShutters(card);
                yield return new Move.PlayAnchor(card);
                for (int i = 0; i < cells.Length; i++)
                {
                    yield return new Move.PlayStorm(card, cells[i]);
                    yield return new Move.PlayBoat(card, cells[i]);
                    yield return new Move.PlaySpyglass(card, cells[i], LighthouseId.None);
                    for (int j = 0; j < i; j++)
                    {
                        yield return new Move.PlaySpyglass(card, cells[i], cells[j]);
                    }
                }
            }

            yield return Move.Pass.Instance;
        }

        /// <summary>The table of moves from ADR 0003, row by row, straight on the snapshot.</summary>
        private static bool IsLegalByTheTable(MatchSnapshot snapshot, Seat seat, Move move)
        {
            RulesConfig rules = snapshot.Rules;
            bool action = snapshot.State.Phase == Phase.Action;
            bool InHand(CardId card) => snapshot.Cards[card.Number].Location.Owner == seat;
            bool Has(CardId card, CardKind kind) => InHand(card) && rules.Card(card).Kind == kind;
            bool IsDark(LighthouseId id) => snapshot.Lighthouses[id.Number].Owner.IsNone;
            bool IsEnemy(LighthouseId id) => !IsDark(id) && snapshot.Lighthouses[id.Number].Owner != seat;
            CardKind? attack = snapshot.PendingAttack is PendingAttack pending ? rules.Card(pending.Card).Kind : (CardKind?)null;
            switch (move)
            {
                case Move.Ignite m:
                    int cost = rules.Keeper(snapshot.Lighthouses[m.Lighthouse.Number].Keeper).Height == Height.Tall ? 8 : 5;
                    return action && IsDark(m.Lighthouse) && m.Cards.All(card => Has(card, CardKind.Oil)) && m.Cards.Sum(card => rules.Card(card).OilValue) >= cost;
                case Move.PlayStorm m:
                    return action && Has(m.Card, CardKind.Storm) && IsEnemy(m.Lighthouse);
                case Move.PlayBoat m:
                    return action && Has(m.Card, CardKind.Boat) && IsEnemy(m.Lighthouse);
                case Move.PlaySpyglass m:
                    bool pair = m.Second.IsNone
                        ? snapshot.Lighthouses.Count(lighthouse => lighthouse.Owner.IsNone) == 1
                        : IsDark(m.Second);
                    return action && Has(m.Card, CardKind.Spyglass) && IsDark(m.First) && pair;
                case Move.Exchange m:
                    return action && m.Cards.All(InHand);
                case Move.PlayShutters m:
                    return attack == CardKind.Storm && Has(m.Card, CardKind.Shutters);
                case Move.PlayAnchor m:
                    return attack == CardKind.Boat && Has(m.Card, CardKind.Anchor);
                default:
                    return !action;
            }
        }

        /// <summary>What the move does, without the ids of the cards.</summary>
        private static string Meaning(RulesConfig rules, Move move)
        {
            string Names(IEnumerable<CardId> cards) =>
                string.Join("+", cards.Select(card => rules.Card(card).Kind + ":" + rules.Card(card).OilValue).OrderBy(name => name, StringComparer.Ordinal));
            switch (move)
            {
                case Move.Ignite m:
                    return "Ignite " + m.Lighthouse + " " + Names(m.Cards);
                case Move.PlayStorm m:
                    return "Storm " + m.Lighthouse;
                case Move.PlayBoat m:
                    return "Boat " + m.Lighthouse;
                case Move.PlaySpyglass m:
                    return "Spyglass " + m.First + " " + m.Second;
                case Move.Exchange m:
                    return "Exchange " + Names(m.Cards);
                default:
                    return move.Kind.ToString();
            }
        }

        /// <summary>The order from ADR 0003: kind, lighthouses, cards from left to right, a shorter beginning first.</summary>
        private static int CompareByContract(Move left, Move right)
        {
            int[] a = Key(left);
            int[] b = Key(right);
            int difference = a.Zip(b, (x, y) => x.CompareTo(y)).FirstOrDefault(order => order != 0);
            return difference != 0 ? difference : a.Length.CompareTo(b.Length);
        }

        private static int[] Key(Move move)
        {
            IEnumerable<int> key = new[] { (int)move.Kind };
            switch (move)
            {
                case Move.Ignite m:
                    return key.Append(m.Lighthouse.Number).Concat(m.Cards.Select(card => card.Number)).ToArray();
                case Move.PlayStorm m:
                    return key.Append(m.Lighthouse.Number).ToArray();
                case Move.PlayBoat m:
                    return key.Append(m.Lighthouse.Number).ToArray();
                case Move.PlaySpyglass m:
                    return key.Append(m.First.Number).Append(m.Second.IsNone ? -1 : m.Second.Number).ToArray();
                case Move.Exchange m:
                    return key.Concat(m.Cards.Select(card => card.Number)).ToArray();
                default:
                    return key.ToArray();
            }
        }

        /// <summary>A grid of six cells where every listed one is lit, by three players in turn.</summary>
        private static Scenario Small(params int[] lit)
        {
            RulesConfig standard = RulesConfig.Standard;
            var rules = new RulesConfig(
                3, 2, standard.Keepers.Take(6).ToArray(), 5, 8, standard.Deck, 5, new[] { new WinThreshold(3, 6) }, 1, 3, 3, 100);
            var scenario = Scenario.ForPlayers(3, rules);
            for (int i = 0; i < lit.Length; i++)
            {
                scenario.Lit(lit[i], i % 3);
            }

            return scenario;
        }

        private static List<Move> Generate(Scenario scenario)
        {
            using (var world = MatchWorld.FromSnapshot(scenario.Build()))
            {
                return LegalMoves.Generate(world);
            }
        }

        private static int IndexOf(MatchWorld world, int seat, Move move) => LegalMoves.IndexOf(world, LegalMoves.Generate(world), new Seat(seat), move);

        private static IEnumerable<string> CardsToIgnite(List<Move> moves, int lighthouse) =>
            moves.OfType<Move.Ignite>().Where(move => move.Lighthouse == new LighthouseId(lighthouse)).Select(move => Text(move.Cards));

        private static string Text(IEnumerable<CardId> cards) => string.Join(" ", cards.Select(card => card.Number));

        private static Move Ignite(int lighthouse, params int[] cards) => new Move.Ignite(new LighthouseId(lighthouse), cards.Select(card => new CardId(card)));

        private static Move.PlaySpyglass Peek(int first, int second) => new Move.PlaySpyglass(new CardId(56), new LighthouseId(first), new LighthouseId(second));

        private static TestCaseData Illegal(string name, int seat, Move move) => new TestCaseData(seat, move).SetName("{m}(" + name + ")");
    }
}
