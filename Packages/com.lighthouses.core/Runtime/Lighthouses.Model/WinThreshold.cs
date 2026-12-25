namespace Lighthouses.Model
{
    /// <summary>
    /// How many lit lighthouses win the match for a player count; the table also lists the allowed player counts.
    /// </summary>
    public readonly struct WinThreshold
    {
        public WinThreshold(int playerCount, int lighthouses)
        {
            PlayerCount = playerCount;
            Lighthouses = lighthouses;
        }

        /// <summary>The number of players.</summary>
        public int PlayerCount { get; }

        /// <summary>The lighthouses a player needs to win at once.</summary>
        public int Lighthouses { get; }

        public override string ToString() => $"PlayerCount {PlayerCount}, Lighthouses {Lighthouses}";
    }
}
