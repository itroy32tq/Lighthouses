namespace Lighthouses.Model.Components
{
    /// <summary>
    /// The state of the match on the match entity (ADR 0002, ADR 0003).
    /// </summary>
    public struct MatchState
    {
        /// <summary>Whose turn it is.</summary>
        public Seat CurrentSeat;

        /// <summary>Completed turns; 0 after setup.</summary>
        public int TurnNumber;

        /// <summary>The next <see cref="CardLocation.Position"/> to hand out.</summary>
        public int NextPosition;

        public Phase Phase;

        public MatchState(Seat currentSeat, int turnNumber, int nextPosition, Phase phase)
        {
            CurrentSeat = currentSeat;
            TurnNumber = turnNumber;
            NextPosition = nextPosition;
            Phase = phase;
        }
    }
}
