using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Lighthouses.Model
{
    /// <summary>
    /// Every number and table of the rules (ADR 0001, ADR 0005). Immutable, and valid by construction: the
    /// constructor rejects a config that no match could be played with.
    /// </summary>
    public sealed class RulesConfig : IEquatable<RulesConfig>
    {
        /// <summary>The largest grid: <c>KnownLighthouses</c> keeps one bit per cell in a <c>uint</c> (ADR 0002).</summary>
        public const int MaxCells = 32;

        /// <summary>
        /// The largest deck. Far above any real one: it keeps a corrupt log or snapshot from expanding into
        /// billions of cards.
        /// </summary>
        public const int MaxCards = 1000;

        /// <summary>
        /// The largest hand. Every card doubles the number of card sets, and all of them are legal moves (ADR 0003).
        /// </summary>
        public const int MaxHandSize = 8;

        /// <summary>The fewest players a match can have.</summary>
        public const int MinPlayers = 2;

        /// <summary>The most players a match can have: <c>CardKnowledge</c> has lanes for six seats (ADR 0007).</summary>
        public const int MaxPlayers = 6;

        // Bump when the layout of the canonical bytes changes, so the change is explicit.
        private const int CanonicalFormat = 1;

        private readonly int _lowIgnitionCost;
        private readonly int _tallIgnitionCost;

        /// <exception cref="ArgumentException">The config breaks one of the checks listed in ADR 0005.</exception>
        public RulesConfig(
            int gridWidth,
            int gridHeight,
            IReadOnlyList<KeeperRule> keepers,
            int lowIgnitionCost,
            int tallIgnitionCost,
            IReadOnlyList<DeckEntry> deck,
            int handSize,
            IReadOnlyList<WinThreshold> winThresholds,
            int neighborBonus,
            int crewSize,
            int crewBonus,
            int maxTurns)
        {
            if (keepers == null)
            {
                throw new ArgumentNullException(nameof(keepers));
            }

            if (deck == null)
            {
                throw new ArgumentNullException(nameof(deck));
            }

            if (winThresholds == null)
            {
                throw new ArgumentNullException(nameof(winThresholds));
            }

            GridWidth = gridWidth;
            GridHeight = gridHeight;
            Keepers = new ReadOnlyCollection<KeeperRule>(keepers.ToArray());
            _lowIgnitionCost = lowIgnitionCost;
            _tallIgnitionCost = tallIgnitionCost;
            Deck = new ReadOnlyCollection<DeckEntry>(deck.ToArray());
            HandSize = handSize;
            WinThresholds = new ReadOnlyCollection<WinThreshold>(winThresholds.OrderBy(threshold => threshold.PlayerCount).ToArray());
            NeighborBonus = neighborBonus;
            CrewSize = crewSize;
            CrewBonus = crewBonus;
            MaxTurns = maxTurns;

            Validate();

            Cards = new ReadOnlyCollection<CardRule>(Deck
                .SelectMany(entry => Enumerable.Repeat(new CardRule(entry.Kind, entry.OilValue), entry.Count))
                .ToArray());
            Version = ComputeVersion();
        }

        /// <summary>The rules of <c>RULES.md</c> 0.3.</summary>
        public static RulesConfig Standard { get; } = CreateStandard();

        /// <summary>Columns of the grid.</summary>
        public int GridWidth { get; }

        /// <summary>Rows of the grid.</summary>
        public int GridHeight { get; }

        /// <summary>Cells of the grid, which is also the number of lighthouses and of keepers.</summary>
        public int CellCount => GridWidth * GridHeight;

        /// <summary>The keeper table: the index is the <see cref="KeeperId"/> number.</summary>
        public IReadOnlyList<KeeperRule> Keepers { get; }

        /// <summary>The deck composition in declaration order.</summary>
        public IReadOnlyList<DeckEntry> Deck { get; }

        /// <summary>The deck expanded card by card: the index is the <see cref="CardId"/> number.</summary>
        public IReadOnlyList<CardRule> Cards { get; }

        /// <summary>Cards a player refills to after each turn.</summary>
        public int HandSize { get; }

        /// <summary>The win thresholds ordered by player count; they also list the allowed player counts.</summary>
        public IReadOnlyList<WinThreshold> WinThresholds { get; }

        /// <summary>Points for each pair of side-by-side lighthouses of one owner.</summary>
        public int NeighborBonus { get; }

        /// <summary>Keepers of one light color that make a crew.</summary>
        public int CrewSize { get; }

        /// <summary>Points for each crew.</summary>
        public int CrewBonus { get; }

        /// <summary>Turns of all players after which the match ends on points.</summary>
        public int MaxTurns { get; }

        /// <summary>
        /// SHA-256 of the canonical bytes of the config, in lower-case hex (ADR 0006). Logs and snapshots keep it:
        /// the meaning of <see cref="CardId"/> and <see cref="KeeperId"/> depends on the config.
        /// </summary>
        public string Version { get; }

        /// <summary>The keeper with the given id.</summary>
        public KeeperRule Keeper(KeeperId id) => Keepers[id.Number];

        /// <summary>The card with the given id.</summary>
        public CardRule Card(CardId id) => Cards[id.Number];

        /// <summary>Oil needed to ignite a lighthouse of the given height.</summary>
        public int IgnitionCost(Height height)
        {
            switch (height)
            {
                case Height.Low:
                    return _lowIgnitionCost;
                case Height.Tall:
                    return _tallIgnitionCost;
                default:
                    throw new ArgumentOutOfRangeException(nameof(height), height, "Unknown height.");
            }
        }

        /// <summary>Whether the win thresholds list this player count.</summary>
        public bool SupportsPlayerCount(int playerCount) => WinThresholds.Any(threshold => threshold.PlayerCount == playerCount);

        /// <summary>Checks the part of a match config that depends on the rules: the player count.</summary>
        /// <exception cref="ArgumentException">The win thresholds do not list this player count.</exception>
        public void ValidatePlayerCount(int playerCount)
        {
            if (!SupportsPlayerCount(playerCount))
            {
                throw new ArgumentException(
                    "The rules allow " + string.Join(", ", WinThresholds.Select(threshold => threshold.PlayerCount)) + " players, not " + playerCount + ".",
                    nameof(playerCount));
            }
        }

        /// <summary>Lit lighthouses that win the match at once for this player count.</summary>
        /// <exception cref="ArgumentException">The win thresholds do not list this player count.</exception>
        public int LighthousesToWin(int playerCount)
        {
            ValidatePlayerCount(playerCount);
            return WinThresholds.First(threshold => threshold.PlayerCount == playerCount).Lighthouses;
        }

        /// <summary>Configs are equal when their canonical bytes are, that is, when their versions are.</summary>
        public bool Equals(RulesConfig? other) => other != null && Version == other.Version;

        public override bool Equals(object? obj) => Equals(obj as RulesConfig);

        public override int GetHashCode() => Version.GetHashCode();

        private void Validate()
        {
            if (GridWidth <= 0 || GridHeight <= 0)
            {
                throw Invalid("The grid must have positive width and height, not " + GridWidth + " x " + GridHeight + ".");
            }

            if ((long)GridWidth * GridHeight > MaxCells)
            {
                throw Invalid("The grid can have at most " + MaxCells + " cells, not " + (long)GridWidth * GridHeight + ".");
            }

            if (Keepers.Count != CellCount)
            {
                throw Invalid("The keeper table must have one keeper per cell: " + CellCount + ", not " + Keepers.Count + ".");
            }

            for (int i = 0; i < Keepers.Count; i++)
            {
                KeeperRule keeper = Keepers[i];
                if (!Enum.IsDefined(typeof(LightColor), keeper.Color) || !Enum.IsDefined(typeof(Height), keeper.Height))
                {
                    throw Invalid("Keeper " + i + " has an unknown color or height: " + keeper + ".");
                }

                if (keeper.Points <= 0)
                {
                    throw Invalid("Keeper " + i + " must have positive points, not " + keeper.Points + ".");
                }
            }

            if (_lowIgnitionCost <= 0 || _tallIgnitionCost <= 0)
            {
                throw Invalid("Ignition costs must be positive, not " + _lowIgnitionCost + " and " + _tallIgnitionCost + ".");
            }

            ValidateDeck();

            if (HandSize <= 0 || HandSize > MaxHandSize)
            {
                throw Invalid("The hand size must be 1 to " + MaxHandSize + ", not " + HandSize + ".");
            }

            ValidateWinThresholds();

            if (NeighborBonus < 0 || CrewBonus < 0)
            {
                throw Invalid("Bonuses cannot be negative: neighbor " + NeighborBonus + ", crew " + CrewBonus + ".");
            }

            if (CrewSize <= 0)
            {
                throw Invalid("The crew size must be positive, not " + CrewSize + ".");
            }

            if (MaxTurns <= 0)
            {
                throw Invalid("The turn limit must be positive, not " + MaxTurns + ".");
            }
        }

        private void ValidateDeck()
        {
            var seen = new HashSet<(CardKind, int)>();
            long deckSize = 0;
            for (int i = 0; i < Deck.Count; i++)
            {
                DeckEntry entry = Deck[i];
                if (!Enum.IsDefined(typeof(CardKind), entry.Kind))
                {
                    throw Invalid("Deck entry " + i + " has an unknown kind: " + entry + ".");
                }

                if (entry.Kind == CardKind.Oil ? entry.OilValue <= 0 : entry.OilValue != 0)
                {
                    throw Invalid("Deck entry " + i + " must have a positive oil value for oil and 0 otherwise: " + entry + ".");
                }

                if (entry.Count <= 0)
                {
                    throw Invalid("Deck entry " + i + " must have a positive count: " + entry + ".");
                }

                if (!seen.Add((entry.Kind, entry.OilValue)))
                {
                    throw Invalid("Deck entry " + i + " repeats an earlier entry: " + entry + ".");
                }

                deckSize += entry.Count;
            }

            if (deckSize > MaxCards)
            {
                throw Invalid("The deck can have at most " + MaxCards + " cards, not " + deckSize + ".");
            }
        }

        private void ValidateWinThresholds()
        {
            if (WinThresholds.Count == 0)
            {
                throw Invalid("The win thresholds must list at least one player count.");
            }

            long deckSize = Deck.Sum(entry => (long)entry.Count);
            for (int i = 0; i < WinThresholds.Count; i++)
            {
                WinThreshold threshold = WinThresholds[i];
                if (threshold.PlayerCount < MinPlayers || threshold.PlayerCount > MaxPlayers)
                {
                    throw Invalid("A match has " + MinPlayers + " to " + MaxPlayers + " players, not " + threshold.PlayerCount + ".");
                }

                if (i > 0 && WinThresholds[i - 1].PlayerCount == threshold.PlayerCount)
                {
                    throw Invalid("The win thresholds list " + threshold.PlayerCount + " players twice.");
                }

                if (threshold.Lighthouses <= 0 || threshold.Lighthouses > CellCount)
                {
                    throw Invalid("The win threshold for " + threshold.PlayerCount + " players must be 1 to " + CellCount + " lighthouses, not " + threshold.Lighthouses + ".");
                }

                // Cards never leave the game, so a deck larger than all hands is never empty together with the discard pile (ADR 0003).
                if (deckSize <= (long)threshold.PlayerCount * HandSize)
                {
                    throw Invalid("The deck of " + deckSize + " cards must be larger than " + threshold.PlayerCount + " hands of " + HandSize + ".");
                }
            }
        }

        private static ArgumentException Invalid(string message) => new ArgumentException("Invalid rules: " + message);

        private string ComputeVersion()
        {
            var bytes = new List<byte>();
            void Write(int value)
            {
                bytes.Add((byte)value);
                bytes.Add((byte)(value >> 8));
                bytes.Add((byte)(value >> 16));
                bytes.Add((byte)(value >> 24));
            }

            Write(CanonicalFormat);
            Write(GridWidth);
            Write(GridHeight);

            Write(Keepers.Count);
            foreach (KeeperRule keeper in Keepers)
            {
                Write((int)keeper.Color);
                Write(keeper.Points);
                Write((int)keeper.Height);
            }

            Write(_lowIgnitionCost);
            Write(_tallIgnitionCost);

            Write(Deck.Count);
            foreach (DeckEntry entry in Deck)
            {
                Write((int)entry.Kind);
                Write(entry.OilValue);
                Write(entry.Count);
            }

            Write(HandSize);

            Write(WinThresholds.Count);
            foreach (WinThreshold threshold in WinThresholds)
            {
                Write(threshold.PlayerCount);
                Write(threshold.Lighthouses);
            }

            Write(NeighborBonus);
            Write(CrewSize);
            Write(CrewBonus);
            Write(MaxTurns);

            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes.ToArray());
                var hex = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                {
                    hex.Append(b.ToString("x2"));
                }

                return hex.ToString();
            }
        }

        private static RulesConfig CreateStandard()
        {
            // The keeper table of RULES.md, row by row: the row index is the KeeperId.
            KeeperRule[] keepers =
            {
                new KeeperRule(LightColor.Amber, 2, Height.Low),
                new KeeperRule(LightColor.Amber, 3, Height.Low),
                new KeeperRule(LightColor.Amber, 4, Height.Tall),
                new KeeperRule(LightColor.White, 2, Height.Low),
                new KeeperRule(LightColor.White, 3, Height.Low),
                new KeeperRule(LightColor.White, 4, Height.Tall),
                new KeeperRule(LightColor.Green, 1, Height.Low),
                new KeeperRule(LightColor.Green, 2, Height.Low),
                new KeeperRule(LightColor.Green, 4, Height.Tall),
                new KeeperRule(LightColor.Blue, 1, Height.Low),
                new KeeperRule(LightColor.Blue, 3, Height.Low),
                new KeeperRule(LightColor.Blue, 3, Height.Tall),
            };

            DeckEntry[] deck =
            {
                new DeckEntry(CardKind.Oil, 1, 8),
                new DeckEntry(CardKind.Oil, 2, 8),
                new DeckEntry(CardKind.Oil, 3, 8),
                new DeckEntry(CardKind.Oil, 4, 8),
                new DeckEntry(CardKind.Oil, 5, 8),
                new DeckEntry(CardKind.Storm, 0, 4),
                new DeckEntry(CardKind.Shutters, 0, 4),
                new DeckEntry(CardKind.Boat, 0, 4),
                new DeckEntry(CardKind.Anchor, 0, 4),
                new DeckEntry(CardKind.Spyglass, 0, 4),
            };

            WinThreshold[] winThresholds =
            {
                new WinThreshold(2, 5),
                new WinThreshold(3, 4),
                new WinThreshold(4, 3),
            };

            return new RulesConfig(
                gridWidth: 4,
                gridHeight: 3,
                keepers: keepers,
                lowIgnitionCost: 5,
                tallIgnitionCost: 8,
                deck: deck,
                handSize: 5,
                winThresholds: winThresholds,
                neighborBonus: 1,
                crewSize: 3,
                crewBonus: 3,
                maxTurns: 100);
        }
    }
}
