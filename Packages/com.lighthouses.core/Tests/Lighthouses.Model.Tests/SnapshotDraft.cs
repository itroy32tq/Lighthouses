using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model.Components;

namespace Lighthouses.Model.Tests
{
    /// <summary>
    /// An editable snapshot: starts valid, right after dealing the cards by the standard rules, and lets a test
    /// break one thing.
    /// </summary>
    internal sealed class SnapshotDraft
    {
        public RulesConfig Rules = RulesConfig.Standard;
        public string RulesVersion = RulesConfig.Standard.Version;
        public MatchState State;
        public RandomState Random = RandomState.FromSeed(42);
        public KnownLighthouses PublicKnowledge;
        public PendingAttack? PendingAttack;
        public MatchResult? Result;
        public List<KnownLighthouses> Players;
        public List<LighthouseSnapshot> Lighthouses;
        public List<CardSnapshot> Cards;

        /// <summary>Cards 0–4 are in the hand of seat 0, 5–9 of seat 1 and so on; keeper <c>i</c> is on lighthouse <c>i</c>.</summary>
        public SnapshotDraft(int playerCount = 2)
        {
            State = new MatchState(new Seat(0), 0, Rules.Cards.Count, Phase.Action);
            Players = new KnownLighthouses[playerCount].ToList();
            Lighthouses = Enumerable.Range(0, Rules.CellCount)
                .Select(number => new LighthouseSnapshot(new KeeperId(number), Seat.None))
                .ToList();
            Cards = new CardSnapshot[Rules.Cards.Count].ToList();
            for (int card = 0; card < Cards.Count; card++)
            {
                int seat = card / Rules.HandSize;
                Locate(card, seat < playerCount ? Zone.Hand : Zone.Deck, seat < playerCount ? new Seat(seat) : Seat.None, card);
            }
        }

        /// <summary>Seat 0 has played a Storm (card 40) on lighthouse 3 of seat 1.</summary>
        public static SnapshotDraft Reaction(int playerCount = 2)
        {
            var draft = new SnapshotDraft(playerCount);
            draft.State.Phase = Phase.Reaction;
            draft.Light(3, 1);
            draft.Locate(40, Zone.DiscardPile, Seat.None, 40);
            draft.PendingAttack = new PendingAttack(new CardId(40), new LighthouseId(3), new Seat(0));
            return draft;
        }

        /// <summary>Seat 0 has won with five lighthouses.</summary>
        public static SnapshotDraft Ended()
        {
            var draft = new SnapshotDraft();
            draft.State.Phase = Phase.Ended;
            draft.State.TurnNumber = 9;
            draft.LightAll(0, 0, 1, 2, 3, 4);
            draft.Result = new MatchResult(EndReason.LighthouseCount, 0b01);
            return draft;
        }

        public void Light(int lighthouse, int owner) =>
            Lighthouses[lighthouse] = new LighthouseSnapshot(Lighthouses[lighthouse].Keeper, new Seat(owner));

        public void LightAll(int owner, params int[] lighthouses)
        {
            foreach (int lighthouse in lighthouses)
            {
                Light(lighthouse, owner);
            }
        }

        /// <summary>Puts a card somewhere; viewers who do not see it believe it is in any hidden place.</summary>
        public void Locate(int card, Zone zone, Seat owner, int position)
        {
            var knowledge = default(CardKnowledge);
            foreach (Viewer viewer in Enumerable.Range(0, Players.Count).Select(number => Viewer.Player(new Seat(number))).Append(Viewer.Spectator))
            {
                CardPlaces places = CardKnowledge.PlaceOf(zone, owner);
                if (zone != Zone.DiscardPile && !viewer.SeesSecretsOf(owner))
                {
                    places = CardPlaces.Deck;
                    for (int number = 0; number < Players.Count; number++)
                    {
                        if (!viewer.SeesSecretsOf(new Seat(number)))
                        {
                            places |= CardKnowledge.PlaceOf(Zone.Hand, new Seat(number));
                        }
                    }
                }

                knowledge = knowledge.With(viewer, places);
            }

            Cards[card] = new CardSnapshot(new CardLocation(zone, owner, position), knowledge);
        }

        /// <summary>Changes the location of a card and leaves its knowledge as it was.</summary>
        public void SetLocation(int card, Zone zone, Seat owner, int position) =>
            Cards[card] = new CardSnapshot(new CardLocation(zone, owner, position), Cards[card].Knowledge);

        public void SetPlaces(int card, Viewer viewer, CardPlaces places) =>
            Cards[card] = new CardSnapshot(Cards[card].Location, Cards[card].Knowledge.With(viewer, places));

        public void SetMasks(int card, ulong masks) =>
            Cards[card] = new CardSnapshot(Cards[card].Location, new CardKnowledge(masks));

        public MatchSnapshot Build() => new MatchSnapshot(
            Rules, RulesVersion, State, Random, PublicKnowledge, PendingAttack, Result, Players, Lighthouses, Cards);
    }
}
