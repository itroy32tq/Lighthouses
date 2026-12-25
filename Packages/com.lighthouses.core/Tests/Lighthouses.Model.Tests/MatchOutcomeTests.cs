using System.Linq;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    /// <remarks>
    /// Keeper <c>i</c> is on cell <c>i</c>. Points: 2 3 4 2 / 3 4 1 2 / 4 1 3 3; every three keepers are one color.
    /// </remarks>
    public class MatchOutcomeTests
    {
        [Test]
        public void NoCondition_TheMatchGoesOn()
        {
            Assert.That(Determine(2, 99, "0000 1111 ...."), Is.Null);
        }

        [TestCase(2, "0000 0... 1...")]
        [TestCase(3, "0000 1... 2...")]
        [TestCase(4, "000. 1... 23..")]
        public void EnoughLighthouses_WinAtOnce(int playerCount, string grid)
        {
            MatchOutcome? outcome = Determine(playerCount, 7, grid);

            Assert.That(outcome!.Reason, Is.EqualTo(EndReason.LighthouseCount));
            Assert.That(outcome.Winners, Is.EqualTo(new[] { new Seat(0) }));
        }

        [Test]
        public void EnoughLighthouses_ComeBeforePointsAndOtherConditions()
        {
            // The turn limit is reached too, and seat 1 has more points thanks to the crew.
            var outcome = MatchOutcome.Determine(Rules(crewBonus: 50), 2, Cells("1110 ..00 .00."), 100);

            Assert.That(outcome!.Reason, Is.EqualTo(EndReason.LighthouseCount));
            Assert.That(outcome.Scores[1], Is.GreaterThan(outcome.Scores[0]));
            Assert.That(outcome.Winners, Is.EqualTo(new[] { new Seat(0) }));
        }

        [Test]
        public void EnoughLighthouses_OfSeveralPlayers_ShareTheWin()
        {
            MatchOutcome? outcome = Determine(2, 7, "0000 0111 11..");

            Assert.That(outcome!.Winners, Is.EqualTo(new[] { new Seat(0), new Seat(1) }));
        }

        [Test]
        public void AllLit_EndsTheMatchOnPoints_EvenOnTheLastTurn()
        {
            var outcome = MatchOutcome.Determine(Rules(lighthousesToWin: 12), 2, Cells("0000 0011 1111"), 100);

            // 2 + 3 + 4 + 2 + 3 + 4 against 1 + 2 + 4 + 1 + 3 + 3.
            Assert.That(outcome!.Reason, Is.EqualTo(EndReason.AllLit));
            Assert.That(outcome.Scores, Is.EqualTo(new[] { 18, 14 }));
            Assert.That(outcome.Winners, Is.EqualTo(new[] { new Seat(0) }));
        }

        [Test]
        public void TurnLimit_EndsTheMatchOnPoints()
        {
            // One lighthouse of 4 points beats two of 1 point.
            var outcome = MatchOutcome.Determine(Rules(), 2, Cells("..1. ..0. .0.."), 100);

            Assert.That(outcome!.Reason, Is.EqualTo(EndReason.TurnLimit));
            Assert.That(outcome.Winners, Is.EqualTo(new[] { new Seat(1) }));
        }

        [Test]
        public void EqualPoints_MoreLighthousesWin()
        {
            // 4 points each: one lighthouse against 3 + 1.
            var outcome = MatchOutcome.Determine(Rules(), 2, Cells("..0. 1... .1.."), 100);

            Assert.That(outcome!.Scores, Is.EqualTo(new[] { 4, 4 }));
            Assert.That(outcome.Winners, Is.EqualTo(new[] { new Seat(1) }));
        }

        [Test]
        public void EqualPointsAndLighthouses_ShareTheWin()
        {
            // 4 points each for seats 0 and 2; seat 1 has more lighthouses, but only 3 points.
            var outcome = MatchOutcome.Determine(Rules(), 3, Cells("..0. .211 ...."), 100);

            Assert.That(outcome!.Scores, Is.EqualTo(new[] { 4, 3, 4 }));
            Assert.That(outcome.Winners, Is.EqualTo(new[] { new Seat(0), new Seat(2) }));
            Assert.That(outcome.ToResult().Reason, Is.EqualTo(EndReason.TurnLimit));
            Assert.That(outcome.ToResult().WinnerMask, Is.EqualTo(0b101u));
        }

        [Test]
        public void DarkGrid_AtTheTurnLimit_IsSharedByEverybody()
        {
            MatchOutcome? outcome = Determine(2, 100, ".... .... ....");

            Assert.That(outcome!.Winners, Is.EqualTo(new[] { new Seat(0), new Seat(1) }));
        }

        [Test]
        public void Outcomes_AreEqualByValue()
        {
            MatchOutcome? outcome = Determine(2, 100, "0... .... ....");

            Assert.That(outcome, Is.EqualTo(Determine(2, 100, "0... .... ....")));
            Assert.That(outcome!.GetHashCode(), Is.EqualTo(Determine(2, 100, "0... .... ....")!.GetHashCode()));
            Assert.That(outcome, Is.Not.EqualTo(Determine(2, 100, "1... .... ....")));
            Assert.That(outcome, Is.Not.EqualTo(Determine(2, 100, ".0.. .... ....")));
            Assert.That(outcome, Is.Not.EqualTo(Determine(2, 100, "0000 0... ....")));
        }

        private static MatchOutcome? Determine(int playerCount, int turnNumber, string grid) =>
            MatchOutcome.Determine(RulesConfig.Standard, playerCount, Cells(grid), turnNumber);

        /// <summary>Row by row: the owner of the cell or a dot for a dark one.</summary>
        private static ScoringCell[] Cells(string grid) => grid
            .Replace(" ", string.Empty)
            .Select((cell, number) => cell == '.' ? default : new ScoringCell(new Seat(cell - '0'), new KeeperId(number)))
            .ToArray();

        /// <summary>The standard rules without the neighbor bonus, so the points are those of the keepers.</summary>
        private static RulesConfig Rules(int crewBonus = 0, int? lighthousesToWin = null)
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
                standard.WinThresholds.Select(threshold => new WinThreshold(threshold.PlayerCount, lighthousesToWin ?? threshold.Lighthouses)).ToArray(),
                0,
                standard.CrewSize,
                crewBonus,
                standard.MaxTurns);
        }
    }
}
