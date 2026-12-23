namespace Lighthouses.Model
{
    /// <summary>
    /// A row of the deck composition in <see cref="RulesConfig"/>: <see cref="Count"/> equal cards.
    /// </summary>
    public readonly struct DeckEntry
    {
        public DeckEntry(CardKind kind, int oilValue, int count)
        {
            Kind = kind;
            OilValue = oilValue;
            Count = count;
        }

        /// <summary>The kind of the cards.</summary>
        public CardKind Kind { get; }

        /// <summary>The oil value from 1 for oil, 0 for every other kind.</summary>
        public int OilValue { get; }

        /// <summary>How many such cards the deck has.</summary>
        public int Count { get; }

        public override string ToString() => $"Kind {Kind}, OilValue {OilValue}, Count {Count}";
    }
}
