namespace Lighthouses.Model.Components
{
    /// <summary>
    /// Which card this entity is. Kind and oil value come from the rules config (ADR 0002).
    /// </summary>
    public struct Card
    {
        public CardId Id;

        public Card(CardId id)
        {
            Id = id;
        }
    }
}
