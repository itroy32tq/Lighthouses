using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>The player, and nobody else, learns the keepers of the chosen dark lighthouses.</summary>
    internal sealed class SpyglassSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            if (!(context.Move is Move.PlaySpyglass spyglass))
            {
                return;
            }

            // The move keeps the lighthouses in the order of ids.
            Peek(world, context, spyglass.First);
            if (!spyglass.Second.IsNone)
            {
                Peek(world, context, spyglass.Second);
            }
        }

        private static void Peek(MatchWorld world, in TurnContext context, LighthouseId id)
        {
            world.World.Get<KnownLighthouses>(world.Find(context.Seat)).CellMask |= 1u << id.Number;
            KeeperId keeper = world.World.Get<Lighthouse>(world.Find(id)).Keeper;
            context.Events.Add(new MatchEvent.LighthousePeeked(context.Seat, id, keeper));
        }
    }
}
