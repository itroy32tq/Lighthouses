using System;

namespace Lighthouses.Model.Components
{
    /// <summary>
    /// Where each viewer believes the card may lie (ADR 0007).
    /// </summary>
    public struct CardKnowledge
    {
        private const int LaneBits = 8;
        private const int SpectatorLane = RulesConfig.MaxPlayers;

        /// <summary>8 bits per viewer: seats 0–5, then the spectator. Each lane is a <see cref="CardPlaces"/>.</summary>
        public ulong Masks;

        public CardKnowledge(ulong masks)
        {
            Masks = masks;
        }

        /// <summary>The place of a card in this zone. The owner matters only for a hand.</summary>
        /// <exception cref="ArgumentException">The zone is unknown, or the hand belongs to no possible seat.</exception>
        public static CardPlaces PlaceOf(Zone zone, Seat owner)
        {
            switch (zone)
            {
                case Zone.Deck:
                    return CardPlaces.Deck;
                case Zone.DiscardPile:
                    return CardPlaces.DiscardPile;
                case Zone.Hand:
                    return (CardPlaces)((int)CardPlaces.HandOfSeat0 << SeatNumber(owner, nameof(owner)));
                default:
                    throw new ArgumentException("Unknown zone: " + zone + ".", nameof(zone));
            }
        }

        /// <summary>The places where the card may lie for this viewer.</summary>
        /// <exception cref="ArgumentException">
        /// The viewer is omniscient, who needs no mask, or a player at an impossible seat.
        /// </exception>
        public readonly CardPlaces For(Viewer viewer) => (CardPlaces)(byte)(Masks >> Shift(viewer));

        /// <summary>The same knowledge with other places for this viewer.</summary>
        /// <exception cref="ArgumentException">
        /// The viewer is omniscient, who needs no mask, or a player at an impossible seat.
        /// </exception>
        public readonly CardKnowledge With(Viewer viewer, CardPlaces places)
        {
            int shift = Shift(viewer);
            return new CardKnowledge((Masks & ~((ulong)byte.MaxValue << shift)) | ((ulong)places << shift));
        }

        private static int Shift(Viewer viewer)
        {
            switch (viewer.Kind)
            {
                case ViewerKind.Spectator:
                    return SpectatorLane * LaneBits;
                case ViewerKind.Player:
                    return SeatNumber(viewer.Seat, nameof(viewer)) * LaneBits;
                default:
                    throw new ArgumentException("There is no mask for " + viewer + ".", nameof(viewer));
            }
        }

        private static int SeatNumber(Seat seat, string parameter) =>
            seat.IsNone || seat.Number >= RulesConfig.MaxPlayers
                ? throw new ArgumentException("There is no mask for " + seat + ".", parameter)
                : seat.Number;
    }
}
