using System;

namespace Lighthouses.Replay
{
    /// <summary>The core does not do what the log says: the rules have changed, or the log is spoiled.</summary>
    public sealed class ReplayMismatchException : Exception
    {
        public ReplayMismatchException(int line, string what, string recorded, string actual)
            : base("Line " + line + ": " + what + " differs. Recorded: " + recorded + ". Actual: " + actual + ".")
        {
            Line = line;
            Recorded = recorded;
            Actual = actual;
        }

        /// <summary>The line of the log file, counted from 1.</summary>
        public int Line { get; }

        /// <summary>What the log says, as it is written there.</summary>
        public string Recorded { get; }

        /// <summary>What the core gives now, in the same form.</summary>
        public string Actual { get; }
    }
}
