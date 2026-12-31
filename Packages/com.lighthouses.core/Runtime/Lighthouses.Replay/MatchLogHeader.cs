using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Lighthouses.Model;

namespace Lighthouses.Replay
{
    /// <summary>The first line of a log: what defines the match, and for whom the log is written (ADR 0006).</summary>
    public sealed class MatchLogHeader
    {
        /// <param name="engine">See <see cref="Engine"/>.</param>
        /// <param name="rules">The rules of the match.</param>
        /// <param name="playerCount">The number of players.</param>
        /// <param name="seed">Must be there in a full log, and only there.</param>
        /// <param name="viewer">For whom the log is written.</param>
        /// <param name="setupEvents">The events before the first move, as this viewer sees them.</param>
        /// <exception cref="ArgumentException">The values contradict each other.</exception>
        public MatchLogHeader(
            string engine, RulesConfig rules, int playerCount, ulong? seed, Viewer viewer, IEnumerable<MatchEvent> setupEvents)
        {
            Engine = engine ?? throw new ArgumentNullException(nameof(engine));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            rules.ValidatePlayerCount(playerCount);
            PlayerView.CheckViewer(viewer, playerCount);
            if (seed.HasValue != (viewer.Kind == ViewerKind.Omniscient))
            {
                throw new ArgumentException(seed.HasValue ? "The seed must be hidden from " + viewer + "." : "A full log needs the seed.", nameof(seed));
            }

            PlayerCount = playerCount;
            Seed = seed;
            Viewer = viewer;
            SetupEvents = new ReadOnlyCollection<MatchEvent>((setupEvents ?? throw new ArgumentNullException(nameof(setupEvents))).ToArray());
        }

        /// <summary>The version of the core that wrote the log, for information only.</summary>
        public string Engine { get; }

        public RulesConfig Rules { get; }

        public int PlayerCount { get; }

        /// <summary><c>null</c> when the log is not full: with the seed everything hidden can be found.</summary>
        public ulong? Seed { get; }

        public Viewer Viewer { get; }

        public IReadOnlyList<MatchEvent> SetupEvents { get; }

        internal MatchLogHeader For(Viewer viewer) => new MatchLogHeader(
            Engine,
            Rules,
            PlayerCount,
            viewer.Kind == ViewerKind.Omniscient ? Seed : null,
            viewer,
            SetupEvents.Select(e => EventFilter.Redact(e, viewer)));
    }
}
