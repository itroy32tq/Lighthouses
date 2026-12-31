using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lighthouses.Model;
using Lighthouses.Model.Components;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lighthouses.Replay
{
    /// <summary>
    /// A snapshot as one JSON object (ADR 0007). A new or changed field needs a new <see cref="Format"/>.
    /// </summary>
    public static class SnapshotJson
    {
        private const int Format = 1;

        /// <exception cref="ArgumentException">The snapshot has knowledge of viewers who are not in the match.</exception>
        public static string Write(MatchSnapshot snapshot)
        {
            if (snapshot is null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            Viewer[] viewers = Viewers(snapshot.PlayerCount);
            RandomState random = snapshot.Random;
            return new JObject
            {
                ["format"] = Format,
                ["engine"] = EngineVersion.Current,
                ["rulesVersion"] = snapshot.RulesVersion,
                ["rules"] = ModelJson.Write(snapshot.Rules),
                ["state"] = new JObject
                {
                    ["currentSeat"] = ModelJson.Write(snapshot.State.CurrentSeat),
                    ["turnNumber"] = snapshot.State.TurnNumber,
                    ["nextPosition"] = snapshot.State.NextPosition,
                    ["phase"] = ModelJson.Write(snapshot.State.Phase),
                },
                ["random"] = new JArray(new[] { random.S0, random.S1, random.S2, random.S3 }.Select(word => word.ToString(CultureInfo.InvariantCulture))),
                ["publicKnowledge"] = snapshot.PublicKnowledge.CellMask,
                ["pendingAttack"] = snapshot.PendingAttack is PendingAttack attack
                    ? new JObject
                    {
                        ["card"] = ModelJson.Write(attack.Card),
                        ["target"] = ModelJson.Write(attack.Target),
                        ["attacker"] = ModelJson.Write(attack.Attacker),
                    }
                    : JValue.CreateNull(),
                ["result"] = snapshot.Result is MatchResult result
                    ? new JObject { ["reason"] = ModelJson.Write(result.Reason), ["winnerMask"] = result.WinnerMask }
                    : JValue.CreateNull(),
                ["players"] = new JArray(snapshot.Players.Select(player => player.CellMask)),
                ["lighthouses"] = new JArray(snapshot.Lighthouses.Select(lighthouse => new JObject
                {
                    ["keeper"] = ModelJson.Write(lighthouse.Keeper),
                    ["owner"] = ModelJson.Write(lighthouse.Owner),
                })),
                ["cards"] = new JArray(snapshot.Cards.Select(card => new JObject
                {
                    ["zone"] = ModelJson.Write(card.Location.Zone),
                    ["owner"] = ModelJson.Write(card.Location.Owner),
                    ["position"] = card.Location.Position,
                    ["knowledge"] = Write(card.Knowledge, viewers),
                })),
            }.ToString(Formatting.None);
        }

        /// <summary>
        /// Reads what <see cref="Write(MatchSnapshot)"/> writes, and nothing else. Whether a match can be in this state
        /// is up to <see cref="SnapshotValidator"/>.
        /// </summary>
        /// <exception cref="FormatException">The text is spoiled, or the format is not supported.</exception>
        public static MatchSnapshot Read(string json) => JsonFields.Parse(json ?? throw new ArgumentNullException(nameof(json)), fields =>
        {
            ModelJson.CheckFormat(fields, Format);
            fields.Text("engine");
            RulesConfig rules = ModelJson.Rules(fields);
            KnownLighthouses[] players = fields.List("players", Known);
            if (!rules.SupportsPlayerCount(players.Length))
            {
                throw new FormatException("The rules do not allow " + players.Length + " players.");
            }

            Viewer[] viewers = Viewers(players.Length);
            return new MatchSnapshot(
                rules,
                rules.Version,
                fields.Get("state", token => JsonFields.Read(token, state => new MatchState(
                    state.Get("currentSeat", ModelJson.Seat), state.Int("turnNumber"), state.Int("nextPosition"), state.Enum<Phase>("phase")))),
                ReadRandom(fields.List("random", JsonFields.ULong)),
                fields.Get("publicKnowledge", Known),
                fields.Get("pendingAttack", token => IsNull(token) ? (PendingAttack?)null : JsonFields.Read(token, attack => new PendingAttack(
                    attack.Get("card", ModelJson.Card), attack.Get("target", ModelJson.Lighthouse), attack.Get("attacker", ModelJson.Seat)))),
                fields.Get("result", token => IsNull(token) ? (MatchResult?)null : JsonFields.Read(token, result => new MatchResult(
                    result.Enum<EndReason>("reason"), result.Get("winnerMask", JsonFields.UInt)))),
                players,
                fields.List("lighthouses", token => JsonFields.Read(token, lighthouse => new LighthouseSnapshot(
                    lighthouse.Get("keeper", ModelJson.Keeper), lighthouse.Get("owner", ModelJson.Seat)))),
                fields.List("cards", token => JsonFields.Read(token, card => new CardSnapshot(
                    new CardLocation(card.Enum<Zone>("zone"), card.Get("owner", ModelJson.Seat), card.Int("position")),
                    ReadKnowledge(card.List("knowledge", JsonFields.Int), viewers)))));
        });

        /// <summary>The order of the masks of a card: the players by seat, then the spectator.</summary>
        private static Viewer[] Viewers(int playerCount) =>
            Enumerable.Range(0, playerCount).Select(number => Viewer.Player(new Seat(number))).Append(Viewer.Spectator).ToArray();

        private static JArray Write(CardKnowledge knowledge, Viewer[] viewers)
        {
            int[] masks = viewers.Select(viewer => (int)knowledge.For(viewer)).ToArray();
            return ReadKnowledge(masks, viewers).Masks == knowledge.Masks
                ? new JArray(masks)
                : throw new ArgumentException("The snapshot has knowledge of viewers who are not in the match.");
        }

        private static CardKnowledge ReadKnowledge(IReadOnlyList<int> masks, Viewer[] viewers)
        {
            if (masks.Count != viewers.Length || masks.Any(mask => mask < 0 || mask > byte.MaxValue))
            {
                throw new FormatException("A card needs " + viewers.Length + " masks from 0 to 255, not [" + string.Join(", ", masks) + "].");
            }

            var knowledge = default(CardKnowledge);
            for (int i = 0; i < viewers.Length; i++)
            {
                knowledge = knowledge.With(viewers[i], (CardPlaces)masks[i]);
            }

            return knowledge;
        }

        private static RandomState ReadRandom(ulong[] words) => words.Length == 4
            ? new RandomState(words[0], words[1], words[2], words[3])
            : throw new FormatException("The random state has 4 words, not " + words.Length + ".");

        private static KnownLighthouses Known(JToken token) => new KnownLighthouses(JsonFields.UInt(token));

        private static bool IsNull(JToken token) => token.Type == JTokenType.Null;
    }
}
