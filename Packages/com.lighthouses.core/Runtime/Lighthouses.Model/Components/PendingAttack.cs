namespace Lighthouses.Model.Components
{
    /// <summary>
    /// Present only in <see cref="Model.Phase.Reaction"/>: the attack waiting for an answer (ADR 0003).
    /// </summary>
    public struct PendingAttack
    {
        /// <summary>The Storm or Boat card, already in the discard pile.</summary>
        public CardId Card;

        public LighthouseId Target;

        public Seat Attacker;

        public PendingAttack(CardId card, LighthouseId target, Seat attacker)
        {
            Card = card;
            Target = target;
            Attacker = attacker;
        }
    }
}
