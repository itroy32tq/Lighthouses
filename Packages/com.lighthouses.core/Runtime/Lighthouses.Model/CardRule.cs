namespace Lighthouses.Model
{
    /// <summary>
    /// What a card is: the deck composition expanded by <see cref="CardId"/>.
    /// </summary>
    public readonly struct CardRule
    {
        public CardRule(CardKind kind, int oilValue)
        {
            Kind = kind;
            OilValue = oilValue;
        }

        /// <summary>The kind of the card.</summary>
        public CardKind Kind { get; }

        /// <summary>The oil value from 1 for oil, 0 for every other kind.</summary>
        public int OilValue { get; }

        public override string ToString() => $"Kind {Kind}, OilValue {OilValue}";
    }
}
