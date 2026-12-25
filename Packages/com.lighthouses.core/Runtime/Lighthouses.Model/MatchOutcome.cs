using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Lighthouses.Model.Components;

namespace Lighthouses.Model
{
    /// <summary>
    /// How a match ended (ADR 0003, ADR 0005). <see cref="Determine"/> is the only place that knows the end conditions.
    /// </summary>
    public sealed class MatchOutcome : IEquatable<MatchOutcome>
    {
        private MatchOutcome(EndReason reason, IList<Seat> winners, IList<int> scores)
        {
            Reason = reason;
            Winners = new ReadOnlyCollection<Seat>(winners);
            Scores = new ReadOnlyCollection<int>(scores);
        }

        public EndReason Reason { get; }

        /// <summary>In seat order; several when the win is shared.</summary>
        public IReadOnlyList<Seat> Winners { get; }

        /// <summary>The score of every player, indexed by the seat number.</summary>
        public IReadOnlyList<int> Scores { get; }

        /// <summary>
        /// Checks the end conditions in the order of ADR 0003; <c>null</c> when the match goes on. Meant for a fully
        /// resolved turn, after the turn counter has grown.
        /// </summary>
        /// <remarks>
        /// Only one player at a time can reach the winning number of lighthouses in a real match. If several have it,
        /// all of them win.
        /// </remarks>
        /// <param name="rules">The end conditions, the points and the grid.</param>
        /// <param name="playerCount">The number of players in the match.</param>
        /// <param name="cells">Every cell of the grid, indexed by the <see cref="LighthouseId"/> number.</param>
        /// <param name="turnNumber">The number of completed turns.</param>
        /// <exception cref="ArgumentException"><see cref="Scoring.Compute"/> rejects the input.</exception>
        /// <exception cref="OverflowException">The points of the rules are too large to add up.</exception>
        public static MatchOutcome? Determine(RulesConfig rules, int playerCount, IReadOnlyList<ScoringCell> cells, int turnNumber)
        {
            int[] scores = Scoring.Compute(rules, playerCount, cells);
            int[] lighthouses = new int[playerCount];
            int lit = 0;
            foreach (ScoringCell cell in cells)
            {
                if (!cell.Owner.IsNone)
                {
                    lighthouses[cell.Owner.Number]++;
                    lit++;
                }
            }

            int toWin = rules.LighthousesToWin(playerCount);
            if (lighthouses.Any(count => count >= toWin))
            {
                return new MatchOutcome(EndReason.LighthouseCount, SeatsWhere(playerCount, seat => lighthouses[seat] >= toWin), scores);
            }

            bool allLit = lit == cells.Count;
            if (!allLit && turnNumber < rules.MaxTurns)
            {
                return null;
            }

            int bestScore = scores.Max();
            int mostLighthouses = lighthouses.Where((_, seat) => scores[seat] == bestScore).Max();
            return new MatchOutcome(
                allLit ? EndReason.AllLit : EndReason.TurnLimit,
                SeatsWhere(playerCount, seat => scores[seat] == bestScore && lighthouses[seat] == mostLighthouses),
                scores);
        }

        /// <summary>The component that keeps this outcome in the match.</summary>
        public MatchResult ToResult() =>
            new MatchResult(Reason, Winners.Aggregate(0u, (mask, winner) => mask | (1u << winner.Number)));

        public bool Equals(MatchOutcome? other) =>
            other != null
            && Reason == other.Reason
            && Winners.SequenceEqual(other.Winners)
            && Scores.SequenceEqual(other.Scores);

        public override bool Equals(object? obj) => Equals(obj as MatchOutcome);

        public override int GetHashCode() => HashCode.Combine(Reason, Winners.Count, Winners[0], Scores.Max());

        public override string ToString() =>
            $"{Reason}, won by {string.Join(", ", Winners)}, scores {string.Join(", ", Scores)}";

        private static Seat[] SeatsWhere(int playerCount, Func<int, bool> condition) =>
            Enumerable.Range(0, playerCount).Where(condition).Select(number => new Seat(number)).ToArray();
    }
}
