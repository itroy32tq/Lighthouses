using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Arch.Core;
using NUnit.Framework;
using Schedulers;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>
    /// Keeps the module boundaries from ADR 0004, 0005 and 0006: the ECS stays behind the facade.
    /// </summary>
    public class ArchitectureTests
    {
        private const string ModelAssembly = "Lighthouses.Model";
        private const string SystemsAssembly = "Lighthouses.Systems";
        private const string SimulationAssembly = "Lighthouses.Simulation";
        private const string ReplayAssembly = "Lighthouses.Replay";

        private const BindingFlags DeclaredMembers =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        /// <summary>
        /// Every assembly in Plugins/Arch: Arch and the libraries shipped with it (see CREDITS.md).
        /// </summary>
        private static readonly HashSet<string> _ecsAssemblies = new HashSet<string>
        {
            "Arch",
            "Arch.LowLevel",
            "Schedulers",
            "Collections.Pooled",
            "CommunityToolkit.HighPerformance",
            "Microsoft.Extensions.ObjectPool",
            "System.Runtime.CompilerServices.Unsafe",
        };

        [TestCase(ModelAssembly)]
        [TestCase(ReplayAssembly)]
        public void Assembly_DoesNotReferenceEcsAssemblies(string assemblyName)
        {
            IEnumerable<string?> references = Assembly.Load(assemblyName).GetReferencedAssemblies().Select(reference => reference.Name);

            Assert.That(references.Where(name => name != null && _ecsAssemblies.Contains(name)), Is.Empty);
        }

        [Test]
        public void SystemsAssembly_HasNoPublicTypes()
        {
            Type[] publicTypes = Assembly.Load(SystemsAssembly).GetExportedTypes();

            Assert.That(publicTypes, Is.Empty);
        }

        [TestCase(SimulationAssembly)]
        [TestCase(SystemsAssembly)]
        public void PublicApi_DoesNotExposeEcsTypes(string assemblyName)
        {
            var violations = new List<string>();
            foreach (Type type in Assembly.Load(assemblyName).GetTypes().Where(type => type.IsPublic))
            {
                CollectViolations(type, violations);
            }

            Assert.That(violations, Is.Empty);
        }

        [TestCase(typeof(Bait.ReturnsScheduler), "ArchitectureTests+Bait+ReturnsScheduler.Create result: Schedulers.JobScheduler")]
        [TestCase(typeof(Bait.ConstrainedMethod), "ArchitectureTests+Bait+ConstrainedMethod.Each generic constraint: Arch.Core.World")]
        [TestCase(typeof(Bait.WithProtectedNested), "ArchitectureTests+Bait+WithProtectedNested+Hook.World: Arch.Core.World")]
        [TestCase(typeof(Bait.ConstrainedType<>), "ArchitectureTests+Bait+ConstrainedType`1 generic constraint: Arch.Core.World")]
        [TestCase(typeof(Bait.WorldList), "ArchitectureTests+Bait+WorldList base type: Arch.Core.World")]
        public void CollectViolations_FindsEcsTypeInSignature(Type bait, string expected)
        {
            var violations = new List<string>();

            CollectViolations(bait, violations);

            Assert.That(violations, Has.Member(expected));
        }

        [Test]
        public void CollectViolations_IgnoresPrivateMembers()
        {
            var violations = new List<string>();

            CollectViolations(typeof(Bait.HidesWorld), violations);

            Assert.That(violations, Is.Empty);
        }

        private static void CollectViolations(Type type, List<string> violations)
        {
            string owner = type.FullName!.Substring(type.Namespace!.Length + 1);

            Check(type.BaseType, owner + " base type", violations);
            foreach (Type contract in type.GetInterfaces())
            {
                Check(contract, owner + " interface", violations);
            }

            if (type.IsGenericTypeDefinition)
            {
                CheckConstraints(type.GetGenericArguments(), owner, violations);
            }

            foreach (MemberInfo member in type.GetMembers(DeclaredMembers).Where(IsVisibleOutside))
            {
                string where = owner + "." + member.Name;
                switch (member)
                {
                    case FieldInfo field:
                        Check(field.FieldType, where, violations);
                        break;
                    case PropertyInfo property:
                        Check(property.PropertyType, where, violations);
                        break;
                    case EventInfo @event:
                        Check(@event.EventHandlerType, where, violations);
                        break;
                    case MethodBase method:
                        if (method is MethodInfo withResult)
                        {
                            Check(withResult.ReturnType, where + " result", violations);
                        }

                        foreach (ParameterInfo parameter in method.GetParameters())
                        {
                            Check(parameter.ParameterType, where + " parameter " + parameter.Name, violations);
                        }

                        if (method.IsGenericMethodDefinition)
                        {
                            CheckConstraints(method.GetGenericArguments(), where, violations);
                        }

                        break;
                    case Type nested:
                        CollectViolations(nested, violations);
                        break;
                }
            }
        }

        private static bool IsVisibleOutside(MemberInfo member)
        {
            switch (member)
            {
                case FieldInfo field:
                    return field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly;
                case MethodBase method:
                    return method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly;
                case PropertyInfo property:
                    return property.GetAccessors(true).Any(IsVisibleOutside);
                case EventInfo @event:
                    return @event.AddMethod != null && IsVisibleOutside(@event.AddMethod);
                case Type nested:
                    // Protected nested types are visible to subclasses in other assemblies.
                    return nested.IsNestedPublic || nested.IsNestedFamily || nested.IsNestedFamORAssem;
                default:
                    return false;
            }
        }

        private static void CheckConstraints(Type[] genericArguments, string where, List<string> violations)
        {
            foreach (Type argument in genericArguments)
            {
                foreach (Type constraint in argument.GetGenericParameterConstraints())
                {
                    Check(constraint, where + " generic constraint", violations);
                }
            }
        }

        private static void Check(Type? type, string where, List<string> violations)
        {
            if (type == null || type.IsGenericParameter)
            {
                return;
            }

            if (type.HasElementType)
            {
                Check(type.GetElementType(), where, violations);
                return;
            }

            if (_ecsAssemblies.Contains(type.Assembly.GetName().Name!))
            {
                violations.Add(where + ": " + type.FullName);
            }

            if (type.IsGenericType)
            {
                foreach (Type argument in type.GetGenericArguments())
                {
                    Check(argument, where, violations);
                }
            }
        }

        /// <summary>
        /// Types that break the rule on purpose: they prove that the check sees each kind of leak.
        /// </summary>
        private static class Bait
        {
            public class ReturnsScheduler
            {
                public JobScheduler? Create() => null;
            }

            public class ConstrainedMethod
            {
                public void Each<T>()
                    where T : World
                {
                }
            }

            public class WithProtectedNested
            {
                protected class Hook
                {
                    public World? World = null;
                }
            }

            public class ConstrainedType<T>
                where T : World
            {
            }

            public class WorldList : List<World>
            {
            }

            public class HidesWorld
            {
                private readonly World? _world = null;

                public bool HasWorld => _world != null && new Hidden().World != null;

                private class Hidden
                {
                    public World? World = null;
                }
            }
        }
    }
}
