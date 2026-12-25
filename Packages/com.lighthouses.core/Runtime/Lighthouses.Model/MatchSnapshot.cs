using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Lighthouses.Model.Components;

namespace Lighthouses.Model
{
    /// <summary>
    /// The full state of a match by stable ids (ADR 0007): an immutable value, independent of the ECS world.
    /// </summary>
    /// <remarks>
    /// The constructor accepts any content, even a broken one: <see cref="SnapshotValidator"/> tells whether a match
    /// can be in this state.
    /// </remarks>
    public sealed class MatchSnapshot : IEquatable<MatchSnapshot>
    {
        public MatchSnapshot(
            RulesConfig rules,
            string rulesVersion,
            MatchState state,
            RandomState random,
            KnownLighthouses publicKnowledge,
            PendingAttack? pendingAttack,
            MatchResult? result,
            IEnumerable<KnownLighthouses> players,
            IEnumerable<LighthouseSnapshot> lighthouses,
            IEnumerable<CardSnapshot> cards)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            RulesVersion = rulesVersion ?? throw new ArgumentNullException(nameof(rulesVersion));
            State = state;
            Random = random;
            PublicKnowledge = publicKnowledge;
            PendingAttack = pendingAttack;
            Result = result;
            Players = Copy(players, nameof(players));
            Lighthouses = Copy(lighthouses, nameof(lighthouses));
            Cards = Copy(cards, nameof(cards));
        }

        public RulesConfig Rules { get; }

        /// <summary>The version recorded with the snapshot; must match <see cref="RulesConfig.Version"/> of the rules.</summary>
        public string RulesVersion { get; }

        public int PlayerCount => Players.Count;

        public MatchState State { get; }

        public RandomState Random { get; }

        /// <summary>The dark lighthouses whose keeper everybody knows, even the spectator.</summary>
        public KnownLighthouses PublicKnowledge { get; }

        /// <summary>Present only in <see cref="Phase.Reaction"/>.</summary>
        public PendingAttack? PendingAttack { get; }

        /// <summary>Present only in <see cref="Phase.Ended"/>.</summary>
        public MatchResult? Result { get; }

        /// <summary>What each player knows: the index is the <see cref="Seat"/> number.</summary>
        public IReadOnlyList<KnownLighthouses> Players { get; }

        /// <summary>The index is the <see cref="LighthouseId"/> number.</summary>
        public IReadOnlyList<LighthouseSnapshot> Lighthouses { get; }

        /// <summary>The index is the <see cref="CardId"/> number.</summary>
        public IReadOnlyList<CardSnapshot> Cards { get; }

        public static bool operator ==(MatchSnapshot? left, MatchSnapshot? right) => left is null ? right is null : left.Equals(right);

        public static bool operator !=(MatchSnapshot? left, MatchSnapshot? right) => !(left == right);

        public bool Equals(MatchSnapshot? other) =>
            other is not null
            && Rules.Equals(other.Rules)
            && RulesVersion == other.RulesVersion
            && State.Equals(other.State)
            && Random.Equals(other.Random)
            && PublicKnowledge.CellMask == other.PublicKnowledge.CellMask
            && Nullable.Equals(PendingAttack, other.PendingAttack)
            && Nullable.Equals(Result, other.Result)
            && Players.Select(player => player.CellMask).SequenceEqual(other.Players.Select(player => player.CellMask))
            && Lighthouses.SequenceEqual(other.Lighthouses)
            && Cards.SequenceEqual(other.Cards);

        public override bool Equals(object? obj) => Equals(obj as MatchSnapshot);

        // The random state and the counters tell the states of a match apart well enough.
        public override int GetHashCode() =>
            HashCode.Combine(RulesVersion, State.TurnNumber, State.NextPosition, State.Phase, Random.S0, Random.S1);

        private static IReadOnlyList<T> Copy<T>(IEnumerable<T> items, string parameter) =>
            new ReadOnlyCollection<T>((items ?? throw new ArgumentNullException(parameter)).ToArray());
    }
}
