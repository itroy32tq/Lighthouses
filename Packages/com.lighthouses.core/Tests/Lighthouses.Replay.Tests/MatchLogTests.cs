using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using NUnit.Framework;

namespace Lighthouses.Replay.Tests
{
    public class MatchLogTests
    {
        private static readonly Seat _seat0 = new Seat(0);
        private static readonly Seat _seat1 = new Seat(1);
        private static readonly LighthouseId _cell3 = new LighthouseId(3);

        private static readonly Viewer[] _viewers = { Viewer.Player(_seat0), Viewer.Player(_seat1), Viewer.Player(new Seat(2)), Viewer.Spectator };

        private static readonly (Move Move, string Json)[] _moves =
        {
            (new Move.Ignite(_cell3, Ids(17, 9)), "{'type':'Ignite','lighthouse':3,'cards':[9,17]}"),
            (new Move.PlayStorm(new CardId(41), _cell3), "{'type':'PlayStorm','card':41,'lighthouse':3}"),
            (new Move.PlayBoat(new CardId(48), _cell3), "{'type':'PlayBoat','card':48,'lighthouse':3}"),
            (new Move.PlaySpyglass(new CardId(56), new LighthouseId(5), _cell3), "{'type':'PlaySpyglass','card':56,'first':3,'second':5}"),
            (new Move.PlaySpyglass(new CardId(56), _cell3, LighthouseId.None), "{'type':'PlaySpyglass','card':56,'first':3,'second':null}"),
            (new Move.Exchange(Ids(0)), "{'type':'Exchange','cards':[0]}"),
            (new Move.PlayShutters(new CardId(45)), "{'type':'PlayShutters','card':45}"),
            (new Move.PlayAnchor(new CardId(52)), "{'type':'PlayAnchor','card':52}"),
            (Move.Pass.Instance, "{'type':'Pass'}"),
        };

        private static readonly (MatchEvent Event, string Json)[] _events =
        {
            (new MatchEvent.MatchStarted(2, "9f2c"), "{'type':'MatchStarted','players':2,'rulesVersion':'9f2c'}"),
            (new MatchEvent.LighthousePlaced(_cell3, Height.Low, new KeeperId(6)), "{'type':'LighthousePlaced','lighthouse':3,'height':'Low','keeper':6}"),
            (new MatchEvent.LighthousePlaced(_cell3, Height.Tall, KeeperId.None), "{'type':'LighthousePlaced','lighthouse':3,'height':'Tall','keeper':null}"),
            (new MatchEvent.ZoneShuffled(Zone.Deck, null, Ids(2, 0, 1)), "{'type':'ZoneShuffled','zone':'Deck','from':null,'cards':[2,0,1]}"),
            (new MatchEvent.ZoneShuffled(Zone.Deck, Zone.DiscardPile, new[] { CardId.None, CardId.None }), "{'type':'ZoneShuffled','zone':'Deck','from':'DiscardPile','cards':[null,null]}"),
            (new MatchEvent.CardMoved(new CardId(17), Zone.Deck, Seat.None, Zone.Hand, _seat0), "{'type':'CardMoved','card':17,'from':'Deck','fromSeat':null,'to':'Hand','toSeat':0}"),
            (new MatchEvent.CardMoved(CardId.None, Zone.Deck, Seat.None, Zone.Hand, _seat1), "{'type':'CardMoved','card':null,'from':'Deck','fromSeat':null,'to':'Hand','toSeat':1}"),
            (new MatchEvent.TurnStarted(_seat1, 4), "{'type':'TurnStarted','seat':1,'turn':4}"),
            (new MatchEvent.MovePlayed(_seat0, Move.Pass.Instance), "{'type':'MovePlayed','seat':0,'move':{'type':'Pass'}}"),
            (new MatchEvent.LighthouseIgnited(_cell3, _seat0, new KeeperId(4)), "{'type':'LighthouseIgnited','lighthouse':3,'owner':0,'keeper':4}"),
            (new MatchEvent.LighthousePeeked(_seat1, _cell3, new KeeperId(4)), "{'type':'LighthousePeeked','seat':1,'lighthouse':3,'keeper':4}"),
            (new MatchEvent.AttackDeclared(_seat1, CardKind.Storm, _cell3, _seat0), "{'type':'AttackDeclared','attacker':1,'kind':'Storm','lighthouse':3,'defender':0}"),
            (new MatchEvent.AttackCancelled(_cell3), "{'type':'AttackCancelled','lighthouse':3}"),
            (new MatchEvent.LighthouseExtinguished(_cell3, _seat0), "{'type':'LighthouseExtinguished','lighthouse':3,'formerOwner':0}"),
            (new MatchEvent.LighthouseCaptured(_cell3, _seat0, _seat1), "{'type':'LighthouseCaptured','lighthouse':3,'formerOwner':0,'newOwner':1}"),
            (new MatchEvent.TurnCompleted(5), "{'type':'TurnCompleted','turn':5}"),
            (new MatchEvent.MatchEnded(EndReason.TurnLimit, new[] { _seat0, _seat1 }, new[] { 7, 7 }), "{'type':'MatchEnded','reason':'TurnLimit','winners':[0,1],'scores':[7,7]}"),
        };

        [Test]
        public void EveryMove_HasItsText_AndIsReadBack()
        {
            Assert.That(_moves.Select(sample => sample.Move.Kind).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(MoveKind))));
            foreach ((Move move, string json) in _moves)
            {
                string line = Lines(Text(new MatchLog(Header(), new[] { new LoggedMove(_seat1, move, 12, Array.Empty<MatchEvent>()) })))[1];

                Assert.That(line, Is.EqualTo(Json("{'seat':1,'move':" + json + ",'legalIndex':12,'events':[]}")));
                Assert.That(Read(Lines(Text(new MatchLog(Header(), Array.Empty<LoggedMove>())))[0] + "\n" + line).Moves.Single().Move, Is.EqualTo(move));
            }
        }

        [Test]
        public void EveryEvent_HasItsText_AndIsReadBack()
        {
            Assert.That(_events.Select(sample => sample.Event.Kind).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(MatchEventKind))));
            var log = new MatchLog(Header(), new[] { new LoggedMove(_seat0, Move.Pass.Instance, null, _events.Select(sample => sample.Event)) });

            string text = Text(log);

            Assert.That(Lines(text)[1], Is.EqualTo(Json(
                "{'seat':0,'move':{'type':'Pass'},'legalIndex':null,'events':[" + string.Join(",", _events.Select(sample => sample.Json)) + "]}")));
            Assert.That(Read(text).Moves.Single().Events, Is.EqualTo(_events.Select(sample => sample.Event)));
        }

        [Test]
        public void Header_HasItsText_AndIsReadBack()
        {
            string line = Lines(Text(new MatchLog(Header(), Array.Empty<LoggedMove>())))[0];

            Assert.That(line, Does.StartWith(Json("{'format':1,'engine':'1.2.3','rulesVersion':'" + RulesConfig.Standard.Version
                + "','rules':{'gridWidth':4,'gridHeight':3,'keepers':[{'color':'Amber','points':2,'height':'Low'},")));
            Assert.That(line, Does.Contain(Json("'lowIgnitionCost':5,'tallIgnitionCost':8,'deck':[{'kind':'Oil','oilValue':1,'count':8},")));
            Assert.That(line, Does.EndWith(Json("'handSize':5,'winThresholds':[{'players':2,'lighthouses':5},{'players':3,'lighthouses':4},{'players':4,'lighthouses':3}],"
                + "'neighborBonus':1,'crewSize':3,'crewBonus':3,'maxTurns':100},'players':3,'seed':'18446744073709551615','viewer':'Omniscient','viewerSeat':null,"
                + "'setup':[{'type':'TurnStarted','seat':0,'turn':0}]}")));

            MatchLogHeader header = Read(line).Header;
            Assert.That(header.Engine, Is.EqualTo("1.2.3"));
            Assert.That(header.Rules, Is.EqualTo(RulesConfig.Standard));
            Assert.That(header.PlayerCount, Is.EqualTo(3));
            Assert.That(header.Seed, Is.EqualTo(ulong.MaxValue));
            Assert.That(header.Viewer, Is.EqualTo(Viewer.Omniscient));
            Assert.That(header.SetupEvents, Is.EqualTo(new MatchEvent[] { new MatchEvent.TurnStarted(_seat0, 0) }));
        }

        [Test]
        public void RandomMatch_IsReplayed_AndRewrittenByteForByte([Values(2, 3, 4)] int playerCount, [Values(1ul, 2ul)] ulong seed)
        {
            string text = Record(playerCount, seed);
            MatchLog log = Read(text);

            Assert.That(() => MatchReplay.Verify(log), Throws.Nothing);
            Assert.That(Text(log), Is.EqualTo(text));
            Assert.That(log.Moves.Last().Events.Last().Kind, Is.EqualTo(MatchEventKind.MatchEnded));
            Assert.That(text, Does.EndWith("}\n"));
            Assert.That(text, Does.Not.Contain("\r"));
        }

        [Test]
        public void Text_DoesNotDependOnTheCulture()
        {
            string expected = Record(2, 5);
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                var culture = (CultureInfo)CultureInfo.GetCultureInfo("ar-SA").Clone();
                culture.NumberFormat.NegativeSign = "~";
                culture.NumberFormat.NumberGroupSeparator = "_";
                Thread.CurrentThread.CurrentCulture = culture;

                string actual = Record(2, 5);

                Assert.That(actual == expected, Is.True);
                Assert.That(() => MatchReplay.Verify(Read(actual)), Throws.Nothing);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        [Test]
        public void LogOfAnUnfinishedMatch_IsReplayed()
        {
            string[] lines = Lines(Record(2, 1));

            Assert.That(() => MatchReplay.Verify(Read(string.Join("\n", lines.Take(4)))), Throws.Nothing);
            Assert.That(() => MatchReplay.Verify(Read(lines[0])), Throws.Nothing);
        }

        [Test]
        public void Recorder_LogsOnlyAcceptedMoves_InBothWays()
        {
            var output = new StringWriter();
            using (var recorder = new MatchRecorder(new MatchConfig(RulesConfig.Standard, 2, 1), output))
            {
                Move move = recorder.Match.LegalMoves[3];
                Assert.That(() => recorder.Apply(_seat1, move), Throws.TypeOf<IllegalMoveException>());
                Assert.That(() => recorder.ApplyAt(_seat0, 100000), Throws.TypeOf<ArgumentOutOfRangeException>());
                Assert.That(Lines(output.ToString()), Has.Length.EqualTo(1));

                IReadOnlyList<MatchEvent> events = recorder.Apply(_seat0, move);
                recorder.ApplyAt(recorder.Match.DecidingSeat, 0);

                MatchLog log = Read(output.ToString());
                Assert.That(log.Moves.Select(logged => logged.LegalIndex), Is.EqualTo(new int?[] { 3, 0 }));
                Assert.That(log.Moves[0].Move, Is.EqualTo(move));
                Assert.That(log.Moves[0].Events, Is.EqualTo(events));
                Assert.That(() => MatchReplay.Verify(log), Throws.Nothing);
            }
        }

        [Test]
        public void FailedWrite_BreaksTheRecorder_ButNotTheMatch([Values(true, false)] bool byIndex)
        {
            var output = new FailingWriter();
            using (var recorder = new MatchRecorder(new MatchConfig(RulesConfig.Standard, 2, 1), output))
            {
                Play(recorder, byIndex);
                string log = output.ToString();
                output.Fails = true;

                Assert.That(() => Play(recorder, byIndex), Throws.TypeOf<IOException>());

                // The output works again, but the log already has a gap.
                output.Fails = false;
                MatchSnapshot snapshot = recorder.Match.ExportSnapshot();
                Assert.That(() => Play(recorder, true), Throws.InvalidOperationException.With.InnerException.TypeOf<IOException>());
                Assert.That(() => Play(recorder, false), Throws.InvalidOperationException.With.InnerException.TypeOf<IOException>());
                Assert.That(recorder.Match.ExportSnapshot(), Is.EqualTo(snapshot));
                Assert.That(output.ToString(), Is.EqualTo(log));
                Assert.That(() => MatchReplay.Verify(Read(log)), Throws.Nothing);
            }
        }

        [Test]
        public void SpoiledEvent_IsFoundWithItsLine()
        {
            string[] lines = Lines(Record(2, 1));
            int index = Array.FindIndex(lines, 1, line => line.Contains("\"TurnCompleted\",\"turn\":3}"));
            lines[index] = lines[index].Replace("\"TurnCompleted\",\"turn\":3}", "\"TurnCompleted\",\"turn\":4}");

            ReplayMismatchException? mismatch = Assert.Throws<ReplayMismatchException>(() => MatchReplay.Verify(Read(string.Join("\n", lines))));

            Assert.That(mismatch!.Line, Is.EqualTo(index + 1));
            Assert.That(mismatch.Recorded, Is.EqualTo(Json("{'type':'TurnCompleted','turn':4}")));
            Assert.That(mismatch.Actual, Is.EqualTo(Json("{'type':'TurnCompleted','turn':3}")));
        }

        [Test]
        public void SpoiledSetup_IsFoundInTheFirstLine()
        {
            string[] lines = Lines(Record(2, 1));
            lines[0] = lines[0].Replace("\"seed\":\"1\"", "\"seed\":\"2\"");

            ReplayMismatchException? mismatch = Assert.Throws<ReplayMismatchException>(() => MatchReplay.Verify(Read(string.Join("\n", lines))));

            Assert.That(mismatch!.Line, Is.EqualTo(1));
        }

        [Test]
        public void ChangedMoves_AreFoundWithTheirLine()
        {
            MatchLog log = Read(Record(2, 1));
            LoggedMove second = log.Moves[1];

            AssertMismatch(log, 1, new LoggedMove(second.Seat, second.Move, second.LegalIndex + 1, second.Events), "legal index");
            AssertMismatch(log, 1, new LoggedMove(second.Seat, second.Move, null, second.Events), "legal index");
            AssertMismatch(log, 1, new LoggedMove(second.Seat, Move.Pass.Instance, 0, second.Events), "illegal");
            AssertMismatch(log, 1, new LoggedMove(new Seat(5), second.Move, second.LegalIndex, second.Events), "illegal");
            AssertMismatch(log, 1, new LoggedMove(second.Seat, second.Move, second.LegalIndex, second.Events.Skip(1)), "event 1");
            AssertMismatch(log, 1, new LoggedMove(second.Seat, second.Move, second.LegalIndex, second.Events.Append(new MatchEvent.TurnCompleted(9))), "Actual: no event");
            AssertMismatch(log, 1, new LoggedMove(second.Seat, second.Move, second.LegalIndex, second.Events.Take(second.Events.Count - 1)), "Recorded: no event");
        }

        [Test]
        public void MovesAfterTheEnd_AreFound()
        {
            MatchLog log = Read(Record(2, 1));

            var longer = new MatchLog(log.Header, log.Moves.Append(log.Moves.Last()));

            Assert.That(() => MatchReplay.Verify(longer), Throws.TypeOf<ReplayMismatchException>().With.Property("Line").EqualTo(log.Moves.Count + 2));
        }

        [TestCase("'seat':", "'chair':", "seat")]
        [TestCase("'seat':", "'extra':1,'seat':", "extra")]
        [TestCase("'legalIndex':", "'legalIndex':0,'legalIndex':", "legalIndex")]
        [TestCase("'legalIndex':", "'legalIndex':-1,'ignored':", "-1")]
        [TestCase("'legalIndex':", "'legalIndex':1.5,'ignored':", "1.5")]
        [TestCase("'legalIndex':", "'legalIndex':99999999999,'ignored':", "99999999999")]
        [TestCase("'legalIndex':", "'legalIndex':'1','ignored':", "whole number")]
        [TestCase("'from':'Hand'", "'from':1", "a string")]
        [TestCase("'from':'Hand'", "'from':'1'", "one of Deck, Hand, DiscardPile")]
        [TestCase("'type':'CardMoved'", "'type':'CardLost'", "CardLost")]
        [TestCase("'events':[", "'events':{},'ignored':[", "a list")]
        [TestCase("'events':[", "'events':[[],", "an object")]
        [TestCase("'cards':[", "'cards':[-2,", "card number")]
        public void SpoiledLine_IsRejectedWithItsNumber(string from, string to, string problem)
        {
            string[] lines = Lines(Record(2, 1));
            int index = Array.FindIndex(lines, 2, line => line.Contains(Json(from)));
            lines[index] = new Regex(Regex.Escape(Json(from))).Replace(lines[index], Json(to), 1);

            LogFormatException? error = Assert.Throws<LogFormatException>(() => Read(string.Join("\n", lines)));

            Assert.That(error!.Line, Is.EqualTo(index + 1));
            Assert.That(error.Message, Does.Match("^Line " + (index + 1) + ": .*(" + problem + ")"));
        }

        [TestCase("'format':1", "'format':2", "Format 2 is not supported")]
        [TestCase("'maxTurns':100", "'maxTurns':101", "rulesVersion")]
        [TestCase("'handSize':5", "'handSize':50", "hand")]
        [TestCase("'players':2,'seed'", "'players':9,'seed'", "9")]
        [TestCase("'seed':'1'", "'seed':1", "a string")]
        [TestCase("'seed':'1'", "'seed':'-1'", "decimal")]
        [TestCase("'seed':'1'", "'seed':null", "needs the seed")]
        [TestCase("'viewer':'Omniscient'", "'viewer':'Spectator'", "must be hidden")]
        [TestCase("'viewer':'Omniscient','viewerSeat':null", "'viewer':'Omniscient','viewerSeat':0", "viewerSeat")]
        [TestCase("'viewer':'Omniscient'", "'viewer':'Player'", "seat")]
        public void SpoiledHeader_IsRejected(string from, string to, string problem)
        {
            string text = Record(2, 1);
            string spoiled = text.Replace(Json(from), Json(to));
            Assert.That(spoiled, Is.Not.EqualTo(text));

            LogFormatException? error = Assert.Throws<LogFormatException>(() => Read(spoiled));

            Assert.That(error!.Line, Is.EqualTo(1));
            Assert.That(error.Message, Does.Contain(problem).IgnoreCase);
        }

        [Test]
        public void BrokenLines_AreRejectedWithTheirNumber()
        {
            string text = Record(2, 1);
            string[] lines = Lines(text);

            Assert.That(() => Read(text.Substring(0, text.Length - 5)), FailsAt(lines.Length));
            Assert.That(() => Read(text + "\n"), FailsAt(lines.Length + 1));
            Assert.That(() => Read(text + lines[1] + lines[1]), FailsAt(lines.Length + 1));
            Assert.That(() => Read(string.Empty), FailsAt(1));
            Assert.That(() => Read("[]"), FailsAt(1));
        }

        [Test]
        public void LogForAViewer_HidesEverythingTheyDoNotSee()
        {
            MatchLog full = Read(Record(3, 4));
            foreach (Viewer viewer in _viewers)
            {
                string text = Text(full.For(viewer));
                MatchLog log = Read(text);

                Assert.That(text, Does.Contain("\"seed\":null,\"viewer\":\"" + viewer.Kind + "\",\"viewerSeat\":" + (viewer.Seat.IsNone ? "null" : viewer.Seat.Number.ToString(CultureInfo.InvariantCulture)) + ","));
                Assert.That(log.Header.Viewer, Is.EqualTo(viewer));
                Assert.That(log.Header.Seed, Is.Null);
                Assert.That(log.Header.SetupEvents, Is.EqualTo(full.Header.SetupEvents.Select(e => EventFilter.Redact(e, viewer))));
                Assert.That(log.Header.SetupEvents.OfType<MatchEvent.LighthousePlaced>().Select(e => e.Keeper), Is.All.EqualTo(KeeperId.None));
                Assert.That(log.Moves.Count, Is.EqualTo(full.Moves.Count));
                for (int i = 0; i < log.Moves.Count; i++)
                {
                    Assert.That(log.Moves[i].LegalIndex, Is.EqualTo(viewer == Viewer.Player(log.Moves[i].Seat) ? full.Moves[i].LegalIndex : null));
                    Assert.That(log.Moves[i].Move, Is.EqualTo(full.Moves[i].Move));
                    Assert.That(log.Moves[i].Events, Is.EqualTo(full.Moves[i].Events.Select(e => EventFilter.Redact(e, viewer))));
                }
            }
        }

        [Test]
        public void LogForAViewer_CannotBeReplayedOrFilteredAgain()
        {
            MatchLog full = Read(Record(2, 1));
            MatchLog log = full.For(Viewer.Spectator);

            Assert.That(() => MatchReplay.Verify(log), Throws.ArgumentException.With.Message.Contains("full log"));
            Assert.That(() => log.For(Viewer.Omniscient), Throws.InvalidOperationException);
            Assert.That(() => full.For(Viewer.Player(new Seat(2))), Throws.ArgumentException);
            Assert.That(Text(full.For(Viewer.Omniscient)), Is.EqualTo(Text(full)));
        }

        [Test]
        public void EngineVersion_IsTheVersionOfThePackage()
        {
            string? folder = TestContext.CurrentContext.TestDirectory;
            string file = Path.Combine("Packages", "com.lighthouses.core", "package.json");
            while (folder != null && !File.Exists(Path.Combine(folder, file)))
            {
                folder = Path.GetDirectoryName(folder);
            }

            Assert.That(folder, Is.Not.Null, "There is no package.json above the test assembly.");
            Assert.That(File.ReadAllText(Path.Combine(folder!, file)), Does.Contain("\"version\": \"" + EngineVersion.Current + "\""));
        }

        private static void Play(MatchRecorder recorder, bool byIndex)
        {
            if (byIndex)
            {
                recorder.ApplyAt(recorder.Match.DecidingSeat, 0);
            }
            else
            {
                recorder.Apply(recorder.Match.DecidingSeat, recorder.Match.LegalMoves[0]);
            }
        }

        private static void AssertMismatch(MatchLog log, int index, LoggedMove changed, string message)
        {
            LoggedMove[] moves = log.Moves.ToArray();
            moves[index] = changed;

            ReplayMismatchException? mismatch = Assert.Throws<ReplayMismatchException>(() => MatchReplay.Verify(new MatchLog(log.Header, moves)));

            Assert.That(mismatch!.Line, Is.EqualTo(index + 2));
            Assert.That(mismatch.Message, Does.Contain(message));
        }

        private static NUnit.Framework.Constraints.IResolveConstraint FailsAt(int line) =>
            Throws.TypeOf<LogFormatException>().With.Property("Line").EqualTo(line);

        private static string Record(int playerCount, ulong seed)
        {
            var output = new StringWriter();
            using (var recorder = new MatchRecorder(new MatchConfig(RulesConfig.Standard, playerCount, seed), output))
            {
                var random = RandomState.FromSeed(seed);
                while (recorder.Match.Phase != Phase.Ended)
                {
                    recorder.ApplyAt(recorder.Match.DecidingSeat, random.NextInt(recorder.Match.LegalMoves.Count));
                }
            }

            return output.ToString();
        }

        private static MatchLogHeader Header() => new MatchLogHeader(
            "1.2.3", RulesConfig.Standard, 3, ulong.MaxValue, Viewer.Omniscient, new MatchEvent[] { new MatchEvent.TurnStarted(_seat0, 0) });

        private static MatchLog Read(string text) => MatchLogReader.Read(new StringReader(text));

        private static string Text(MatchLog log)
        {
            var output = new StringWriter();
            MatchLogWriter.Write(output, log);
            return output.ToString();
        }

        private static string[] Lines(string text) => text.TrimEnd('\n').Split('\n');

        /// <summary>Single quotes keep the samples readable.</summary>
        private static string Json(string sample) => sample.Replace('\'', '"');

        private static CardId[] Ids(params int[] numbers) => numbers.Select(number => new CardId(number)).ToArray();

        private sealed class FailingWriter : StringWriter
        {
            public bool Fails { get; set; }

            public override void Write(string? value)
            {
                if (Fails)
                {
                    throw new IOException("The disk is full.");
                }

                base.Write(value);
            }
        }
    }
}
