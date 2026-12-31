using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>
    /// Ends the match when <see cref="MatchOutcome"/> says so. The phase becomes <see cref="Phase.Ended"/>, so the
    /// systems after this one do nothing: nobody draws, and the current seat stays with the player of the last turn.
    /// </summary>
    internal sealed class EndOfMatchSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            MatchState state = world.World.Get<MatchState>(world.Match);
            if (state.Phase != Phase.Action)
            {
                return;
            }

            var outcome = MatchOutcome.Determine(world.Rules, world.PlayerCount, world.ScoringCells(), state.TurnNumber);
            if (outcome is null)
            {
                return;
            }

            world.World.Add(world.Match, outcome.ToResult());
            world.World.Get<MatchState>(world.Match).Phase = Phase.Ended;
            context.Events.Add(new MatchEvent.MatchEnded(outcome.Reason, outcome.Winners, outcome.Scores));
        }
    }
}
