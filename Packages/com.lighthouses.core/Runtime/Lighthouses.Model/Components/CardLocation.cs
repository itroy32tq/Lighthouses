namespace Lighthouses.Model.Components
{
    /// <summary>
    /// Where a card lies and its order in the zone (ADR 0002).
    /// </summary>
    public struct CardLocation
    {
        public Zone Zone;

        /// <summary>The holder of the card in <see cref="Model.Zone.Hand"/>; <see cref="Seat.None"/> in other zones.</summary>
        public Seat Owner;

        /// <summary>Order inside the zone, taken from <see cref="MatchState.NextPosition"/>: the top card has the largest one.</summary>
        public int Position;

        public CardLocation(Zone zone, Seat owner, int position)
        {
            Zone = zone;
            Owner = owner;
            Position = position;
        }
    }
}
