using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Arch.Core;
using NUnit.Framework;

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

        private const BindingFlags VisibleMembers =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly string _archAssemblyName = typeof(World).Assembly.GetName().Name!;

        [TestCase(ModelAssembly)]
        [TestCase(ReplayAssembly)]
        public void Assembly_DoesNotReferenceArch(string assemblyName)
        {
            IEnumerable<string?> references = Assembly.Load(assemblyName).GetReferencedAssemblies().Select(reference => reference.Name);

            Assert.That(references, Has.None.EqualTo(_archAssemblyName));
        }

        [Test]
        public void SystemsAssembly_HasNoPublicTypes()
        {
            Type[] publicTypes = Assembly.Load(SystemsAssembly).GetExportedTypes();

            Assert.That(publicTypes, Is.Empty);
        }

        [TestCase(SimulationAssembly)]
        [TestCase(SystemsAssembly)]
        public void PublicApi_DoesNotExposeArchTypes(string assemblyName)
        {
            var violations = new List<string>();
            foreach (Type type in Assembly.Load(assemblyName).GetExportedTypes())
            {
                CollectViolations(type, type.FullName!, violations);
            }

            Assert.That(violations, Is.Empty);
        }

        private static void CollectViolations(Type type, string owner, List<string> violations)
        {
            Check(type.BaseType, owner + " base type", violations);
            foreach (Type contract in type.GetInterfaces())
            {
                Check(contract, owner + " interface", violations);
            }

            foreach (Type argument in type.IsGenericTypeDefinition ? type.GetGenericArguments() : Type.EmptyTypes)
            {
                foreach (Type constraint in argument.GetGenericParameterConstraints())
                {
                    Check(constraint, owner + " generic constraint", violations);
                }
            }

            foreach (MemberInfo member in type.GetMembers(VisibleMembers).Where(IsVisibleOutside))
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
                default:
                    // Nested types are checked on their own: GetExportedTypes lists the visible ones.
                    return false;
            }
        }

        private static void Check(Type? type, string where, List<string> violations)
        {
            if (type == null)
            {
                return;
            }

            if (type.HasElementType)
            {
                Check(type.GetElementType(), where, violations);
                return;
            }

            if (type.Assembly.GetName().Name == _archAssemblyName)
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
    }
}
