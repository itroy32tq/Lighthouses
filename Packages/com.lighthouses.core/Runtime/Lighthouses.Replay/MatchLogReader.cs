using System;
using System.Collections.Generic;
using System.IO;

namespace Lighthouses.Replay
{
    /// <summary>Reads what <see cref="MatchLogWriter"/> writes, and nothing else: an unknown field is an error too.</summary>
    public static class MatchLogReader
    {
        /// <exception cref="LogFormatException">A line is spoiled, or the format is not supported.</exception>
        public static MatchLog Read(TextReader input)
        {
            if (input is null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            MatchLogHeader header = ReadLine(1, input.ReadLine() ?? string.Empty, LogJson.ReadHeader);
            var moves = new List<LoggedMove>();
            while (input.ReadLine() is string line)
            {
                moves.Add(ReadLine(moves.Count + 2, line, LogJson.ReadMove));
            }

            return new MatchLog(header, moves);
        }

        private static T ReadLine<T>(int number, string line, Func<string, T> read)
        {
            try
            {
                return read(line);
            }
            catch (FormatException problem)
            {
                throw new LogFormatException(number, problem.Message, problem);
            }
        }
    }
}
