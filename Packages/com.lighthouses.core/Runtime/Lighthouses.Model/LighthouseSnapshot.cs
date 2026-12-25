using System;

namespace Lighthouses.Model
{
    /// <summary>
    /// A lighthouse in a <see cref="MatchSnapshot"/>: its index in the list is the <see cref="LighthouseId"/>.
    /// </summary>
    public readonly struct LighthouseSnapshot : IEquatable<LighthouseSnapshot>
    {
        public LighthouseSnapshot(KeeperId keeper, Seat owner)
        {
            Keeper = keeper;
            Owner = owner;
        }

        public KeeperId Keeper { get; }

        /// <summary>Whose token stands on the lighthouse; <c>None</c> when it is dark.</summary>
        public Seat Owner { get; }

        public static bool operator ==(LighthouseSnapshot left, LighthouseSnapshot right) => left.Equals(right);

        public static bool operator !=(LighthouseSnapshot left, LighthouseSnapshot right) => !left.Equals(right);

        public bool Equals(LighthouseSnapshot other) => Keeper == other.Keeper && Owner == other.Owner;

        public override bool Equals(object? obj) => obj is LighthouseSnapshot other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Keeper, Owner);

        public override string ToString() => Owner.IsNone ? $"{Keeper}, dark" : $"{Keeper} of {Owner}";
    }
}
