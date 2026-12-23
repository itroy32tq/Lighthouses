namespace Lighthouses.Model
{
    /// <summary>
    /// The light color of a keeper (ADR 0001).
    /// </summary>
    /// <remarks>
    /// The numbers are explicit: they go into the canonical bytes of the rules version, so reordering
    /// the members must not change them.
    /// </remarks>
    public enum LightColor
    {
        Amber = 0,
        White = 1,
        Green = 2,
        Blue = 3,
    }
}
