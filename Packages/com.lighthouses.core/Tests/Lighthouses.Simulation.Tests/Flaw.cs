namespace Lighthouses.Simulation.Tests
{
    /// <summary>What makes a spoiled move illegal, whatever else is in it.</summary>
    internal enum Flaw
    {
        /// <summary>The player does not decide now.</summary>
        Sender = 0,

        /// <summary>A card is not in the hand of the player.</summary>
        CardFromElsewhere = 1,

        /// <summary>The card in the hand has another kind.</summary>
        CardKind = 2,

        /// <summary>The lighthouse is lit, dark or owned when it must not be.</summary>
        Lighthouse = 3,

        /// <summary>An action instead of an answer, or an answer without an attack.</summary>
        Phase = 4,
    }
}
