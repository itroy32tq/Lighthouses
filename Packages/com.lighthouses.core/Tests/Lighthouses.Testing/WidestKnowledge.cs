using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Testing
{
    /// <summary>
    /// The least a viewer can know about a card (ADR 0008): the exact place when they see it, any place hidden from
    /// them otherwise.
    /// </summary>
    /// <remarks>
    /// <see cref="SnapshotValidator"/> has its own copy of this rule on purpose, so that they check each other.
    /// </remarks>
    public static class WidestKnowledge
    {
        /// <summary>The knowledge of every viewer of the match about a card in this zone.</summary>
        public static CardKnowledge Of(Zone zone, Seat owner, int playerCount)
        {
            CardKnowledge knowledge = default(CardKnowledge).With(Viewer.Spectator, PlacesFor(Viewer.Spectator, zone, owner, playerCount));
            for (int number = 0; number < playerCount; number++)
            {
                var viewer = Viewer.Player(new Seat(number));
                knowledge = knowledge.With(viewer, PlacesFor(viewer, zone, owner, playerCount));
            }

            return knowledge;
        }

        private static CardPlaces PlacesFor(Viewer viewer, Zone zone, Seat owner, int playerCount)
        {
            if (zone == Zone.DiscardPile || (zone == Zone.Hand && viewer.SeesSecretsOf(owner)))
            {
                return CardKnowledge.PlaceOf(zone, owner);
            }

            CardPlaces hidden = CardPlaces.Deck;
            for (int number = 0; number < playerCount; number++)
            {
                var seat = new Seat(number);
                if (!viewer.SeesSecretsOf(seat))
                {
                    hidden |= CardKnowledge.PlaceOf(Zone.Hand, seat);
                }
            }

            return hidden;
        }
    }
}
