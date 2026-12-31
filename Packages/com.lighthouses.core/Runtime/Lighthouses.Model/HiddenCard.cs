using System;

namespace Lighthouses.Model
{
    /// <summary>
    /// A card the viewer does not see, in a <see cref="PlayerView"/>. That it exists is no secret: the rules list the
    /// whole deck.
    /// </summary>
    public readonly struct HiddenCard : IEquatable<HiddenCard>
    {
        public HiddenCard(CardId card, CardPlaces places)
        {
            Card = card;
            Places = places;
        }

        public CardId Card { get; }

        /// <summary>Everywhere the card may lie, as far as the viewer can tell for certain.</summary>
        public CardPlaces Places { get; }

        public static bool operator ==(HiddenCard left, HiddenCard right) => left.Equals(right);

        public static bool operator !=(HiddenCard left, HiddenCard right) => !left.Equals(right);

        public bool Equals(HiddenCard other) => Card == other.Card && Places == other.Places;

        public override bool Equals(object? obj) => obj is HiddenCard other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Card, Places);

        public override string ToString() => $"{Card} in {Places}";
    }
}
