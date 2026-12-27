using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Arch.Core;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>
    /// The only list of component types (ADR 0007): entities are created and checked by it. A new component goes here
    /// and into <see cref="MatchWorld.ExportSnapshot"/>.
    /// </summary>
    internal static class ComponentRegistry
    {
        public static EntityShape Card { get; } = new EntityShape(new[]
        {
            Component<Card>.ComponentType,
            Component<CardLocation>.ComponentType,
            Component<CardKnowledge>.ComponentType,
        });

        public static EntityShape Lighthouse { get; } = new EntityShape(
            new[] { Component<Lighthouse>.ComponentType },
            Component<Lit>.ComponentType);

        public static EntityShape Player { get; } = new EntityShape(new[]
        {
            Component<Player>.ComponentType,
            Component<KnownLighthouses>.ComponentType,
        });

        public static EntityShape Match { get; } = new EntityShape(
            new[]
            {
                Component<MatchState>.ComponentType,
                Component<RandomState>.ComponentType,
                Component<KnownLighthouses>.ComponentType,
            },
            Component<PendingAttack>.ComponentType,
            Component<MatchResult>.ComponentType);

        /// <summary>Every component type once.</summary>
        public static IReadOnlyList<ComponentType> All { get; } = new ReadOnlyCollection<ComponentType>(
            new[] { Card, Lighthouse, Player, Match }
                .SelectMany(shape => shape.Required.Concat(shape.Optional))
                .Distinct()
                .ToArray());
    }
}
