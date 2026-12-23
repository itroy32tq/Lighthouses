namespace Lighthouses.Model.Components
{
    /// <summary>
    /// A player at the table (ADR 0001).
    /// </summary>
    public struct Player
    {
        public Seat Seat;

        public Player(Seat seat)
        {
            Seat = seat;
        }
    }
}
