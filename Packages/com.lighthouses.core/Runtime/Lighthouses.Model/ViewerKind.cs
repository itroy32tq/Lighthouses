namespace Lighthouses.Model
{
    /// <summary>
    /// The kind of a <see cref="Viewer"/> (ADR 0006).
    /// </summary>
    /// <remarks>
    /// The spectator is 0 on purpose: a forgotten initialization must reveal nothing.
    /// </remarks>
    public enum ViewerKind
    {
        Spectator = 0,
        Player = 1,
        Omniscient = 2,
    }
}
