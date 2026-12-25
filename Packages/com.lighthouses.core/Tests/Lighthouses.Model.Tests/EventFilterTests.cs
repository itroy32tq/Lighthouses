using System;
using System.Linq;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    public class EventFilterTests
    {
        private static readonly Seat _actor = new Seat(0);
        private static readonly Seat _opponent = new Seat(1);
        private static readonly CardId _card = new CardId(17);
        private static readonly LighthouseId _lighthouse = new LighthouseId(3);
        private static readonly KeeperId _keeper = new KeeperId(4);

        private static readonly Viewer[] _viewers =
        {
            Viewer.Player(_actor),
            Viewer.Player(_opponent),
            Viewer.Spectator,
            Viewer.Omniscient,
        };

        // The only kinds with hidden fields; everything else is open to everybody.
        private static readonly MatchEventKind[] _redactable =
        {
            MatchEventKind.LighthousePlaced,
            MatchEventKind.ZoneShuffled,
            MatchEventKind.CardMoved,
            MatchEventKind.LighthousePeeked,
        };

        [Test]
        public void CardMoved_Draw_ShowsCardToThePlayerWhoDrew()
        {
            AssertCardIsSeenBy(
                new MatchEvent.CardMoved(_card, Zone.Deck, Seat.None, Zone.Hand, _actor),
                Viewer.Player(_actor),
                Viewer.Omniscient);
        }

        [Test]
        public void CardMoved_FromHandToDeck_ShowsCardToThePlayerWhoHeldIt()
        {
            AssertCardIsSeenBy(
                new MatchEvent.CardMoved(_card, Zone.Hand, _actor, Zone.Deck, Seat.None),
                Viewer.Player(_actor),
                Viewer.Omniscient);
        }

        [Test]
        public void CardMoved_FromHandToHand_ShowsCardToBothPlayers()
        {
            AssertCardIsSeenBy(
                new MatchEvent.CardMoved(_card, Zone.Hand, _actor, Zone.Hand, _opponent),
                Viewer.Player(_actor),
                Viewer.Player(_opponent),
                Viewer.Omniscient);
        }

        [Test]
        public void CardMoved_BetweenHands_HidesCardFromThirdPlayer()
        {
            var moved = new MatchEvent.CardMoved(_card, Zone.Hand, _actor, Zone.Hand, _opponent);

            Assert.That(
                EventFilter.Redact(moved, Viewer.Player(new Seat(2))),
                Is.EqualTo(new MatchEvent.CardMoved(CardId.None, Zone.Hand, _actor, Zone.Hand, _opponent)));
        }

        [Test]
        public void CardMoved_ToDiscardPile_ShowsCardToEverybody()
        {
            AssertCardIsSeenBy(
                new MatchEvent.CardMoved(_card, Zone.Hand, _actor, Zone.DiscardPile, Seat.None),
                _viewers);
        }

        [Test]
        public void CardMoved_FromDiscardPile_ShowsCardToEverybody()
        {
            AssertCardIsSeenBy(
                new MatchEvent.CardMoved(_card, Zone.DiscardPile, Seat.None, Zone.Hand, _actor),
                _viewers);
        }

        [Test]
        public void ZoneShuffled_ShowsOnlyTheNumberOfCards([Values(null, Zone.DiscardPile)] Zone? from)
        {
            var shuffled = new MatchEvent.ZoneShuffled(Zone.Deck, from, new[] { _card, new CardId(2), new CardId(5) });

            AssertRedacted(
                shuffled,
                new MatchEvent.ZoneShuffled(Zone.Deck, from, new[] { CardId.None, CardId.None, CardId.None }),
                Viewer.Omniscient);
        }

        [Test]
        public void LighthousePlaced_HidesKeeperFromEverybody()
        {
            AssertRedacted(
                new MatchEvent.LighthousePlaced(_lighthouse, Height.Tall, _keeper),
                new MatchEvent.LighthousePlaced(_lighthouse, Height.Tall, KeeperId.None),
                Viewer.Omniscient);
        }

        [Test]
        public void LighthousePeeked_ShowsKeeperToThePlayerWhoPeeked()
        {
            AssertRedacted(
                new MatchEvent.LighthousePeeked(_actor, _lighthouse, _keeper),
                new MatchEvent.LighthousePeeked(_actor, _lighthouse, KeeperId.None),
                Viewer.Player(_actor),
                Viewer.Omniscient);
        }

        [Test]
        public void OtherEvents_AreOpenToEverybody()
        {
            foreach (MatchEvent sample in MatchEventTests.Samples.Where(sample => !_redactable.Contains(sample.Kind)))
            {
                foreach (Viewer viewer in _viewers)
                {
                    Assert.That(EventFilter.Redact(sample, viewer), Is.SameAs(sample), sample + " for " + viewer);
                }
            }
        }

        [Test]
        public void Omniscient_GetsTheSameEvent()
        {
            foreach (MatchEvent sample in MatchEventTests.Samples)
            {
                Assert.That(EventFilter.Redact(sample, Viewer.Omniscient), Is.SameAs(sample), sample.ToString());
            }
        }

        [Test]
        public void Redact_KeepsTheKind_AndRepeatingItChangesNothing()
        {
            foreach (MatchEvent sample in MatchEventTests.Samples)
            {
                foreach (Viewer viewer in _viewers)
                {
                    MatchEvent redacted = EventFilter.Redact(sample, viewer);

                    Assert.That(redacted.Kind, Is.EqualTo(sample.Kind), sample + " for " + viewer);
                    Assert.That(EventFilter.Redact(redacted, viewer), Is.SameAs(redacted), sample + " for " + viewer);
                }
            }
        }

        [Test]
        public void Redact_RejectsNull()
        {
            Assert.Throws<ArgumentNullException>(() => EventFilter.Redact(null!, Viewer.Omniscient));
        }

        private static void AssertCardIsSeenBy(MatchEvent.CardMoved moved, params Viewer[] allowed) =>
            AssertRedacted(
                moved,
                new MatchEvent.CardMoved(CardId.None, moved.From, moved.FromSeat, moved.To, moved.ToSeat),
                allowed);

        private static void AssertRedacted(MatchEvent full, MatchEvent redacted, params Viewer[] allowed)
        {
            foreach (Viewer viewer in _viewers)
            {
                MatchEvent expected = allowed.Contains(viewer) ? full : redacted;
                Assert.That(EventFilter.Redact(full, viewer), Is.EqualTo(expected), "For " + viewer);
            }
        }
    }
}
