using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Testing;
using NUnit.Framework;
using static Lighthouses.Testing.Cards;

namespace Lighthouses.Systems.Tests
{
    /// <summary>The end of a turn and of a match: each system on its own, then through the pipeline.</summary>
    /// <remarks>Cards by id: Oil 1 is 0–7, Oil 5 is 32–39, Storm 40, Shutters 44, Boat 48, Anchor 52, Spyglass 56.</remarks>
    public class EndOfTurnTests : TurnFixture
    {
        private static readonly ITurnSystem[] _systems =
        {
            new CompleteTurnSystem(), new EndOfMatchSystem(), new RefillSystem(), new AdvanceSeatSystem(),
        };

        [Test]
        public void CompleteTurn_CountsTheTurn()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).TurnNumber(6));

            new CompleteTurnSystem().Execute(world, AfterPass());

            Assert.That(world.ExportSnapshot().State.TurnNumber, Is.EqualTo(7));
            Assert.That(Events, Is.EqualTo(new MatchEvent[] { new MatchEvent.TurnCompleted(7) }));
        }

        [Test]
        public void Refill_IsForThePlayerWhoseTurnItIs_NotForTheOneWhoDecided()
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Turn(2).Hand(1, Storm).Hand(2, Boat, Boat, Boat).DeckTop(Anchor, Oil(5)));

            new RefillSystem().Execute(world, AfterPass());

            Assert.That(CardZones.Hand(world, Seat2), Is.EqualTo(Ids(48, 49, 50, 52, 32)));
            Assert.That(CardZones.Hand(world, Seat1), Is.EqualTo(Ids(40)));
            Assert.That(Events, Is.EqualTo(new[] { Drawn(52, Seat2), Drawn(32, Seat2) }));
        }

        [TestCase(0, 1)]
        [TestCase(1, 2)]
        [TestCase(2, 0)]
        public void AdvanceSeat_GoesAroundTheTable(int seat, int next)
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Turn(seat).TurnNumber(7));

            new AdvanceSeatSystem().Execute(world, AfterPass());

            Assert.That(world.ExportSnapshot().State.CurrentSeat, Is.EqualTo(new Seat(next)));
            Assert.That(Events, Is.EqualTo(new MatchEvent[] { new MatchEvent.TurnStarted(new Seat(next), 7) }));
        }

        [Test]
        public void EndOfMatch_DoesNothing_WhenTheMatchGoesOn()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Lit(0, 0).Lit(1, 0).Lit(3, 0).Lit(4, 0).TurnNumber(RulesConfig.Standard.MaxTurns - 1));
            MatchSnapshot before = world.ExportSnapshot();

            new EndOfMatchSystem().Execute(world, AfterPass());

            Assert.That(world.ExportSnapshot(), Is.EqualTo(before));
            Assert.That(Events, Is.Empty);
        }

        [TestCase(Phase.Reaction)]
        [TestCase(Phase.Ended)]
        public void Systems_WorkOnlyInTheActionPhase(Phase phase)
        {
            // The turn limit is reached, so in the action phase every system would have work.
            MatchWorld world = Create(Scenario.ForPlayers(2));
            ref MatchState state = ref world.World.Get<MatchState>(world.Match);
            state.Phase = phase;
            state.TurnNumber = world.Rules.MaxTurns;
            MatchSnapshot before = world.ExportSnapshot();

            foreach (ITurnSystem system in _systems)
            {
                system.Execute(world, AfterPass());

                Assert.That(world.ExportSnapshot(), Is.EqualTo(before), system.GetType().Name);
                Assert.That(Events, Is.Empty, system.GetType().Name);
            }
        }

        [Test]
        public void Pipeline_IgnitingEnoughLighthouses_Wins()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Oil(5), Storm).Lit(0, 0).Lit(1, 0).Lit(3, 0).Lit(4, 0));

            RunLegal(world, new Move.Ignite(new LighthouseId(6), Ids(32)));

            // Keepers 2 + 3 + 2 + 3 + 1 and two pairs of neighbors.
            Assert.That(Events, Is.EqualTo(new MatchEvent[]
            {
                Discarded(32, Seat0),
                new MatchEvent.LighthouseIgnited(new LighthouseId(6), Seat0, new KeeperId(6)),
                new MatchEvent.TurnCompleted(1),
                new MatchEvent.MatchEnded(EndReason.LighthouseCount, new[] { Seat0 }, new[] { 13, 0 }),
            }));
            AssertEnded(world, EndReason.LighthouseCount, 0b01, Seat0, 1);
            Assert.That(CardZones.Hand(world, Seat0), Is.EqualTo(Ids(40)));
        }

        [Test]
        public void Pipeline_BoatWins_WhenNobodyAnswers()
        {
            MatchWorld world = Create(WinningBoat());

            RunLegal(world, Move.Pass.Instance);

            Assert.That(Events, Is.EqualTo(new MatchEvent[]
            {
                new MatchEvent.LighthouseCaptured(new LighthouseId(6), Seat1, Seat0),
                new MatchEvent.TurnCompleted(1),
                new MatchEvent.MatchEnded(EndReason.LighthouseCount, new[] { Seat0 }, new[] { 13, 0 }),
            }));
            AssertEnded(world, EndReason.LighthouseCount, 0b01, Seat0, 1);
            Assert.That(CardZones.Hand(world, Seat0), Is.Empty);
        }

        [Test]
        public void Pipeline_AnchorPreventsTheWin()
        {
            MatchWorld world = Create(WinningBoat());

            RunLegal(world, new Move.PlayAnchor(new CardId(52)));

            MatchSnapshot after = world.ExportSnapshot();
            Assert.That(after.Result, Is.Null);
            Assert.That(after.State.Phase, Is.EqualTo(Phase.Action));
            Assert.That(after.State.CurrentSeat, Is.EqualTo(Seat1));
            Assert.That(Events.Last(), Is.EqualTo(new MatchEvent.TurnStarted(Seat1, 1)));
        }

        [Test]
        public void Pipeline_LightingTheLastLighthouse_EndsTheMatchOnPoints()
        {
            RulesConfig standard = RulesConfig.Standard;
            var rules = new RulesConfig(
                2, 2, standard.Keepers.Take(4).ToArray(), 5, 8, standard.Deck, 5, new[] { new WinThreshold(2, 4) }, 1, 3, 3, 100);
            MatchWorld world = Create(Scenario.ForPlayers(2, rules).Turn(1).Hand(1, Oil(5)).Lit(0, 0).Lit(1, 0).Lit(2, 1));

            RunLegal(world, new Move.Ignite(new LighthouseId(3), Ids(32)));

            // 2 + 3 against 4 + 2, and a pair of neighbors for each.
            Assert.That(Events.Last(), Is.EqualTo(new MatchEvent.MatchEnded(EndReason.AllLit, new[] { Seat1 }, new[] { 6, 7 })));
            AssertEnded(world, EndReason.AllLit, 0b10, Seat1, 1);
        }

        [Test]
        public void Pipeline_TheLastTurn_EndsTheMatch_AndTheWinCanBeShared()
        {
            int limit = RulesConfig.Standard.MaxTurns;
            MatchWorld world = Create(Scenario.ForPlayers(2).TurnNumber(limit - 2).Hand(0, Storm).Hand(1, Boat).Lit(3, 0).Lit(7, 1));

            RunLegal(world, new Move.Exchange(Ids(40)));

            Assert.That(world.ExportSnapshot().State.Phase, Is.EqualTo(Phase.Action));

            RunLegal(world, new Move.Exchange(Ids(48)));

            Assert.That(Events.Skip(Events.Count - 2), Is.EqualTo(new MatchEvent[]
            {
                new MatchEvent.TurnCompleted(limit),
                new MatchEvent.MatchEnded(EndReason.TurnLimit, new[] { Seat0, Seat1 }, new[] { 2, 2 }),
            }));
            AssertEnded(world, EndReason.TurnLimit, 0b11, Seat1, limit);
        }

        /// <summary>The first matches the core plays to the end. The large runs are a separate matter (ADR 0008).</summary>
        [Test]
        public void RandomLegalMoves_LeadToTheEnd([Values(2, 3, 4)] int playerCount, [Values(1ul, 2ul, 3ul)] ulong seed)
        {
            var events = new List<MatchEvent>();
            var random = RandomState.FromSeed(seed + 100);
            using (MatchWorld world = MatchSetup.Create(RulesConfig.Standard, playerCount, seed, events, Checked))
            {
                // A turn is one move, or two with an answer.
                for (int i = 0; i < 2 * world.Rules.MaxTurns && !LegalMoves.DecidingSeat(world).IsNone; i++)
                {
                    List<Move> moves = LegalMoves.Generate(world);
                    Move move = moves[random.NextInt(moves.Count)];
                    TurnPipeline.Run(world, new TurnContext(LegalMoves.DecidingSeat(world), move, events), Checked);

                    MatchState state = world.World.Get<MatchState>(world.Match);
                    if (state.Phase == Phase.Action)
                    {
                        Assert.That(state.CurrentSeat.Number, Is.EqualTo(state.TurnNumber % playerCount));
                        Assert.That(
                            Enumerable.Range(0, playerCount).Select(number => CardZones.Hand(world, new Seat(number)).Count),
                            Is.All.EqualTo(world.Rules.HandSize),
                            "After " + move);
                    }
                }

                Assert.That(world.ExportSnapshot().State.Phase, Is.EqualTo(Phase.Ended));
                Assert.That(events.Last().Kind, Is.EqualTo(MatchEventKind.MatchEnded));
                Assert.That(events.Count(e => e.Kind == MatchEventKind.TurnCompleted), Is.EqualTo(world.ExportSnapshot().State.TurnNumber));
            }
        }

        /// <summary>Seat 1 has decided, whoever has the turn.</summary>
        private TurnContext AfterPass() => Context(Seat1, Move.Pass.Instance);

        /// <summary>Seat 0 has four lighthouses of five and attacks one more; seat 1 can answer.</summary>
        private static Scenario WinningBoat() =>
            Scenario.ForPlayers(2).Hand(1, Anchor).Lit(0, 0).Lit(1, 0).Lit(3, 0).Lit(4, 0).Lit(6, 1).Attack(Boat, 6);

        private static void AssertEnded(MatchWorld world, EndReason reason, uint winners, Seat lastSeat, int turnNumber)
        {
            MatchSnapshot after = world.ExportSnapshot();
            Assert.That(after.State.Phase, Is.EqualTo(Phase.Ended));
            Assert.That(after.Result, Is.EqualTo(new MatchResult(reason, winners)));
            Assert.That(after.State.CurrentSeat, Is.EqualTo(lastSeat));
            Assert.That(after.State.TurnNumber, Is.EqualTo(turnNumber));
            Assert.That(LegalMoves.DecidingSeat(world), Is.EqualTo(Seat.None));
        }
    }
}
