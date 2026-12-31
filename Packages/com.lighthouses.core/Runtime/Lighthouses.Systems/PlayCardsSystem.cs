using Lighthouses.Model;

namespace Lighthouses.Systems
{
    /// <summary>The cards of any move go from the hand to the discard pile, in the order of ids.</summary>
    internal sealed class PlayCardsSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            foreach (CardId card in MoveCards.Of(context.Move))
            {
                CardZones.Discard(world, card, context.Events);
            }
        }
    }
}
