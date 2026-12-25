using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model.Components;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    public class SnapshotValidatorTests
    {
        private static readonly Seat _first = new Seat(0);
        private static readonly Seat _second = new Seat(1);
        private static readonly Seat _outsider = new Seat(2);

        private static readonly Dictionary<string, Func<SnapshotDraft>> _valid = new Dictionary<string, Func<SnapshotDraft>>
        {
            ["after the setup"] = () => new SnapshotDraft(),
            ["3 players"] = () => new SnapshotDraft(3),
            ["4 players"] = () => new SnapshotDraft(4),
            ["reaction"] = () => SnapshotDraft.Reaction(),
            ["ended"] = SnapshotDraft.Ended,
            ["ended by the turn limit"] = () => Change(new SnapshotDraft(), draft =>
            {
                draft.State.TurnNumber = 100;
                draft.State.Phase = Phase.Ended;
                draft.Result = new MatchResult(EndReason.TurnLimit, 0b11);
            }),
            ["the last turn is being played"] = () => Change(new SnapshotDraft(), draft => draft.State.TurnNumber = 99),
            ["known lighthouses"] = () => Change(new SnapshotDraft(), draft =>
            {
                draft.PublicKnowledge.CellMask = 0b0001;
                draft.Players[0] = new KnownLighthouses(0b0011);
                draft.Players[1] = new KnownLighthouses(0b0001);
            }),
            ["exact knowledge of a hidden card"] = () =>
                Change(new SnapshotDraft(), draft => draft.SetPlaces(0, Viewer.Player(_second), CardPlaces.HandOfSeat0)),
        };

        // Each case breaks one thing in a valid snapshot; the text is a part of the only expected problem.
        private static readonly Dictionary<string, (Func<SnapshotDraft> Draft, Action<SnapshotDraft> Break)> _broken =
            new Dictionary<string, (Func<SnapshotDraft>, Action<SnapshotDraft>)>
            {
                // Structure.
                ["do not allow 5 players"] = (() => new SnapshotDraft(), draft => draft.Players.AddRange(new KnownLighthouses[3])),
                ["The grid has 12 cells, not 11"] = (() => new SnapshotDraft(), draft => draft.Lighthouses.RemoveAt(11)),
                ["The deck has 60 cards, not 59"] = (() => new SnapshotDraft(), draft => draft.Cards.RemoveAt(59)),
                ["Unknown phase: 7"] = (() => new SnapshotDraft(), draft => draft.State.Phase = (Phase)7),
                ["The current seat is not in the match: Seat None"] = (() => new SnapshotDraft(), draft => draft.State.CurrentSeat = Seat.None),
                ["The current seat is not in the match: Seat 2"] = (() => new SnapshotDraft(), draft => draft.State.CurrentSeat = _outsider),
                ["Lighthouse 5 has a keeper outside the rules: Keeper None"] = (() => new SnapshotDraft(), draft => draft.Lighthouses[5] = new LighthouseSnapshot(KeeperId.None, Seat.None)),
                ["Lighthouse 5 has a keeper outside the rules: Keeper 12"] = (() => new SnapshotDraft(), draft => draft.Lighthouses[5] = new LighthouseSnapshot(new KeeperId(12), Seat.None)),
                ["The owner of lighthouse 5 is not in the match: Seat 2"] = (() => new SnapshotDraft(), draft => draft.Light(5, 2)),
                ["Card 20 is in an unknown zone: 9"] = (() => new SnapshotDraft(), draft => draft.SetLocation(20, (Zone)9, Seat.None, 20)),
                ["Card 20 in Deck has a wrong owner: Seat 0"] = (() => new SnapshotDraft(), draft => draft.SetLocation(20, Zone.Deck, _first, 20)),
                ["Card 20 in DiscardPile has a wrong owner: Seat 0"] = (() => new SnapshotDraft(), draft => draft.SetLocation(20, Zone.DiscardPile, _first, 20)),
                ["Card 0 in Hand has a wrong owner: Seat None"] = (() => new SnapshotDraft(), draft => draft.SetLocation(0, Zone.Hand, Seat.None, 0)),
                ["Card 0 in Hand has a wrong owner: Seat 2"] = (() => new SnapshotDraft(), draft => draft.SetLocation(0, Zone.Hand, _outsider, 0)),
                ["The attack card is outside the deck: Card None"] = (() => SnapshotDraft.Reaction(), draft => draft.PendingAttack = Attack(CardId.None, 3, _first)),
                ["The attack card is outside the deck: Card 60"] = (() => SnapshotDraft.Reaction(), draft => draft.PendingAttack = Attack(new CardId(60), 3, _first)),
                ["The attack target is outside the grid: Lighthouse None"] = (() => SnapshotDraft.Reaction(), draft => draft.PendingAttack = new PendingAttack(new CardId(40), LighthouseId.None, _first)),
                ["The attack target is outside the grid: Lighthouse 12"] = (() => SnapshotDraft.Reaction(), draft => draft.PendingAttack = Attack(new CardId(40), 12, _first)),
                ["The attacker is not in the match: Seat None"] = (() => SnapshotDraft.Reaction(), draft => draft.PendingAttack = Attack(new CardId(40), 3, Seat.None)),
                ["The attacker is not in the match: Seat 2"] = (() => SnapshotDraft.Reaction(), draft => draft.PendingAttack = Attack(new CardId(40), 3, _outsider)),

                // Header and match state.
                ["not 0123"] = (() => new SnapshotDraft(), draft => draft.RulesVersion = "0123"),
                ["The random state is all zero"] = (() => new SnapshotDraft(), draft => draft.Random = default),
                ["The turn number must be 0 to 100, not -1"] = (() => new SnapshotDraft(), draft => draft.State.TurnNumber = -1),
                ["The turn number must be 0 to 100, not 101"] = (() => new SnapshotDraft(), draft => draft.State.TurnNumber = 101),

                // Lighthouses.
                ["Keeper 4 is on lighthouses 4 and 5"] = (() => new SnapshotDraft(), draft => draft.Lighthouses[5] = draft.Lighthouses[4]),
                ["Everybody knows lighthouses outside the grid: 0x1000"] = (() => new SnapshotDraft(), draft => draft.PublicKnowledge.CellMask = 1 << 12),
                ["Seat 1 knows lighthouses outside the grid: 0x1000"] = (() => new SnapshotDraft(), draft => draft.Players[1] = new KnownLighthouses(1 << 12)),
                ["Seat 1 does not know lighthouses that everybody knows: 0x4"] = (() => new SnapshotDraft(), draft =>
                {
                    draft.PublicKnowledge.CellMask = 0b0101;
                    draft.Players[0] = new KnownLighthouses(0b0111);
                    draft.Players[1] = new KnownLighthouses(0b0011);
                }
                ),

                // Cards.
                ["Cards 20 and 21 have the same position 20"] = (() => new SnapshotDraft(), draft => draft.Locate(21, Zone.Deck, Seat.None, 20)),
                ["Card 20 has position -1"] = (() => new SnapshotDraft(), draft => draft.Locate(20, Zone.Deck, Seat.None, -1)),
                ["Card 59 has position 59"] = (() => new SnapshotDraft(), draft => draft.State.NextPosition = 59),
                ["Seat 1 holds 6 cards, more than 5"] = (() => new SnapshotDraft(), draft => draft.Locate(20, Zone.Hand, _second, 20)),

                // Card knowledge: card 0 is in the hand of seat 0, card 20 in the deck.
                ["Player (Seat 0) sees card 0 in HandOfSeat0, but the mask says Deck, HandOfSeat0"] = (() => new SnapshotDraft(), draft =>
                    draft.SetPlaces(0, Viewer.Player(_first), CardPlaces.Deck | CardPlaces.HandOfSeat0)),
                ["Spectator sees card 40 in DiscardPile, but the mask says Deck"] = (() => SnapshotDraft.Reaction(), draft =>
                    draft.SetPlaces(40, Viewer.Spectator, CardPlaces.Deck)),
                ["The mask of Player (Seat 1) for card 0 misses its place HandOfSeat0: Deck"] = (() => new SnapshotDraft(), draft =>
                    draft.SetPlaces(0, Viewer.Player(_second), CardPlaces.Deck)),
                ["The mask of Spectator for card 20 misses its place Deck: Nowhere"] = (() => new SnapshotDraft(), draft =>
                    draft.SetPlaces(20, Viewer.Spectator, CardPlaces.Nowhere)),
                ["for hidden card 20 has impossible places: DiscardPile"] = (() => new SnapshotDraft(), draft =>
                    draft.SetPlaces(20, Viewer.Spectator, CardPlaces.Deck | CardPlaces.DiscardPile)),
                ["for hidden card 20 has impossible places: HandOfSeat0"] = (() => new SnapshotDraft(), draft =>
                    draft.SetPlaces(20, Viewer.Player(_first), CardPlaces.Deck | CardPlaces.HandOfSeat0)),
                ["for hidden card 20 has impossible places: HandOfSeat2"] = (() => new SnapshotDraft(), draft =>
                    draft.SetPlaces(20, Viewer.Player(_first), CardPlaces.Deck | CardPlaces.HandOfSeat2)),
                ["Card 20 has knowledge of viewers"] = (() => new SnapshotDraft(), draft => draft.SetPlaces(20, Viewer.Player(_outsider), CardPlaces.Deck)),
                ["Card 21 has knowledge of viewers"] = (() => new SnapshotDraft(), draft => draft.SetMasks(21, draft.Cards[21].Knowledge.Masks | (1ul << 56))),

                // Attack.
                ["The reaction phase has no attack"] = (() => SnapshotDraft.Reaction(), draft => draft.PendingAttack = null),
                ["There is an attack in the phase Action"] = (() => SnapshotDraft.Reaction(), draft => draft.State.Phase = Phase.Action),
                ["The attack is played with Shutters"] = (() => SnapshotDraft.Reaction(), draft =>
                {
                    draft.Locate(44, Zone.DiscardPile, Seat.None, 44);
                    draft.PendingAttack = Attack(new CardId(44), 3, _first);
                }
                ),
                ["The attack card must be in the discard pile, not in Deck"] = (() => SnapshotDraft.Reaction(), draft => draft.Locate(40, Zone.Deck, Seat.None, 40)),
                ["The attacker is Seat 2, but it is the turn of Seat 0"] = (() => SnapshotDraft.Reaction(3), draft => draft.PendingAttack = Attack(new CardId(40), 3, _outsider)),
                ["The attacked lighthouse is dark: Lighthouse 4"] = (() => SnapshotDraft.Reaction(), draft => draft.PendingAttack = Attack(new CardId(40), 4, _first)),
                ["The attacked lighthouse belongs to the attacker: Lighthouse 3"] = (() => SnapshotDraft.Reaction(), draft => draft.Light(3, 0)),

                // Outcome.
                ["The ended match has no result"] = (SnapshotDraft.Ended, draft => draft.Result = null),
                ["There is a result in the phase Action"] = (() => new SnapshotDraft(), draft => draft.Result = new MatchResult(EndReason.AllLit, 0b01)),
                ["The match has ended, but no end condition is met"] = (SnapshotDraft.Ended, draft => draft.Lighthouses[0] = new LighthouseSnapshot(new KeeperId(0), Seat.None)),
                ["The result is AllLit with winners 0x1 instead of LighthouseCount with winners 0x1"] = (SnapshotDraft.Ended, draft => draft.Result = new MatchResult(EndReason.AllLit, 0b01)),
                ["The result is LighthouseCount with winners 0x3 instead of LighthouseCount with winners 0x1"] = (SnapshotDraft.Ended, draft => draft.Result = new MatchResult(EndReason.LighthouseCount, 0b11)),
                ["The match must have ended: LighthouseCount, won by Seat 0"] = (() => new SnapshotDraft(), draft => draft.LightAll(0, 0, 1, 2, 3, 4)),
                ["The match must have ended: LighthouseCount, won by Seat 1"] = (() => SnapshotDraft.Reaction(), draft => draft.LightAll(1, 0, 1, 2, 3, 4)),
                ["The match must have ended: TurnLimit"] = (() => new SnapshotDraft(), draft => draft.State.TurnNumber = 100),
                ["The points are too large to add up"] = (() => new SnapshotDraft(), draft =>
                {
                    draft.Rules = RulesWithNeighborBonus(int.MaxValue);
                    draft.RulesVersion = draft.Rules.Version;
                    draft.LightAll(0, 0, 1);
                }
                ),
            };

        private static IEnumerable<string> ValidCases => _valid.Keys;

        private static IEnumerable<string> BrokenCases => _broken.Keys;

        [TestCaseSource(nameof(ValidCases))]
        public void ValidSnapshot_HasNoProblems(string name)
        {
            MatchSnapshot snapshot = _valid[name]().Build();

            Assert.That(SnapshotValidator.FindProblems(snapshot), Is.Empty);
            Assert.DoesNotThrow(() => SnapshotValidator.Validate(snapshot));
        }

        [TestCaseSource(nameof(BrokenCases))]
        public void BrokenSnapshot_HasExactlyThisProblem(string expected)
        {
            (Func<SnapshotDraft> create, Action<SnapshotDraft> breakIt) = _broken[expected];
            SnapshotDraft draft = create();
            Assert.That(SnapshotValidator.FindProblems(draft.Build()), Is.Empty, "The snapshot must be valid before it is broken.");
            breakIt(draft);

            IReadOnlyList<string> problems = SnapshotValidator.FindProblems(draft.Build());

            Assert.That(problems.Count, Is.EqualTo(1), string.Join(" ", problems));
            Assert.That(problems[0], Does.Contain(expected));
        }

        [Test]
        public void SeveralProblems_AreAllReported()
        {
            var draft = new SnapshotDraft { Random = default, RulesVersion = "0123" };
            draft.State.TurnNumber = -1;
            MatchSnapshot snapshot = draft.Build();

            Assert.That(SnapshotValidator.FindProblems(snapshot).Count, Is.EqualTo(3));
            ArgumentException? exception = Assert.Throws<ArgumentException>(() => SnapshotValidator.Validate(snapshot));
            Assert.That(exception!.Message, Does.Contain("random state").And.Contain("0123").And.Contain("turn number"));
        }

        [Test]
        public void Grid_OfThirtyTwoCells_UsesEveryBit()
        {
            RulesConfig standard = RulesConfig.Standard;
            KeeperRule[] keepers = Enumerable.Repeat(standard.Keepers[0], 32).ToArray();
            var rules = new RulesConfig(
                8, 4, keepers, 5, 8, standard.Deck, standard.HandSize, standard.WinThresholds, 1, 3, 3, 100);
            var draft = new SnapshotDraft
            {
                Rules = rules,
                RulesVersion = rules.Version,
                PublicKnowledge = new KnownLighthouses(uint.MaxValue),
                Players = new List<KnownLighthouses> { new KnownLighthouses(uint.MaxValue), new KnownLighthouses(uint.MaxValue) },
                Lighthouses = Enumerable.Range(0, 32).Select(number => new LighthouseSnapshot(new KeeperId(number), Seat.None)).ToList(),
            };

            Assert.That(SnapshotValidator.FindProblems(draft.Build()), Is.Empty);
        }

        [Test]
        public void Null_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => SnapshotValidator.FindProblems(null!));
            Assert.Throws<ArgumentNullException>(() => SnapshotValidator.Validate(null!));
        }

        private static SnapshotDraft Change(SnapshotDraft draft, Action<SnapshotDraft> change)
        {
            change(draft);
            return draft;
        }

        private static PendingAttack Attack(CardId card, int target, Seat attacker) =>
            new PendingAttack(card, new LighthouseId(target), attacker);

        private static RulesConfig RulesWithNeighborBonus(int bonus)
        {
            RulesConfig standard = RulesConfig.Standard;
            return new RulesConfig(
                standard.GridWidth,
                standard.GridHeight,
                standard.Keepers,
                standard.IgnitionCost(Height.Low),
                standard.IgnitionCost(Height.Tall),
                standard.Deck,
                standard.HandSize,
                standard.WinThresholds,
                bonus,
                standard.CrewSize,
                standard.CrewBonus,
                standard.MaxTurns);
        }
    }
}
