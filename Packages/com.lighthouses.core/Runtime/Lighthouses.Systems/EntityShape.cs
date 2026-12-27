using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Arch.Core;

namespace Lighthouses.Systems
{
    /// <summary>
    /// The components of one kind of entity (ADR 0002).
    /// </summary>
    internal sealed class EntityShape
    {
        private readonly ComponentType[] _required;

        public EntityShape(ComponentType[] required, params ComponentType[] optional)
        {
            _required = required;
            Required = new ReadOnlyCollection<ComponentType>(required);
            Optional = new ReadOnlyCollection<ComponentType>(optional);
        }

        /// <summary>Always on the entity.</summary>
        public IReadOnlyList<ComponentType> Required { get; }

        /// <summary>On the entity only in some states, such as <c>Lit</c>.</summary>
        public IReadOnlyList<ComponentType> Optional { get; }

        /// <summary>Creates an entity with the required components, all <c>default</c>.</summary>
        public Entity Create(World world) => world.Create(_required);

        /// <summary>Whether the entity has every required component and nothing outside the shape.</summary>
        public bool Matches(World world, Entity entity)
        {
            ComponentType[] actual = world.GetSignature(entity).Components.ToArray();
            return Required.All(actual.Contains) && actual.All(type => Required.Contains(type) || Optional.Contains(type));
        }
    }
}
