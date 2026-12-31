// Never in the Unity editor: it would take hours there.
#if !UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using NUnit.Framework;

namespace Lighthouses.Simulation.Tests
{
    /// <summary>
    /// A search for rare errors in a great number of matches (ADR 0008). Only the workflow <c>long-run.yml</c> starts it.
    /// </summary>
    [Category("Slow")]
    public class LongRunTests
    {
        /// <summary>Enough to see whether the errors are alike.</summary>
        private const int MaxFailures = 10;

        /// <summary>One match of this many is played by each of the other rules.</summary>
        private const int OtherRulesPeriod = 40;

        [Test]
        public void RandomMatches_KeepTheRules()
        {
            int count = checked((int)(Setting("LIGHTHOUSES_RUN_MATCHES") ?? 100000));
            ulong seed = Setting("LIGHTHOUSES_RUN_SEED") ?? BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);
            bool plantError = Setting("LIGHTHOUSES_RUN_PLANT_ERROR") == 1;

            // In the order of the matches, so that the seed of the run alone repeats all of them.
            var random = RandomState.FromSeed(seed);
            ulong[] seeds = new ulong[count];
            for (int i = 0; i < count; i++)
            {
                seeds[i] = random.NextUInt64();
            }

            RulesConfig limited = RandomRunTests.WithoutAnEarlyWin(12);
            RulesConfig endless = RandomRunTests.WithoutAnEarlyWin(1000);
            var failures = new ConcurrentQueue<string>();
            int played = 0;
            Parallel.For(0, count, () => new RunCoverage(), (i, loop, coverage) =>
            {
                RulesConfig rules = (i % OtherRulesPeriod) switch
                {
                    1 => limited,
                    2 => endless,
                    _ => RulesConfig.Standard,
                };
                try
                {
                    FailedRuns.Play(new MatchConfig(rules, 2 + (i % 3), seeds[i]), coverage, plantError && i == 0 ? BreakKnowledge : (Action<Match, int>?)null);
                }
                catch (RandomRunException failure)
                {
                    failures.Enqueue(failure.Message);
                    if (failures.Count >= MaxFailures)
                    {
                        loop.Stop();
                    }
                }

                Interlocked.Increment(ref played);
                return coverage;
            }, _ => { });

            string summary = "Seed of the run: " + seed + ", matches played: " + played + " of " + count + ", failed: " + failures.Count + ".";
            TestContext.WriteLine(summary);
            if (!failures.IsEmpty)
            {
                Assert.Fail(summary + " The logs are in " + FailedRuns.Folder + ".\n" + string.Join("\n", failures));
            }

            Assert.That(played, Is.EqualTo(count));
        }

        /// <summary>Shows that a failure leaves its log.</summary>
        private static void BreakKnowledge(Match match, int moves)
        {
            if (moves == 5)
            {
                match.World.World.Get<CardKnowledge>(match.World.Find(new CardId(0))).Masks = 0;
            }
        }

        private static ulong? Setting(string name)
        {
            string? value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(value) ? (ulong?)null : ulong.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);
        }
    }
}
#endif
