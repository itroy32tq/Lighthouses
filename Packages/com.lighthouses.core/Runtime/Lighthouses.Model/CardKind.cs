namespace Lighthouses.Model
{
    /// <summary>
    /// The kind of a deck card (ADR 0001).
    /// </summary>
    /// <remarks>
    /// The numbers are explicit: they go into the canonical bytes of the rules version, so reordering
    /// the members must not change them.
    /// </remarks>
    public enum CardKind
    {
        Oil = 0,
        Storm = 1,
        Shutters = 2,
        Boat = 3,
        Anchor = 4,
        Spyglass = 5,
    }
}
