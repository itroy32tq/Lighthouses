using System;

namespace Lighthouses.Model
{
    /// <summary>
    /// Who looks at a match, which decides what hidden information they get (ADR 0006).
    /// </summary>
    /// <remarks>
    /// <c>default</c> is <see cref="Spectator"/>, who sees only what is open.
    /// </remarks>
    public readonly struct Viewer : IEquatable<Viewer>
    {
        private Viewer(ViewerKind kind, Seat seat)
        {
            Kind = kind;
            Seat = seat;
        }

        /// <summary>Sees only what is open to everybody.</summary>
        public static Viewer Spectator => default;

        /// <summary>Sees everything: for debugging, analysis and the full log.</summary>
        public static Viewer Omniscient => new Viewer(ViewerKind.Omniscient, Seat.None);

        public ViewerKind Kind { get; }

        /// <summary>The seat of a player, <see cref="Model.Seat.None"/> for other viewers.</summary>
        public Seat Seat { get; }

        public static bool operator ==(Viewer left, Viewer right) => left.Equals(right);

        public static bool operator !=(Viewer left, Viewer right) => !left.Equals(right);

        /// <summary>A player at the table: sees what is open and their own secrets.</summary>
        /// <exception cref="ArgumentException">The seat is <c>None</c>.</exception>
        public static Viewer Player(Seat seat) => seat.IsNone
            ? throw new ArgumentException("A player needs a seat.", nameof(seat))
            : new Viewer(ViewerKind.Player, seat);

        /// <summary>
        /// Whether the viewer sees what only the player at this seat knows; nobody but the omniscient viewer does
        /// for <see cref="Model.Seat.None"/>.
        /// </summary>
        public bool SeesSecretsOf(Seat seat) =>
            Kind == ViewerKind.Omniscient || (Kind == ViewerKind.Player && Seat == seat);

        public bool Equals(Viewer other) => Kind == other.Kind && Seat == other.Seat;

        public override bool Equals(object? obj) => obj is Viewer other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Kind, Seat);

        public override string ToString() => Kind == ViewerKind.Player ? $"{Kind} ({Seat})" : Kind.ToString();
    }
}
