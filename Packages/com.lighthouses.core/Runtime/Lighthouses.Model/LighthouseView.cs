using System;
using System.Collections.Generic;
using System.Linq;

namespace Lighthouses.Model
{
    /// <summary>A lighthouse in a <see cref="PlayerView"/>: its index in the list is the <see cref="LighthouseId"/>.</summary>
    public sealed class LighthouseView : IEquatable<LighthouseView>
    {
        internal LighthouseView(Height height, Seat owner, KeeperId keeper, IReadOnlyList<Seat> knownBy)
        {
            Height = height;
            Owner = owner;
            Keeper = keeper;
            KnownBy = knownBy;
        }

        /// <summary>Printed on the back of the card, so everybody sees it.</summary>
        public Height Height { get; }

        public bool IsLit => !Owner.IsNone;

        /// <summary>Whose token stands on the lighthouse; <c>None</c> when it is dark.</summary>
        public Seat Owner { get; }

        /// <summary><c>None</c> when the lighthouse is dark and the viewer does not know the keeper.</summary>
        public KeeperId Keeper { get; }

        /// <summary>
        /// The players who know the keeper of a dark lighthouse, in seat order. Who has looked where is open to
        /// everybody. Empty for a lit lighthouse: all see its keeper.
        /// </summary>
        public IReadOnlyList<Seat> KnownBy { get; }

        public static bool operator ==(LighthouseView? left, LighthouseView? right) => left is null ? right is null : left.Equals(right);

        public static bool operator !=(LighthouseView? left, LighthouseView? right) => !(left == right);

        public bool Equals(LighthouseView? other) =>
            other is not null
            && Height == other.Height
            && Owner == other.Owner
            && Keeper == other.Keeper
            && KnownBy.SequenceEqual(other.KnownBy);

        public override bool Equals(object? obj) => Equals(obj as LighthouseView);

        public override int GetHashCode() => HashCode.Combine(Height, Owner, Keeper, KnownBy.Count);

        public override string ToString() =>
            $"{Height}, {(IsLit ? "lit by " + Owner : "dark")}, {Keeper}, known by [{string.Join(", ", KnownBy)}]";
    }
}
