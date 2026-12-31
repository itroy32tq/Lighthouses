using Lighthouses.Model;

namespace Lighthouses.Systems
{
    /// <summary>
    /// The defender draws one card for the answer at once. When the deck runs out, both the answer and the attack card
    /// are already in the discard pile and get shuffled with it.
    /// </summary>
    internal sealed class ReactionDrawSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            if (context.Move is Move.PlayShutters || context.Move is Move.PlayAnchor)
            {
                CardZones.Draw(world, context.Seat, context.Events);
            }
        }
    }
}
