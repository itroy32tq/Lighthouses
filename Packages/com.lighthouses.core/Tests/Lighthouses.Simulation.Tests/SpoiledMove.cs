using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>
    /// A move that is illegal by construction (ADR 0008). The moves are built from the snapshot alone, without the list
    /// of legal moves, so an error in that list cannot hide here.
    /// </summary>
    internal sealed class SpoiledMove
    {
        private SpoiledMove(Flaw flaw, Seat sender, Move move)
        {
            Flaw = flaw;
            Sender = sender;
            Move = move;
        }

        public Flaw Flaw { get; }

        public Seat Sender { get; }

        public Move Move { get; }

        public override string ToString() => Move + " from " + Sender + " with a wrong " + Flaw;

        /// <summary>
        /// Who must decide by the rules (ADR 0003). Not taken from the match: with a wrong player there, all its members
        /// would still agree with each other.
        /// </summary>
        public static Seat DecidingSeat(MatchSnapshot state)
        {
            switch (state.State.Phase)
            {
                case Phase.Action:
                    return state.State.CurrentSeat;
                case Phase.Reaction:
                    return state.Lighthouses[state.PendingAttack!.Value.Target.Number].Owner;
                default:
                    return Seat.None;
            }
        }

        /// <summary>Every kind of a flaw possible in this state. The random numbers choose the cards and lighthouses.</summary>
        public static List<SpoiledMove> In(MatchSnapshot state, ref RandomState random)
        {
            Seat deciding = DecidingSeat(state);
            var moves = new List<SpoiledMove>();
            void Add(Flaw flaw, Move move) => moves.Add(new SpoiledMove(flaw, deciding, move));

            ILookup<bool, CardId> cards = Enumerable.Range(0, state.Cards.Count)
                .Select(number => new CardId(number))
                .ToLookup(card => state.Cards[card.Number].Location.Owner == deciding);
            CardId[] hand = cards[true].ToArray();
            CardId[] elsewhere = cards[false].ToArray();
            CardId[] oil = OfKind(state, hand, CardKind.Oil);

            LighthouseId[] all = Enumerable.Range(0, state.Lighthouses.Count).Select(number => new LighthouseId(number)).ToArray();
            LighthouseId[] dark = all.Where(id => state.Lighthouses[id.Number].Owner.IsNone).ToArray();
            LighthouseId[] lit = all.Except(dark).ToArray();
            LighthouseId[] own = lit.Where(id => state.Lighthouses[id.Number].Owner == deciding).ToArray();
            LighthouseId[] foreign = lit.Except(own).ToArray();

            bool reaction = state.State.Phase == Phase.Reaction;
            CardId any = Pick(hand.Length > 0 ? hand : elsewhere, ref random);
            for (int number = 0; number < state.PlayerCount; number++)
            {
                var seat = new Seat(number);
                if (seat != deciding)
                {
                    moves.Add(new SpoiledMove(Flaw.Sender, seat, reaction ? Move.Pass.Instance : (Move)new Move.Exchange(new[] { any })));
                }
            }

            foreach (CardKind kind in reaction ? new[] { CardKind.Shutters, CardKind.Anchor } : new[] { CardKind.Storm, CardKind.Boat, CardKind.Spyglass })
            {
                LighthouseId[] targets = kind == CardKind.Spyglass ? dark : foreign;
                if (!reaction && targets.Length == 0)
                {
                    continue;
                }

                LighthouseId target = reaction ? LighthouseId.None : Pick(targets, ref random);
                foreach (IGrouping<Zone, CardId> zone in OfKind(state, elsewhere, kind).GroupBy(card => state.Cards[card.Number].Location.Zone))
                {
                    Add(Flaw.CardFromElsewhere, Play(kind, Pick(zone.ToArray(), ref random), target));
                }

                CardId[] others = hand.Except(OfKind(state, hand, kind)).ToArray();
                if (others.Length > 0)
                {
                    Add(Flaw.CardKind, Play(kind, Pick(others, ref random), target));
                }
            }

            if (reaction)
            {
                if (hand.Length > 0)
                {
                    Add(Flaw.Phase, new Move.Exchange(new[] { any }));
                }

                return moves;
            }

            Add(Flaw.Phase, Move.Pass.Instance);
            foreach (CardId answer in OfKind(state, hand, CardKind.Shutters).Concat(OfKind(state, hand, CardKind.Anchor)))
            {
                Add(Flaw.Phase, Play(state.Rules.Card(answer).Kind, answer, LighthouseId.None));
            }

            foreach (IGrouping<Zone, CardId> zone in elsewhere.GroupBy(card => state.Cards[card.Number].Location.Zone))
            {
                Add(Flaw.CardFromElsewhere, new Move.Exchange(new[] { any, Pick(zone.ToArray(), ref random) }));
                CardId[] zoneOil = OfKind(state, zone, CardKind.Oil);
                if (dark.Length > 0 && zoneOil.Length > 0)
                {
                    Add(Flaw.CardFromElsewhere, new Move.Ignite(Pick(dark, ref random), oil.Append(Pick(zoneOil, ref random))));
                }
            }

            CardId[] notOil = hand.Except(oil).ToArray();
            if (dark.Length > 0 && notOil.Length > 0)
            {
                Add(Flaw.CardKind, new Move.Ignite(Pick(dark, ref random), oil.Append(Pick(notOil, ref random))));
            }

            if (lit.Length > 0 && oil.Length > 0)
            {
                Add(Flaw.Lighthouse, new Move.Ignite(Pick(lit, ref random), oil));
            }

            foreach (CardId attack in OfKind(state, hand, CardKind.Storm).Concat(OfKind(state, hand, CardKind.Boat)))
            {
                foreach (LighthouseId[] targets in new[] { dark, own }.Where(targets => targets.Length > 0))
                {
                    Add(Flaw.Lighthouse, Play(state.Rules.Card(attack).Kind, attack, Pick(targets, ref random)));
                }
            }

            foreach (CardId spyglass in OfKind(state, hand, CardKind.Spyglass))
            {
                if (lit.Length > 0)
                {
                    LighthouseId second = dark.Length > 0 ? Pick(dark, ref random) : LighthouseId.None;
                    Add(Flaw.Lighthouse, new Move.PlaySpyglass(spyglass, Pick(lit, ref random), second));
                }
            }

            return moves;
        }

        public static T Pick<T>(IReadOnlyList<T> items, ref RandomState random) => items[random.NextInt(items.Count)];

        private static CardId[] OfKind(MatchSnapshot state, IEnumerable<CardId> cards, CardKind kind) =>
            cards.Where(card => state.Rules.Card(card).Kind == kind).ToArray();

        private static Move Play(CardKind kind, CardId card, LighthouseId target)
        {
            switch (kind)
            {
                case CardKind.Storm:
                    return new Move.PlayStorm(card, target);
                case CardKind.Boat:
                    return new Move.PlayBoat(card, target);
                case CardKind.Spyglass:
                    return new Move.PlaySpyglass(card, target, LighthouseId.None);
                case CardKind.Shutters:
                    return new Move.PlayShutters(card);
                default:
                    return new Move.PlayAnchor(card);
            }
        }
    }
}
