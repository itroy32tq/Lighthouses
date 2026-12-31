using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouses.Model;
using Newtonsoft.Json.Linq;

namespace Lighthouses.Replay
{
    /// <summary>
    /// The parts shared by logs and snapshots (ADR 0006). Every field is written by hand, so the order is fixed and
    /// nothing depends on reflection.
    /// </summary>
    internal static class ModelJson
    {
        public static JToken Write(CardId id) => id.IsNone ? JValue.CreateNull() : new JValue(id.Number);

        public static JToken Write(LighthouseId id) => id.IsNone ? JValue.CreateNull() : new JValue(id.Number);

        public static JToken Write(KeeperId id) => id.IsNone ? JValue.CreateNull() : new JValue(id.Number);

        public static JToken Write(Seat seat) => seat.IsNone ? JValue.CreateNull() : new JValue(seat.Number);

        public static JToken Write<T>(T value)
            where T : struct, Enum => new JValue(value.ToString());

        public static JArray Write(IEnumerable<CardId> cards) => new JArray(cards.Select(Write));

        public static CardId Card(JToken token) => JsonFields.NullableInt(token) is int number ? new CardId(number) : CardId.None;

        public static LighthouseId Lighthouse(JToken token) =>
            JsonFields.NullableInt(token) is int number ? new LighthouseId(number) : LighthouseId.None;

        public static KeeperId Keeper(JToken token) => JsonFields.NullableInt(token) is int number ? new KeeperId(number) : KeeperId.None;

        public static Seat Seat(JToken token) => JsonFields.NullableInt(token) is int number ? new Seat(number) : Model.Seat.None;

        public static JObject Write(RulesConfig rules) => new JObject
        {
            ["gridWidth"] = rules.GridWidth,
            ["gridHeight"] = rules.GridHeight,
            ["keepers"] = new JArray(rules.Keepers.Select(keeper => new JObject
            {
                ["color"] = Write(keeper.Color),
                ["points"] = keeper.Points,
                ["height"] = Write(keeper.Height),
            })),
            ["lowIgnitionCost"] = rules.IgnitionCost(Height.Low),
            ["tallIgnitionCost"] = rules.IgnitionCost(Height.Tall),
            ["deck"] = new JArray(rules.Deck.Select(entry => new JObject
            {
                ["kind"] = Write(entry.Kind),
                ["oilValue"] = entry.OilValue,
                ["count"] = entry.Count,
            })),
            ["handSize"] = rules.HandSize,
            ["winThresholds"] = new JArray(rules.WinThresholds.Select(threshold => new JObject
            {
                ["players"] = threshold.PlayerCount,
                ["lighthouses"] = threshold.Lighthouses,
            })),
            ["neighborBonus"] = rules.NeighborBonus,
            ["crewSize"] = rules.CrewSize,
            ["crewBonus"] = rules.CrewBonus,
            ["maxTurns"] = rules.MaxTurns,
        };

        /// <summary>Reads the fields <c>rules</c> and <c>rulesVersion</c> and makes sure that they belong together.</summary>
        public static RulesConfig Rules(JsonFields fields)
        {
            string version = fields.Text("rulesVersion");
            RulesConfig rules = fields.Get("rules", token => JsonFields.Read(token, ReadRules));
            return rules.Version == version
                ? rules
                : throw new FormatException("The rules have version " + rules.Version + ", but \"rulesVersion\" is " + version + ".");
        }

        /// <summary>Must be read first: another format may have other fields.</summary>
        public static void CheckFormat(JsonFields fields, int supported)
        {
            int format = fields.Int("format");
            if (format != supported)
            {
                throw new FormatException("Format " + format + " is not supported, only " + supported + ".");
            }
        }

        private static RulesConfig ReadRules(JsonFields fields) => new RulesConfig(
            fields.Int("gridWidth"),
            fields.Int("gridHeight"),
            fields.List("keepers", token => JsonFields.Read(token, keeper =>
                new KeeperRule(keeper.Enum<LightColor>("color"), keeper.Int("points"), keeper.Enum<Height>("height")))),
            fields.Int("lowIgnitionCost"),
            fields.Int("tallIgnitionCost"),
            fields.List("deck", token => JsonFields.Read(token, entry =>
                new DeckEntry(entry.Enum<CardKind>("kind"), entry.Int("oilValue"), entry.Int("count")))),
            fields.Int("handSize"),
            fields.List("winThresholds", token => JsonFields.Read(token, threshold =>
                new WinThreshold(threshold.Int("players"), threshold.Int("lighthouses")))),
            fields.Int("neighborBonus"),
            fields.Int("crewSize"),
            fields.Int("crewBonus"),
            fields.Int("maxTurns"));
    }
}
