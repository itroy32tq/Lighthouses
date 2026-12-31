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
    /// <summary>The systems of a turn, each on its own, and then the pipeline as a whole.</summary>
    /// <remarks>
    /// Standard deck by id: Oil 1 is 0–7, Oil 2 is 8–15, Oil 3 is 16–23, Oil 4 is 24–31, Oil 5 is 32–39, then four of
    /// each: Storm 40, Shutters 44, Boat 48, Anchor 52, Spyglass 56.
    /// </remarks>
    public class TurnPipelineTests
    {
        private static readonly Seat _seat0 = new Seat(0);
        private static readonly Seat _seat1 = new Seat(1);
        private static readonly MatchDiagnostics _checked = new MatchDiagnostics(checkInvariants: true);

        private static readonly Move[] _allMoves =
        {
            new Move.Ignite(new LighthouseId(2), Ids(0)),
            new Move.PlayStorm(new CardId(40), new LighthouseId(2)),
            new Move.PlayBoat(new CardId(48), new LighthouseId(2)),
            new Move.PlaySpyglass(new CardId(56), new LighthouseId(2), new LighthouseId(5)),
            new Move.Exchange(Ids(0)),
            new Move.PlayShutters(new CardId(44)),
            new Move.PlayAnchor(new CardId(52)),
            Move.Pass.Instance,
        };

        private MatchWorld? _world;
        private List<MatchEvent> _events = new List<MatchEvent>();

        [TearDown]
        public void DestroyWorld() => _world?.Dispose();

        private static IEnumerable<TestCaseData> MovesWithCards()
        {
            yield return Case(new Move.Ignite(new LighthouseId(2), Ids(16, 0)), 0, 16);
            yield return Case(new Move.PlayStorm(new CardId(40), new LighthouseId(2)), 40);
            yield return Case(new Move.PlayBoat(new CardId(48), new LighthouseId(2)), 48);
            yield return Case(new Move.PlaySpyglass(new CardId(56), new LighthouseId(2), LighthouseId.None), 56);
            yield return Case(new Move.Exchange(Ids(48, 0, 40)), 0, 40, 48);
            yield return Case(new Move.PlayShutters(new CardId(44)), 44);
            yield return Case(new Move.PlayAnchor(new CardId(52)), 52);
            yield return Case(Move.Pass.Instance);
        }

        [TestCaseSource(nameof(MovesWithCards))]
        public void PlayCards_DiscardsExactlyTheCardsOfTheMove(Move move, int[] cards)
        {
            // A hand of seven fits the cards of all moves at once.
            RulesConfig standard = RulesConfig.Standard;
            var rules = new RulesConfig(
                4, 3, standard.Keepers, 5, 8, standard.Deck, 7, standard.WinThresholds, 1, 3, 3, 100);
            MatchWorld world = Create(Scenario.ForPlayers(2, rules).Hand(1, Spyglass, Oil(3), Anchor, Boat, Oil(1), Shutters, Storm));

            new PlayCardsSystem().Execute(world, Context(_seat1, move));

            Assert.That(CardZones.Pile(world, Zone.DiscardPile), Is.EqualTo(Ids(cards)));
            Assert.That(CardZones.Hand(world, _seat1), Is.EqualTo(Ids(56, 16, 52, 48, 0, 44, 40).Except(Ids(cards))));
            Assert.That(_events, Is.EqualTo(cards.Select(card => Discarded(card, _seat1))));
        }

        [Test]
        public void Ignite_LightsTheLighthouseForThePlayer()
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Keeper(2, 9).Lit(4, 0));

            new IgniteSystem().Execute(world, Context(_seat1, new Move.Ignite(new LighthouseId(2), Ids(0))));

            IReadOnlyList<LighthouseSnapshot> lighthouses = world.ExportSnapshot().Lighthouses;
            Assert.That(lighthouses[2].Owner, Is.EqualTo(_seat1));
            Assert.That(lighthouses[4].Owner, Is.EqualTo(_seat0));
            Assert.That(lighthouses.Count(lighthouse => !lighthouse.Owner.IsNone), Is.EqualTo(2));
            Assert.That(_events, Is.EqualTo(new MatchEvent[] { new MatchEvent.LighthouseIgnited(new LighthouseId(2), _seat1, new KeeperId(9)) }));
        }

        [Test]
        public void Spyglass_TellsOnlyThePlayer_AndKeepsWhatTheyKnew()
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Keeper(2, 9).Known(1, 0).Known(2, 3).KnownToAll(7));

            new SpyglassSystem().Execute(world, Context(_seat1, new Move.PlaySpyglass(new CardId(56), new LighthouseId(5), new LighthouseId(2))));

            MatchSnapshot after = world.ExportSnapshot();
            Assert.That(after.Players.Select(player => player.CellMask), Is.EqualTo(new[] { 1u << 7, 1u | (1u << 2) | (1u << 5) | (1u << 7), (1u << 3) | (1u << 7) }));
            Assert.That(after.PublicKnowledge.CellMask, Is.EqualTo(1u << 7));
            Assert.That(_events, Is.EqualTo(new[] { Peeked(2, 9), Peeked(5, 5) }));
        }

        [Test]
        public void Spyglass_OnTheOnlyDarkLighthouse_WritesOneEvent()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2));

            new SpyglassSystem().Execute(world, Context(_seat1, new Move.PlaySpyglass(new CardId(56), new LighthouseId(11), LighthouseId.None)));

            Assert.That(world.ExportSnapshot().Players.Select(player => player.CellMask), Is.EqualTo(new[] { 0u, 1u << 11 }));
            Assert.That(_events, Is.EqualTo(new[] { Peeked(11, 11) }));
        }

        [Test]
        public void ExchangeDraw_FillsTheHandOfThePlayer()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm).Hand(1, Boat, Boat, Boat).DeckTop(Anchor, Oil(5)));

            new ExchangeDrawSystem().Execute(world, Context(_seat1, new Move.Exchange(Ids(0))));

            Assert.That(CardZones.Hand(world, _seat1), Is.EqualTo(Ids(48, 49, 50, 52, 32)));
            Assert.That(CardZones.Hand(world, _seat0), Is.EqualTo(Ids(40)));
            Assert.That(_events, Is.EqualTo(new[] { Drawn(52, _seat1), Drawn(32, _seat1) }));
        }

        [TestCaseSource(nameof(_allMoves))]
        public void Systems_IgnoreTheMovesOfOthers(Move move)
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(1, Storm));
            MatchSnapshot before = world.ExportSnapshot();
            var kinds = new Dictionary<ITurnSystem, MoveKind>
            {
                [new IgniteSystem()] = MoveKind.Ignite,
                [new SpyglassSystem()] = MoveKind.PlaySpyglass,
                [new ExchangeDrawSystem()] = MoveKind.Exchange,
            };

            foreach (ITurnSystem system in kinds.Where(pair => pair.Value != move.Kind).Select(pair => pair.Key))
            {
                system.Execute(world, Context(_seat1, move));

                Assert.That(world.ExportSnapshot(), Is.EqualTo(before), system.GetType().Name);
                Assert.That(_events, Is.Empty, system.GetType().Name);
            }
        }

        [Test]
        public void AllMoves_CoverEveryKind() =>
            Assert.That(_allMoves.Select(move => move.Kind), Is.EquivalentTo(Enum.GetValues(typeof(MoveKind))));

        [Test]
        public void Pipeline_RunsTheSystemsInTheOrderOfTheAdr() =>
            Assert.That(TurnPipeline.Systems.Select(system => system.GetType()), Is.EqualTo(new[]
            {
                typeof(PlayCardsSystem), typeof(IgniteSystem), typeof(SpyglassSystem), typeof(ExchangeDrawSystem),
            }));

        [Test]
        public void Pipeline_Ignite_BurnsTheWholeSet_EvenWhenItOverpays()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Oil(5), Storm, Oil(4), Oil(5)).Keeper(2, 0));

            RunLegal(world, new Move.Ignite(new LighthouseId(2), Ids(33, 32, 24)));

            Assert.That(world.ExportSnapshot().Lighthouses[2].Owner, Is.EqualTo(_seat0));
            Assert.That(CardZones.Hand(world, _seat0), Is.EqualTo(Ids(40)));
            Assert.That(_events, Is.EqualTo(new[]
            {
                Discarded(24, _seat0), Discarded(32, _seat0), Discarded(33, _seat0),
                new MatchEvent.LighthouseIgnited(new LighthouseId(2), _seat0, new KeeperId(0)),
            }));
        }

        [Test]
        public void Pipeline_Spyglass_DiscardsTheCard_ThenPeeks()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(1, Spyglass).Turn(1));

            RunLegal(world, new Move.PlaySpyglass(new CardId(56), new LighthouseId(3), new LighthouseId(8)));

            Assert.That(_events, Is.EqualTo(new[] { Discarded(56, _seat1), Peeked(3, 3), Peeked(8, 8) }));
        }

        [Test]
        public void Pipeline_Exchange_PlaysTheCardsThatWereSent()
        {
            // The canonical move would take 0, the first of the same cards.
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Oil(1), Oil(1), Boat, Boat, Storm).DeckTop(Anchor, Oil(5)));

            RunLegal(world, new Move.Exchange(Ids(49, 1)));

            Assert.That(CardZones.Hand(world, _seat0), Is.EqualTo(Ids(0, 48, 40, 52, 32)));
            Assert.That(_events, Is.EqualTo(new[] { Discarded(1, _seat0), Discarded(49, _seat0), Drawn(52, _seat0), Drawn(32, _seat0) }));
        }

        [Test]
        public void Pipeline_Exchange_ShufflesTheDiscardedCardsIntoTheNewDeck()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm, Storm, Boat, Boat, Boat).DeckTop(Anchor).RestInDiscard());

            RunLegal(world, new Move.Exchange(Ids(40, 41, 48)));

            Assert.That(_events, Has.Count.EqualTo(7));
            Assert.That(_events.Take(4), Is.EqualTo(new[] { Discarded(40, _seat0), Discarded(41, _seat0), Discarded(48, _seat0), Drawn(52, _seat0) }));
            var shuffled = (MatchEvent.ZoneShuffled)_events[4];
            Assert.That(shuffled.Cards, Is.SupersetOf(Ids(40, 41, 48)));
            Assert.That(_events.Skip(5), Is.EqualTo(shuffled.Cards.Reverse().Take(2).Select(card => Drawn(card.Number, _seat0))));
            Assert.That(CardZones.Pile(world, Zone.DiscardPile), Is.Empty);
        }

        [Test]
        public void Pipeline_RejectsAnUnknownPhase_WithoutDiagnostics()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2));
            world.World.Get<MatchState>(world.Match).Phase = (Phase)3;

            Assert.That(() => TurnPipeline.Run(world, Context(_seat0, Move.Pass.Instance)), Throws.InvalidOperationException.With.Message.Contains("not stable"));
        }

        [Test]
        public void Pipeline_ChecksTheInvariants_OnlyWhenAsked()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2));
            world.World.Get<MatchState>(world.Match).TurnNumber = -1;

            Assert.That(() => TurnPipeline.Run(world, Context(_seat0, Move.Pass.Instance)), Throws.Nothing);
            Assert.That(() => TurnPipeline.Run(world, Context(_seat0, Move.Pass.Instance), new MatchDiagnostics()), Throws.Nothing);
            Assert.That(() => TurnPipeline.Run(world, Context(_seat0, Move.Pass.Instance), _checked), Throws.InvalidOperationException.With.Message.Contains("turn number"));
        }

        /// <summary>Makes sure that the test plays a move the systems may trust.</summary>
        private void RunLegal(MatchWorld world, Move move)
        {
            Seat seat = LegalMoves.DecidingSeat(world);
            Assert.That(LegalMoves.IndexOf(world, LegalMoves.Generate(world), seat, move), Is.Not.Negative, "The move is illegal: " + move);
            TurnPipeline.Run(world, Context(seat, move), _checked);
        }

        private MatchWorld Create(Scenario scenario)
        {
            _events = new List<MatchEvent>();
            _world = MatchWorld.FromSnapshot(scenario.Build());
            return _world;
        }

        private TurnContext Context(Seat seat, Move move) => new TurnContext(seat, move, _events);

        private static TestCaseData Case(Move move, params int[] cards) => new TestCaseData(move, cards).SetName("PlayCards_" + move.Kind);

        private static MatchEvent Peeked(int cell, int keeper) => new MatchEvent.LighthousePeeked(_seat1, new LighthouseId(cell), new KeeperId(keeper));

        private static MatchEvent Discarded(int card, Seat seat) => new MatchEvent.CardMoved(new CardId(card), Zone.Hand, seat, Zone.DiscardPile, Seat.None);

        private static MatchEvent Drawn(int card, Seat seat) => new MatchEvent.CardMoved(new CardId(card), Zone.Deck, Seat.None, Zone.Hand, seat);

        private static CardId[] Ids(params int[] numbers) => numbers.Select(number => new CardId(number)).ToArray();
    }
}
