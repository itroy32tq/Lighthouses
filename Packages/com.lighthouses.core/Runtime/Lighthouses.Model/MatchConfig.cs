using System;

namespace Lighthouses.Model
{
    /// <summary>Everything that defines a match before the first move (ADR 0005): the same config gives the same match.</summary>
    public sealed class MatchConfig
    {
        /// <remarks>Whether the rules allow this number of players is checked when the match is created.</remarks>
        /// <exception cref="ArgumentNullException">There are no rules.</exception>
        public MatchConfig(RulesConfig rules, int playerCount, ulong seed)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            PlayerCount = playerCount;
            Seed = seed;
        }

        public RulesConfig Rules { get; }

        public int PlayerCount { get; }

        /// <summary>The caller chooses it: the core never takes a seed from a clock.</summary>
        public ulong Seed { get; }
    }
}
