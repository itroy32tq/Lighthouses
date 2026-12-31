using Arch.Core;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>Lights the lighthouse for the player.</summary>
    internal sealed class IgniteSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            if (!(context.Move is Move.Ignite ignite))
            {
                return;
            }

            Entity lighthouse = world.Find(ignite.Lighthouse);
            world.World.Add(lighthouse, new Lit(context.Seat));
            KeeperId keeper = world.World.Get<Lighthouse>(lighthouse).Keeper;
            context.Events.Add(new MatchEvent.LighthouseIgnited(ignite.Lighthouse, context.Seat, keeper));
        }
    }
}
