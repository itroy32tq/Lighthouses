using System;
using System.Collections.Generic;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Systems;

namespace Lighthouses.Simulation
{
    /// <summary>
    /// A match, the only way into the core (ADR 0005). It owns an ECS world, so it must be disposed.
    /// </summary>
    /// <remarks>
    /// One match belongs to one thread; different matches may run in different threads. After an error of the core
    /// itself the state cannot be trusted: every member but <see cref="Dispose"/> throws
    /// <see cref="InvalidOperationException"/> with the first error inside. After <see cref="Dispose"/> they throw
    /// <see cref="ObjectDisposedException"/>.
    /// </remarks>
    public sealed class Match : IDisposable
    {
        private readonly MatchWorld _world;
        private readonly MatchDiagnostics? _diagnostics;
        private readonly IReadOnlyList<MatchEvent> _setupEvents;
        private List<Move>? _legalMoves;
        private Exception? _failure;
        private bool _disposed;

        private Match(MatchWorld world, List<MatchEvent> setupEvents, MatchDiagnostics? diagnostics)
        {
            _world = world;
            _setupEvents = setupEvents.AsReadOnly();
            _diagnostics = diagnostics;
        }

        public Phase Phase => State.Phase;

        /// <summary>Who must move now; <c>None</c> when the match has ended.</summary>
        public Seat DecidingSeat => Guard(Systems.LegalMoves.DecidingSeat);

        /// <summary>Whose turn it is. In the reaction phase somebody else decides.</summary>
        public Seat CurrentSeat => State.CurrentSeat;

        /// <summary>The number of completed turns.</summary>
        public int TurnNumber => State.TurnNumber;

        /// <summary>How the match ended; <c>null</c> while it goes on.</summary>
        public MatchOutcome? Outcome => Guard(world =>
        {
            MatchState state = world.World.Get<MatchState>(world.Match);
            return state.Phase == Phase.Ended
                ? MatchOutcome.Determine(world.Rules, world.PlayerCount, world.ScoringCells(), state.TurnNumber)
                : null;
        });

        /// <summary>
        /// The canonical legal moves of the deciding player in a fixed order; empty when the match has ended. The list
        /// stays the same until the next move.
        /// </summary>
        public IReadOnlyList<Move> LegalMoves => LegalMoveList().AsReadOnly();

        /// <summary>The events of the setup; empty for a match from a snapshot.</summary>
        public IReadOnlyList<MatchEvent> SetupEvents
        {
            get
            {
                CheckUsable();
                return _setupEvents;
            }
        }

        /// <summary>Only for tests that need to look inside or to break the state.</summary>
        internal MatchWorld World => _world;

        private MatchState State => Guard(world => world.World.Get<MatchState>(world.Match));

        /// <summary>Sets up a match ready for the first move of seat 0.</summary>
        /// <exception cref="ArgumentException">The rules do not allow this number of players.</exception>
        public static Match Create(MatchConfig config) => Create(config, null);

        internal static Match Create(MatchConfig config, MatchDiagnostics? diagnostics)
        {
            if (config is null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            var events = new List<MatchEvent>();
            MatchWorld world = MatchSetup.Create(config.Rules, config.PlayerCount, config.Seed, events, diagnostics);
            return new Match(world, events, diagnostics);
        }

        /// <summary>Continues a match from any state. The public import is a separate matter (ADR 0007).</summary>
        /// <exception cref="ArgumentException">The snapshot breaks an invariant.</exception>
        internal static Match FromSnapshot(MatchSnapshot snapshot, MatchDiagnostics? diagnostics = null) =>
            new Match(MatchWorld.FromSnapshot(snapshot, diagnostics?.EntityOrderSeed), new List<MatchEvent>(), diagnostics);

        /// <summary>Whether <see cref="Apply"/> would accept the move. For input that cannot be trusted.</summary>
        public bool IsLegal(Seat seat, Move move) => LegalIndexOf(seat, move) >= 0;

        /// <summary>
        /// The index in <see cref="LegalMoves"/> of the move with the same meaning, or -1 for an illegal move, including
        /// any move of a player who does not decide now.
        /// </summary>
        public int LegalIndexOf(Seat seat, Move move)
        {
            CheckUsable();
            if (move is null)
            {
                throw new ArgumentNullException(nameof(move));
            }

            List<Move> moves = LegalMoveList();
            return Guard(world => Systems.LegalMoves.IndexOf(world, moves, seat, move));
        }

        /// <summary>
        /// Plays a move with exactly the cards it names and returns its events, all of them and not filtered for any
        /// viewer.
        /// </summary>
        /// <param name="seat">Who sent the move.</param>
        /// <param name="move">Any legal move, not only a canonical one.</param>
        /// <exception cref="IllegalMoveException">The move is illegal, or the player does not decide now.</exception>
        /// <exception cref="InvalidOperationException">The match has ended, or the core is broken.</exception>
        public IReadOnlyList<MatchEvent> Apply(Seat seat, Move move)
        {
            CheckNotEnded();
            if (LegalIndexOf(seat, move) < 0)
            {
                CheckSender(seat);
                throw new IllegalMoveException("The move of " + seat + " is illegal: " + move + ".");
            }

            return Run(seat, move);
        }

        /// <summary>Plays a move from <see cref="LegalMoves"/> without looking it up again.</summary>
        /// <param name="seat">Who sent the move.</param>
        /// <param name="legalMoveIndex">The index in <see cref="LegalMoves"/>.</param>
        /// <exception cref="IllegalMoveException">The player does not decide now.</exception>
        /// <exception cref="ArgumentOutOfRangeException">There is no move with this index.</exception>
        /// <exception cref="InvalidOperationException">The match has ended, or the core is broken.</exception>
        public IReadOnlyList<MatchEvent> ApplyAt(Seat seat, int legalMoveIndex)
        {
            CheckNotEnded();
            CheckSender(seat);
            List<Move> moves = LegalMoveList();
            if (legalMoveIndex < 0 || legalMoveIndex >= moves.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(legalMoveIndex), legalMoveIndex, "There are " + moves.Count + " legal moves.");
            }

            return Run(seat, moves[legalMoveIndex]);
        }

        /// <summary>The points of a player now. Everybody can count them: they depend only on lit lighthouses.</summary>
        /// <exception cref="ArgumentException">The seat is not in the match.</exception>
        public int Score(Seat seat)
        {
            CheckUsable();
            if (seat.IsNone || seat.Number >= _world.PlayerCount)
            {
                throw new ArgumentException(seat + " is not in the match.", nameof(seat));
            }

            return Guard(world => Scoring.Compute(world.Rules, world.PlayerCount, world.ScoringCells()))[seat.Number];
        }

        /// <summary>What this viewer sees and knows now (ADR 0007).</summary>
        /// <exception cref="ArgumentException">The viewer is a player who is not in the match.</exception>
        public PlayerView GetView(Viewer viewer)
        {
            CheckUsable();
            PlayerView.CheckViewer(viewer, _world.PlayerCount);
            return Guard(world => PlayerView.FromSnapshot(world.ExportSnapshot(), viewer));
        }

        /// <summary>The whole state with everything hidden from the players.</summary>
        public MatchSnapshot ExportSnapshot() => Guard(world => world.ExportSnapshot());

        /// <summary>Frees the world, even of a broken match. Can be called again and never throws.</summary>
        public void Dispose()
        {
            _disposed = true;
            try
            {
                _world.Dispose();
            }
            catch (Exception)
            {
                // Inside "using" it would hide the error that broke the match.
            }
        }

        private List<Move> LegalMoveList() => Guard(world => _legalMoves ??= Systems.LegalMoves.Generate(world));

        private IReadOnlyList<MatchEvent> Run(Seat seat, Move move) => Guard(world =>
        {
            var events = new List<MatchEvent> { new MatchEvent.MovePlayed(seat, move) };
            _legalMoves = null;
            TurnPipeline.Run(world, new TurnContext(seat, move, events), _diagnostics);
            return events.AsReadOnly();
        });

        /// <summary>
        /// The only way to the world: any error in it, even while reading, breaks the match. Errors of the caller must
        /// be found outside.
        /// </summary>
        private T Guard<T>(Func<MatchWorld, T> action)
        {
            CheckUsable();
            try
            {
                return action(_world);
            }
            catch (Exception failure)
            {
                _failure ??= failure;
                throw;
            }
        }

        private void CheckNotEnded()
        {
            if (Phase == Phase.Ended)
            {
                throw new InvalidOperationException("The match has ended.");
            }
        }

        private void CheckSender(Seat seat)
        {
            Seat deciding = DecidingSeat;
            if (seat != deciding)
            {
                throw new IllegalMoveException("The move came from " + seat + ", but " + deciding + " decides now.");
            }
        }

        private void CheckUsable()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(Match));
            }

            if (_failure != null)
            {
                throw new InvalidOperationException("The match is broken by an earlier error: " + _failure.Message, _failure);
            }
        }
    }
}
