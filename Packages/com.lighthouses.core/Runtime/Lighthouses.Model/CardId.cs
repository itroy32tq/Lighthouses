using System;

namespace Lighthouses.Model
{
    /// <summary>
    /// A card of the deck: its number in the deck composition of the rules config, assigned before shuffling (ADR 0001).
    /// </summary>
    /// <remarks>
    /// Stores the number plus one, so <c>default</c> is <see cref="None"/> and a forgotten
    /// initialization cannot silently point at number 0 (ADR 0002).
    /// </remarks>
    public readonly struct CardId : IEquatable<CardId>, IComparable<CardId>
    {
        private const int MaxNumber = int.MaxValue - 1;

        private readonly int _value;

        /// <summary>Creates the id of the card with the given number, counted from 0.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The number is negative.</exception>
        public CardId(int number)
        {
            if (number < 0 || number > MaxNumber)
            {
                throw new ArgumentOutOfRangeException(nameof(number), number, "A card number must be between 0 and " + MaxNumber + ".");
            }

            _value = number + 1;
        }

        /// <summary>No card: the value of <c>default</c>.</summary>
        public static CardId None => default;

        /// <summary>Whether this is <see cref="None"/>.</summary>
        public bool IsNone => _value == 0;

        /// <summary>The number, counted from 0.</summary>
        /// <exception cref="InvalidOperationException">The id is <see cref="None"/>.</exception>
        public int Number => _value != 0
            ? _value - 1
            : throw new InvalidOperationException("CardId.None has no number.");

        public static bool operator ==(CardId left, CardId right) => left.Equals(right);

        public static bool operator !=(CardId left, CardId right) => !left.Equals(right);

        public bool Equals(CardId other) => _value == other._value;

        public override bool Equals(object? obj) => obj is CardId other && Equals(other);

        public override int GetHashCode() => _value;

        /// <summary>Orders by number; <see cref="None"/> comes first.</summary>
        public int CompareTo(CardId other) => _value.CompareTo(other._value);

        public override string ToString() => IsNone ? "Card None" : "Card " + Number;
    }
}
