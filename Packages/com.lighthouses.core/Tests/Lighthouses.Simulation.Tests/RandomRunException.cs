using System;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>A random run has found an error. The message has everything to repeat the match.</summary>
    internal sealed class RandomRunException : Exception
    {
        public RandomRunException(string message, Exception inner)
            : base(message, inner)
        {
        }
    }
}
