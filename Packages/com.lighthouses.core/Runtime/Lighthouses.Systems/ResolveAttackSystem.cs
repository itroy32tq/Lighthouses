using System;
using Arch.Core;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>The attack succeeds after a pass and is cancelled by an answer. Either way it is over.</summary>
    internal sealed class ResolveAttackSystem : ITurnSystem
    {
        public void Execute(MatchWorld world, in TurnContext context)
        {
            switch (context.Move)
            {
                case Move.Pass _:
                    Succeed(world, context);
                    break;
                case Move.PlayShutters _:
                case Move.PlayAnchor _:
                    context.Events.Add(new MatchEvent.AttackCancelled(world.World.Get<PendingAttack>(world.Match).Target));
                    break;
                default:
                    return;
            }

            world.World.Remove<PendingAttack>(world.Match);
            world.World.Get<MatchState>(world.Match).Phase = Phase.Action;
        }

        private static void Succeed(MatchWorld world, in TurnContext context)
        {
            PendingAttack attack = world.World.Get<PendingAttack>(world.Match);
            CardKind kind = world.Rules.Card(attack.Card).Kind;
            switch (kind)
            {
                case CardKind.Storm:
                    Extinguish(world, context, attack.Target);
                    break;
                case CardKind.Boat:
                    Capture(world, context, attack);
                    break;
                default:
                    throw new InvalidOperationException(kind + " is not an attack.");
            }
        }

        /// <summary>Everybody, even the spectator, has seen the keeper while the lighthouse was lit (ADR 0007).</summary>
        private static void Extinguish(MatchWorld world, in TurnContext context, LighthouseId target)
        {
            Entity lighthouse = world.Find(target);
            Seat formerOwner = world.World.Get<Lit>(lighthouse).Owner;
            world.World.Remove<Lit>(lighthouse);

            uint cell = 1u << target.Number;
            world.World.Get<KnownLighthouses>(world.Match).CellMask |= cell;
            for (int number = 0; number < world.PlayerCount; number++)
            {
                world.World.Get<KnownLighthouses>(world.Find(new Seat(number))).CellMask |= cell;
            }

            context.Events.Add(new MatchEvent.LighthouseExtinguished(target, formerOwner));
        }

        private static void Capture(MatchWorld world, in TurnContext context, PendingAttack attack)
        {
            ref Lit lit = ref world.World.Get<Lit>(world.Find(attack.Target));
            Seat formerOwner = lit.Owner;
            lit.Owner = attack.Attacker;
            context.Events.Add(new MatchEvent.LighthouseCaptured(attack.Target, formerOwner, attack.Attacker));
        }
    }
}
