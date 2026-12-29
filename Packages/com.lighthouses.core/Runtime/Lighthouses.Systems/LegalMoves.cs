using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>
    /// The only implementation of the rules of legality (ADR 0003, ADR 0004). A move is legal when its canonical
    /// representative is in the generated list.
    /// </summary>
    /// <remarks>
    /// Cards of the same kind and oil value are interchangeable. The canonical move uses those that came to the hand
    /// first, so moves with the same meaning appear in the list once.
    /// </remarks>
    internal static class LegalMoves
    {
        /// <summary>Who decides now; <c>None</c> when the match has ended.</summary>
        public static Seat DecidingSeat(MatchWorld world)
        {
            MatchState state = world.World.Get<MatchState>(world.Match);
            switch (state.Phase)
            {
                case Phase.Action:
                    return state.CurrentSeat;
                case Phase.Reaction:
                    return Owner(world, world.World.Get<PendingAttack>(world.Match).Target);
                case Phase.Ended:
                    return Seat.None;
                default:
                    throw new InvalidOperationException("Unknown phase: " + state.Phase + ".");
            }
        }

        /// <summary>
        /// The canonical legal moves of the deciding player, ordered by kind, then by lighthouses, then by cards. The
        /// index of a move is the action label for a model, so the order is a part of the contract.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The player must act but has no cards. Only a state before the deal is like that, and no move leads out of it.
        /// </exception>
        public static List<Move> Generate(MatchWorld world)
        {
            var moves = new List<Move>();
            switch (world.World.Get<MatchState>(world.Match).Phase)
            {
                case Phase.Action:
                    AddActions(world, moves);
                    break;
                case Phase.Reaction:
                    AddReactions(world, moves);
                    break;
            }

            return moves;
        }

        /// <summary>
        /// The index of the canonical representative of the move, or -1 for an illegal move, including any move of a
        /// player who does not decide now.
        /// </summary>
        /// <param name="world">The match.</param>
        /// <param name="legalMoves">The result of <see cref="Generate"/> for the current state.</param>
        /// <param name="seat">Who sent the move.</param>
        /// <param name="move">Any move, not only a canonical one.</param>
        public static int IndexOf(MatchWorld world, List<Move> legalMoves, Seat seat, Move move)
        {
            if (seat.IsNone || seat != DecidingSeat(world))
            {
                return -1;
            }

            Move? canonical = Canonicalize(world, CardZones.Hand(world, seat), move);
            return canonical is null ? -1 : legalMoves.IndexOf(canonical);
        }

        private static void AddActions(MatchWorld world, List<Move> moves)
        {
            Seat seat = DecidingSeat(world);
            List<CardId> hand = CardZones.Hand(world, seat);
            if (hand.Count == 0)
            {
                throw new InvalidOperationException(seat + " must act but has no cards.");
            }

            List<CardId[]> sets = CanonicalSets(world.Rules, hand);
            LighthouseId[] all = Enumerable.Range(0, world.Rules.CellCount).Select(number => new LighthouseId(number)).ToArray();
            LighthouseId[] dark = all.Where(id => Owner(world, id).IsNone).ToArray();
            LighthouseId[] targets = all.Where(id => !Owner(world, id).IsNone && Owner(world, id) != seat).ToArray();

            (CardId[] Cards, long Value)[] oil = sets
                .Where(set => set.All(card => world.Rules.Card(card).Kind == CardKind.Oil))
                .Select(set => (set, set.Sum(card => (long)world.Rules.Card(card).OilValue)))
                .ToArray();
            foreach (LighthouseId lighthouse in dark)
            {
                KeeperId keeper = world.World.Get<Lighthouse>(world.Find(lighthouse)).Keeper;
                int cost = world.Rules.IgnitionCost(world.Rules.Keeper(keeper).Height);
                moves.AddRange(oil.Where(set => set.Value >= cost).Select(set => new Move.Ignite(lighthouse, set.Cards)));
            }

            if (FirstOf(world.Rules, hand, CardKind.Storm) is CardId storm)
            {
                moves.AddRange(targets.Select(target => new Move.PlayStorm(storm, target)));
            }

            if (FirstOf(world.Rules, hand, CardKind.Boat) is CardId boat)
            {
                moves.AddRange(targets.Select(target => new Move.PlayBoat(boat, target)));
            }

            if (FirstOf(world.Rules, hand, CardKind.Spyglass) is CardId spyglass)
            {
                AddSpyglass(spyglass, dark, moves);
            }

            moves.AddRange(sets.Select(set => new Move.Exchange(set)));
        }

        /// <summary>Every pair of dark lighthouses once, or the only one left.</summary>
        private static void AddSpyglass(CardId card, LighthouseId[] dark, List<Move> moves)
        {
            if (dark.Length == 1)
            {
                moves.Add(new Move.PlaySpyglass(card, dark[0], LighthouseId.None));
            }

            for (int i = 0; i < dark.Length; i++)
            {
                for (int j = i + 1; j < dark.Length; j++)
                {
                    moves.Add(new Move.PlaySpyglass(card, dark[i], dark[j]));
                }
            }
        }

        private static void AddReactions(MatchWorld world, List<Move> moves)
        {
            List<CardId> hand = CardZones.Hand(world, DecidingSeat(world));
            CardKind attack = world.Rules.Card(world.World.Get<PendingAttack>(world.Match).Card).Kind;
            if (attack == CardKind.Storm && FirstOf(world.Rules, hand, CardKind.Shutters) is CardId shutters)
            {
                moves.Add(new Move.PlayShutters(shutters));
            }

            if (attack == CardKind.Boat && FirstOf(world.Rules, hand, CardKind.Anchor) is CardId anchor)
            {
                moves.Add(new Move.PlayAnchor(anchor));
            }

            moves.Add(Move.Pass.Instance);
        }

        /// <summary>
        /// Every different set of cards, as ids in ascending order. The sets are compared card by card, and a set that
        /// is the beginning of another one comes first.
        /// </summary>
        private static List<CardId[]> CanonicalSets(RulesConfig rules, List<CardId> hand)
        {
            // A set is canonical when each of its cards comes with the previous card of the same kind and value.
            int[] previous = hand.Select((card, i) => hand.FindLastIndex(i, i + 1, other => other != card && IsSame(rules, other, card))).ToArray();
            var sets = new List<CardId[]>();
            for (int mask = 1; mask < 1 << hand.Count; mask++)
            {
                int[] chosen = Enumerable.Range(0, hand.Count).Where(i => (mask & (1 << i)) != 0).ToArray();
                if (chosen.All(i => previous[i] < 0 || (mask & (1 << previous[i])) != 0))
                {
                    sets.Add(chosen.Select(i => hand[i]).OrderBy(card => card).ToArray());
                }
            }

            sets.Sort(Compare);
            return sets;
        }

        private static int Compare(CardId[] left, CardId[] right)
        {
            for (int i = 0; i < left.Length && i < right.Length; i++)
            {
                int order = left[i].CompareTo(right[i]);
                if (order != 0)
                {
                    return order;
                }
            }

            return left.Length.CompareTo(right.Length);
        }

        /// <summary>The same move with the canonical cards, or <c>null</c> when a card is not in the hand.</summary>
        private static Move? Canonicalize(MatchWorld world, List<CardId> hand, Move move)
        {
            IReadOnlyList<CardId> cards = CardsOf(move);
            if (!cards.All(hand.Contains))
            {
                return null;
            }

            CardId[] canonical = cards
                .GroupBy(card => (world.Rules.Card(card).Kind, world.Rules.Card(card).OilValue))
                .SelectMany(group => hand.Where(card => IsSame(world.Rules, card, group.First())).Take(group.Count()))
                .ToArray();
            switch (move)
            {
                case Move.Ignite ignite:
                    return new Move.Ignite(ignite.Lighthouse, canonical);
                case Move.PlayStorm storm:
                    return new Move.PlayStorm(canonical[0], storm.Lighthouse);
                case Move.PlayBoat boat:
                    return new Move.PlayBoat(canonical[0], boat.Lighthouse);
                case Move.PlaySpyglass spyglass:
                    return new Move.PlaySpyglass(canonical[0], spyglass.First, spyglass.Second);
                case Move.Exchange _:
                    return new Move.Exchange(canonical);
                case Move.PlayShutters _:
                    return new Move.PlayShutters(canonical[0]);
                case Move.PlayAnchor _:
                    return new Move.PlayAnchor(canonical[0]);
                default:
                    return move;
            }
        }

        private static IReadOnlyList<CardId> CardsOf(Move move)
        {
            switch (move)
            {
                case Move.Ignite ignite:
                    return ignite.Cards;
                case Move.PlayStorm storm:
                    return new[] { storm.Card };
                case Move.PlayBoat boat:
                    return new[] { boat.Card };
                case Move.PlaySpyglass spyglass:
                    return new[] { spyglass.Card };
                case Move.Exchange exchange:
                    return exchange.Cards;
                case Move.PlayShutters shutters:
                    return new[] { shutters.Card };
                case Move.PlayAnchor anchor:
                    return new[] { anchor.Card };
                case Move.Pass _:
                    return Array.Empty<CardId>();
                default:
                    throw new ArgumentException("Unknown move: " + move + ".", nameof(move));
            }
        }

        private static Seat Owner(MatchWorld world, LighthouseId id) =>
            world.World.Has<Lit>(world.Find(id)) ? world.World.Get<Lit>(world.Find(id)).Owner : Seat.None;

        private static CardId? FirstOf(RulesConfig rules, List<CardId> hand, CardKind kind)
        {
            int index = hand.FindIndex(card => rules.Card(card).Kind == kind);
            return index < 0 ? (CardId?)null : hand[index];
        }

        private static bool IsSame(RulesConfig rules, CardId left, CardId right) =>
            rules.Card(left).Kind == rules.Card(right).Kind && rules.Card(left).OilValue == rules.Card(right).OilValue;
    }
}
