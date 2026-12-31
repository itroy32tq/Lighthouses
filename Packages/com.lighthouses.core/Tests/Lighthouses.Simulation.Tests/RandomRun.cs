using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Replay;
using Lighthouses.Systems;
using Lighthouses.Testing;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>
    /// A match of random players with the checks of ADR 0008 after the setup and after every move. The config defines the
    /// whole run, so the same config repeats it.
    /// </summary>
    internal sealed class RandomRun
    {
        /// <summary>The check of indistinguishable states builds a world for every viewer, so it is not made every time.</summary>
        private const int RearrangementPeriod = 10;

        private readonly MatchConfig _config;
        private readonly ulong[] _playerSeeds;
        private readonly Viewer[] _viewers;
        private readonly RunCoverage _coverage;
        private readonly List<LoggedMove> _log = new List<LoggedMove>();
        private RandomState _random;

        private RandomRun(MatchConfig config, RunCoverage coverage)
        {
            _config = config;
            _coverage = coverage;

            // Not the seed itself: the choices must not repeat the random numbers of the match.
            _random = RandomState.FromSeed(~config.Seed);
            _playerSeeds = new ulong[config.PlayerCount];
            for (int i = 0; i < _playerSeeds.Length; i++)
            {
                _playerSeeds[i] = _random.NextUInt64();
            }

            _viewers = Enumerable.Range(0, config.PlayerCount)
                .Select(number => Viewer.Player(new Seat(number)))
                .Append(Viewer.Spectator)
                .Append(Viewer.Omniscient)
                .ToArray();
        }

        /// <param name="config">The rules, the number of players and the seed of the match.</param>
        /// <param name="coverage">Adds what has happened.</param>
        /// <param name="beforeMove">Can break the match to test the run itself; gets the number of moves made.</param>
        /// <exception cref="RandomRunException">A check has failed.</exception>
        public static void Play(MatchConfig config, RunCoverage coverage, Action<Match, int>? beforeMove = null) =>
            new RandomRun(config, coverage).Play(beforeMove);

        private void Play(Action<Match, int>? beforeMove)
        {
            int moves = 0;
            IReadOnlyList<MatchEvent>? setupEvents = null;
            Move? attempt = null;
            try
            {
                RandomBot[] bots = _playerSeeds.Select(seed => new RandomBot(seed)).ToArray();
                var diagnostics = new MatchDiagnostics(entityOrderSeed: _random.NextUInt64(), checkInvariants: true);
                using (var match = Match.Create(_config, diagnostics))
                {
                    setupEvents = match.SetupEvents;
                    CheckEvents(setupEvents);
                    CheckState(match, moves);
                    while (match.Phase != Phase.Ended)
                    {
                        // A turn is one move and at most one answer.
                        if (moves >= 2 * _config.Rules.MaxTurns)
                        {
                            throw new InvalidOperationException("The match does not end.");
                        }

                        beforeMove?.Invoke(match, moves);
                        Seat seat = match.DecidingSeat;
                        int choice = bots[seat.Number].Choose(match.LegalMoves);
                        attempt = match.LegalMoves[choice];
                        _coverage.Moves.Add(attempt.Kind);
                        IReadOnlyList<MatchEvent> events = match.ApplyAt(seat, choice);
                        _log.Add(new LoggedMove(seat, attempt, choice, events));
                        attempt = null;
                        moves++;
                        CheckEvents(events);
                        CheckState(match, moves);
                    }

                    _coverage.Ends.Add(match.Outcome!.Reason);
                }
            }
            catch (Exception problem)
            {
                MatchLog? log = setupEvents is null
                    ? null
                    : new MatchLog(
                        new MatchLogHeader(EngineVersion.Current, _config.Rules, _config.PlayerCount, _config.Seed, Viewer.Omniscient, setupEvents),
                        _log);
                throw new RandomRunException(
                    $"Match of {_config.PlayerCount} players with seed {_config.Seed}, player seeds {string.Join(", ", _playerSeeds)}, "
                    + $"rules {_config.Rules.Version}, after move {moves}{(attempt is null ? string.Empty : ", playing " + attempt)}: {problem.Message}",
                    _config,
                    log,
                    problem);
            }
        }

        private void CheckState(Match match, int moves)
        {
            MatchSnapshot state = match.ExportSnapshot();
            IReadOnlyList<string> problems = SnapshotValidator.FindProblems(state);
            if (problems.Count > 0)
            {
                throw new InvalidOperationException("The state is impossible: " + string.Join(" ", problems));
            }

            Seat deciding = SpoiledMove.DecidingSeat(state);
            if (match.DecidingSeat != deciding)
            {
                throw new InvalidOperationException("In " + match.Phase + " " + match.DecidingSeat + " decides instead of " + deciding + ".");
            }

            CheckLegalMoves(match);
            CheckSpoiledMoves(match, state);
            foreach (Viewer viewer in _viewers)
            {
                PlayerView view = match.GetView(viewer);
                if (view.DecidingSeat != deciding)
                {
                    throw new InvalidOperationException("In the view of " + viewer + " " + view.DecidingSeat + " decides instead of " + deciding + ".");
                }

                if (HiddenInformation.FindLeak(view, state) is string leak)
                {
                    throw new InvalidOperationException("The view of " + viewer + " is wrong about " + leak + ".");
                }

                if (moves % RearrangementPeriod == 0 && viewer.Kind != ViewerKind.Omniscient)
                {
                    CheckRearrangement(state, view);
                }
            }
        }

        private void CheckLegalMoves(Match match)
        {
            Seat deciding = match.DecidingSeat;
            IReadOnlyList<Move> moves = match.LegalMoves;
            if ((match.Phase == Phase.Ended) != (moves.Count == 0))
            {
                throw new InvalidOperationException("In " + match.Phase + " there are " + moves.Count + " legal moves.");
            }

            for (int i = 0; i < moves.Count; i++)
            {
                int index = match.LegalIndexOf(deciding, moves[i]);
                if (index != i)
                {
                    throw new InvalidOperationException("Legal move " + i + ", " + moves[i] + ", has the index " + index + ".");
                }

                for (int number = 0; number < _config.PlayerCount; number++)
                {
                    var seat = new Seat(number);
                    if (seat != deciding && match.IsLegal(seat, moves[i]))
                    {
                        throw new InvalidOperationException(moves[i] + " is legal for " + seat + ", but " + deciding + " decides.");
                    }
                }
            }
        }

        private void CheckSpoiledMoves(Match match, MatchSnapshot state)
        {
            if (match.Phase == Phase.Ended)
            {
                return;
            }

            List<SpoiledMove> spoiled = SpoiledMove.In(state, ref _random);
            foreach (SpoiledMove move in spoiled)
            {
                _coverage.Flaws.Add(move.Flaw);
                if (match.LegalIndexOf(move.Sender, move.Move) != -1)
                {
                    throw new InvalidOperationException("An illegal move is accepted: " + move + ".");
                }
            }

            var sent = SpoiledMove.Pick(spoiled, ref _random);
            try
            {
                match.Apply(sent.Sender, sent.Move);
            }
            catch (IllegalMoveException)
            {
                if (match.ExportSnapshot() != state)
                {
                    throw new InvalidOperationException("The rejected move has changed the match: " + sent + ".");
                }

                return;
            }

            throw new InvalidOperationException("An illegal move is played: " + sent + ".");
        }

        private void CheckEvents(IReadOnlyList<MatchEvent> events)
        {
            foreach (MatchEvent matchEvent in events)
            {
                _coverage.Events.Add(matchEvent.Kind);
                if (matchEvent is MatchEvent.ZoneShuffled shuffled && shuffled.From == Zone.DiscardPile)
                {
                    _coverage.Reshuffles++;
                }

                foreach (Viewer viewer in _viewers)
                {
                    MatchEvent seen = EventFilter.Redact(matchEvent, viewer);
                    if (seen != HiddenInformation.Expected(matchEvent, viewer))
                    {
                        throw new InvalidOperationException(viewer + " sees a wrong event: " + seen + ".");
                    }
                }
            }
        }

        private void CheckRearrangement(MatchSnapshot state, PlayerView view)
        {
            MatchSnapshot other = HiddenInformation.Rearrange(state, view.Viewer, ref _random);
            using (var match = Match.FromSnapshot(other))
            {
                if (match.GetView(view.Viewer) != view)
                {
                    throw new InvalidOperationException(view.Viewer + " can tell apart two states that must look the same.");
                }

                if (match.GetView(Viewer.Omniscient) != PlayerView.FromSnapshot(state, Viewer.Omniscient))
                {
                    _coverage.IndistinguishableStates++;
                }
            }
        }
    }
}
