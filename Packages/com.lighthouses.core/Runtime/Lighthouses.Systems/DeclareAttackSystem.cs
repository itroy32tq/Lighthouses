using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>A Storm or a Boat does nothing yet: the owner of the lighthouse decides first.</summary>
    internal sealed class DeclareAttackSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            switch (context.Move)
            {
                case Move.PlayStorm storm:
                    Declare(world, context, storm.Card, storm.Lighthouse);
                    break;
                case Move.PlayBoat boat:
                    Declare(world, context, boat.Card, boat.Lighthouse);
                    break;
            }
        }

        private static void Declare(MatchWorld world, in TurnContext context, CardId card, LighthouseId target)
        {
            Seat defender = world.World.Get<Lit>(world.Find(target)).Owner;
            world.World.Add(world.Match, new PendingAttack(card, target, context.Seat));
            world.World.Get<MatchState>(world.Match).Phase = Phase.Reaction;
            context.Events.Add(new MatchEvent.AttackDeclared(context.Seat, world.Rules.Card(card).Kind, target, defender));
        }
    }
}
