namespace Lighthouses.Model
{
    /// <summary>
    /// A row of the keeper table in <see cref="RulesConfig"/>: its index is the <see cref="KeeperId"/>.
    /// </summary>
    public readonly struct KeeperRule
    {
        public KeeperRule(LightColor color, int points, Height height)
        {
            Color = color;
            Points = points;
            Height = height;
        }

        /// <summary>The light color, which counts toward the crew bonus.</summary>
        public LightColor Color { get; }

        /// <summary>The points of the keeper.</summary>
        public int Points { get; }

        /// <summary>The height of the lighthouse, printed on the back of the same card.</summary>
        public Height Height { get; }

        public override string ToString() => $"Color {Color}, Points {Points}, Height {Height}";
    }
}
