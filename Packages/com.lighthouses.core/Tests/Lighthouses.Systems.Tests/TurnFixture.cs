using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Testing;
using NUnit.Framework;

namespace Lighthouses.Systems.Tests
{
    /// <summary>What the tests of the systems of a turn share: a world from a scenario and the events written to it.</summary>
    public abstract class TurnFixture
    {
        private MatchWorld? _world;

        private protected static Seat Seat0 { get; } = new Seat(0);

        private protected static Seat Seat1 { get; } = new Seat(1);

        private protected static Seat Seat2 { get; } = new Seat(2);

        private protected static MatchDiagnostics Checked { get; } = new MatchDiagnostics(checkInvariants: true);

        private protected List<MatchEvent> Events { get; private set; } = new List<MatchEvent>();

        [TearDown]
        public void DestroyWorld() => _world?.Dispose();

        private protected MatchWorld Create(Scenario scenario)
        {
            Events = new List<MatchEvent>();
            _world = MatchWorld.FromSnapshot(scenario.Build());
            return _world;
        }

        private protected TurnContext Context(Seat seat, Move move) => new TurnContext(seat, move, Events);

        /// <summary>
        /// Plays the move of the deciding player with the invariants checked. Makes sure that it is legal: only such
        /// moves may be trusted. <see cref="Events"/> keeps the events of this move alone.
        /// </summary>
        private protected void RunLegal(MatchWorld world, Move move)
        {
            Seat seat = LegalMoves.DecidingSeat(world);
            Assert.That(LegalMoves.IndexOf(world, LegalMoves.Generate(world), seat, move), Is.Not.Negative, "The move is illegal: " + move);
            Events.Clear();
            TurnPipeline.Run(world, Context(seat, move), Checked);
        }

        private protected static MatchEvent Discarded(int card, Seat seat) =>
            new MatchEvent.CardMoved(new CardId(card), Zone.Hand, seat, Zone.DiscardPile, Seat.None);

        private protected static MatchEvent Drawn(int card, Seat seat) =>
            new MatchEvent.CardMoved(new CardId(card), Zone.Deck, Seat.None, Zone.Hand, seat);

        /// <summary>What a turn that does not end the match writes last.</summary>
        /// <param name="turn">The number of completed turns, including this one.</param>
        /// <param name="seat">Whose turn it was.</param>
        /// <param name="next">Whose turn is next.</param>
        /// <param name="refill">The cards drawn to fill the hand.</param>
        private protected static IEnumerable<MatchEvent> EndOfTurn(int turn, Seat seat, Seat next, params int[] refill) =>
            new MatchEvent[] { new MatchEvent.TurnCompleted(turn) }
                .Concat(refill.Select(card => Drawn(card, seat)))
                .Append(new MatchEvent.TurnStarted(next, turn));

        private protected static CardId[] Ids(params int[] numbers) => numbers.Select(number => new CardId(number)).ToArray();
    }
}
