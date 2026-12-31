using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Systems;
using Lighthouses.Testing;
using NUnit.Framework;
using static Lighthouses.Testing.Cards;

namespace Lighthouses.Simulation.Tests
{
    /// <remarks>Cards by id: Oil 1 is 0–7, Oil 5 is 32–39, Storm 40, Shutters 44, Boat 48, Anchor 52, Spyglass 56.</remarks>
    public class MatchTests
    {
        private static readonly Seat _seat0 = new Seat(0);
        private static readonly Seat _seat1 = new Seat(1);
        private static readonly MatchDiagnostics _checked = new MatchDiagnostics(checkInvariants: true);

        /// <summary>Every public member that must refuse to work after an error or <c>Dispose</c>.</summary>
        private static readonly Dictionary<string, Action<Match>> _members = new Dictionary<string, Action<Match>>
        {
            [nameof(Match.Phase)] = match => _ = match.Phase,
            [nameof(Match.DecidingSeat)] = match => _ = match.DecidingSeat,
            [nameof(Match.CurrentSeat)] = match => _ = match.CurrentSeat,
            [nameof(Match.TurnNumber)] = match => _ = match.TurnNumber,
            [nameof(Match.Outcome)] = match => _ = match.Outcome,
            [nameof(Match.LegalMoves)] = match => _ = match.LegalMoves,
            [nameof(Match.SetupEvents)] = match => _ = match.SetupEvents,
            [nameof(Match.IsLegal)] = match => match.IsLegal(_seat0, Move.Pass.Instance),
            [nameof(Match.LegalIndexOf)] = match => match.LegalIndexOf(_seat0, Move.Pass.Instance),
            [nameof(Match.Apply)] = match => match.Apply(_seat0, Move.Pass.Instance),
            [nameof(Match.ApplyAt)] = match => match.ApplyAt(_seat0, 0),
            [nameof(Match.Score)] = match => match.Score(_seat0),
            [nameof(Match.GetView)] = match => match.GetView(Viewer.Spectator),
            [nameof(Match.ExportSnapshot)] = match => match.ExportSnapshot(),
        };

        [Test]
        public void Members_ListsThePublicApi()
        {
            IEnumerable<string> declared = typeof(Match).GetMembers()
                .Where(member => member.DeclaringType == typeof(Match) && !member.Name.StartsWith("get_", StringComparison.Ordinal))
                .Select(member => member.Name)
                .Distinct();

            Assert.That(declared, Is.EquivalentTo(_members.Keys.Concat(new[] { nameof(Match.Create), nameof(Match.Dispose) })));
        }

        [Test]
        public void Create_IsReadyForTheFirstMove()
        {
            using (var match = Match.Create(new MatchConfig(RulesConfig.Standard, 3, 42)))
            {
                Assert.That(match.Phase, Is.EqualTo(Phase.Action));
                Assert.That(match.DecidingSeat, Is.EqualTo(_seat0));
                Assert.That(match.CurrentSeat, Is.EqualTo(_seat0));
                Assert.That(match.TurnNumber, Is.Zero);
                Assert.That(match.Outcome, Is.Null);
                Assert.That(match.LegalMoves, Is.Not.Empty);
                Assert.That(match.SetupEvents.First().Kind, Is.EqualTo(MatchEventKind.MatchStarted));
                Assert.That(match.SetupEvents.Last(), Is.EqualTo(new MatchEvent.TurnStarted(_seat0, 0)));
            }
        }

        [TestCase(1)]
        [TestCase(5)]
        public void Create_WithAWrongPlayerCount_IsRejected(int playerCount) =>
            Assert.That(() => Match.Create(new MatchConfig(RulesConfig.Standard, playerCount, 1)), Throws.ArgumentException);

        [Test]
        public void Nulls_AreRejected()
        {
            Assert.That(() => new MatchConfig(null!, 2, 1), Throws.ArgumentNullException);
            Assert.That(() => Match.Create(null!), Throws.ArgumentNullException);
            using (Match match = From(Scenario.ForPlayers(2).Hand(0, Storm)))
            {
                Assert.That(() => match.Apply(_seat0, null!), Throws.ArgumentNullException);
                Assert.That(() => match.IsLegal(_seat0, null!), Throws.ArgumentNullException);
            }
        }

        /// <summary>The example of ADR 0005.</summary>
        [Test]
        public void TwoRandomPlayers_PlayToTheEnd()
        {
            using (var match = Match.Create(new MatchConfig(RulesConfig.Standard, playerCount: 2, seed: 42)))
            {
                RandomBot[] bots = new[] { new RandomBot(1), new RandomBot(2) };
                var log = new List<MatchEvent>(match.SetupEvents);

                while (match.Phase != Phase.Ended)
                {
                    Seat seat = match.DecidingSeat;
                    int choice = bots[seat.Number].Choose(match.LegalMoves.Count);
                    log.AddRange(match.ApplyAt(seat, choice));
                }

                MatchOutcome outcome = match.Outcome!;
                Assert.That(log.Last(), Is.EqualTo(new MatchEvent.MatchEnded(outcome.Reason, outcome.Winners, outcome.Scores)));
                Assert.That(new[] { match.Score(_seat0), match.Score(_seat1) }, Is.EqualTo(outcome.Scores));
                Assert.That(match.DecidingSeat, Is.EqualTo(Seat.None));
                Assert.That(match.LegalMoves, Is.Empty);
            }
        }

        [Test]
        public void Apply_PlaysTheCardsThatWereSent_AndStartsWithMovePlayed()
        {
            using (Match match = From(Scenario.ForPlayers(2).Hand(0, Oil(1), Oil(1), Storm)))
            {
                var move = new Move.Exchange(new[] { new CardId(1) });
                Assert.That(match.LegalMoves, Has.No.Member(move));

                IReadOnlyList<MatchEvent> events = match.Apply(_seat0, move);

                Assert.That(events[0], Is.EqualTo(new MatchEvent.MovePlayed(_seat0, move)));
                Assert.That(events[1], Is.EqualTo(new MatchEvent.CardMoved(new CardId(1), Zone.Hand, _seat0, Zone.DiscardPile, Seat.None)));
                Assert.That(events.Count(e => e.Kind == MatchEventKind.MovePlayed), Is.EqualTo(1));
            }
        }

        [Test]
        public void LegalIndexOf_FindsTheMoveWithTheSameMeaning()
        {
            using (Match match = From(Scenario.ForPlayers(2).Hand(0, Oil(1), Oil(1), Storm)))
            {
                int index = match.LegalIndexOf(_seat0, new Move.Exchange(new[] { new CardId(1) }));

                Assert.That(match.LegalMoves[index], Is.EqualTo(new Move.Exchange(new[] { new CardId(0) })));
                Assert.That(match.IsLegal(_seat0, new Move.Exchange(new[] { new CardId(1) })), Is.True);
                Assert.That(match.IsLegal(_seat1, new Move.Exchange(new[] { new CardId(1) })), Is.False);
                Assert.That(match.IsLegal(Seat.None, new Move.Exchange(new[] { new CardId(1) })), Is.False);
                Assert.That(match.LegalIndexOf(_seat0, new Move.Exchange(new[] { new CardId(5) })), Is.EqualTo(-1));
            }
        }

        [Test]
        public void ApplyAt_DoesTheSameAsApply()
        {
            MatchSnapshot start = Scenario.ForPlayers(2).Hand(0, Oil(5), Storm, Spyglass).Hand(1, Shutters).Lit(3, 1).Build();
            int count;
            using (var match = Match.FromSnapshot(start))
            {
                count = match.LegalMoves.Count;
            }

            for (int i = 0; i < count; i++)
            {
                using (var byMove = Match.FromSnapshot(start, _checked))
                using (var byIndex = Match.FromSnapshot(start, _checked))
                {
                    IReadOnlyList<MatchEvent> events = byMove.Apply(_seat0, byMove.LegalMoves[i]);

                    Assert.That(byIndex.ApplyAt(_seat0, i), Is.EqualTo(events));
                    Assert.That(byIndex.ExportSnapshot(), Is.EqualTo(byMove.ExportSnapshot()));
                }
            }
        }

        [Test]
        public void ReturnedLists_StayAsTheyWere()
        {
            using (var match = Match.Create(new MatchConfig(RulesConfig.Standard, 2, 3)))
            {
                IReadOnlyList<Move> moves = match.LegalMoves;
                Move[] movesBefore = moves.ToArray();
                IReadOnlyList<MatchEvent> events = match.ApplyAt(_seat0, 0);
                MatchEvent[] eventsBefore = events.ToArray();
                match.ApplyAt(match.DecidingSeat, 0);

                Assert.That(moves, Is.EqualTo(movesBefore));
                Assert.That(events, Is.EqualTo(eventsBefore));
                Assert.That(() => ((IList<MatchEvent>)events).Clear(), Throws.TypeOf<NotSupportedException>());
                Assert.That(() => ((IList<Move>)moves).Clear(), Throws.TypeOf<NotSupportedException>());
            }
        }

        [Test]
        public void IllegalMoves_AreRejected_AndTheMatchIsTheSame()
        {
            using (Match match = From(Scenario.ForPlayers(2).Hand(1, Shutters).Lit(3, 1).Attack(Storm, 3)))
            {
                MatchSnapshot before = match.ExportSnapshot();
                int count = match.LegalMoves.Count;

                // A pass has no sender inside, so only the seat tells who gives up the lighthouse.
                Assert.That(() => match.Apply(_seat0, Move.Pass.Instance), Throws.TypeOf<IllegalMoveException>().With.Message.Contains("Seat 1 decides"));
                Assert.That(() => match.Apply(Seat.None, Move.Pass.Instance), Throws.TypeOf<IllegalMoveException>());
                Assert.That(() => match.Apply(_seat1, new Move.PlayAnchor(new CardId(52))), Throws.TypeOf<IllegalMoveException>().With.Message.Contains("PlayAnchor"));
                Assert.That(() => match.ApplyAt(_seat0, 0), Throws.TypeOf<IllegalMoveException>());
                Assert.That(() => match.ApplyAt(_seat1, -1), Throws.TypeOf<ArgumentOutOfRangeException>());
                Assert.That(() => match.ApplyAt(_seat1, count), Throws.TypeOf<ArgumentOutOfRangeException>());

                Assert.That(match.ExportSnapshot(), Is.EqualTo(before));
                Assert.That(match.Apply(_seat1, Move.Pass.Instance), Is.Not.Empty);
            }
        }

        [Test]
        public void MovesAfterTheEnd_AreRejected_AndTheMatchCanStillBeRead()
        {
            using (Match match = From(Scenario.ForPlayers(2).Hand(0, Storm).TurnNumber(RulesConfig.Standard.MaxTurns - 1)))
            {
                match.ApplyAt(_seat0, 0);
                MatchSnapshot before = match.ExportSnapshot();

                Assert.That(() => match.ApplyAt(_seat0, 0), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("ended"));
                Assert.That(() => match.Apply(_seat1, Move.Pass.Instance), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("ended"));

                Assert.That(match.ExportSnapshot(), Is.EqualTo(before));
                Assert.That(match.Outcome!.Reason, Is.EqualTo(EndReason.TurnLimit));
                Assert.That(match.IsLegal(_seat0, Move.Pass.Instance), Is.False);
            }
        }

        [Test]
        public void Score_IsKnownInAnyPhase()
        {
            using (Match match = From(Scenario.ForPlayers(2).Lit(0, 0).Lit(1, 0).Lit(5, 1).Turn(1).Attack(Boat, 0)))
            {
                // 2 + 3 and a pair of neighbors against 4.
                Assert.That(match.Score(_seat0), Is.EqualTo(6));
                Assert.That(match.Score(_seat1), Is.EqualTo(4));
                Assert.That(() => match.Score(new Seat(2)), Throws.ArgumentException);
                Assert.That(() => match.Score(Seat.None), Throws.ArgumentException);
            }
        }

        [Test]
        public void ErrorInThePipeline_BreaksTheMatch()
        {
            using (Match match = From(Scenario.ForPlayers(2).Hand(0, Storm), _checked))
            {
                match.World.World.Get<CardLocation>(match.World.Find(new CardId(59))).Position = -1;

                InvalidOperationException? first = Assert.Throws<InvalidOperationException>(() => match.ApplyAt(_seat0, 0));

                AssertRefuses(match, first!);
            }
        }

        [Test]
        public void ErrorInTheMoveGeneration_BreaksTheMatch()
        {
            // Nobody has cards, which cannot happen after a deal.
            using (Match match = From(Scenario.ForPlayers(2)))
            {
                InvalidOperationException? first = Assert.Throws<InvalidOperationException>(() => _ = match.LegalMoves);

                AssertRefuses(match, first!);
            }
        }

        private static IEnumerable<TestCaseData> BrokenReads()
        {
            void UnknownPhase(MatchWorld world) => world.World.Get<MatchState>(world.Match).Phase = (Phase)3;
            void UnknownOwner(MatchWorld world) => world.World.Add(world.Find(new LighthouseId(0)), new Lit(new Seat(5)));

            yield return Read(nameof(Match.ExportSnapshot), world => world.World.Create(new Card(new CardId(0))));
            yield return Read(nameof(Match.GetView), world => world.World.Create(new Card(new CardId(0))));
            yield return Read(nameof(Match.DecidingSeat), UnknownPhase);
            yield return Read(nameof(Match.LegalIndexOf), UnknownPhase);
            yield return Read(nameof(Match.IsLegal), UnknownPhase);
            yield return Read(nameof(Match.Score), UnknownOwner);
            yield return Read(nameof(Match.Outcome), world =>
            {
                UnknownOwner(world);
                world.World.Get<MatchState>(world.Match).Phase = Phase.Ended;
            });

            TestCaseData Read(string member, Action<MatchWorld> corrupt) =>
                new TestCaseData(member, corrupt).SetName("ErrorInARead_BreaksTheMatch_" + member);
        }

        [TestCaseSource(nameof(BrokenReads))]
        public void ErrorInARead_BreaksTheMatch(string member, object corrupt)
        {
            using (Match match = From(Scenario.ForPlayers(2).Hand(0, Storm)))
            {
                // The generated moves are kept, so the error is found by the member itself.
                _ = match.LegalMoves;
                ((Action<MatchWorld>)corrupt)(match.World);

                Exception? first = Assert.Catch(() => _members[member](match));

                AssertRefuses(match, first!);
            }
        }

        [Test]
        public void ErrorsOfTheCaller_DoNotBreakTheMatch()
        {
            using (Match match = From(Scenario.ForPlayers(2).Hand(0, Storm)))
            {
                Assert.That(() => match.Score(new Seat(2)), Throws.ArgumentException);
                Assert.That(() => match.GetView(Viewer.Player(new Seat(2))), Throws.ArgumentException);
                Assert.That(() => match.Apply(_seat0, null!), Throws.ArgumentNullException);
                Assert.That(() => match.LegalIndexOf(_seat0, null!), Throws.ArgumentNullException);
                Assert.That(match.LegalIndexOf(new Seat(7), new Move.Exchange(new[] { new CardId(999) })), Is.EqualTo(-1));
                Assert.That(match.LegalIndexOf(_seat0, new Move.Exchange(new[] { new CardId(999) })), Is.EqualTo(-1));
                Assert.That(match.LegalIndexOf(_seat0, new Move.PlayStorm(new CardId(40), new LighthouseId(999))), Is.EqualTo(-1));

                foreach (string member in _members.Keys.Where(name => !name.StartsWith("Apply", StringComparison.Ordinal)))
                {
                    Assert.That(() => _members[member](match), Throws.Nothing, member);
                }
            }
        }

        [Test]
        public void AfterDispose_EveryMemberThrows_ButDisposeDoesNot()
        {
            var match = Match.Create(new MatchConfig(RulesConfig.Standard, 2, 1));
            match.Dispose();

            Assert.That(match.Dispose, Throws.Nothing);
            foreach (KeyValuePair<string, Action<Match>> member in _members)
            {
                Assert.That(() => member.Value(match), Throws.TypeOf<ObjectDisposedException>(), member.Key);
            }
        }

        [Test]
        public void BrokenMatch_CanBeDisposed()
        {
            Match match = From(Scenario.ForPlayers(2));
            Assert.That(() => match.LegalMoves, Throws.InvalidOperationException);

            Assert.That(match.Dispose, Throws.Nothing);
            Assert.That(() => match.Phase, Throws.TypeOf<ObjectDisposedException>());
        }

        [TestCase(1ul)]
        [TestCase(2ul)]
        public void ImportInTheMiddle_ContinuesTheSameMatch(ulong seed)
        {
            using (var original = Match.Create(new MatchConfig(RulesConfig.Standard, 3, seed), _checked))
            {
                var bot = new RandomBot(seed);
                for (int i = 0; i < 10; i++)
                {
                    original.ApplyAt(original.DecidingSeat, bot.Choose(original.LegalMoves.Count));
                }

                MatchSnapshot middle = original.ExportSnapshot();
                using (var imported = Match.FromSnapshot(middle, new MatchDiagnostics(entityOrderSeed: 5, checkInvariants: true)))
                {
                    Assert.That(imported.ExportSnapshot(), Is.EqualTo(middle));
                    Assert.That(imported.SetupEvents, Is.Empty);
                    while (original.Phase != Phase.Ended)
                    {
                        Assert.That(imported.LegalMoves, Is.EqualTo(original.LegalMoves));
                        Seat seat = original.DecidingSeat;
                        int choice = bot.Choose(original.LegalMoves.Count);
                        Assert.That(imported.ApplyAt(seat, choice), Is.EqualTo(original.ApplyAt(seat, choice)));
                    }

                    Assert.That(imported.Outcome, Is.EqualTo(original.Outcome));
                }
            }
        }

        /// <summary>Compares the views with the full state after every move of a match, by the rules of ADR 0007.</summary>
        [Test]
        public void Views_AgreeWithTheState_AndHideTheRest([Values(2, 3, 4)] int playerCount)
        {
            using (var match = Match.Create(new MatchConfig(RulesConfig.Standard, playerCount, 11)))
            {
                var bot = new RandomBot(11);
                while (match.Phase != Phase.Ended)
                {
                    MatchSnapshot state = match.ExportSnapshot();
                    for (int number = 0; number < playerCount; number++)
                    {
                        AssertHonest(match.GetView(Viewer.Player(new Seat(number))), state, state.Players[number].CellMask);
                    }

                    AssertHonest(match.GetView(Viewer.Spectator), state, state.PublicKnowledge.CellMask);
                    Assert.That(match.GetView(Viewer.Omniscient).HiddenCards, Is.Empty);
                    match.ApplyAt(match.DecidingSeat, bot.Choose(match.LegalMoves.Count));
                }

                Assert.That(match.GetView(Viewer.Spectator).Outcome, Is.EqualTo(match.Outcome));
            }
        }

        [Test]
        public void ParallelMatches_GiveTheSameEventsAsSequentialOnes()
        {
            const int Count = 32;
            var parallel = new List<MatchEvent>[Count];
            Parallel.For(0, Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => parallel[i] = Play(i));

            for (int i = 0; i < Count; i++)
            {
                Assert.That(parallel[i].SequenceEqual(Play(i)), Is.True, "Match " + i);
            }
        }

        private static List<MatchEvent> Play(int number)
        {
            using (var match = Match.Create(new MatchConfig(RulesConfig.Standard, 2 + (number % 3), (ulong)number)))
            {
                var bot = new RandomBot((ulong)number);
                var log = new List<MatchEvent>(match.SetupEvents);
                while (match.Phase != Phase.Ended)
                {
                    log.AddRange(match.ApplyAt(match.DecidingSeat, bot.Choose(match.LegalMoves.Count)));
                }

                return log;
            }
        }

        private static void AssertHonest(PlayerView view, MatchSnapshot state, uint knownCells)
        {
            Assert.That(view.Deck, Is.Empty);
            for (int number = 0; number < view.PlayerCount; number++)
            {
                Assert.That(view.Players[number].Hand.Count, Is.EqualTo(view.Viewer.SeesSecretsOf(new Seat(number)) ? view.Players[number].HandSize : 0));
            }

            for (int cell = 0; cell < view.Lighthouses.Count; cell++)
            {
                bool known = view.Lighthouses[cell].IsLit || (knownCells & (1u << cell)) != 0;
                Assert.That(view.Lighthouses[cell].Keeper, Is.EqualTo(known ? state.Lighthouses[cell].Keeper : KeeperId.None));
            }

            // Every card is either seen or listed as hidden, and its true place is among the possible ones.
            IEnumerable<CardId> seen = view.Players.SelectMany(player => player.Hand).Concat(view.DiscardPile);
            Assert.That(seen.Concat(view.HiddenCards.Select(hidden => hidden.Card)), Is.EquivalentTo(Enumerable.Range(0, state.Cards.Count).Select(number => new CardId(number))));
            foreach (HiddenCard hidden in view.HiddenCards)
            {
                CardLocation location = state.Cards[hidden.Card.Number].Location;
                Assert.That(hidden.Places & CardKnowledge.PlaceOf(location.Zone, location.Owner), Is.Not.EqualTo(CardPlaces.Nowhere));
            }

            Assert.That(view.HiddenCards.Count, Is.EqualTo(view.DeckSize + view.Players.Sum(player => player.HandSize - player.Hand.Count)));
        }

        private static void AssertRefuses(Match match, Exception first)
        {
            foreach (KeyValuePair<string, Action<Match>> member in _members)
            {
                InvalidOperationException? refusal = Assert.Throws<InvalidOperationException>(() => member.Value(match), member.Key);
                Assert.That(refusal!.InnerException, Is.SameAs(first), member.Key);
            }
        }

        private static Match From(Scenario scenario, MatchDiagnostics? diagnostics = null) => Match.FromSnapshot(scenario.Build(), diagnostics);

        private sealed class RandomBot
        {
            private RandomState _random;

            public RandomBot(ulong seed)
            {
                _random = RandomState.FromSeed(seed);
            }

            public int Choose(int count) => _random.NextInt(count);
        }
    }
}
