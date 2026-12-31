using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Lighthouses.Simulation;
using Lighthouses.Testing;
using NUnit.Framework;
using static Lighthouses.Testing.Cards;

namespace Lighthouses.Replay.Tests
{
    public class SnapshotJsonTests
    {
        private static IEnumerable<TestCaseData> Snapshots()
        {
            yield return Case("Start", Scenario.ForPlayers(4).Build());
            yield return Case("Action", Middle());
            yield return Case("Reaction", Scenario.ForPlayers(2).Hand(0, Shutters).Lit(3, 0).Turn(1).Attack(Storm, 3).Build());
            yield return Case("Ended", Ended());

            TestCaseData Case(string name, MatchSnapshot snapshot) => new TestCaseData(snapshot).SetName("Snapshot_IsReadBack_" + name);
        }

        [TestCaseSource(nameof(Snapshots))]
        public void Snapshot_IsReadBack(MatchSnapshot snapshot)
        {
            string json = SnapshotJson.Write(snapshot);

            MatchSnapshot read = SnapshotJson.Read(json);

            Assert.That(read, Is.EqualTo(snapshot));
            Assert.That(SnapshotJson.Write(read), Is.EqualTo(json));
        }

        [Test]
        public void SnapshotOfAMatch_IsReadBack_AtEveryMove()
        {
            using (var match = Match.Create(new MatchConfig(RulesConfig.Standard, 3, 8)))
            {
                var random = RandomState.FromSeed(8);
                while (match.Phase != Phase.Ended)
                {
                    MatchSnapshot snapshot = match.ExportSnapshot();
                    Assert.That(SnapshotJson.Read(SnapshotJson.Write(snapshot)), Is.EqualTo(snapshot));
                    match.ApplyAt(match.DecidingSeat, random.NextInt(match.LegalMoves.Count));
                }
            }
        }

        [Test]
        public void Snapshot_HasItsText()
        {
            string json = SnapshotJson.Write(Scenario.ForPlayers(2).Hand(0, Oil(1)).Lit(3, 0).Turn(1).TurnNumber(5).Known(0, 2).KnownToAll(1).Attack(Boat, 3).Build());

            Assert.That(json, Does.StartWith(Json("{'format':1,'engine':'" + EngineVersion.Current + "','rulesVersion':'" + RulesConfig.Standard.Version + "','rules':{'gridWidth':4,")));
            Assert.That(json, Does.Contain(Json("'state':{'currentSeat':1,'turnNumber':5,'nextPosition':60,'phase':'Reaction'},'random':['")));
            Assert.That(json, Does.Contain(Json("'publicKnowledge':2,'pendingAttack':{'card':48,'target':3,'attacker':1},'result':null,'players':[6,2],"
                + "'lighthouses':[{'keeper':0,'owner':null},{'keeper':1,'owner':null},{'keeper':2,'owner':null},{'keeper':3,'owner':0},")));

            // The masks of seat 0, seat 1 and the spectator: 1 is the deck, 4 and 8 are the hands.
            Assert.That(json, Does.Contain(Json("'cards':[{'zone':'Hand','owner':0,'position':58,'knowledge':[4,5,13]},{'zone':'Deck','owner':null,'position':57,'knowledge':[9,5,13]},")));
            Assert.That(SnapshotJson.Write(Ended()), Does.Contain(Json("'pendingAttack':null,'result':{'reason':'TurnLimit','winnerMask':3}")));
        }

        [TestCase("'format':1", "'format':7", "Format 7")]
        [TestCase("'maxTurns':100", "'maxTurns':99", "rulesVersion")]
        [TestCase("'random':['", "'random':['1','", "4 words, not 5")]
        [TestCase("'random':['", "'random':['x", "decimal")]
        [TestCase("'publicKnowledge':0", "'publicKnowledge':-1", "a mask")]
        [TestCase("'players':[0,0]", "'players':[0]", "do not allow 1 players")]
        [TestCase("'players':[0,0]", "'players':[0,0,0]", "needs 4 masks")]
        [TestCase("'knowledge':[", "'knowledge':[256,", "masks from 0 to 255")]
        [TestCase("'phase':'Action'", "'phase':'Dream'", "one of Action, Reaction, Ended")]
        [TestCase("'result':null", "'result':null,'winner':1", "winner")]
        [TestCase("'result':null,", "", "result")]
        [TestCase("'cards':[{", "'cards':[{'id':0,", "id")]
        public void SpoiledSnapshot_IsRejected(string from, string to, string problem)
        {
            string json = SnapshotJson.Write(Scenario.ForPlayers(2).Build());
            string spoiled = json.Replace(Json(from), Json(to));
            Assert.That(spoiled, Is.Not.EqualTo(json));

            Assert.That(() => SnapshotJson.Read(spoiled), Throws.TypeOf<FormatException>().With.Message.Contains(problem));
        }

        [Test]
        public void BrokenText_IsRejected()
        {
            string json = SnapshotJson.Write(Scenario.ForPlayers(2).Build());

            Assert.That(() => SnapshotJson.Read(json.Substring(0, json.Length - 1)), Throws.TypeOf<FormatException>());
            Assert.That(() => SnapshotJson.Read(json + json), Throws.TypeOf<FormatException>());
            Assert.That(() => SnapshotJson.Read(string.Empty), Throws.TypeOf<FormatException>());
            Assert.That(() => SnapshotJson.Read(null!), Throws.ArgumentNullException);
        }

        /// <summary>The import decides whether to trust a snapshot, not the reader.</summary>
        [Test]
        public void ImpossibleState_IsReadAsItIs()
        {
            string json = SnapshotJson.Write(Middle()).Replace("\"turnNumber\":17", "\"turnNumber\":-3");

            MatchSnapshot snapshot = SnapshotJson.Read(json);

            Assert.That(snapshot.State.TurnNumber, Is.EqualTo(-3));
            Assert.That(SnapshotValidator.FindProblems(snapshot), Is.Not.Empty);
        }

        [Test]
        public void KnowledgeOfAbsentViewers_IsNotLostSilently()
        {
            MatchSnapshot source = Scenario.ForPlayers(2).Build();
            CardSnapshot[] cards = source.Cards.ToArray();
            cards[0] = new CardSnapshot(cards[0].Location, cards[0].Knowledge.With(Viewer.Player(new Seat(4)), CardPlaces.Deck));

            Assert.That(() => SnapshotJson.Write(Copy(source, source.State, null, cards)), Throws.ArgumentException);
        }

        private static MatchSnapshot Middle() => Scenario.ForPlayers(3)
            .Hand(0, Storm, Oil(3)).Hand(2, Boat).Discard(Oil(1), Anchor).DeckTop(Spyglass)
            .Keeper(0, 11).Lit(3, 1).Lit(4, 2).Known(0, 1, 2).KnownToAll(7).Turn(2).TurnNumber(17).Build();

        private static MatchSnapshot Ended()
        {
            MatchSnapshot source = Scenario.ForPlayers(2).Build();
            var state = new MatchState(new Seat(1), source.Rules.MaxTurns, source.State.NextPosition, Phase.Ended);
            return Copy(source, state, new MatchResult(EndReason.TurnLimit, 0b11), source.Cards);
        }

        private static MatchSnapshot Copy(MatchSnapshot source, MatchState state, MatchResult? result, IEnumerable<CardSnapshot> cards) => new MatchSnapshot(
            source.Rules, source.RulesVersion, state, source.Random, source.PublicKnowledge, null, result, source.Players, source.Lighthouses, cards);

        private static string Json(string sample) => sample.Replace('\'', '"');
    }
}
