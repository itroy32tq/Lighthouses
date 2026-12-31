using System;

namespace Lighthouses.Model
{
    /// <summary>
    /// The move is against the rules, or it came from a player who does not decide now (ADR 0005). The match has not
    /// changed.
    /// </summary>
    public sealed class IllegalMoveException : ArgumentException
    {
        public IllegalMoveException(string message)
            : base(message)
        {
        }
    }
}
