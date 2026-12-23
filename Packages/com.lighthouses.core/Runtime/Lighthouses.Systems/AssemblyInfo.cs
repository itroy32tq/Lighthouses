using System.Runtime.CompilerServices;

// The systems assembly is internal as a whole: only the facade and the system tests see it (ADR 0005, ADR 0008).
[assembly: InternalsVisibleTo("Lighthouses.Simulation")]
[assembly: InternalsVisibleTo("Lighthouses.Systems.Tests")]
