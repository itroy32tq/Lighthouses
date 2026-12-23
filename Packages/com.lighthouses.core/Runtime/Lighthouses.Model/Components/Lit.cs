namespace Lighthouses.Model.Components
{
    /// <summary>
    /// Present only on a lit lighthouse (ADR 0002).
    /// </summary>
    public struct Lit
    {
        /// <summary>Whose token stands on the lighthouse.</summary>
        public Seat Owner;

        public Lit(Seat owner)
        {
            Owner = owner;
        }
    }
}
