using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;

namespace Lighthouses.Testing
{
    /// <summary>
    /// A short way to describe the state of a match for a test (ADR 0008). Everything left out is filled in the same
    /// way every time, and the order of the calls does not matter.
    /// </summary>
    /// <remarks>
    /// By default hands are empty, lighthouses are dark, keeper <c>i</c> is on cell <c>i</c>, and seat 0 starts turn 0.
    /// Setting the same thing twice is an error. Seats, cells and keepers are plain numbers counted from 0.
    /// </remarks>
    public sealed class Scenario
    {
        private const ulong Seed = 42;

        private readonly RulesConfig _rules;
        private readonly int _playerCount;
        private readonly SortedDictionary<int, CardRule[]> _hands = new SortedDictionary<int, CardRule[]>();
        private readonly Dictionary<int, int> _keeperByCell = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _ownerByCell = new Dictionary<int, int>();
        private readonly uint[] _known;
        private uint _knownToAll;
        private CardRule[]? _deckTop;
        private CardRule[]? _discard;
        private bool _restInDiscard;
        private (CardRule Card, int Cell)? _attack;
        private int? _turn;
        private int? _turnNumber;

        private Scenario(int playerCount, RulesConfig rules)
        {
            rules.ValidatePlayerCount(playerCount);
            _rules = rules;
            _playerCount = playerCount;
            _known = new uint[playerCount];
        }

        /// <summary>Starts a scenario, by default with <see cref="RulesConfig.Standard"/>.</summary>
        /// <exception cref="ArgumentException">The rules do not allow this number of players.</exception>
        public static Scenario ForPlayers(int playerCount, RulesConfig? rules = null) =>
            new Scenario(playerCount, rules ?? RulesConfig.Standard);

        /// <summary>The whole hand of a player.</summary>
        public Scenario Hand(int seat, params CardRule[] cards)
        {
            CheckSeat(seat, nameof(seat));
            RejectRepeat(_hands.ContainsKey(seat), "the hand of seat " + seat);
            _hands.Add(seat, cards.ToArray());
            return this;
        }

        /// <summary>
        /// Puts a keeper on a cell. The other keepers stay on their own cells; those whose cell is taken fill the free
        /// cells in ascending order, so a single call swaps two keepers.
        /// </summary>
        public Scenario Keeper(int cell, int keeper)
        {
            CheckCell(cell, nameof(cell));
            CheckRange(keeper, _rules.Keepers.Count, "keeper", nameof(keeper));
            RejectRepeat(_keeperByCell.ContainsKey(cell), "the keeper of cell " + cell);
            RejectRepeat(_keeperByCell.ContainsValue(keeper), "the cell of keeper " + keeper);
            _keeperByCell.Add(cell, keeper);
            return this;
        }

        /// <summary>Lights the lighthouse on a cell.</summary>
        public Scenario Lit(int cell, int owner)
        {
            CheckCell(cell, nameof(cell));
            CheckSeat(owner, nameof(owner));
            RejectRepeat(_ownerByCell.ContainsKey(cell), "the owner of cell " + cell);
            _ownerByCell.Add(cell, owner);
            return this;
        }

        /// <summary>The player knows the keepers on these cells. Several calls add up.</summary>
        public Scenario Known(int seat, params int[] cells)
        {
            CheckSeat(seat, nameof(seat));
            _known[seat] |= Mask(cells);
            return this;
        }

        /// <summary>Everybody, even the spectator, knows the keepers on these cells. Several calls add up.</summary>
        public Scenario KnownToAll(params int[] cells)
        {
            _knownToAll |= Mask(cells);
            return this;
        }

        /// <summary>The top of the deck, the next card to draw first. The rest follows by ascending <see cref="CardId"/>.</summary>
        public Scenario DeckTop(params CardRule[] cards)
        {
            RejectRepeat(_deckTop != null, "the top of the deck");
            _deckTop = cards.ToArray();
            return this;
        }

        /// <summary>Cards in the discard pile, the top one first.</summary>
        public Scenario Discard(params CardRule[] cards)
        {
            RejectRepeat(_discard != null, "the discard pile");
            _discard = cards.ToArray();
            return this;
        }

        /// <summary>
        /// Puts the cards not mentioned anywhere under the discard pile instead of the deck: only
        /// <see cref="DeckTop"/> is left to draw.
        /// </summary>
        public Scenario RestInDiscard()
        {
            _restInDiscard = true;
            return this;
        }

        /// <summary>Whose turn it is. Does not change the turn number.</summary>
        public Scenario Turn(int seat)
        {
            CheckSeat(seat, nameof(seat));
            RejectRepeat(_turn.HasValue, "the current seat");
            _turn = seat;
            return this;
        }

        /// <summary>How many turns are completed.</summary>
        public Scenario TurnNumber(int turnNumber)
        {
            RejectRepeat(_turnNumber.HasValue, "the turn number");
            _turnNumber = turnNumber;
            return this;
        }

        /// <summary>
        /// The player whose turn it is has attacked this cell and waits for an answer. The card is on top of the
        /// discard pile.
        /// </summary>
        public Scenario Attack(CardRule card, int cell)
        {
            CheckCell(cell, nameof(cell));
            RejectRepeat(_attack.HasValue, "the attack");
            _attack = (card, cell);
            return this;
        }

        /// <summary>Builds the snapshot and checks it with <see cref="SnapshotValidator"/>.</summary>
        /// <exception cref="ArgumentException">The deck lacks the cards, or no match can be in this state.</exception>
        public MatchSnapshot Build()
        {
            CheckCardCounts();

            // The order of taking cards is fixed, so the ids do not depend on the order of the calls.
            var free = Enumerable.Range(0, _rules.Cards.Count).ToList();
            var hands = _hands.Select(hand => (Seat: new Seat(hand.Key), Cards: Take(free, hand.Value))).ToList();
            int? attackCard = _attack is (CardRule card, int _) ? Take(free, new[] { card })[0] : (int?)null;
            List<int> discard = Take(free, _discard);
            List<int> deck = Take(free, _deckTop);
            (_restInDiscard ? discard : deck).AddRange(free);
            if (attackCard is int top)
            {
                discard.Insert(0, top);
            }

            var cards = new CardSnapshot[_rules.Cards.Count];
            int position = 0;
            void Place(int card, Zone zone, Seat owner)
            {
                cards[card] = new CardSnapshot(new CardLocation(zone, owner, position), WidestKnowledge.Of(zone, owner, _playerCount));
                position++;
            }

            // The top card has the largest position, so piles are laid from the bottom.
            foreach (int id in Enumerable.Reverse(deck))
            {
                Place(id, Zone.Deck, Seat.None);
            }

            foreach ((Seat seat, List<int> hand) in hands)
            {
                foreach (int id in hand)
                {
                    Place(id, Zone.Hand, seat);
                }
            }

            foreach (int id in Enumerable.Reverse(discard))
            {
                Place(id, Zone.DiscardPile, Seat.None);
            }

            var currentSeat = new Seat(_turn ?? 0);
            PendingAttack? pendingAttack = null;
            if (_attack is (CardRule _, int target) && attackCard is int attackId)
            {
                pendingAttack = new PendingAttack(new CardId(attackId), new LighthouseId(target), currentSeat);
            }

            var snapshot = new MatchSnapshot(
                _rules,
                _rules.Version,
                new MatchState(currentSeat, _turnNumber ?? 0, position, pendingAttack.HasValue ? Phase.Reaction : Phase.Action),
                RandomState.FromSeed(Seed),
                new KnownLighthouses(_knownToAll),
                pendingAttack,
                null,
                _known.Select(known => new KnownLighthouses(known | _knownToAll)),
                BuildLighthouses(),
                cards);
            SnapshotValidator.Validate(snapshot);
            return snapshot;
        }

        private IEnumerable<LighthouseSnapshot> BuildLighthouses()
        {
            var keepers = new Dictionary<int, int>(_keeperByCell);
            var free = Enumerable.Range(0, _rules.Keepers.Count).Except(_keeperByCell.Values).ToList();
            foreach (int keeper in free.Where(keeper => !_keeperByCell.ContainsKey(keeper)).ToList())
            {
                keepers.Add(keeper, keeper);
                free.Remove(keeper);
            }

            var displaced = new Queue<int>(free);
            return Enumerable.Range(0, _rules.CellCount)
                .Select(cell => new LighthouseSnapshot(
                    new KeeperId(keepers.TryGetValue(cell, out int keeper) ? keeper : displaced.Dequeue()),
                    _ownerByCell.TryGetValue(cell, out int owner) ? new Seat(owner) : Seat.None))
                .ToList();
        }

        private void CheckCardCounts()
        {
            IEnumerable<CardRule> needed = _hands.Values.SelectMany(hand => hand)
                .Concat(_discard ?? Array.Empty<CardRule>())
                .Concat(_deckTop ?? Array.Empty<CardRule>());
            if (_attack is (CardRule attackCard, int _))
            {
                needed = needed.Append(attackCard);
            }

            var problems = needed
                .GroupBy(card => (card.Kind, card.OilValue))
                .Select(group => (Card: group.First(), Needed: group.Count(), Available: _rules.Cards.Count(card => IsSame(card, group.First()))))
                .Where(count => count.Needed > count.Available)
                .Select(count => "The scenario needs " + count.Needed + " x " + Name(count.Card) + ", but the deck has " + count.Available + ".")
                .ToList();
            if (problems.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", problems));
            }
        }

        /// <summary>Takes the free cards with the smallest ids; <see cref="CheckCardCounts"/> has made sure there are enough.</summary>
        private List<int> Take(List<int> free, CardRule[]? cards)
        {
            var taken = new List<int>();
            foreach (CardRule card in cards ?? Array.Empty<CardRule>())
            {
                int id = free.First(number => IsSame(_rules.Cards[number], card));
                free.Remove(id);
                taken.Add(id);
            }

            return taken;
        }

        private uint Mask(int[] cells)
        {
            uint mask = 0;
            foreach (int cell in cells)
            {
                CheckCell(cell, nameof(cells));
                mask |= 1u << cell;
            }

            return mask;
        }

        private void CheckSeat(int seat, string parameter) => CheckRange(seat, _playerCount, "seat", parameter);

        private void CheckCell(int cell, string parameter) => CheckRange(cell, _rules.CellCount, "cell", parameter);

        private static void CheckRange(int number, int count, string what, string parameter)
        {
            if (number < 0 || number >= count)
            {
                throw new ArgumentOutOfRangeException(parameter, number, "The " + what + " must be 0 to " + (count - 1) + ".");
            }
        }

        private static void RejectRepeat(bool isSet, string what)
        {
            if (isSet)
            {
                throw new ArgumentException("The scenario sets " + what + " twice.");
            }
        }

        private static bool IsSame(CardRule left, CardRule right) => left.Kind == right.Kind && left.OilValue == right.OilValue;

        private static string Name(CardRule card) => card.Kind == CardKind.Oil ? "Oil " + card.OilValue : card.Kind.ToString();
    }
}
