namespace Lighthouses.Systems
{
    /// <summary>
    /// One step of applying a move (ADR 0004). A system has no state of its own, decides itself whether it has work, and
    /// trusts the input: the move has been checked against <see cref="LegalMoves"/>.
    /// </summary>
    internal interface ITurnSystem
    {
        void Execute(MatchWorld world, in TurnContext context);
    }
}
