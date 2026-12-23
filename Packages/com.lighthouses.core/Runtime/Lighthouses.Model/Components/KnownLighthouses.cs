namespace Lighthouses.Model.Components
{
    /// <summary>
    /// Dark lighthouses whose keeper is known: on a player for that player, on the match for everybody (ADR 0002, ADR 0007).
    /// </summary>
    public struct KnownLighthouses
    {
        /// <summary>One bit per grid cell, bit index is the <see cref="LighthouseId"/> number.</summary>
        public uint CellMask;

        public KnownLighthouses(uint cellMask)
        {
            CellMask = cellMask;
        }
    }
}
