using System;
using System.Collections.Generic;

namespace Lighthouses.Model
{
    /// <summary>
    /// The score of the players (ADR 0004, ADR 0007): a pure function of open information, the only place that
    /// knows how points add up.
    /// </summary>
    public static class Scoring
    {
        private static readonly int _colorCount = Enum.GetValues(typeof(LightColor)).Length;

        /// <summary>The scores indexed by the seat number.</summary>
        /// <param name="rules">The points, the bonuses and the grid.</param>
        /// <param name="playerCount">The number of players in the match.</param>
        /// <param name="cells">Every cell of the grid, indexed by the <see cref="LighthouseId"/> number.</param>
        /// <exception cref="ArgumentException">
        /// The rules do not allow this player count, the cells do not match the grid, an owner is not in the match,
        /// or a lit lighthouse has no keeper from the rules.
        /// </exception>
        /// <exception cref="OverflowException">The points of the rules are too large to add up.</exception>
        public static int[] Compute(RulesConfig rules, int playerCount, IReadOnlyList<ScoringCell> cells)
        {
            Validate(rules, playerCount, cells);

            int[] scores = new int[playerCount];
            int[,] keepersByColor = new int[playerCount, _colorCount];
            checked
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    Seat owner = cells[i].Owner;
                    if (owner.IsNone)
                    {
                        continue;
                    }

                    KeeperRule keeper = rules.Keeper(cells[i].Keeper);
                    scores[owner.Number] += keeper.Points;

                    // Looking only right and down counts each pair once.
                    bool hasRight = (i + 1) % rules.GridWidth != 0;
                    if (hasRight && cells[i + 1].Owner == owner)
                    {
                        scores[owner.Number] += rules.NeighborBonus;
                    }

                    int below = i + rules.GridWidth;
                    if (below < cells.Count && cells[below].Owner == owner)
                    {
                        scores[owner.Number] += rules.NeighborBonus;
                    }

                    // One bonus per color, no matter how much larger than a crew the group is.
                    if (++keepersByColor[owner.Number, (int)keeper.Color] == rules.CrewSize)
                    {
                        scores[owner.Number] += rules.CrewBonus;
                    }
                }
            }

            return scores;
        }

        private static void Validate(RulesConfig rules, int playerCount, IReadOnlyList<ScoringCell> cells)
        {
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            if (cells == null)
            {
                throw new ArgumentNullException(nameof(cells));
            }

            rules.ValidatePlayerCount(playerCount);
            if (cells.Count != rules.CellCount)
            {
                throw new ArgumentException("The grid has " + rules.CellCount + " cells, not " + cells.Count + ".", nameof(cells));
            }

            for (int i = 0; i < cells.Count; i++)
            {
                ScoringCell cell = cells[i];
                if (cell.Owner.IsNone)
                {
                    continue;
                }

                if (cell.Owner.Number >= playerCount)
                {
                    throw new ArgumentException("Cell " + i + " belongs to " + cell.Owner + ", but there are " + playerCount + " players.", nameof(cells));
                }

                if (cell.Keeper.IsNone || cell.Keeper.Number >= rules.Keepers.Count)
                {
                    throw new ArgumentException("Cell " + i + " is lit, but the rules have no keeper for it: " + cell.Keeper + ".", nameof(cells));
                }
            }
        }
    }
}
