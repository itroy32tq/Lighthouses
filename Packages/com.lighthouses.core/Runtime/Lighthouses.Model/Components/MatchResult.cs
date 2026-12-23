namespace Lighthouses.Model.Components
{
    /// <summary>
    /// Present only in <see cref="Model.Phase.Ended"/>: how the match ended (ADR 0003).
    /// </summary>
    public struct MatchResult
    {
        public EndReason Reason;

        /// <summary>One bit per winning seat; several bits when the win is shared.</summary>
        public uint WinnerMask;

        public MatchResult(EndReason reason, uint winnerMask)
        {
            Reason = reason;
            WinnerMask = winnerMask;
        }
    }
}
