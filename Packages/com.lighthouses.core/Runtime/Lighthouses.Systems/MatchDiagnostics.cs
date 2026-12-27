namespace Lighthouses.Systems
{
    /// <summary>
    /// Internal switches of a match for tests and runs (ADR 0004, ADR 0008). They never change the outcome, and they
    /// work in every build configuration: CI builds Release.
    /// </summary>
    internal sealed class MatchDiagnostics
    {
        public MatchDiagnostics(ulong? entityOrderSeed = null, bool checkInvariants = false)
        {
            EntityOrderSeed = entityOrderSeed;
            CheckInvariants = checkInvariants;
        }

        /// <summary>
        /// Creates the entities in an order shuffled with this seed, so a query visits them differently. The random
        /// numbers of the match itself are not touched.
        /// </summary>
        public ulong? EntityOrderSeed { get; }

        /// <summary>Checks the whole state every time the match becomes stable.</summary>
        public bool CheckInvariants { get; }
    }
}
