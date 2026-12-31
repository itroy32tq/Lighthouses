using System;
using System.Globalization;
using System.Linq;
using Lighthouses.Model;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lighthouses.Replay
{
    /// <summary>The lines of a log (ADR 0006). A new or changed field needs a new <see cref="Format"/>.</summary>
    internal static class LogJson
    {
        private const int Format = 1;

        public static string Write(MatchLogHeader header) => ToText(new JObject
        {
            ["format"] = Format,
            ["engine"] = header.Engine,
            ["rulesVersion"] = header.Rules.Version,
            ["rules"] = ModelJson.Write(header.Rules),
            ["players"] = header.PlayerCount,
            ["seed"] = header.Seed?.ToString(CultureInfo.InvariantCulture),
            ["viewer"] = ModelJson.Write(header.Viewer.Kind),
            ["viewerSeat"] = ModelJson.Write(header.Viewer.Seat),
            ["setup"] = new JArray(header.SetupEvents.Select(ToJson)),
        });

        public static string Write(LoggedMove move) => ToText(new JObject
        {
            ["seat"] = ModelJson.Write(move.Seat),
            ["move"] = ToJson(move.Move),
            ["legalIndex"] = move.LegalIndex,
            ["events"] = new JArray(move.Events.Select(ToJson)),
        });

        public static string Write(MatchEvent matchEvent) => ToText(ToJson(matchEvent));

        /// <exception cref="FormatException">The line is spoiled.</exception>
        public static MatchLogHeader ReadHeader(string line) => JsonFields.Parse(line, fields =>
        {
            ModelJson.CheckFormat(fields, Format);
            string engine = fields.Text("engine");
            RulesConfig rules = ModelJson.Rules(fields);
            int players = fields.Int("players");
            ulong? seed = fields.Get("seed", token => token.Type == JTokenType.Null ? (ulong?)null : JsonFields.ULong(token));
            Viewer viewer = ReadViewer(fields.Enum<ViewerKind>("viewer"), fields.Get("viewerSeat", ModelJson.Seat));
            return new MatchLogHeader(engine, rules, players, seed, viewer, fields.List("setup", ReadEvent));
        });

        /// <exception cref="FormatException">The line is spoiled.</exception>
        public static LoggedMove ReadMove(string line) => JsonFields.Parse(line, fields => new LoggedMove(
            fields.Get("seat", ModelJson.Seat),
            fields.Get("move", ReadMove),
            fields.Get("legalIndex", JsonFields.NullableInt),
            fields.List("events", ReadEvent)));

        private static string ToText(JObject json) => json.ToString(Formatting.None);

        private static Viewer ReadViewer(ViewerKind kind, Seat seat)
        {
            if (kind == ViewerKind.Player)
            {
                return Viewer.Player(seat);
            }

            if (!seat.IsNone)
            {
                throw new FormatException(kind + " has no seat, but \"viewerSeat\" is " + seat.Number + ".");
            }

            return kind == ViewerKind.Omniscient ? Viewer.Omniscient : Viewer.Spectator;
        }

        private static JObject ToJson(Move move)
        {
            var json = new JObject { ["type"] = ModelJson.Write(move.Kind) };
            switch (move)
            {
                case Move.Ignite ignite:
                    json["lighthouse"] = ModelJson.Write(ignite.Lighthouse);
                    json["cards"] = ModelJson.Write(ignite.Cards);
                    break;
                case Move.PlayStorm storm:
                    json["card"] = ModelJson.Write(storm.Card);
                    json["lighthouse"] = ModelJson.Write(storm.Lighthouse);
                    break;
                case Move.PlayBoat boat:
                    json["card"] = ModelJson.Write(boat.Card);
                    json["lighthouse"] = ModelJson.Write(boat.Lighthouse);
                    break;
                case Move.PlaySpyglass spyglass:
                    json["card"] = ModelJson.Write(spyglass.Card);
                    json["first"] = ModelJson.Write(spyglass.First);
                    json["second"] = ModelJson.Write(spyglass.Second);
                    break;
                case Move.Exchange exchange:
                    json["cards"] = ModelJson.Write(exchange.Cards);
                    break;
                case Move.PlayShutters shutters:
                    json["card"] = ModelJson.Write(shutters.Card);
                    break;
                case Move.PlayAnchor anchor:
                    json["card"] = ModelJson.Write(anchor.Card);
                    break;
                case Move.Pass _:
                    break;
                default:
                    throw new ArgumentException("Unknown move: " + move + ".", nameof(move));
            }

            return json;
        }

        private static Move ReadMove(JToken token) => JsonFields.Read<Move>(token, fields =>
        {
            MoveKind kind = fields.Enum<MoveKind>("type");
            switch (kind)
            {
                case MoveKind.Ignite:
                    return new Move.Ignite(fields.Get("lighthouse", ModelJson.Lighthouse), fields.List("cards", ModelJson.Card));
                case MoveKind.PlayStorm:
                    return new Move.PlayStorm(fields.Get("card", ModelJson.Card), fields.Get("lighthouse", ModelJson.Lighthouse));
                case MoveKind.PlayBoat:
                    return new Move.PlayBoat(fields.Get("card", ModelJson.Card), fields.Get("lighthouse", ModelJson.Lighthouse));
                case MoveKind.PlaySpyglass:
                    return new Move.PlaySpyglass(
                        fields.Get("card", ModelJson.Card), fields.Get("first", ModelJson.Lighthouse), fields.Get("second", ModelJson.Lighthouse));
                case MoveKind.Exchange:
                    return new Move.Exchange(fields.List("cards", ModelJson.Card));
                case MoveKind.PlayShutters:
                    return new Move.PlayShutters(fields.Get("card", ModelJson.Card));
                case MoveKind.PlayAnchor:
                    return new Move.PlayAnchor(fields.Get("card", ModelJson.Card));
                case MoveKind.Pass:
                    return Move.Pass.Instance;
                default:
                    throw new FormatException("Unknown move: " + kind + ".");
            }
        });

        private static JObject ToJson(MatchEvent matchEvent)
        {
            var json = new JObject { ["type"] = ModelJson.Write(matchEvent.Kind) };
            switch (matchEvent)
            {
                case MatchEvent.MatchStarted e:
                    json["players"] = e.PlayerCount;
                    json["rulesVersion"] = e.RulesVersion;
                    break;
                case MatchEvent.LighthousePlaced e:
                    json["lighthouse"] = ModelJson.Write(e.Lighthouse);
                    json["height"] = ModelJson.Write(e.Height);
                    json["keeper"] = ModelJson.Write(e.Keeper);
                    break;
                case MatchEvent.ZoneShuffled e:
                    json["zone"] = ModelJson.Write(e.Zone);
                    json["from"] = e.From is Zone from ? ModelJson.Write(from) : JValue.CreateNull();
                    json["cards"] = ModelJson.Write(e.Cards);
                    break;
                case MatchEvent.CardMoved e:
                    json["card"] = ModelJson.Write(e.Card);
                    json["from"] = ModelJson.Write(e.From);
                    json["fromSeat"] = ModelJson.Write(e.FromSeat);
                    json["to"] = ModelJson.Write(e.To);
                    json["toSeat"] = ModelJson.Write(e.ToSeat);
                    break;
                case MatchEvent.TurnStarted e:
                    json["seat"] = ModelJson.Write(e.Seat);
                    json["turn"] = e.Turn;
                    break;
                case MatchEvent.MovePlayed e:
                    json["seat"] = ModelJson.Write(e.Seat);
                    json["move"] = ToJson(e.Move);
                    break;
                case MatchEvent.LighthouseIgnited e:
                    json["lighthouse"] = ModelJson.Write(e.Lighthouse);
                    json["owner"] = ModelJson.Write(e.Owner);
                    json["keeper"] = ModelJson.Write(e.Keeper);
                    break;
                case MatchEvent.LighthousePeeked e:
                    json["seat"] = ModelJson.Write(e.Seat);
                    json["lighthouse"] = ModelJson.Write(e.Lighthouse);
                    json["keeper"] = ModelJson.Write(e.Keeper);
                    break;
                case MatchEvent.AttackDeclared e:
                    json["attacker"] = ModelJson.Write(e.Attacker);
                    json["kind"] = ModelJson.Write(e.Card);
                    json["lighthouse"] = ModelJson.Write(e.Lighthouse);
                    json["defender"] = ModelJson.Write(e.Defender);
                    break;
                case MatchEvent.AttackCancelled e:
                    json["lighthouse"] = ModelJson.Write(e.Lighthouse);
                    break;
                case MatchEvent.LighthouseExtinguished e:
                    json["lighthouse"] = ModelJson.Write(e.Lighthouse);
                    json["formerOwner"] = ModelJson.Write(e.FormerOwner);
                    break;
                case MatchEvent.LighthouseCaptured e:
                    json["lighthouse"] = ModelJson.Write(e.Lighthouse);
                    json["formerOwner"] = ModelJson.Write(e.FormerOwner);
                    json["newOwner"] = ModelJson.Write(e.NewOwner);
                    break;
                case MatchEvent.TurnCompleted e:
                    json["turn"] = e.Turn;
                    break;
                case MatchEvent.MatchEnded e:
                    json["reason"] = ModelJson.Write(e.Reason);
                    json["winners"] = new JArray(e.Winners.Select(ModelJson.Write));
                    json["scores"] = new JArray(e.Scores);
                    break;
                default:
                    throw new ArgumentException("Unknown event: " + matchEvent + ".", nameof(matchEvent));
            }

            return json;
        }

        private static MatchEvent ReadEvent(JToken token) => JsonFields.Read<MatchEvent>(token, fields =>
        {
            MatchEventKind kind = fields.Enum<MatchEventKind>("type");
            switch (kind)
            {
                case MatchEventKind.MatchStarted:
                    return new MatchEvent.MatchStarted(fields.Int("players"), fields.Text("rulesVersion"));
                case MatchEventKind.LighthousePlaced:
                    return new MatchEvent.LighthousePlaced(
                        fields.Get("lighthouse", ModelJson.Lighthouse), fields.Enum<Height>("height"), fields.Get("keeper", ModelJson.Keeper));
                case MatchEventKind.ZoneShuffled:
                    return new MatchEvent.ZoneShuffled(
                        fields.Enum<Zone>("zone"),
                        fields.Get("from", from => from.Type == JTokenType.Null ? (Zone?)null : JsonFields.Enum<Zone>(from)),
                        fields.List("cards", ModelJson.Card));
                case MatchEventKind.CardMoved:
                    return new MatchEvent.CardMoved(
                        fields.Get("card", ModelJson.Card),
                        fields.Enum<Zone>("from"),
                        fields.Get("fromSeat", ModelJson.Seat),
                        fields.Enum<Zone>("to"),
                        fields.Get("toSeat", ModelJson.Seat));
                case MatchEventKind.TurnStarted:
                    return new MatchEvent.TurnStarted(fields.Get("seat", ModelJson.Seat), fields.Int("turn"));
                case MatchEventKind.MovePlayed:
                    return new MatchEvent.MovePlayed(fields.Get("seat", ModelJson.Seat), fields.Get("move", ReadMove));
                case MatchEventKind.LighthouseIgnited:
                    return new MatchEvent.LighthouseIgnited(
                        fields.Get("lighthouse", ModelJson.Lighthouse), fields.Get("owner", ModelJson.Seat), fields.Get("keeper", ModelJson.Keeper));
                case MatchEventKind.LighthousePeeked:
                    return new MatchEvent.LighthousePeeked(
                        fields.Get("seat", ModelJson.Seat), fields.Get("lighthouse", ModelJson.Lighthouse), fields.Get("keeper", ModelJson.Keeper));
                case MatchEventKind.AttackDeclared:
                    return new MatchEvent.AttackDeclared(
                        fields.Get("attacker", ModelJson.Seat),
                        fields.Enum<CardKind>("kind"),
                        fields.Get("lighthouse", ModelJson.Lighthouse),
                        fields.Get("defender", ModelJson.Seat));
                case MatchEventKind.AttackCancelled:
                    return new MatchEvent.AttackCancelled(fields.Get("lighthouse", ModelJson.Lighthouse));
                case MatchEventKind.LighthouseExtinguished:
                    return new MatchEvent.LighthouseExtinguished(
                        fields.Get("lighthouse", ModelJson.Lighthouse), fields.Get("formerOwner", ModelJson.Seat));
                case MatchEventKind.LighthouseCaptured:
                    return new MatchEvent.LighthouseCaptured(
                        fields.Get("lighthouse", ModelJson.Lighthouse),
                        fields.Get("formerOwner", ModelJson.Seat),
                        fields.Get("newOwner", ModelJson.Seat));
                case MatchEventKind.TurnCompleted:
                    return new MatchEvent.TurnCompleted(fields.Int("turn"));
                case MatchEventKind.MatchEnded:
                    return new MatchEvent.MatchEnded(
                        fields.Enum<EndReason>("reason"), fields.List("winners", ModelJson.Seat), fields.List("scores", JsonFields.Int));
                default:
                    throw new FormatException("Unknown event: " + kind + ".");
            }
        });
    }
}
