using System;
using Lighthouses.Model.Components;

namespace Lighthouses.Model
{
    /// <summary>
    /// A card in a <see cref="MatchSnapshot"/>: its index in the list is the <see cref="CardId"/>.
    /// </summary>
    public readonly struct CardSnapshot : IEquatable<CardSnapshot>
    {
        public CardSnapshot(CardLocation location, CardKnowledge knowledge)
        {
            Location = location;
            Knowledge = knowledge;
        }

        public CardLocation Location { get; }

        public CardKnowledge Knowledge { get; }

        public static bool operator ==(CardSnapshot left, CardSnapshot right) => left.Equals(right);

        public static bool operator !=(CardSnapshot left, CardSnapshot right) => !left.Equals(right);

        public bool Equals(CardSnapshot other) =>
            Location.Zone == other.Location.Zone
            && Location.Owner == other.Location.Owner
            && Location.Position == other.Location.Position
            && Knowledge.Masks == other.Knowledge.Masks;

        public override bool Equals(object? obj) => obj is CardSnapshot other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(Location.Zone, Location.Owner, Location.Position, Knowledge.Masks);

        public override string ToString() =>
            $"{Location.Zone}, {Location.Owner}, position {Location.Position}, knowledge {Knowledge.Masks:x16}";
    }
}
