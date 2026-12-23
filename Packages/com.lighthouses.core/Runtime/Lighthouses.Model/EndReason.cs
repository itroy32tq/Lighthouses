namespace Lighthouses.Model
{
    /// <summary>
    /// Why a match ended (ADR 0003).
    /// </summary>
    /// <remarks>
    /// The numbers are explicit: they go into the canonical bytes of the rules version, so reordering
    /// the members must not change them.
    /// </remarks>
    public enum EndReason
    {
        LighthouseCount = 0,
        AllLit = 1,
        TurnLimit = 2,
    }
}
