using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Systems
{
    /// <summary>
    /// Creates a match ready for the first move (ADR 0004). Rules, player count and seed define everything.
    /// </summary>
    internal static class MatchSetup
    {
        /// <summary>Writes the setup events and returns the world; the caller disposes it.</summary>
        /// <exception cref="ArgumentException">The rules do not allow this number of players.</exception>
        public static MatchWorld Create(
            RulesConfig rules, int playerCount, ulong seed, List<MatchEvent> events, MatchDiagnostics? diagnostics = null)
        {
            rules.ValidatePlayerCount(playerCount);
            var world = MatchWorld.FromSnapshot(BeforeShuffling(rules, playerCount, seed), diagnostics?.EntityOrderSeed);
            try
            {
                events.Add(new MatchEvent.MatchStarted(playerCount, rules.Version));
                PlaceKeepers(world, events);
                CardZones.ShuffleDeck(world, events);
                Deal(world, events);

                MatchState state = world.World.Get<MatchState>(world.Match);
                events.Add(new MatchEvent.TurnStarted(state.CurrentSeat, state.TurnNumber));

                if (diagnostics?.CheckInvariants == true)
                {
                    world.CheckInvariants();
                }

                return world;
            }
            catch
            {
                world.Dispose();
                throw;
            }
        }

        /// <summary>Everything is in the order of ids, and everybody knows that all cards are in the deck.</summary>
        private static MatchSnapshot BeforeShuffling(RulesConfig rules, int playerCount, ulong seed)
        {
            CardKnowledge inDeck = default(CardKnowledge).With(Viewer.Spectator, CardPlaces.Deck);
            for (int number = 0; number < playerCount; number++)
            {
                inDeck = inDeck.With(Viewer.Player(new Seat(number)), CardPlaces.Deck);
            }

            return new MatchSnapshot(
                rules,
                rules.Version,
                new MatchState(new Seat(0), 0, rules.Cards.Count, Phase.Action),
                RandomState.FromSeed(seed),
                default,
                null,
                null,
                new KnownLighthouses[playerCount],
                Enumerable.Range(0, rules.CellCount).Select(number => new LighthouseSnapshot(new KeeperId(number), Seat.None)),
                Enumerable.Range(0, rules.Cards.Count).Select(number => new CardSnapshot(new CardLocation(Zone.Deck, Seat.None, number), inDeck)));
        }

        private static void PlaceKeepers(MatchWorld world, List<MatchEvent> events)
        {
            var keepers = Enumerable.Range(0, world.Rules.Keepers.Count).Select(number => new KeeperId(number)).ToList();
            world.World.Get<RandomState>(world.Match).Shuffle(keepers);
            for (int i = 0; i < keepers.Count; i++)
            {
                var id = new LighthouseId(i);
                world.World.Get<Lighthouse>(world.Find(id)).Keeper = keepers[i];
                events.Add(new MatchEvent.LighthousePlaced(id, world.Rules.Keeper(keepers[i]).Height, keepers[i]));
            }
        }

        /// <summary>One card at a time around the table, starting from seat 0.</summary>
        private static void Deal(MatchWorld world, List<MatchEvent> events)
        {
            for (int round = 0; round < world.Rules.HandSize; round++)
            {
                for (int number = 0; number < world.PlayerCount; number++)
                {
                    CardZones.Draw(world, new Seat(number), events);
                }
            }
        }
    }
}
