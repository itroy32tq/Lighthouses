using System;
using System.Collections.Generic;
using System.Linq;
using Arch.Core;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Testing;
using NUnit.Framework;
using static Lighthouses.Testing.Cards;

namespace Lighthouses.Systems.Tests
{
    public class MatchWorldTests
    {
        /// <summary>
        /// For each component, a change that must be visible in the snapshot. The components in
        /// <see cref="_onlyIds"/> hold nothing but an id, which is the index in a list of the snapshot.
        /// </summary>
        private static readonly Dictionary<Type, Action<MatchWorld>> _changes = new Dictionary<Type, Action<MatchWorld>>
        {
            [typeof(CardLocation)] = world => world.World.Get<CardLocation>(world.Find(new CardId(7))).Position = 1000,
            [typeof(CardKnowledge)] = world => world.World.Get<CardKnowledge>(world.Find(new CardId(7))).Masks ^= 1,
            [typeof(Lighthouse)] = world => world.World.Get<Lighthouse>(world.Find(new LighthouseId(2))).Keeper = new KeeperId(3),
            [typeof(Lit)] = world => world.World.Add(world.Find(new LighthouseId(2)), new Lit(new Seat(1))),
            [typeof(KnownLighthouses)] = world => world.World.Get<KnownLighthouses>(world.Find(new Seat(1))).CellMask ^= 1,
            [typeof(MatchState)] = world => world.World.Get<MatchState>(world.Match).TurnNumber++,
            [typeof(RandomState)] = world => world.World.Get<RandomState>(world.Match).NextUInt64(),
            [typeof(PendingAttack)] = world => world.World.Add(world.Match, new PendingAttack(new CardId(40), new LighthouseId(2), new Seat(0))),
            [typeof(MatchResult)] = world => world.World.Add(world.Match, new MatchResult(EndReason.AllLit, 1)),
        };

        private static readonly Type[] _onlyIds = { typeof(Card), typeof(Player) };

        private static IEnumerable<TestCaseData> Snapshots()
        {
            yield return Case("Start2", Scenario.ForPlayers(2).Build());
            yield return Case("Start4", Scenario.ForPlayers(4).Build());
            yield return Case("Middle", Scenario.ForPlayers(3)
                .Hand(0, Storm, Oil(3)).Hand(2, Boat).Discard(Oil(1), Anchor).DeckTop(Spyglass)
                .Keeper(0, 11).Lit(3, 1).Lit(4, 2).Known(0, 1, 2).KnownToAll(7).Turn(2).TurnNumber(17).Build());
            yield return Case("Reaction", Scenario.ForPlayers(2).Lit(3, 0).Turn(1).Attack(Boat, 3).Build());
            yield return Case("Ended", Ended());
        }

        [TestCaseSource(nameof(Snapshots))]
        public void SnapshotToWorldToSnapshot_IsTheSame(MatchSnapshot snapshot)
        {
            using (var world = MatchWorld.FromSnapshot(snapshot))
            {
                Assert.That(world.ExportSnapshot(), Is.EqualTo(snapshot));
            }
        }

        [Test]
        public void InvalidSnapshot_IsRejected()
        {
            MatchSnapshot valid = Scenario.ForPlayers(2).Build();
            MatchSnapshot broken = Copy(valid, new MatchState(new Seat(0), -1, 60, Phase.Action), null, valid.Lighthouses);

            Assert.That(() => MatchWorld.FromSnapshot(broken), Throws.ArgumentException);
        }

        [Test]
        public void Find_ReturnsTheEntityWithTheId()
        {
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(3).Build()))
            {
                Assert.That(world.PlayerCount, Is.EqualTo(3));
                Assert.That(world.World.Get<Card>(world.Find(new CardId(59))).Id, Is.EqualTo(new CardId(59)));
                Assert.That(world.World.Get<Lighthouse>(world.Find(new LighthouseId(11))).Id, Is.EqualTo(new LighthouseId(11)));
                Assert.That(world.World.Get<Player>(world.Find(new Seat(2))).Seat, Is.EqualTo(new Seat(2)));
                Assert.That(world.World.Has<MatchState>(world.Match), Is.True);
            }
        }

        [Test]
        public void Registry_HasEveryComponentOfTheModel()
        {
            Type[] components = typeof(Card).Assembly.GetTypes()
                .Where(type => type.Namespace == typeof(Card).Namespace && !type.IsNested)
                .ToArray();

            Assert.That(ComponentRegistry.All.Select(component => component.Type), Is.EquivalentTo(components));
        }

        private static IEnumerable<Type> RegisteredComponents() => ComponentRegistry.All.Select(component => component.Type);

        [TestCaseSource(nameof(RegisteredComponents))]
        public void ChangeOfAnyComponent_IsVisibleInTheSnapshot(Type component)
        {
            if (_onlyIds.Contains(component))
            {
                Assert.That(component.GetFields(), Has.Length.EqualTo(1), "The component is not just an id anymore: add a change for it.");
                return;
            }

            Assert.That(_changes.ContainsKey(component), Is.True, "Add the component to the snapshot and a change for it here.");
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Build()))
            {
                MatchSnapshot before = world.ExportSnapshot();

                _changes[component](world);

                Assert.That(world.ExportSnapshot(), Is.Not.EqualTo(before));
            }
        }

        [Test]
        public void PublicKnowledge_IsExportedSeparatelyFromPlayers()
        {
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Build()))
            {
                world.World.Get<KnownLighthouses>(world.Match).CellMask = 5;

                MatchSnapshot snapshot = world.ExportSnapshot();

                Assert.That(snapshot.PublicKnowledge.CellMask, Is.EqualTo(5));
                Assert.That(snapshot.Players.Select(player => player.CellMask), Is.All.Zero);
            }
        }

        private static IEnumerable<TestCaseData> BrokenWorlds()
        {
            yield return Break("StrayEntity", world => world.World.Create(new Card(new CardId(0))), "must have 75 entities, not 76");
            yield return Break("CardId", world => world.World.Get<Card>(world.Find(new CardId(3))).Id = new CardId(4), "has the id");
            yield return Break("LighthouseId", world => world.World.Get<Lighthouse>(world.Find(new LighthouseId(3))).Id = default, "has the id");
            yield return Break("Seat", world => world.World.Get<Player>(world.Find(new Seat(1))).Seat = new Seat(0), "has the id");
            yield return Break("LitWithoutOwner", world => world.World.Add(world.Find(new LighthouseId(3)), new Lit(Seat.None)), "is lit but has no owner");
            yield return Break("MissingComponent", world => world.World.Remove<CardKnowledge>(world.Find(new CardId(3))), "wrong components");
            yield return Break("ForeignComponent", world => world.World.Add(world.Find(new CardId(3)), new Lit(new Seat(0))), "wrong components");
        }

        [TestCaseSource(nameof(BrokenWorlds))]
        public void BrokenWorld_IsNotExported(object breakWorld, string message)
        {
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Build()))
            {
                ((Action<MatchWorld>)breakWorld)(world);

                Assert.That(() => world.ExportSnapshot(), Throws.InvalidOperationException.With.Message.Contains(message));
            }
        }

        [Test]
        public void CheckInvariants_RejectsAnImpossibleState()
        {
            using (var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Build()))
            {
                Assert.That(() => world.CheckInvariants(), Throws.Nothing);

                world.World.Get<MatchState>(world.Match).TurnNumber = -1;

                Assert.That(() => world.CheckInvariants(), Throws.InvalidOperationException.With.Message.Contains("turn number"));
            }
        }

        [Test]
        public void Dispose_CanBeCalledTwice()
        {
            var world = MatchWorld.FromSnapshot(Scenario.ForPlayers(2).Build());
            world.Dispose();

            Assert.That(() => world.Dispose(), Throws.Nothing);
        }

        private static TestCaseData Case(string name, MatchSnapshot snapshot) => new TestCaseData(snapshot).SetName("{m}(" + name + ")");

        private static TestCaseData Break(string name, Action<MatchWorld> change, string message) =>
            new TestCaseData(change, message).SetName("{m}(" + name + ")");

        /// <summary>Seat 0 has won with five lighthouses; <see cref="Scenario"/> does not build ended matches.</summary>
        private static MatchSnapshot Ended()
        {
            MatchSnapshot last = Scenario.ForPlayers(2).Lit(0, 0).Lit(1, 0).Lit(2, 0).Lit(3, 0).Build();
            LighthouseSnapshot[] lighthouses = last.Lighthouses.ToArray();
            lighthouses[4] = new LighthouseSnapshot(lighthouses[4].Keeper, new Seat(0));
            return Copy(last, new MatchState(new Seat(0), 9, 60, Phase.Ended), new MatchResult(EndReason.LighthouseCount, 1), lighthouses);
        }

        private static MatchSnapshot Copy(MatchSnapshot source, MatchState state, MatchResult? result, IEnumerable<LighthouseSnapshot> lighthouses) =>
            new MatchSnapshot(
                source.Rules, source.RulesVersion, state, source.Random, source.PublicKnowledge, source.PendingAttack, result, source.Players, lighthouses, source.Cards);
    }
}
