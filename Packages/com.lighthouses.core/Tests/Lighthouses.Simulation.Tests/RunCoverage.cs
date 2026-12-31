using System.Collections.Generic;
using Lighthouses.Model;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>What has happened in random runs: a run that never meets a rule does not check it.</summary>
    internal sealed class RunCoverage
    {
        public HashSet<MoveKind> Moves { get; } = new HashSet<MoveKind>();

        public HashSet<MatchEventKind> Events { get; } = new HashSet<MatchEventKind>();

        public HashSet<EndReason> Ends { get; } = new HashSet<EndReason>();

        public HashSet<Flaw> Flaws { get; } = new HashSet<Flaw>();

        /// <summary>How many times the discard pile became the deck.</summary>
        public int Reshuffles { get; set; }

        /// <summary>How many different states looked the same to a viewer.</summary>
        public int IndistinguishableStates { get; set; }
    }
}
