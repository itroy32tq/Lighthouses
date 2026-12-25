using System;

namespace Lighthouses.Model
{
    /// <summary>
    /// The rules of hidden information in events (ADR 0006).
    /// </summary>
    public static class EventFilter
    {
        /// <summary>
        /// The event as the viewer sees it: hidden ids are replaced with <c>None</c>. The event never disappears and
        /// never changes its kind; when nothing is hidden, the same object is returned.
        /// </summary>
        /// <remarks>
        /// Open events are listed explicitly, so a new event cannot leak silently: without a rule here it throws.
        /// </remarks>
        public static MatchEvent Redact(MatchEvent matchEvent, Viewer viewer)
        {
            if (matchEvent is null)
            {
                throw new ArgumentNullException(nameof(matchEvent));
            }

            if (viewer.Kind == ViewerKind.Omniscient)
            {
                return matchEvent;
            }

            switch (matchEvent)
            {
                case MatchEvent.LighthousePlaced placed:
                    return placed.WithoutKeeper();

                case MatchEvent.ZoneShuffled shuffled:
                    return shuffled.WithoutOrder();

                case MatchEvent.CardMoved moved:
                    return SeesCard(moved, viewer) ? moved : moved.WithoutCard();

                case MatchEvent.LighthousePeeked peeked:
                    return viewer.SeesSecretsOf(peeked.Seat) ? peeked : peeked.WithoutKeeper();

                case MatchEvent.MatchStarted _:
                case MatchEvent.TurnStarted _:
                case MatchEvent.MovePlayed _:
                case MatchEvent.LighthouseIgnited _:
                case MatchEvent.AttackDeclared _:
                case MatchEvent.AttackCancelled _:
                case MatchEvent.LighthouseExtinguished _:
                case MatchEvent.LighthouseCaptured _:
                case MatchEvent.TurnCompleted _:
                case MatchEvent.MatchEnded _:
                    return matchEvent;

                default:
                    throw new ArgumentException("There is no visibility rule for " + matchEvent.Kind + ".", nameof(matchEvent));
            }
        }

        // The card is visible before or after the move: one of the sides is the discard pile or the viewer's hand.
        private static bool SeesCard(MatchEvent.CardMoved moved, Viewer viewer) =>
            moved.From == Zone.DiscardPile
            || moved.To == Zone.DiscardPile
            || viewer.SeesSecretsOf(moved.FromSeat)
            || viewer.SeesSecretsOf(moved.ToSeat);
    }
}
