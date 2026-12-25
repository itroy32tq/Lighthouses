namespace Lighthouses.Model
{
    /// <summary>
    /// The kind of a <see cref="Move"/>, in the order of the table in ADR 0003.
    /// </summary>
    /// <remarks>
    /// The numbers are explicit: legal moves are ordered by kind first, so the numbers define the index of a move
    /// in that list, which is the action label for a model.
    /// </remarks>
    public enum MoveKind
    {
        Ignite = 0,
        PlayStorm = 1,
        PlayBoat = 2,
        PlaySpyglass = 3,
        Exchange = 4,
        PlayShutters = 5,
        PlayAnchor = 6,
        Pass = 7,
    }
}
