using System.Runtime.CompilerServices;

// The internal snapshot import and setup options are open to tests only (ADR 0008).
[assembly: InternalsVisibleTo("Lighthouses.Simulation.Tests")]
[assembly: InternalsVisibleTo("Lighthouses.Replay.Tests")]
