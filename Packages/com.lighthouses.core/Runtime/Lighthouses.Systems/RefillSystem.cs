using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>
    /// The player whose turn it is draws up to the full hand. After an attack that is the attacker, although the last
    /// move was made by the defender.
    /// </summary>
    internal sealed class RefillSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            MatchState state = world.World.Get<MatchState>(world.Match);
            if (state.Phase == Phase.Action)
            {
                CardZones.DrawUpTo(world, state.CurrentSeat, world.Rules.HandSize, context.Events);
            }
        }
    }
}
