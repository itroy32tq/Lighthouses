using System;
using Lighthouses.Model;
using Lighthouses.Replay;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>A random run has found an error. The message has everything to repeat the match.</summary>
    internal sealed class RandomRunException : Exception
    {
        public RandomRunException(string message, MatchConfig config, MatchLog? log, Exception inner)
            : base(message, inner)
        {
            Config = config;
            Log = log;
        }

        public MatchConfig Config { get; }

        /// <summary>The full log up to the error; <c>null</c> when even the setup has failed.</summary>
        public MatchLog? Log { get; }
    }
}
