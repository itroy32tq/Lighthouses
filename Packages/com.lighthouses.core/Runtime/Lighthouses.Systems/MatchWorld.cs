using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Arch.Core;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>
    /// The ECS world of one match with its rules and the index from stable ids to entities (ADR 0004). Entities live as
    /// long as the match, so the index never changes.
    /// </summary>
    /// <remarks>
    /// Structural changes, adding or removing a component, are forbidden inside a query: collect the ids first, then
    /// change the entities one by one through the index. They also move the entity, so a <c>ref</c> to a component
    /// taken before the change is no longer valid.
    /// </remarks>
    internal sealed class MatchWorld : IDisposable
    {
        private readonly Entity[] _cards;
        private readonly Entity[] _lighthouses;
        private readonly Entity[] _players;
        private bool _disposed;

        private MatchWorld(World world, MatchSnapshot snapshot, ulong? entityOrderSeed)
        {
            World = world;
            Rules = snapshot.Rules;
            Viewers = new ReadOnlyCollection<Viewer>(Enumerable.Range(0, snapshot.PlayerCount)
                .Select(number => Viewer.Player(new Seat(number)))
                .Append(Viewer.Spectator)
                .ToArray());

            _players = new Entity[snapshot.PlayerCount];
            _lighthouses = new Entity[snapshot.Lighthouses.Count];
            _cards = new Entity[snapshot.Cards.Count];

            var creations = new List<Action> { () => Match = CreateMatch(world, snapshot) };
            creations.AddRange(_players.Select((_, i) => (Action)(() => _players[i] = CreatePlayer(world, new Seat(i), snapshot.Players[i]))));
            creations.AddRange(_lighthouses.Select((_, i) => (Action)(() => _lighthouses[i] = CreateLighthouse(world, new LighthouseId(i), snapshot.Lighthouses[i]))));
            creations.AddRange(_cards.Select((_, i) => (Action)(() => _cards[i] = CreateCard(world, new CardId(i), snapshot.Cards[i]))));
            if (entityOrderSeed is ulong seed)
            {
                RandomState.FromSeed(seed).Shuffle(creations);
            }

            foreach (Action create in creations)
            {
                create();
            }
        }

        public World World { get; }

        public RulesConfig Rules { get; }

        /// <summary>Everybody with a mask in <see cref="CardKnowledge"/>: the players in turn order, then the spectator.</summary>
        public IReadOnlyList<Viewer> Viewers { get; }

        public int PlayerCount => _players.Length;

        /// <summary>The only match entity.</summary>
        public Entity Match { get; private set; }

        /// <summary>Checks the snapshot and builds a world from it. The caller disposes the world.</summary>
        /// <param name="snapshot">The state of the match.</param>
        /// <param name="entityOrderSeed">See <see cref="MatchDiagnostics.EntityOrderSeed"/>.</param>
        /// <exception cref="ArgumentException">The snapshot breaks an invariant.</exception>
        public static MatchWorld FromSnapshot(MatchSnapshot snapshot, ulong? entityOrderSeed = null)
        {
            SnapshotValidator.Validate(snapshot);
            var world = World.Create();
            try
            {
                return new MatchWorld(world, snapshot, entityOrderSeed);
            }
            catch
            {
                World.Destroy(world);
                throw;
            }
        }

        public Entity Find(CardId id) => _cards[id.Number];

        public Entity Find(LighthouseId id) => _lighthouses[id.Number];

        public Entity Find(Seat seat) => _players[seat.Number];

        /// <summary>What the points and the end of the match depend on, indexed by the <see cref="LighthouseId"/> number.</summary>
        public ScoringCell[] ScoringCells() =>
            _lighthouses.Select(lighthouse => new ScoringCell(OwnerOf(lighthouse), World.Get<Lighthouse>(lighthouse).Keeper)).ToArray();

        /// <summary>The whole state by stable ids. Does not check the invariants of the match, only of the world itself.</summary>
        /// <exception cref="InvalidOperationException">The world has entities, components or ids it must not have.</exception>
        public MatchSnapshot ExportSnapshot()
        {
            CheckEntities();
            return new MatchSnapshot(
                Rules,
                Rules.Version,
                World.Get<MatchState>(Match),
                World.Get<RandomState>(Match),
                World.Get<KnownLighthouses>(Match),
                World.Has<PendingAttack>(Match) ? World.Get<PendingAttack>(Match) : (PendingAttack?)null,
                World.Has<MatchResult>(Match) ? World.Get<MatchResult>(Match) : (MatchResult?)null,
                _players.Select(player => World.Get<KnownLighthouses>(player)),
                _lighthouses.Select(lighthouse => new LighthouseSnapshot(
                    World.Get<Lighthouse>(lighthouse).Keeper,
                    OwnerOf(lighthouse))),
                _cards.Select(card => new CardSnapshot(World.Get<CardLocation>(card), World.Get<CardKnowledge>(card))));
        }

        /// <summary>Checks the whole state: a problem is an error of the core, not of its caller.</summary>
        /// <exception cref="InvalidOperationException">The world or the match breaks an invariant.</exception>
        public void CheckInvariants()
        {
            IReadOnlyList<string> problems = SnapshotValidator.FindProblems(ExportSnapshot());
            if (problems.Count > 0)
            {
                throw new InvalidOperationException("The match is broken: " + string.Join(" ", problems));
            }
        }

        /// <summary>Can be called again without harm.</summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                World.Destroy(World);
            }
        }

        private Seat OwnerOf(Entity lighthouse) => World.Has<Lit>(lighthouse) ? World.Get<Lit>(lighthouse).Owner : Seat.None;

        private static Entity CreateMatch(World world, MatchSnapshot snapshot)
        {
            Entity match = ComponentRegistry.Match.Create(world);
            world.Set(match, snapshot.State);
            world.Set(match, snapshot.Random);
            world.Set(match, snapshot.PublicKnowledge);
            if (snapshot.PendingAttack is PendingAttack attack)
            {
                world.Add(match, attack);
            }

            if (snapshot.Result is MatchResult result)
            {
                world.Add(match, result);
            }

            return match;
        }

        private static Entity CreatePlayer(World world, Seat seat, KnownLighthouses known)
        {
            Entity player = ComponentRegistry.Player.Create(world);
            world.Set(player, new Player(seat));
            world.Set(player, known);
            return player;
        }

        private static Entity CreateLighthouse(World world, LighthouseId id, LighthouseSnapshot snapshot)
        {
            Entity lighthouse = ComponentRegistry.Lighthouse.Create(world);
            world.Set(lighthouse, new Lighthouse(id, snapshot.Keeper));
            if (!snapshot.Owner.IsNone)
            {
                world.Add(lighthouse, new Lit(snapshot.Owner));
            }

            return lighthouse;
        }

        private static Entity CreateCard(World world, CardId id, CardSnapshot snapshot)
        {
            Entity card = ComponentRegistry.Card.Create(world);
            world.Set(card, new Card(id));
            world.Set(card, snapshot.Location);
            world.Set(card, snapshot.Knowledge);
            return card;
        }

        /// <summary>
        /// The snapshot is read through the index and loses the ids, so a stray entity or a wrong id would go unnoticed.
        /// </summary>
        private void CheckEntities()
        {
            int expected = 1 + _players.Length + _lighthouses.Length + _cards.Length;
            if (World.Size != expected)
            {
                throw new InvalidOperationException("The world must have " + expected + " entities, not " + World.Size + ".");
            }

            CheckShape(ComponentRegistry.Match, Match, "The match");
            for (int i = 0; i < _players.Length; i++)
            {
                var seat = new Seat(i);
                CheckShape(ComponentRegistry.Player, _players[i], seat.ToString());
                CheckId(seat, World.Get<Player>(_players[i]).Seat);
            }

            for (int i = 0; i < _lighthouses.Length; i++)
            {
                var id = new LighthouseId(i);
                CheckShape(ComponentRegistry.Lighthouse, _lighthouses[i], id.ToString());
                CheckId(id, World.Get<Lighthouse>(_lighthouses[i]).Id);

                // In a snapshot it would look like a dark lighthouse.
                if (World.Has<Lit>(_lighthouses[i]) && World.Get<Lit>(_lighthouses[i]).Owner.IsNone)
                {
                    throw new InvalidOperationException(id + " is lit but has no owner.");
                }
            }

            for (int i = 0; i < _cards.Length; i++)
            {
                var id = new CardId(i);
                CheckShape(ComponentRegistry.Card, _cards[i], id.ToString());
                CheckId(id, World.Get<Card>(_cards[i]).Id);
            }
        }

        private void CheckShape(EntityShape shape, Entity entity, string name)
        {
            if (!shape.Matches(World, entity))
            {
                throw new InvalidOperationException(name + " has wrong components: " + World.GetSignature(entity) + ".");
            }
        }

        private static void CheckId<T>(T expected, T actual)
            where T : struct, IEquatable<T>
        {
            if (!expected.Equals(actual))
            {
                throw new InvalidOperationException("The entity of " + expected + " has the id " + actual + ".");
            }
        }
    }
}
