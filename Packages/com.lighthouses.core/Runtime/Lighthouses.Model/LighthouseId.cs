using System;

namespace Lighthouses.Model
{
    /// <summary>
    /// A lighthouse, which is also its grid cell: <c>row * Width + col</c> (ADR 0002).
    /// </summary>
    /// <remarks>
    /// Stores the number plus one, so <c>default</c> is <see cref="None"/> and a forgotten
    /// initialization cannot silently point at number 0 (ADR 0002).
    /// </remarks>
    public readonly struct LighthouseId : IEquatable<LighthouseId>, IComparable<LighthouseId>
    {
        private const int MaxNumber = int.MaxValue - 1;

        private readonly int _value;

        /// <summary>Creates the id of the lighthouse with the given number, counted from 0.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The number is negative.</exception>
        public LighthouseId(int number)
        {
            if (number < 0 || number > MaxNumber)
            {
                throw new ArgumentOutOfRangeException(nameof(number), number, "A lighthouse number must be between 0 and " + MaxNumber + ".");
            }

            _value = number + 1;
        }

        /// <summary>No lighthouse: the value of <c>default</c>.</summary>
        public static LighthouseId None => default;

        /// <summary>Whether this is <see cref="None"/>.</summary>
        public bool IsNone => _value == 0;

        /// <summary>The number, counted from 0.</summary>
        /// <exception cref="InvalidOperationException">The id is <see cref="None"/>.</exception>
        public int Number => _value != 0
            ? _value - 1
            : throw new InvalidOperationException("LighthouseId.None has no number.");

        public static bool operator ==(LighthouseId left, LighthouseId right) => left.Equals(right);

        public static bool operator !=(LighthouseId left, LighthouseId right) => !left.Equals(right);

        public bool Equals(LighthouseId other) => _value == other._value;

        public override bool Equals(object? obj) => obj is LighthouseId other && Equals(other);

        public override int GetHashCode() => _value;

        /// <summary>Orders by number; <see cref="None"/> comes first.</summary>
        public int CompareTo(LighthouseId other) => _value.CompareTo(other._value);

        public override string ToString() => IsNone ? "Lighthouse None" : "Lighthouse " + Number;
    }
}
