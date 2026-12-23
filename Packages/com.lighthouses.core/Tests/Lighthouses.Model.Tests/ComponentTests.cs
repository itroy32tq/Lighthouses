using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Lighthouses.Model.Components;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    public class ComponentTests
    {
        private static readonly Type[] _components = typeof(Card).Assembly.GetTypes()
            .Where(type => type.Namespace == "Lighthouses.Model.Components")
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToArray();

        [Test]
        public void Namespace_HoldsTheElevenComponents()
        {
            // A new component must also reach the component registry and the snapshot (ADR 0007).
            string[] expected =
            {
                "Card", "CardKnowledge", "CardLocation", "KnownLighthouses", "Lighthouse", "Lit",
                "MatchResult", "MatchState", "PendingAttack", "Player", "RandomState",
            };

            Assert.That(_components.Select(type => type.Name), Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(_components))]
        public void Component_IsUnmanagedStruct(Type component)
        {
            var references = new List<string>();

            CollectReferences(component, component.Name, references);

            Assert.That(component.IsValueType, Is.True, component.Name + " is not a struct");
            Assert.That(references, Is.Empty);
        }

        [Test]
        public void CollectReferences_FindsNestedReference()
        {
            var references = new List<string>();

            CollectReferences(typeof(Outer), nameof(Outer), references);

            Assert.That(references, Is.EqualTo(new[] { "Outer.Inner.Name: System.String" }));
        }

        private static void CollectReferences(Type type, string path, List<string> references)
        {
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                Type fieldType = field.FieldType;
                string where = path + "." + field.Name;
                if (fieldType.IsPrimitive || fieldType.IsEnum || fieldType.IsPointer)
                {
                    continue;
                }

                if (fieldType.IsValueType)
                {
                    CollectReferences(fieldType, where, references);
                }
                else
                {
                    references.Add(where + ": " + fieldType.FullName);
                }
            }
        }

        // The bait types are only inspected by reflection, never assigned.
#pragma warning disable CS0649
        private struct Outer
        {
            public int Count;
            public Holder Inner;
        }

        private struct Holder
        {
            public string Name;
        }
#pragma warning restore CS0649
    }
}
