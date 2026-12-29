using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    public class RulesConfigTests
    {
        // Computed independently from the canonical layout in ADR 0006 (a short Python script over the same fields).
        // A change here means every log and snapshot written with the standard rules no longer replays.
        private const string StandardVersion = "478794b72b7b1fc5d936cb63692bf0fb0d6b788b656cfb1ef569d6491538b790";

        private static readonly Dictionary<string, Func<Args, Args>> _invalid = new Dictionary<string, Func<Args, Args>>
        {
            ["zero width"] = a => a.With(width: 0),
            ["negative height"] = a => a.With(height: -1),
            ["more than 32 cells"] = a => a.With(width: 11, keepers: Repeat(a.Keepers[0], 33)),
            ["cell count overflows int"] = a => a.With(width: int.MaxValue, height: 2),
            ["keeper count differs from cell count"] = a => a.With(keepers: a.Keepers.Take(11).ToArray()),
            ["unknown light color"] = a => a.With(keepers: Replace(a.Keepers, 0, new KeeperRule((LightColor)99, 2, Height.Low))),
            ["unknown height"] = a => a.With(keepers: Replace(a.Keepers, 0, new KeeperRule(LightColor.Amber, 2, (Height)7))),
            ["keeper without points"] = a => a.With(keepers: Replace(a.Keepers, 0, new KeeperRule(LightColor.Amber, 0, Height.Low))),
            ["zero low ignition cost"] = a => a.With(lowCost: 0),
            ["negative tall ignition cost"] = a => a.With(tallCost: -8),
            ["unknown card kind"] = a => a.With(deck: Replace(a.Deck, 5, new DeckEntry((CardKind)42, 0, 4))),
            ["oil without value"] = a => a.With(deck: Replace(a.Deck, 0, new DeckEntry(CardKind.Oil, 0, 8))),
            ["action card with oil value"] = a => a.With(deck: Replace(a.Deck, 5, new DeckEntry(CardKind.Storm, 1, 4))),
            ["deck entry without cards"] = a => a.With(deck: Replace(a.Deck, 5, new DeckEntry(CardKind.Storm, 0, 0))),
            ["repeated deck entry"] = a => a.With(deck: a.Deck.Concat(new[] { new DeckEntry(CardKind.Storm, 0, 1) }).ToArray()),
            ["deck entry with int.MaxValue cards"] = a => a.With(deck: Replace(a.Deck, 5, new DeckEntry(CardKind.Storm, 0, int.MaxValue))),
            ["deck size overflows int"] = a => a.With(deck: a.Deck.Select(e => new DeckEntry(e.Kind, e.OilValue, int.MaxValue)).ToArray()),
            ["one card over the deck limit"] = a => a.With(deck: new[] { new DeckEntry(CardKind.Oil, 1, RulesConfig.MaxCards + 1) }),
            ["zero hand size"] = a => a.With(handSize: 0),
            ["one card over the hand limit"] = a => a.With(handSize: RulesConfig.MaxHandSize + 1),
            ["no win thresholds"] = a => a.With(thresholds: new WinThreshold[0]),
            ["one player"] = a => a.With(thresholds: new[] { new WinThreshold(1, 5) }),
            ["seven players"] = a => a.With(thresholds: new[] { new WinThreshold(7, 2) }),
            ["player count listed twice"] = a => a.With(thresholds: new[] { new WinThreshold(2, 5), new WinThreshold(2, 4) }),
            ["win with no lighthouses"] = a => a.With(thresholds: new[] { new WinThreshold(2, 0) }),
            ["win with more lighthouses than cells"] = a => a.With(thresholds: new[] { new WinThreshold(2, 13) }),
            ["deck not larger than all hands"] = a => a.With(deck: new[] { new DeckEntry(CardKind.Oil, 1, 20) }),
            ["negative neighbor bonus"] = a => a.With(neighborBonus: -1),
            ["negative crew bonus"] = a => a.With(crewBonus: -1),
            ["zero crew size"] = a => a.With(crewSize: 0),
            ["zero turn limit"] = a => a.With(maxTurns: 0),
        };

        private static readonly Dictionary<string, Func<Args, Args>> _changes = new Dictionary<string, Func<Args, Args>>
        {
            ["width and height swapped"] = a => a.With(width: 3, height: 4),
            ["keeper points"] = a => a.With(keepers: Replace(a.Keepers, 0, new KeeperRule(LightColor.Amber, 1, Height.Low))),
            ["keeper order"] = a => a.With(keepers: a.Keepers.Reverse().ToArray()),
            ["low ignition cost"] = a => a.With(lowCost: 6),
            ["tall ignition cost"] = a => a.With(tallCost: 9),
            ["deck count"] = a => a.With(deck: Replace(a.Deck, 5, new DeckEntry(CardKind.Storm, 0, 5))),
            ["deck order"] = a => a.With(deck: a.Deck.Reverse().ToArray()),
            ["hand size"] = a => a.With(handSize: 4),
            ["win threshold"] = a => a.With(thresholds: new[] { new WinThreshold(2, 6), new WinThreshold(3, 4), new WinThreshold(4, 3) }),
            ["neighbor bonus"] = a => a.With(neighborBonus: 2),
            ["crew size"] = a => a.With(crewSize: 2),
            ["crew bonus"] = a => a.With(crewBonus: 4),
            ["turn limit"] = a => a.With(maxTurns: 99),
        };

        private static IEnumerable<string> InvalidCases => _invalid.Keys;

        private static IEnumerable<string> ChangeCases => _changes.Keys;

        [Test]
        public void Standard_Version_MatchesReference()
        {
            Assert.That(RulesConfig.Standard.Version, Is.EqualTo(StandardVersion));
        }

        [Test]
        public void Standard_MatchesTheTableOfAdr0005()
        {
            RulesConfig rules = RulesConfig.Standard;

            Assert.That(rules.GridWidth, Is.EqualTo(4));
            Assert.That(rules.GridHeight, Is.EqualTo(3));
            Assert.That(rules.IgnitionCost(Height.Low), Is.EqualTo(5));
            Assert.That(rules.IgnitionCost(Height.Tall), Is.EqualTo(8));
            Assert.That(rules.HandSize, Is.EqualTo(5));
            Assert.That(rules.WinThresholds.Select(t => t.PlayerCount), Is.EqualTo(new[] { 2, 3, 4 }));
            Assert.That(rules.WinThresholds.Select(t => t.Lighthouses), Is.EqualTo(new[] { 5, 4, 3 }));
            Assert.That(rules.NeighborBonus, Is.EqualTo(1));
            Assert.That(rules.CrewSize, Is.EqualTo(3));
            Assert.That(rules.CrewBonus, Is.EqualTo(3));
            Assert.That(rules.MaxTurns, Is.EqualTo(100));
        }

        [Test]
        public void Standard_HasOneTallLighthousePerColor()
        {
            IEnumerable<LightColor> tallColors = RulesConfig.Standard.Keepers.Where(k => k.Height == Height.Tall).Select(k => k.Color);

            Assert.That(tallColors, Is.EquivalentTo(new[] { LightColor.Amber, LightColor.White, LightColor.Green, LightColor.Blue }));
        }

        [Test]
        public void Standard_KeepersMatchRulesDocument()
        {
            string[][] rows = TableRows(RulesDocument(), "### Смотрители");
            var colors = new Dictionary<string, LightColor>
            {
                ["Янтарный"] = LightColor.Amber,
                ["Белый"] = LightColor.White,
                ["Зелёный"] = LightColor.Green,
                ["Синий"] = LightColor.Blue,
            };
            var heights = new Dictionary<string, Height> { ["низкий"] = Height.Low, ["высокий"] = Height.Tall };

            KeeperRule[] expected = rows
                .Select(cells => new KeeperRule(colors[cells[0]], int.Parse(cells[3]), heights[cells[4]]))
                .ToArray();

            Assert.That(RulesConfig.Standard.Keepers.Select(k => k.ToString()), Is.EqualTo(expected.Select(k => k.ToString())));
        }

        [Test]
        public void Standard_DeckMatchesRulesDocument()
        {
            string[][] rows = TableRows(RulesDocument(), "### Колода");
            var kinds = new Dictionary<string, CardKind>
            {
                ["Шторм"] = CardKind.Storm,
                ["Ставни"] = CardKind.Shutters,
                ["Лодка"] = CardKind.Boat,
                ["Якорь"] = CardKind.Anchor,
                ["Подзорная труба"] = CardKind.Spyglass,
            };
            var expected = new List<DeckEntry>();
            foreach (string[] cells in rows)
            {
                Match oil = Regex.Match(cells[0], @"^Масло (\d+)–(\d+)$");
                if (oil.Success)
                {
                    int perValue = int.Parse(Regex.Match(cells[1], @"по (\d+)").Groups[1].Value);
                    for (int value = int.Parse(oil.Groups[1].Value); value <= int.Parse(oil.Groups[2].Value); value++)
                    {
                        expected.Add(new DeckEntry(CardKind.Oil, value, perValue));
                    }
                }
                else
                {
                    expected.Add(new DeckEntry(kinds[cells[0]], 0, int.Parse(cells[1])));
                }
            }

            Assert.That(RulesConfig.Standard.Deck.Select(e => e.ToString()), Is.EqualTo(expected.Select(e => e.ToString())));
        }

        [Test]
        public void Cards_ExpandTheDeckInDeclarationOrder()
        {
            RulesConfig rules = RulesConfig.Standard;

            Assert.That(rules.Cards.Count, Is.EqualTo(60));
            Assert.That(rules.Card(new CardId(0)).ToString(), Is.EqualTo(new CardRule(CardKind.Oil, 1).ToString()));
            Assert.That(rules.Card(new CardId(7)).ToString(), Is.EqualTo(new CardRule(CardKind.Oil, 1).ToString()));
            Assert.That(rules.Card(new CardId(8)).ToString(), Is.EqualTo(new CardRule(CardKind.Oil, 2).ToString()));
            Assert.That(rules.Card(new CardId(39)).ToString(), Is.EqualTo(new CardRule(CardKind.Oil, 5).ToString()));
            Assert.That(rules.Card(new CardId(40)).ToString(), Is.EqualTo(new CardRule(CardKind.Storm, 0).ToString()));
            Assert.That(rules.Card(new CardId(59)).ToString(), Is.EqualTo(new CardRule(CardKind.Spyglass, 0).ToString()));
        }

        [Test]
        public void Keeper_ReturnsTheRowOfTheTable()
        {
            RulesConfig rules = RulesConfig.Standard;

            Assert.That(rules.Keeper(new KeeperId(2)).ToString(), Is.EqualTo(new KeeperRule(LightColor.Amber, 4, Height.Tall).ToString()));
            Assert.That(rules.Keeper(new KeeperId(11)).ToString(), Is.EqualTo(new KeeperRule(LightColor.Blue, 3, Height.Tall).ToString()));
        }

        [Test]
        public void Lookup_ByNoneId_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => RulesConfig.Standard.Card(CardId.None));
            Assert.Throws<InvalidOperationException>(() => RulesConfig.Standard.Keeper(KeeperId.None));
        }

        [TestCase(2, 5)]
        [TestCase(3, 4)]
        [TestCase(4, 3)]
        public void LighthousesToWin_FollowsTheTable(int players, int lighthouses)
        {
            Assert.That(RulesConfig.Standard.LighthousesToWin(players), Is.EqualTo(lighthouses));
            Assert.That(RulesConfig.Standard.SupportsPlayerCount(players), Is.True);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(5)]
        public void ValidatePlayerCount_NotInTheTable_Throws(int players)
        {
            Assert.That(RulesConfig.Standard.SupportsPlayerCount(players), Is.False);
            Assert.Throws<ArgumentException>(() => RulesConfig.Standard.ValidatePlayerCount(players));
            Assert.Throws<ArgumentException>(() => RulesConfig.Standard.LighthousesToWin(players));
        }

        [TestCaseSource(nameof(InvalidCases))]
        public void Constructor_RejectsInvalidConfig(string name)
        {
            Args args = _invalid[name](Args.Standard());

            Assert.Throws<ArgumentException>(() => args.Build());
        }

        [Test]
        public void Constructor_RejectsNullTables()
        {
            var a = Args.Standard();

            Assert.Throws<ArgumentNullException>(() => new RulesConfig(
                a.Width, a.Height, null!, a.LowCost, a.TallCost, a.Deck, a.HandSize, a.Thresholds, a.NeighborBonus, a.CrewSize, a.CrewBonus, a.MaxTurns));
            Assert.Throws<ArgumentNullException>(() => new RulesConfig(
                a.Width, a.Height, a.Keepers, a.LowCost, a.TallCost, null!, a.HandSize, a.Thresholds, a.NeighborBonus, a.CrewSize, a.CrewBonus, a.MaxTurns));
            Assert.Throws<ArgumentNullException>(() => new RulesConfig(
                a.Width, a.Height, a.Keepers, a.LowCost, a.TallCost, a.Deck, a.HandSize, null!, a.NeighborBonus, a.CrewSize, a.CrewBonus, a.MaxTurns));
        }

        [Test]
        public void Constructor_AcceptsEdgeValues()
        {
            // 8 x 4 = 32 cells, zero bonuses, the largest hand, and a deck just larger than 4 hands of 8.
            Args args = Args.Standard().With(
                width: 8,
                height: 4,
                keepers: Repeat(new KeeperRule(LightColor.Green, 1, Height.Low), 32),
                deck: new[] { new DeckEntry(CardKind.Oil, 1, 33) },
                handSize: RulesConfig.MaxHandSize,
                thresholds: new[] { new WinThreshold(4, 3) },
                neighborBonus: 0,
                crewBonus: 0);

            Assert.DoesNotThrow(() => args.Build());
            Assert.Throws<ArgumentException>(() => args.With(deck: new[] { new DeckEntry(CardKind.Oil, 1, 32) }).Build());
        }

        [Test]
        public void Constructor_AcceptsTheLargestDeck()
        {
            RulesConfig rules = Args.Standard().With(deck: new[] { new DeckEntry(CardKind.Oil, 1, RulesConfig.MaxCards) }).Build();

            Assert.That(rules.Cards.Count, Is.EqualTo(RulesConfig.MaxCards));
        }

        [Test]
        public void Version_IsLowerCaseSha256Hex()
        {
            Assert.That(RulesConfig.Standard.Version, Does.Match("^[0-9a-f]{64}$"));
        }

        [Test]
        public void EqualConfigs_HaveEqualVersions_AndAreEqual()
        {
            RulesConfig copy = Args.Standard().Build();

            Assert.That(copy.Version, Is.EqualTo(RulesConfig.Standard.Version));
            Assert.That(copy, Is.EqualTo(RulesConfig.Standard));
            Assert.That(copy.GetHashCode(), Is.EqualTo(RulesConfig.Standard.GetHashCode()));
        }

        [Test]
        public void WinThresholdOrder_DoesNotChangeVersion()
        {
            RulesConfig reordered = Args.Standard().With(thresholds: RulesConfig.Standard.WinThresholds.Reverse().ToArray()).Build();

            Assert.That(reordered.WinThresholds.Select(t => t.PlayerCount), Is.EqualTo(new[] { 2, 3, 4 }));
            Assert.That(reordered.Version, Is.EqualTo(StandardVersion));
        }

        [TestCaseSource(nameof(ChangeCases))]
        public void AnyChange_ChangesVersion(string name)
        {
            RulesConfig changed = _changes[name](Args.Standard()).Build();

            Assert.That(changed.Version, Is.Not.EqualTo(StandardVersion));
            Assert.That(changed, Is.Not.EqualTo(RulesConfig.Standard));
        }

        [Test]
        public void Config_DoesNotChangeWhenSourceArraysChange()
        {
            var args = Args.Standard();
            RulesConfig rules = args.Build();

            args.Keepers[0] = new KeeperRule(LightColor.Blue, 4, Height.Tall);
            args.Deck[0] = new DeckEntry(CardKind.Oil, 5, 1);

            Assert.That(rules.Version, Is.EqualTo(StandardVersion));
            Assert.That(rules.Keepers, Is.InstanceOf<System.Collections.ObjectModel.ReadOnlyCollection<KeeperRule>>());
        }

        private static string RulesDocument()
        {
            // RULES.md sits at the repository root: above the Unity project folder and above the dotnet test output.
            foreach (string start in new[] { TestContext.CurrentContext.TestDirectory, Directory.GetCurrentDirectory() })
            {
                for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
                {
                    string path = Path.Combine(directory.FullName, "RULES.md");
                    if (File.Exists(path))
                    {
                        return File.ReadAllText(path);
                    }
                }
            }

            Assert.Fail("RULES.md not found above " + TestContext.CurrentContext.TestDirectory);
            return string.Empty;
        }

        // The body rows of the first Markdown table after the heading that starts with the given text, as trimmed cells.
        private static string[][] TableRows(string document, string heading)
        {
            string[] lines = document.Replace("\r\n", "\n").Split('\n');
            int start = Array.FindIndex(lines, line => line.StartsWith(heading, StringComparison.Ordinal));
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Heading not found in RULES.md: " + heading);

            string[] table = lines.Skip(start + 1)
                .SkipWhile(line => !line.StartsWith("|", StringComparison.Ordinal))
                .TakeWhile(line => line.StartsWith("|", StringComparison.Ordinal))
                .ToArray();
            Assert.That(table.Length, Is.GreaterThan(2), "No table under " + heading);

            return table.Skip(2)
                .Select(line => line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray())
                .ToArray();
        }

        private static T[] Repeat<T>(T item, int count) => Enumerable.Repeat(item, count).ToArray();

        private static T[] Replace<T>(T[] items, int index, T item)
        {
            T[] copy = items.ToArray();
            copy[index] = item;
            return copy;
        }

        /// <summary>Constructor arguments, starting from the standard rules, to change one at a time.</summary>
        private sealed class Args
        {
            public int Width;
            public int Height;
            public KeeperRule[] Keepers = new KeeperRule[0];
            public int LowCost;
            public int TallCost;
            public DeckEntry[] Deck = new DeckEntry[0];
            public int HandSize;
            public WinThreshold[] Thresholds = new WinThreshold[0];
            public int NeighborBonus;
            public int CrewSize;
            public int CrewBonus;
            public int MaxTurns;

            public static Args Standard()
            {
                RulesConfig rules = RulesConfig.Standard;
                return new Args
                {
                    Width = rules.GridWidth,
                    Height = rules.GridHeight,
                    Keepers = rules.Keepers.ToArray(),
                    LowCost = rules.IgnitionCost(Model.Height.Low),
                    TallCost = rules.IgnitionCost(Model.Height.Tall),
                    Deck = rules.Deck.ToArray(),
                    HandSize = rules.HandSize,
                    Thresholds = rules.WinThresholds.ToArray(),
                    NeighborBonus = rules.NeighborBonus,
                    CrewSize = rules.CrewSize,
                    CrewBonus = rules.CrewBonus,
                    MaxTurns = rules.MaxTurns,
                };
            }

            public Args With(
                int? width = null,
                int? height = null,
                KeeperRule[]? keepers = null,
                int? lowCost = null,
                int? tallCost = null,
                DeckEntry[]? deck = null,
                int? handSize = null,
                WinThreshold[]? thresholds = null,
                int? neighborBonus = null,
                int? crewSize = null,
                int? crewBonus = null,
                int? maxTurns = null)
            {
                return new Args
                {
                    Width = width ?? Width,
                    Height = height ?? Height,
                    Keepers = keepers ?? Keepers,
                    LowCost = lowCost ?? LowCost,
                    TallCost = tallCost ?? TallCost,
                    Deck = deck ?? Deck,
                    HandSize = handSize ?? HandSize,
                    Thresholds = thresholds ?? Thresholds,
                    NeighborBonus = neighborBonus ?? NeighborBonus,
                    CrewSize = crewSize ?? CrewSize,
                    CrewBonus = crewBonus ?? CrewBonus,
                    MaxTurns = maxTurns ?? MaxTurns,
                };
            }

            public RulesConfig Build() => new RulesConfig(
                Width, Height, Keepers, LowCost, TallCost, Deck, HandSize, Thresholds, NeighborBonus, CrewSize, CrewBonus, MaxTurns);
        }
    }
}
