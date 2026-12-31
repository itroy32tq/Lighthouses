using System;

namespace Lighthouses.Replay
{
    /// <summary>A line of a log cannot be read.</summary>
    public sealed class LogFormatException : FormatException
    {
        public LogFormatException(int line, string problem, Exception? inner = null)
            : base("Line " + line + ": " + problem, inner)
        {
            Line = line;
        }

        /// <summary>Counted from 1.</summary>
        public int Line { get; }
    }
}
