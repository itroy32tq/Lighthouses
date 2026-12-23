namespace Lighthouses.Model
{
    /// <summary>
    /// The phase of a match: only phases in which somebody decides (ADR 0003).
    /// </summary>
    /// <remarks>
    /// The numbers are explicit: they go into the canonical bytes of the rules version, so reordering
    /// the members must not change them.
    /// </remarks>
    public enum Phase
    {
        Action = 0,
        Reaction = 1,
        Ended = 2,
    }
}
