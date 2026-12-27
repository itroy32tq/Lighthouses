using Lighthouses.Model;

namespace Lighthouses.Testing
{
    /// <summary>
    /// Short names of the cards for <see cref="Scenario"/>, meant for <c>using static</c>.
    /// </summary>
    public static class Cards
    {
        public static CardRule Storm => new CardRule(CardKind.Storm, 0);

        public static CardRule Shutters => new CardRule(CardKind.Shutters, 0);

        public static CardRule Boat => new CardRule(CardKind.Boat, 0);

        public static CardRule Anchor => new CardRule(CardKind.Anchor, 0);

        public static CardRule Spyglass => new CardRule(CardKind.Spyglass, 0);

        public static CardRule Oil(int value) => new CardRule(CardKind.Oil, value);
    }
}
