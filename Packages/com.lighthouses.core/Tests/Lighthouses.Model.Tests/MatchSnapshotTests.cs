using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model.Components;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    public class MatchSnapshotTests
    {
        private static readonly Dictionary<string, Action<SnapshotDraft>> _changes = new Dictionary<string, Action<SnapshotDraft>>
        {
            ["rules version"] = draft => draft.RulesVersion = "0123",
            ["current seat"] = draft => draft.State.CurrentSeat = new Seat(1),
            ["turn number"] = draft => draft.State.TurnNumber++,
            ["next position"] = draft => draft.State.NextPosition++,
            ["phase"] = draft => draft.State.Phase = Phase.Ended,
            ["random state, first word"] = draft => draft.Random.S0++,
            ["random state, last word"] = draft => draft.Random.S3++,
            ["public knowledge"] = draft => draft.PublicKnowledge.CellMask = 1,
            ["no attack"] = draft => draft.PendingAttack = null,
            ["attack card"] = draft => draft.PendingAttack = new PendingAttack(new CardId(41), new LighthouseId(3), new Seat(0)),
            ["result"] = draft => draft.Result = new MatchResult(EndReason.AllLit, 1),
            ["player knowledge"] = draft => draft.Players[1] = new KnownLighthouses(1),
            ["player count"] = draft => draft.Players.Add(default),
            ["keeper"] = draft => draft.Lighthouses[0] = new LighthouseSnapshot(new KeeperId(1), Seat.None),
            ["lighthouse owner"] = draft => draft.Light(0, 0),
            ["card zone"] = draft => draft.SetLocation(20, Zone.DiscardPile, Seat.None, 20),
            ["card owner"] = draft => draft.SetLocation(0, Zone.Hand, new Seat(1), 0),
            ["card position"] = draft => draft.SetLocation(20, Zone.Deck, Seat.None, 70),
            ["card knowledge"] = draft => draft.SetMasks(20, 1),
        };

        private static IEnumerable<string> Changes => _changes.Keys;

        [Test]
        public void Snapshots_WithTheSameContent_AreEqual()
        {
            MatchSnapshot left = SnapshotDraft.Reaction().Build();
            MatchSnapshot right = SnapshotDraft.Reaction().Build();

            Assert.That(left, Is.EqualTo(right));
            Assert.That(left == right, Is.True);
            Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
        }

        [TestCaseSource(nameof(Changes))]
        public void Snapshots_WithAnyDifference_AreNotEqual(string change)
        {
            var draft = SnapshotDraft.Reaction();
            MatchSnapshot original = draft.Build();
            _changes[change](draft);

            Assert.That(draft.Build() != original, Is.True);
        }

        [Test]
        public void Snapshot_DoesNotChangeWithTheSourceLists()
        {
            var draft = new SnapshotDraft();
            MatchSnapshot snapshot = draft.Build();
            draft.Players.Clear();
            draft.Lighthouses.Clear();
            draft.Cards.Clear();

            Assert.That(snapshot, Is.EqualTo(new SnapshotDraft().Build()));
        }

        [Test]
        public void Knowledge_KeepsTheLanesOfTheViewersApart()
        {
            Viewer[] viewers = Enumerable.Range(0, RulesConfig.MaxPlayers)
                .Select(number => Viewer.Player(new Seat(number)))
                .Append(Viewer.Spectator)
                .ToArray();
            for (int i = 0; i < viewers.Length; i++)
            {
                CardKnowledge all = new CardKnowledge(ulong.MaxValue).With(viewers[i], CardPlaces.Deck);
                CardKnowledge one = default(CardKnowledge).With(viewers[i], CardPlaces.HandOfSeat5);

                // The layout is fixed by ADR 0007: seats 0-5, then the spectator.
                Assert.That(one.Masks, Is.EqualTo(0x80ul << (i * 8)));
                for (int j = 0; j < viewers.Length; j++)
                {
                    Assert.That(one.For(viewers[j]), Is.EqualTo(i == j ? CardPlaces.HandOfSeat5 : CardPlaces.Nowhere));
                    Assert.That(all.For(viewers[j]), Is.EqualTo(i == j ? CardPlaces.Deck : (CardPlaces)byte.MaxValue));
                }
            }
        }

        [Test]
        public void PlaceOf_FollowsTheLayout()
        {
            Assert.That(CardKnowledge.PlaceOf(Zone.Deck, Seat.None), Is.EqualTo(CardPlaces.Deck));
            Assert.That(CardKnowledge.PlaceOf(Zone.DiscardPile, Seat.None), Is.EqualTo(CardPlaces.DiscardPile));
            Assert.That(CardKnowledge.PlaceOf(Zone.Hand, new Seat(0)), Is.EqualTo(CardPlaces.HandOfSeat0));
            Assert.That(CardKnowledge.PlaceOf(Zone.Hand, new Seat(5)), Is.EqualTo(CardPlaces.HandOfSeat5));
        }

        [Test]
        public void Knowledge_RejectsWhatHasNoMask()
        {
            Assert.Throws<ArgumentException>(() => default(CardKnowledge).For(Viewer.Omniscient));
            Assert.Throws<ArgumentException>(() => default(CardKnowledge).With(Viewer.Player(new Seat(6)), CardPlaces.Deck));
            Assert.Throws<ArgumentException>(() => CardKnowledge.PlaceOf(Zone.Hand, Seat.None));
            Assert.Throws<ArgumentException>(() => CardKnowledge.PlaceOf(Zone.Hand, new Seat(6)));
            Assert.Throws<ArgumentException>(() => CardKnowledge.PlaceOf((Zone)9, Seat.None));
        }
    }
}
