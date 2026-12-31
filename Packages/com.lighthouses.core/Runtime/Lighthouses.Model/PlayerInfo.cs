using System;
using System.Collections.Generic;
using System.Linq;

namespace Lighthouses.Model
{
    /// <summary>A player in a <see cref="PlayerView"/>: the index in the list is the <see cref="Seat"/> number.</summary>
    public sealed class PlayerInfo : IEquatable<PlayerInfo>
    {
        internal PlayerInfo(int handSize, IReadOnlyList<CardId> hand, int litLighthouses, int score)
        {
            HandSize = handSize;
            Hand = hand;
            LitLighthouses = litLighthouses;
            Score = score;
        }

        /// <summary>How many cards the player holds. Everybody sees it.</summary>
        public int HandSize { get; }

        /// <summary>The cards in the order they came; empty when the viewer does not see them.</summary>
        public IReadOnlyList<CardId> Hand { get; }

        public int LitLighthouses { get; }

        public int Score { get; }

        public static bool operator ==(PlayerInfo? left, PlayerInfo? right) => left is null ? right is null : left.Equals(right);

        public static bool operator !=(PlayerInfo? left, PlayerInfo? right) => !(left == right);

        public bool Equals(PlayerInfo? other) =>
            other is not null
            && HandSize == other.HandSize
            && Hand.SequenceEqual(other.Hand)
            && LitLighthouses == other.LitLighthouses
            && Score == other.Score;

        public override bool Equals(object? obj) => Equals(obj as PlayerInfo);

        public override int GetHashCode() => HashCode.Combine(HandSize, Hand.Count, LitLighthouses, Score);

        public override string ToString() =>
            $"{HandSize} cards [{string.Join(", ", Hand)}], {LitLighthouses} lighthouses, {Score} points";
    }
}
