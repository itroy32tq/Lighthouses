namespace Lighthouses.Model
{
    /// <summary>
    /// What <see cref="Scoring"/> needs to know about a grid cell. <c>default</c> is a dark lighthouse.
    /// </summary>
    public readonly struct ScoringCell
    {
        public ScoringCell(Seat owner, KeeperId keeper)
        {
            Owner = owner;
            Keeper = keeper;
        }

        /// <summary>Whose token stands on the lighthouse; <c>None</c> when it is dark.</summary>
        public Seat Owner { get; }

        /// <summary>The keeper of a lit lighthouse. For a dark one it is ignored, so it can stay <c>None</c>.</summary>
        public KeeperId Keeper { get; }

        public override string ToString() => Owner.IsNone ? "Dark" : $"{Keeper} of {Owner}";
    }
}
