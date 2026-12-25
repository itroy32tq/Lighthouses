using System;

namespace Lighthouses.Model
{
    /// <summary>
    /// A set of places where a card may lie, as one viewer knows it (ADR 0007). Read and written through
    /// <see cref="Components.CardKnowledge"/>.
    /// </summary>
    [Flags]
    public enum CardPlaces : byte
    {
        Nowhere = 0,
        Deck = 1 << 0,
        DiscardPile = 1 << 1,
        HandOfSeat0 = 1 << 2,
        HandOfSeat1 = 1 << 3,
        HandOfSeat2 = 1 << 4,
        HandOfSeat3 = 1 << 5,
        HandOfSeat4 = 1 << 6,
        HandOfSeat5 = 1 << 7,
    }
}
