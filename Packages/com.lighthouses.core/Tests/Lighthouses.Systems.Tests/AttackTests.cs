using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Testing;
using NUnit.Framework;
using static Lighthouses.Testing.Cards;

namespace Lighthouses.Systems.Tests
{
    /// <summary>Storm, Boat and the answers to them: each system on its own, then through the pipeline.</summary>
    /// <remarks>Cards by id: Oil 1 is 0–7, Oil 5 is 32–39, Storm 40, Shutters 44, Boat 48, Anchor 52, Spyglass 56.</remarks>
    public class AttackTests : TurnFixture
    {
        private static readonly LighthouseId _target = new LighthouseId(3);

        [TestCase(CardKind.Storm, 40)]
        [TestCase(CardKind.Boat, 48)]
        public void Declare_WaitsForTheOwner_AndLeavesTheLighthouse(CardKind kind, int card)
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Turn(1).Lit(3, 0));

            new DeclareAttackSystem().Execute(world, Context(Seat1, AttackMove(kind)));

            MatchSnapshot after = world.ExportSnapshot();
            Assert.That(after.State.Phase, Is.EqualTo(Phase.Reaction));
            Assert.That(after.PendingAttack, Is.EqualTo(new PendingAttack(new CardId(card), _target, Seat1)));
            Assert.That(after.Lighthouses[3].Owner, Is.EqualTo(Seat0));
            Assert.That(LegalMoves.DecidingSeat(world), Is.EqualTo(Seat0));
            Assert.That(Events, Is.EqualTo(new[] { Declared(Seat1, kind, Seat0) }));
        }

        [Test]
        public void ReactionDraw_TakesOneCard_EvenWhenTheHandIsSmall()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(1, Boat).DeckTop(Anchor, Oil(5)));

            new ReactionDrawSystem().Execute(world, Context(Seat1, new Move.PlayShutters(new CardId(44))));

            Assert.That(CardZones.Hand(world, Seat1), Is.EqualTo(Ids(48, 52)));
            Assert.That(Events, Is.EqualTo(new[] { Drawn(52, Seat1) }));
        }

        [Test]
        public void Resolve_StormAfterAPass_PutsTheLighthouseOut_AndEverybodyRemembersIt()
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Lit(3, 1).Lit(4, 1).Known(0, 0).Known(2, 5).KnownToAll(7).Attack(Storm, 3));

            new ResolveAttackSystem().Execute(world, Context(Seat1, Move.Pass.Instance));

            MatchSnapshot after = world.ExportSnapshot();
            const uint Everybody = (1u << 3) | (1u << 7);
            Assert.That(after.Lighthouses[3].Owner, Is.EqualTo(Seat.None));
            Assert.That(after.Lighthouses[4].Owner, Is.EqualTo(Seat1));
            Assert.That(after.PublicKnowledge.CellMask, Is.EqualTo(Everybody));
            Assert.That(after.Players.Select(player => player.CellMask), Is.EqualTo(new[] { Everybody | 1u, Everybody, Everybody | (1u << 5) }));
            Assert.That(Events, Is.EqualTo(new MatchEvent[] { new MatchEvent.LighthouseExtinguished(_target, Seat1) }));
            AssertOver(after);
        }

        [Test]
        public void Resolve_BoatAfterAPass_ChangesTheOwner_AndNoKnowledge()
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Turn(2).Lit(3, 1).Lit(4, 1).Attack(Boat, 3));

            new ResolveAttackSystem().Execute(world, Context(Seat1, Move.Pass.Instance));

            MatchSnapshot after = world.ExportSnapshot();
            Assert.That(after.Lighthouses[3].Owner, Is.EqualTo(Seat2));
            Assert.That(after.Lighthouses[4].Owner, Is.EqualTo(Seat1));
            Assert.That(after.PublicKnowledge.CellMask, Is.Zero);
            Assert.That(after.Players.Select(player => player.CellMask), Is.All.Zero);
            Assert.That(Events, Is.EqualTo(new MatchEvent[] { new MatchEvent.LighthouseCaptured(_target, Seat1, Seat2) }));
            AssertOver(after);
        }

        [TestCase(CardKind.Storm)]
        [TestCase(CardKind.Boat)]
        public void Resolve_AfterAnAnswer_LeavesTheLighthouse(CardKind kind)
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Lit(3, 1).Attack(kind == CardKind.Storm ? Storm : Boat, 3));

            new ResolveAttackSystem().Execute(world, Context(Seat1, Answer(kind)));

            MatchSnapshot after = world.ExportSnapshot();
            Assert.That(after.Lighthouses[3].Owner, Is.EqualTo(Seat1));
            Assert.That(after.PublicKnowledge.CellMask, Is.Zero);
            Assert.That(Events, Is.EqualTo(new MatchEvent[] { new MatchEvent.AttackCancelled(_target) }));
            AssertOver(after);
        }

        /// <summary>The path "Storm answered with Shutters" of ADR 0004, and the same for a Boat and an Anchor.</summary>
        [TestCase(CardKind.Storm, 40, 44)]
        [TestCase(CardKind.Boat, 48, 52)]
        public void Pipeline_AnsweredAttack(CardKind kind, int attack, int answer)
        {
            MatchWorld world = Create(Scenario.ForPlayers(2)
                .Hand(0, Storm, Boat).Hand(1, Shutters, Anchor).DeckTop(Spyglass, Oil(5)).Lit(3, 1));

            RunLegal(world, AttackMove(kind));

            Assert.That(Events, Is.EqualTo(new[] { Discarded(attack, Seat0), Declared(Seat0, kind, Seat1) }));
            Assert.That(LegalMoves.DecidingSeat(world), Is.EqualTo(Seat1));

            RunLegal(world, Answer(kind));

            Assert.That(Events, Is.EqualTo(new[] { Discarded(answer, Seat1), Drawn(56, Seat1), new MatchEvent.AttackCancelled(_target) }
                .Concat(EndOfTurn(1, Seat0, Seat1, 32, 0, 1, 2))));
            MatchSnapshot after = world.ExportSnapshot();
            Assert.That(after.Lighthouses[3].Owner, Is.EqualTo(Seat1));
            Assert.That(after.State.CurrentSeat, Is.EqualTo(Seat1));
            AssertOver(after);
        }

        [Test]
        public void Pipeline_StormThenPass_AndTheLighthouseCanBeLitAgain()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(0, Storm, Oil(5)).Hand(1, Shutters).Lit(3, 1));

            RunLegal(world, AttackMove(CardKind.Storm));
            RunLegal(world, Move.Pass.Instance);

            Assert.That(Events, Is.EqualTo(new MatchEvent[] { new MatchEvent.LighthouseExtinguished(_target, Seat1) }
                .Concat(EndOfTurn(1, Seat0, Seat1, 0, 1, 2, 3))));
            Assert.That(CardZones.Hand(world, Seat1), Is.EqualTo(Ids(44)));

            // Straight through the system: whose turn is next is not a matter of this test.
            new IgniteSystem().Execute(world, Context(Seat0, new Move.Ignite(_target, Ids(32))));

            Assert.That(world.ExportSnapshot().Lighthouses[3].Owner, Is.EqualTo(Seat0));
            world.CheckInvariants();
        }

        [Test]
        public void Pipeline_BoatThenPass_WhenTheDefenderIsNotNextInTurn()
        {
            MatchWorld world = Create(Scenario.ForPlayers(3).Turn(1).Hand(1, Boat).Hand(2, Anchor).Lit(3, 0));

            RunLegal(world, AttackMove(CardKind.Boat));

            Assert.That(LegalMoves.DecidingSeat(world), Is.EqualTo(Seat0));
            Assert.That(LegalMoves.Generate(world), Is.EqualTo(new Move[] { Move.Pass.Instance }));

            RunLegal(world, Move.Pass.Instance);

            Assert.That(Events, Is.EqualTo(new MatchEvent[] { new MatchEvent.LighthouseCaptured(_target, Seat0, Seat1) }
                .Concat(EndOfTurn(1, Seat1, Seat2, 0, 1, 2, 3, 4))));
            AssertOver(world.ExportSnapshot());
        }

        [Test]
        public void Pipeline_AnswerWithAnEmptyDeck_ShufflesTheAttackAndTheAnswer()
        {
            MatchWorld world = Create(Scenario.ForPlayers(2).Hand(1, Shutters).Lit(3, 1).Attack(Storm, 3).RestInDiscard());

            RunLegal(world, Answer(CardKind.Storm));

            Assert.That(Events[0], Is.EqualTo(Discarded(44, Seat1)));
            var shuffled = (MatchEvent.ZoneShuffled)Events[1];
            Assert.That(shuffled.Cards, Is.SupersetOf(Ids(40, 44)));
            Assert.That(Events[2], Is.EqualTo(Drawn(shuffled.Cards.Last().Number, Seat1)));
            Assert.That(Events[3], Is.EqualTo(new MatchEvent.AttackCancelled(_target)));

            // The attacker refills from the same new deck.
            int[] refill = shuffled.Cards.Reverse().Skip(1).Take(5).Select(card => card.Number).ToArray();
            Assert.That(Events.Skip(4), Is.EqualTo(EndOfTurn(1, Seat0, Seat1, refill)));
        }

        private static void AssertOver(MatchSnapshot snapshot)
        {
            Assert.That(snapshot.PendingAttack, Is.Null);
            Assert.That(snapshot.State.Phase, Is.EqualTo(Phase.Action));
        }

        private static Move AttackMove(CardKind kind) =>
            kind == CardKind.Storm ? new Move.PlayStorm(new CardId(40), _target) : (Move)new Move.PlayBoat(new CardId(48), _target);

        private static Move Answer(CardKind kind) =>
            kind == CardKind.Storm ? new Move.PlayShutters(new CardId(44)) : (Move)new Move.PlayAnchor(new CardId(52));

        private static MatchEvent Declared(Seat attacker, CardKind kind, Seat defender) =>
            new MatchEvent.AttackDeclared(attacker, kind, _target, defender);
    }
}
