using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model.Components;

namespace Lighthouses.Model
{
    /// <summary>
    /// Tells whether a match can be in the state of a snapshot: the only implementation of the core invariants
    /// (ADR 0002, ADR 0003, ADR 0007).
    /// </summary>
    public static class SnapshotValidator
    {
        /// <summary>Rejects a snapshot with problems.</summary>
        /// <exception cref="ArgumentException">The snapshot breaks an invariant; the message lists all of them.</exception>
        public static void Validate(MatchSnapshot snapshot)
        {
            IReadOnlyList<string> problems = FindProblems(snapshot);
            if (problems.Count > 0)
            {
                throw new ArgumentException("Invalid snapshot: " + string.Join(" ", problems), nameof(snapshot));
            }
        }

        /// <summary>
        /// Every broken invariant, empty for a valid snapshot. When the lists, ids or enums themselves are wrong, only
        /// that is reported: the other checks rely on them.
        /// </summary>
        public static IReadOnlyList<string> FindProblems(MatchSnapshot snapshot)
        {
            if (snapshot is null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var problems = new List<string>();
            CheckStructure(snapshot, problems);
            if (problems.Count > 0)
            {
                return problems;
            }

            CheckHeader(snapshot, problems);
            CheckLighthouses(snapshot, problems);
            CheckCardOrder(snapshot, problems);
            CheckHands(snapshot, problems);
            CheckCardKnowledge(snapshot, problems);
            CheckAttack(snapshot, problems);
            CheckOutcome(snapshot, problems);
            return problems;
        }

        private static void CheckStructure(MatchSnapshot snapshot, List<string> problems)
        {
            RulesConfig rules = snapshot.Rules;
            if (!rules.SupportsPlayerCount(snapshot.PlayerCount))
            {
                problems.Add("The rules do not allow " + snapshot.PlayerCount + " players.");
            }

            if (snapshot.Lighthouses.Count != rules.CellCount)
            {
                problems.Add("The grid has " + rules.CellCount + " cells, not " + snapshot.Lighthouses.Count + ".");
            }

            if (snapshot.Cards.Count != rules.Cards.Count)
            {
                problems.Add("The deck has " + rules.Cards.Count + " cards, not " + snapshot.Cards.Count + ".");
            }

            if (!Enum.IsDefined(typeof(Phase), snapshot.State.Phase))
            {
                problems.Add("Unknown phase: " + snapshot.State.Phase + ".");
            }

            if (!IsPlayer(snapshot, snapshot.State.CurrentSeat))
            {
                problems.Add("The current seat is not in the match: " + snapshot.State.CurrentSeat + ".");
            }

            for (int i = 0; i < snapshot.Lighthouses.Count; i++)
            {
                LighthouseSnapshot lighthouse = snapshot.Lighthouses[i];
                if (lighthouse.Keeper.IsNone || lighthouse.Keeper.Number >= rules.Keepers.Count)
                {
                    problems.Add("Lighthouse " + i + " has a keeper outside the rules: " + lighthouse.Keeper + ".");
                }

                if (!lighthouse.Owner.IsNone && !IsPlayer(snapshot, lighthouse.Owner))
                {
                    problems.Add("The owner of lighthouse " + i + " is not in the match: " + lighthouse.Owner + ".");
                }
            }

            for (int i = 0; i < snapshot.Cards.Count; i++)
            {
                CardLocation location = snapshot.Cards[i].Location;
                if (!Enum.IsDefined(typeof(Zone), location.Zone))
                {
                    problems.Add("Card " + i + " is in an unknown zone: " + location.Zone + ".");
                }
                else if (location.Zone == Zone.Hand ? !IsPlayer(snapshot, location.Owner) : !location.Owner.IsNone)
                {
                    problems.Add("Card " + i + " in " + location.Zone + " has a wrong owner: " + location.Owner + ".");
                }
            }

            if (snapshot.PendingAttack is PendingAttack attack)
            {
                if (attack.Card.IsNone || attack.Card.Number >= rules.Cards.Count)
                {
                    problems.Add("The attack card is outside the deck: " + attack.Card + ".");
                }

                if (attack.Target.IsNone || attack.Target.Number >= rules.CellCount)
                {
                    problems.Add("The attack target is outside the grid: " + attack.Target + ".");
                }

                if (!IsPlayer(snapshot, attack.Attacker))
                {
                    problems.Add("The attacker is not in the match: " + attack.Attacker + ".");
                }
            }
        }

        private static void CheckHeader(MatchSnapshot snapshot, List<string> problems)
        {
            RulesConfig rules = snapshot.Rules;
            if (snapshot.RulesVersion != rules.Version)
            {
                problems.Add("The rules have version " + rules.Version + ", not " + snapshot.RulesVersion + ".");
            }

            RandomState random = snapshot.Random;
            if ((random.S0 | random.S1 | random.S2 | random.S3) == 0)
            {
                problems.Add("The random state is all zero.");
            }

            if (!IsTurnNumberValid(snapshot))
            {
                problems.Add("The turn number must be 0 to " + rules.MaxTurns + ", not " + snapshot.State.TurnNumber + ".");
            }
        }

        private static void CheckLighthouses(MatchSnapshot snapshot, List<string> problems)
        {
            var cellByKeeper = new Dictionary<KeeperId, int>();
            for (int i = 0; i < snapshot.Lighthouses.Count; i++)
            {
                KeeperId keeper = snapshot.Lighthouses[i].Keeper;
                if (cellByKeeper.TryGetValue(keeper, out int cell))
                {
                    problems.Add(keeper + " is on lighthouses " + cell + " and " + i + ".");
                }
                else
                {
                    cellByKeeper.Add(keeper, i);
                }
            }

            // In ulong, because a grid of 32 cells takes every bit of the mask.
            uint grid = (uint)((1ul << snapshot.Rules.CellCount) - 1);
            uint known = snapshot.PublicKnowledge.CellMask;
            if ((known & ~grid) != 0)
            {
                problems.Add("Everybody knows lighthouses outside the grid: " + Hex(known) + ".");
            }

            for (int i = 0; i < snapshot.PlayerCount; i++)
            {
                uint mask = snapshot.Players[i].CellMask;
                if ((mask & ~grid) != 0)
                {
                    problems.Add(new Seat(i) + " knows lighthouses outside the grid: " + Hex(mask) + ".");
                }

                uint missed = known & grid & ~mask;
                if (missed != 0)
                {
                    problems.Add(new Seat(i) + " does not know lighthouses that everybody knows: " + Hex(missed) + ".");
                }
            }
        }

        private static void CheckCardOrder(MatchSnapshot snapshot, List<string> problems)
        {
            var cardByPosition = new Dictionary<int, int>();
            for (int i = 0; i < snapshot.Cards.Count; i++)
            {
                int position = snapshot.Cards[i].Location.Position;
                if (position < 0 || position >= snapshot.State.NextPosition)
                {
                    problems.Add("Card " + i + " has position " + position + ", which was never handed out: the next one is " + snapshot.State.NextPosition + ".");
                }

                if (cardByPosition.TryGetValue(position, out int card))
                {
                    problems.Add("Cards " + card + " and " + i + " have the same position " + position + ".");
                }
                else
                {
                    cardByPosition.Add(position, i);
                }
            }
        }

        private static void CheckHands(MatchSnapshot snapshot, List<string> problems)
        {
            for (int i = 0; i < snapshot.PlayerCount; i++)
            {
                var seat = new Seat(i);
                int size = snapshot.Cards.Count(card => card.Location.Owner == seat);
                if (size > snapshot.Rules.HandSize)
                {
                    problems.Add(seat + " holds " + size + " cards, more than " + snapshot.Rules.HandSize + ".");
                }
            }
        }

        private static void CheckCardKnowledge(MatchSnapshot snapshot, List<string> problems)
        {
            Viewer[] viewers = Enumerable.Range(0, snapshot.PlayerCount)
                .Select(number => Viewer.Player(new Seat(number)))
                .Append(Viewer.Spectator)
                .ToArray();

            // Where a card hidden from the viewer can be: everywhere but the discard pile and their own hand.
            var hiddenPlaces = new CardPlaces[viewers.Length];
            var used = default(CardKnowledge);
            for (int i = 0; i < viewers.Length; i++)
            {
                hiddenPlaces[i] = CardPlaces.Deck;
                for (int number = 0; number < snapshot.PlayerCount; number++)
                {
                    var seat = new Seat(number);
                    if (!viewers[i].SeesSecretsOf(seat))
                    {
                        hiddenPlaces[i] |= CardKnowledge.PlaceOf(Zone.Hand, seat);
                    }
                }

                used = used.With(viewers[i], (CardPlaces)byte.MaxValue);
            }

            for (int i = 0; i < snapshot.Cards.Count; i++)
            {
                CardSnapshot card = snapshot.Cards[i];
                if ((card.Knowledge.Masks & ~used.Masks) != 0)
                {
                    problems.Add("Card " + i + " has knowledge of viewers who are not in the match.");
                }

                CardPlaces place = CardKnowledge.PlaceOf(card.Location.Zone, card.Location.Owner);
                for (int j = 0; j < viewers.Length; j++)
                {
                    CardPlaces known = card.Knowledge.For(viewers[j]);
                    bool visible = card.Location.Zone == Zone.DiscardPile || viewers[j].SeesSecretsOf(card.Location.Owner);
                    if (visible && known != place)
                    {
                        problems.Add(viewers[j] + " sees card " + i + " in " + place + ", but the mask says " + known + ".");
                    }
                    else if (!visible && (known & place) == 0)
                    {
                        problems.Add("The mask of " + viewers[j] + " for card " + i + " misses its place " + place + ": " + known + ".");
                    }
                    else if (!visible && (known & ~hiddenPlaces[j]) != 0)
                    {
                        problems.Add("The mask of " + viewers[j] + " for hidden card " + i + " has impossible places: " + (known & ~hiddenPlaces[j]) + ".");
                    }
                }
            }
        }

        private static void CheckAttack(MatchSnapshot snapshot, List<string> problems)
        {
            bool reaction = snapshot.State.Phase == Phase.Reaction;
            if (reaction != snapshot.PendingAttack.HasValue)
            {
                problems.Add(reaction ? "The reaction phase has no attack." : "There is an attack in the phase " + snapshot.State.Phase + ".");
            }

            if (!reaction || !(snapshot.PendingAttack is PendingAttack attack))
            {
                return;
            }

            CardKind kind = snapshot.Rules.Card(attack.Card).Kind;
            if (kind != CardKind.Storm && kind != CardKind.Boat)
            {
                problems.Add("The attack is played with " + kind + ".");
            }

            Zone zone = snapshot.Cards[attack.Card.Number].Location.Zone;
            if (zone != Zone.DiscardPile)
            {
                problems.Add("The attack card must be in the discard pile, not in " + zone + ".");
            }

            if (attack.Attacker != snapshot.State.CurrentSeat)
            {
                problems.Add("The attacker is " + attack.Attacker + ", but it is the turn of " + snapshot.State.CurrentSeat + ".");
            }

            Seat defender = snapshot.Lighthouses[attack.Target.Number].Owner;
            if (defender.IsNone)
            {
                problems.Add("The attacked lighthouse is dark: " + attack.Target + ".");
            }
            else if (defender == attack.Attacker)
            {
                problems.Add("The attacked lighthouse belongs to the attacker: " + attack.Target + ".");
            }
        }

        private static void CheckOutcome(MatchSnapshot snapshot, List<string> problems)
        {
            bool ended = snapshot.State.Phase == Phase.Ended;
            if (ended != snapshot.Result.HasValue)
            {
                problems.Add(ended ? "The ended match has no result." : "There is a result in the phase " + snapshot.State.Phase + ".");
            }

            if (!IsTurnNumberValid(snapshot))
            {
                return;
            }

            MatchOutcome? outcome;
            try
            {
                ScoringCell[] cells = snapshot.Lighthouses
                    .Select(lighthouse => new ScoringCell(lighthouse.Owner, lighthouse.Keeper))
                    .ToArray();
                outcome = MatchOutcome.Determine(snapshot.Rules, snapshot.PlayerCount, cells, snapshot.State.TurnNumber);
            }
            catch (OverflowException)
            {
                problems.Add("The points are too large to add up.");
                return;
            }

            if (!ended)
            {
                if (outcome != null)
                {
                    problems.Add("The match must have ended: " + outcome + ".");
                }
            }
            else if (outcome == null)
            {
                problems.Add("The match has ended, but no end condition is met.");
            }
            else if (snapshot.Result is MatchResult result)
            {
                MatchResult expected = outcome.ToResult();
                if (result.Reason != expected.Reason || result.WinnerMask != expected.WinnerMask)
                {
                    problems.Add("The result is " + Describe(result) + " instead of " + Describe(expected) + ".");
                }
            }
        }

        private static bool IsPlayer(MatchSnapshot snapshot, Seat seat) => !seat.IsNone && seat.Number < snapshot.PlayerCount;

        private static bool IsTurnNumberValid(MatchSnapshot snapshot) =>
            snapshot.State.TurnNumber >= 0 && snapshot.State.TurnNumber <= snapshot.Rules.MaxTurns;

        private static string Describe(MatchResult result) => result.Reason + " with winners " + Hex(result.WinnerMask);

        private static string Hex(uint mask) => "0x" + mask.ToString("x");
    }
}
