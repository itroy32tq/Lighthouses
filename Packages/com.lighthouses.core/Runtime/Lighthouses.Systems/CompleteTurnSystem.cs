using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>Counts the turn. An attack waiting for an answer is still a part of it.</summary>
    internal sealed class CompleteTurnSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            ref MatchState state = ref world.World.Get<MatchState>(world.Match);
            if (state.Phase == Phase.Action)
            {
                state.TurnNumber++;
                context.Events.Add(new MatchEvent.TurnCompleted(state.TurnNumber));
            }
        }
    }
}
