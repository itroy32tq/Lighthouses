namespace Lighthouses.Model.Components
{
    /// <summary>
    /// A grid cell and the keeper on it (ADR 0002).
    /// </summary>
    public struct Lighthouse
    {
        public LighthouseId Id;

        public KeeperId Keeper;

        public Lighthouse(LighthouseId id, KeeperId keeper)
        {
            Id = id;
            Keeper = keeper;
        }
    }
}
