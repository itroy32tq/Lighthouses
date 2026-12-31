using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>The turn goes to the next seat around the table.</summary>
    internal sealed class AdvanceSeatSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            ref MatchState state = ref world.World.Get<MatchState>(world.Match);
            if (state.Phase == Phase.Action)
            {
                state.CurrentSeat = new Seat((state.CurrentSeat.Number + 1) % world.PlayerCount);
                context.Events.Add(new MatchEvent.TurnStarted(state.CurrentSeat, state.TurnNumber));
            }
        }
    }
}
