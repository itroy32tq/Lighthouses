using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    /// <remarks>The grid is 4 x 3: cells 0-3, 4-7 and 8-11 are the rows.</remarks>
    public class ScoringTests
    {
        private const int Players = 3;

        private static readonly Dictionary<string, Action> _invalid = new Dictionary<string, Action>
        {
            ["null rules"] = () => Scoring.Compute(null!, Players, Grid()),
            ["null cells"] = () => Scoring.Compute(RulesConfig.Standard, Players, null!),
            ["unsupported player count"] = () => Scoring.Compute(RulesConfig.Standard, 5, Grid()),
            ["too few cells"] = () => Scoring.Compute(RulesConfig.Standard, Players, new ScoringCell[11]),
            ["too many cells"] = () => Scoring.Compute(RulesConfig.Standard, Players, new ScoringCell[13]),
            ["owner outside the match"] = () => Scoring.Compute(RulesConfig.Standard, Players, Grid((0, Players, 0))),
            ["lit without keeper"] = () => Scoring.Compute(RulesConfig.Standard, Players, WithCell(new ScoringCell(new Seat(0), KeeperId.None))),
            ["unknown keeper"] = () => Scoring.Compute(RulesConfig.Standard, Players, Grid((0, 0, 12))),
        };

        private static IEnumerable<string> InvalidCases => _invalid.Keys;

        [Test]
        public void DarkGrid_GivesNoPoints()
        {
            Assert.That(Scoring.Compute(RulesConfig.Standard, Players, Grid()), Is.EqualTo(new[] { 0, 0, 0 }));
        }

        [Test]
        public void DarkLighthouse_IsIgnoredEvenWithKnownKeeper()
        {
            ScoringCell[] cells = WithCell(new ScoringCell(Seat.None, new KeeperId(2)));

            Assert.That(Scoring.Compute(RulesConfig.Standard, Players, cells), Is.EqualTo(new[] { 0, 0, 0 }));
        }

        [Test]
        public void Keepers_AddTheirPointsToTheOwner()
        {
            // The keeper differs from the cell, so mixing them up changes the result.
            ScoringCell[] cells = Grid((0, 0, 2), (1, 0, 9), (2, 1, 4));

            Assert.That(Scoring.Compute(Rules(), Players, cells), Is.EqualTo(new[] { 4 + 1, 3, 0 }));
        }

        [TestCase(new[] { 5 }, 0, TestName = "Neighbors: a single lighthouse")]
        [TestCase(new[] { 5, 6 }, 1, TestName = "Neighbors: side by side")]
        [TestCase(new[] { 5, 9 }, 1, TestName = "Neighbors: one above the other")]
        [TestCase(new[] { 5, 10 }, 0, TestName = "Neighbors: diagonal")]
        [TestCase(new[] { 6, 9 }, 0, TestName = "Neighbors: the other diagonal")]
        [TestCase(new[] { 5, 7 }, 0, TestName = "Neighbors: with a gap")]
        [TestCase(new[] { 3, 4 }, 0, TestName = "Neighbors: across the row edge")]
        [TestCase(new[] { 0, 8 }, 0, TestName = "Neighbors: across the column edge")]
        [TestCase(new[] { 0, 1, 4, 5 }, 4, TestName = "Neighbors: a square")]
        [TestCase(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, 17, TestName = "Neighbors: the whole grid")]
        public void Neighbors_CountEachPairOnce(int[] owned, int pairs)
        {
            ScoringCell[] cells = Grid(owned.Select(cell => (cell, 0, cell)).ToArray());
            int[] withBonus = Scoring.Compute(Rules(neighborBonus: 100), Players, cells);
            int[] withoutBonus = Scoring.Compute(Rules(), Players, cells);

            Assert.That(withBonus[0] - withoutBonus[0], Is.EqualTo(pairs * 100));
        }

        [Test]
        public void Neighbors_OfDifferentOwners_GiveNothing()
        {
            ScoringCell[] cells = Grid((5, 0, 0), (6, 1, 0), (9, 2, 0));

            Assert.That(Scoring.Compute(Rules(neighborBonus: 100), Players, cells), Is.EqualTo(new[] { 2, 2, 2 }));
        }

        [Test]
        public void Crew_OneKeeperShort_GivesNothing()
        {
            ScoringCell[] cells = Grid((0, 0, 0), (1, 0, 1), (2, 0, 3));

            Assert.That(Scoring.Compute(Rules(crewBonus: 100), Players, cells)[0], Is.EqualTo(2 + 3 + 2));
        }

        [Test]
        public void Crew_OfOneColor_GivesTheBonus()
        {
            ScoringCell[] cells = Grid((0, 0, 0), (1, 0, 1), (2, 0, 2));

            Assert.That(Scoring.Compute(Rules(crewBonus: 100), Players, cells)[0], Is.EqualTo(2 + 3 + 4 + 100));
        }

        [Test]
        public void Crew_SplitBetweenPlayers_GivesNothing()
        {
            ScoringCell[] cells = Grid((0, 0, 0), (1, 0, 1), (2, 1, 2));

            Assert.That(Scoring.Compute(Rules(crewBonus: 100), Players, cells), Is.EqualTo(new[] { 2 + 3, 4, 0 }));
        }

        [Test]
        public void Crew_OfEachColor_GivesItsOwnBonus()
        {
            ScoringCell[] cells = Grid((0, 0, 0), (1, 0, 1), (2, 0, 2), (3, 0, 3), (4, 0, 4), (5, 0, 5));

            Assert.That(Scoring.Compute(Rules(crewBonus: 100), Players, cells)[0], Is.EqualTo(9 + 9 + 200));
        }

        [TestCase(1, TestName = "Crew: three times larger than needed")]
        [TestCase(2, TestName = "Crew: one keeper more than needed")]
        public void Crew_LargerThanNeeded_GivesOneBonus(int crewSize)
        {
            ScoringCell[] cells = Grid((0, 0, 0), (1, 0, 1), (2, 0, 2));

            Assert.That(Scoring.Compute(Rules(crewSize: crewSize, crewBonus: 100), Players, cells)[0], Is.EqualTo(9 + 100));
        }

        [Test]
        public void StandardRules_AddUpAllParts()
        {
            // 0 0 1 1
            // 0 . . .
            // . . . 2
            ScoringCell[] cells = Grid((0, 0, 0), (1, 0, 1), (4, 0, 2), (2, 1, 5), (3, 1, 9), (11, 2, 11));

            Assert.That(
                Scoring.Compute(RulesConfig.Standard, Players, cells),
                Is.EqualTo(new[]
                {
                    2 + 3 + 4 + 2 + 3, // the amber crew, two pairs
                    4 + 1 + 1, // two colors, one pair
                    3,
                }));
        }

        [Test]
        public void TooManyPoints_Throw()
        {
            ScoringCell[] cells = Grid((0, 0, 0), (1, 0, 1));

            Assert.Throws<OverflowException>(() => Scoring.Compute(Rules(neighborBonus: int.MaxValue), Players, cells));
        }

        [TestCaseSource(nameof(InvalidCases))]
        public void InvalidInput_IsRejected(string name)
        {
            Assert.That(() => _invalid[name](), Throws.InstanceOf<ArgumentException>());
        }

        /// <summary>The standard rules with other bonuses, off by default.</summary>
        private static RulesConfig Rules(int neighborBonus = 0, int crewSize = 3, int crewBonus = 0)
        {
            RulesConfig standard = RulesConfig.Standard;
            return new RulesConfig(
                standard.GridWidth,
                standard.GridHeight,
                standard.Keepers,
                standard.IgnitionCost(Height.Low),
                standard.IgnitionCost(Height.Tall),
                standard.Deck,
                standard.HandSize,
                standard.WinThresholds,
                neighborBonus,
                crewSize,
                crewBonus,
                standard.MaxTurns);
        }

        private static ScoringCell[] Grid(params (int Cell, int Owner, int Keeper)[] lit)
        {
            var cells = new ScoringCell[RulesConfig.Standard.CellCount];
            foreach ((int cell, int owner, int keeper) in lit)
            {
                cells[cell] = new ScoringCell(new Seat(owner), new KeeperId(keeper));
            }

            return cells;
        }

        private static ScoringCell[] WithCell(ScoringCell cell)
        {
            ScoringCell[] cells = Grid();
            cells[0] = cell;
            return cells;
        }
    }
}
