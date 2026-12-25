using System;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    public class ViewerTests
    {
        private static readonly Seat _seat = new Seat(0);

        [Test]
        public void Default_IsSpectator()
        {
            Viewer viewer = default;

            Assert.That(viewer, Is.EqualTo(Viewer.Spectator));
            Assert.That(viewer.Kind, Is.EqualTo(ViewerKind.Spectator));
        }

        [Test]
        public void Player_NeedsSeat()
        {
            Assert.Throws<ArgumentException>(() => Viewer.Player(Seat.None));
        }

        [Test]
        public void Viewers_AreEqualExactlyWhenKindAndSeatAre()
        {
            Viewer[] distinct = { Viewer.Spectator, Viewer.Omniscient, Viewer.Player(_seat), Viewer.Player(new Seat(1)) };

            for (int i = 0; i < distinct.Length; i++)
            {
                for (int j = 0; j < distinct.Length; j++)
                {
                    Assert.That(distinct[i] == distinct[j], Is.EqualTo(i == j));
                    Assert.That(distinct[i] != distinct[j], Is.EqualTo(i != j));
                }
            }

            Assert.That(Viewer.Player(_seat).GetHashCode(), Is.EqualTo(Viewer.Player(new Seat(0)).GetHashCode()));
        }

        [Test]
        public void SeesSecretsOf_OwnSeatOrEverything()
        {
            Assert.That(Viewer.Player(_seat).SeesSecretsOf(_seat), Is.True);
            Assert.That(Viewer.Player(new Seat(1)).SeesSecretsOf(_seat), Is.False);
            Assert.That(Viewer.Spectator.SeesSecretsOf(_seat), Is.False);
            Assert.That(Viewer.Omniscient.SeesSecretsOf(_seat), Is.True);
        }

        [Test]
        public void SeesSecretsOf_Nobody_IsOnlyForOmniscient()
        {
            Assert.That(Viewer.Player(_seat).SeesSecretsOf(Seat.None), Is.False);
            Assert.That(Viewer.Spectator.SeesSecretsOf(Seat.None), Is.False);
            Assert.That(Viewer.Omniscient.SeesSecretsOf(Seat.None), Is.True);
        }
    }
}
