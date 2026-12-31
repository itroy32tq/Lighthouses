using System;

namespace Lighthouses.Model
{
    /// <summary>The attack waiting for an answer in a <see cref="PlayerView"/>. All of it is open to everybody.</summary>
    public readonly struct AttackView : IEquatable<AttackView>
    {
        public AttackView(Seat attacker, CardId card, LighthouseId lighthouse, Seat defender)
        {
            Attacker = attacker;
            Card = card;
            Lighthouse = lighthouse;
            Defender = defender;
        }

        public Seat Attacker { get; }

        /// <summary>The Storm or the Boat, already in the discard pile.</summary>
        public CardId Card { get; }

        public LighthouseId Lighthouse { get; }

        /// <summary>The owner of the lighthouse, who decides now.</summary>
        public Seat Defender { get; }

        public static bool operator ==(AttackView left, AttackView right) => left.Equals(right);

        public static bool operator !=(AttackView left, AttackView right) => !left.Equals(right);

        public bool Equals(AttackView other) =>
            Attacker == other.Attacker && Card == other.Card && Lighthouse == other.Lighthouse && Defender == other.Defender;

        public override bool Equals(object? obj) => obj is AttackView other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Attacker, Card, Lighthouse, Defender);

        public override string ToString() => $"{Card} of {Attacker} on {Lighthouse} of {Defender}";
    }
}
