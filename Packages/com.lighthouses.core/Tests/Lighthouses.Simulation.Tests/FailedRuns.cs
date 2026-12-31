using System;
using System.IO;
using System.Text;
using Lighthouses.Model;
using Lighthouses.Replay;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>Keeps the matches of failed random runs as files, so CI can publish them (ADR 0008).</summary>
    internal static class FailedRuns
    {
        /// <summary>CI sets the variable; without it the files go to the temporary folder of the system.</summary>
        public static string Folder =>
            Environment.GetEnvironmentVariable("LIGHTHOUSES_FAILED_RUNS") is string folder && folder.Length > 0
                ? folder
                : Path.Combine(Path.GetTempPath(), "lighthouses-failed-runs");

        /// <summary>The same as <see cref="RandomRun.Play"/>, but a failed match leaves its files.</summary>
        /// <exception cref="RandomRunException">A check has failed.</exception>
        public static void Play(MatchConfig config, RunCoverage coverage, Action<Match, int>? beforeMove = null)
        {
            try
            {
                RandomRun.Play(config, coverage, beforeMove);
            }
            catch (RandomRunException failure)
            {
                Save(failure, Folder);
                throw;
            }
        }

        /// <summary>Writes the message with the seeds and, when there is one, the log up to the error.</summary>
        /// <returns>The path of the files without an extension.</returns>
        public static string Save(RandomRunException failure, string folder)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, failure.Config.PlayerCount + "-players-seed-" + failure.Config.Seed);
            File.WriteAllText(path + ".txt", failure + "\n");
            if (failure.Log != null)
            {
                using (var output = new StreamWriter(path + ".jsonl", false, new UTF8Encoding(false)))
                {
                    MatchLogWriter.Write(output, failure.Log);
                }
            }

            return path;
        }
    }
}
