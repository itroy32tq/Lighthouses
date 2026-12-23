namespace Lighthouses.Model.Components
{
    /// <summary>
    /// The state of the match random number generator (ADR 0001, ADR 0005).
    /// </summary>
    public struct RandomState
    {
        public ulong S0;

        public ulong S1;

        public ulong S2;

        public ulong S3;

        public RandomState(ulong s0, ulong s1, ulong s2, ulong s3)
        {
            S0 = s0;
            S1 = s1;
            S2 = s2;
            S3 = s3;
        }
    }
}
