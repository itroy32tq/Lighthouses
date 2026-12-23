namespace Lighthouses.Model
{
    /// <summary>
    /// Where a card lies (ADR 0002).
    /// </summary>
    /// <remarks>
    /// The numbers are explicit: they go into the canonical bytes of the rules version, so reordering
    /// the members must not change them.
    /// </remarks>
    public enum Zone
    {
        Deck = 0,
        Hand = 1,
        DiscardPile = 2,
    }
}
