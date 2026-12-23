namespace Lighthouses.Model.Components
{
    /// <summary>
    /// Where each viewer believes the card may lie (ADR 0007).
    /// </summary>
    public struct CardKnowledge
    {
        /// <summary>8 bits per viewer: seats 0–5, then the spectator. In each lane bit 0 is the deck, bit 1 the discard pile, bits 2–7 the hand of seat 0–5.</summary>
        public ulong Masks;

        public CardKnowledge(ulong masks)
        {
            Masks = masks;
        }
    }
}
