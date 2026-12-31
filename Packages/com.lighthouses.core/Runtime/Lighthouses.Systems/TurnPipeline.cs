using System;
using System.Collections.Generic;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>Applies a move in one pass over a fixed list of systems (ADR 0004).</summary>
    internal static class TurnPipeline
    {
        /// <summary>The order repeats the order of resolving a move from ADR 0003.</summary>
        public static IReadOnlyList<ITurnSystem> Systems { get; } = Array.AsReadOnly(new ITurnSystem[]
        {
            new PlayCardsSystem(),
            new IgniteSystem(),
            new SpyglassSystem(),
            new ExchangeDrawSystem(),
            new DeclareAttackSystem(),
            new ReactionDrawSystem(),
            new ResolveAttackSystem(),
            new CompleteTurnSystem(),
            new EndOfMatchSystem(),
            new RefillSystem(),
            new AdvanceSeatSystem(),
        });

        /// <summary>Leaves the match in a stable state: somebody must decide, or the match has ended.</summary>
        /// <exception cref="InvalidOperationException">The state is not stable, or it breaks an invariant.</exception>
        public static void Run(MatchWorld world, in TurnContext context, MatchDiagnostics? diagnostics = null)
        {
            foreach (ITurnSystem system in Systems)
            {
                system.Execute(world, context);
            }

            Phase phase = world.World.Get<MatchState>(world.Match).Phase;
            if (phase != Phase.Action && phase != Phase.Reaction && phase != Phase.Ended)
            {
                throw new InvalidOperationException("The match is not stable after " + context.Move + ": unknown phase " + phase + ".");
            }

            if (diagnostics?.CheckInvariants == true)
            {
                world.CheckInvariants();
            }
        }
    }
}
