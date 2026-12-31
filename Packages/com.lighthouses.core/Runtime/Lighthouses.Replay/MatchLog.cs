using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Lighthouses.Model;

namespace Lighthouses.Replay
{
    /// <summary>A log of a match in memory. It may stop before the end of the match.</summary>
    public sealed class MatchLog
    {
        public MatchLog(MatchLogHeader header, IEnumerable<LoggedMove> moves)
        {
            Header = header ?? throw new ArgumentNullException(nameof(header));
            Moves = new ReadOnlyCollection<LoggedMove>((moves ?? throw new ArgumentNullException(nameof(moves))).ToArray());
        }

        public MatchLogHeader Header { get; }

        public IReadOnlyList<LoggedMove> Moves { get; }

        /// <summary>The same log without everything hidden from this viewer. It has the same lines and events.</summary>
        /// <exception cref="InvalidOperationException">This log is not full: what is hidden here cannot be restored.</exception>
        /// <exception cref="ArgumentException">The viewer is a player who is not in the match.</exception>
        public MatchLog For(Viewer viewer)
        {
            if (Header.Viewer.Kind != ViewerKind.Omniscient)
            {
                throw new InvalidOperationException("Only a full log can be filtered, but this one is for " + Header.Viewer + ".");
            }

            return new MatchLog(Header.For(viewer), Moves.Select(move => move.For(viewer)));
        }
    }
}
