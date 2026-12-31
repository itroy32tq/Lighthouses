using Lighthouses.Model;

namespace Lighthouses.Systems
{
    /// <summary>
    /// After an exchange the player draws up to the full hand. The discarded cards are already in the pile, so they may
    /// come back when the deck runs out.
    /// </summary>
    internal sealed class ExchangeDrawSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            if (context.Move is Move.Exchange)
            {
                CardZones.DrawUpTo(world, context.Seat, world.Rules.HandSize, context.Events);
            }
        }
    }
}
