namespace Lighthouses.Model
{
    /// <summary>
    /// The height of a lighthouse, printed on the back of the keeper card (ADR 0002).
    /// </summary>
    /// <remarks>
    /// The numbers are explicit: they go into the canonical bytes of the rules version, so reordering
    /// the members must not change them.
    /// </remarks>
    public enum Height
    {
        Low = 0,
        Tall = 1,
    }
}
