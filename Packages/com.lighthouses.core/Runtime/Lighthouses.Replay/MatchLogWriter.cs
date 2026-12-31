using System;
using System.IO;

namespace Lighthouses.Replay
{
    /// <summary>
    /// Writes a log line by line as JSON Lines (ADR 0006). The same log always gives the same characters, whatever the
    /// system: write them in UTF-8 without a byte order mark.
    /// </summary>
    public sealed class MatchLogWriter
    {
        private readonly TextWriter _output;

        /// <summary>Writes the header at once.</summary>
        /// <param name="output">Stays open; the caller closes it.</param>
        /// <param name="header">The first line.</param>
        public MatchLogWriter(TextWriter output, MatchLogHeader header)
        {
            _output = output ?? throw new ArgumentNullException(nameof(output));
            WriteLine(LogJson.Write(header ?? throw new ArgumentNullException(nameof(header))));
        }

        /// <summary>Writes a whole log.</summary>
        public static void Write(TextWriter output, MatchLog log)
        {
            if (log is null)
            {
                throw new ArgumentNullException(nameof(log));
            }

            var writer = new MatchLogWriter(output, log.Header);
            foreach (LoggedMove move in log.Moves)
            {
                writer.Write(move);
            }
        }

        public void Write(LoggedMove move) => WriteLine(LogJson.Write(move ?? throw new ArgumentNullException(nameof(move))));

        // Not TextWriter.WriteLine: its line end depends on the system.
        private void WriteLine(string line) => _output.Write(line + "\n");
    }
}
