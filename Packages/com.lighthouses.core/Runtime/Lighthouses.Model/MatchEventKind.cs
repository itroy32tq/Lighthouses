namespace Lighthouses.Model
{
    /// <summary>
    /// The kind of a <see cref="MatchEvent"/>, in the order of the table in ADR 0006.
    /// </summary>
    public enum MatchEventKind
    {
        MatchStarted = 0,
        LighthousePlaced = 1,
        ZoneShuffled = 2,
        CardMoved = 3,
        TurnStarted = 4,
        MovePlayed = 5,
        LighthouseIgnited = 6,
        LighthousePeeked = 7,
        AttackDeclared = 8,
        AttackCancelled = 9,
        LighthouseExtinguished = 10,
        LighthouseCaptured = 11,
        TurnCompleted = 12,
        MatchEnded = 13,
    }
}
