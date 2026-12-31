using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lighthouses.Replay
{
    /// <summary>
    /// Strict reading of a JSON object: every field must be there once, have the right type and be asked for. Every
    /// problem is a <see cref="FormatException"/>.
    /// </summary>
    internal sealed class JsonFields
    {
        private static readonly JsonLoadSettings _settings = new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
        };

        private readonly JObject _object;
        private readonly HashSet<string> _unread;

        private JsonFields(JObject source)
        {
            _object = source;
            _unread = new HashSet<string>(source.Properties().Select(property => property.Name));
        }

        /// <summary>Reads a text with exactly one object in it.</summary>
        public static T Parse<T>(string json, Func<JsonFields, T> read)
        {
            try
            {
                using (var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None, MaxDepth = 32 })
                {
                    var token = JToken.ReadFrom(reader, _settings);
                    if (reader.Read())
                    {
                        throw new FormatException("There is something after the object.");
                    }

                    return Read(token, read);
                }
            }
            catch (JsonException problem)
            {
                throw new FormatException("This is not valid JSON: " + problem.Message, problem);
            }
            catch (ArgumentException problem)
            {
                // The types of the model check the values themselves.
                throw new FormatException(problem.Message, problem);
            }
        }

        public static T Read<T>(JToken token, Func<JsonFields, T> read)
        {
            var fields = new JsonFields(token as JObject ?? throw Wrong(token, "an object"));
            T value = read(fields);
            if (fields._unread.Count > 0)
            {
                throw new FormatException("Unknown field: " + string.Join(", ", fields._object.Properties().Select(property => property.Name).Where(fields._unread.Contains)) + ".");
            }

            return value;
        }

        public static int Int(JToken token) =>
            NullableInt(token) ?? throw Wrong(token, "a number");

        public static int? NullableInt(JToken token)
        {
            if (token.Type == JTokenType.Null)
            {
                return null;
            }

            return token is JValue { Value: long number } && number >= int.MinValue && number <= int.MaxValue
                ? (int)number
                : throw Wrong(token, "a whole number");
        }

        public static uint UInt(JToken token) =>
            token is JValue { Value: long number } && number >= 0 && number <= uint.MaxValue
                ? (uint)number
                : throw Wrong(token, "a mask");

        public static string Text(JToken token) =>
            token is JValue { Value: string text } ? text : throw Wrong(token, "a string");

        /// <summary>A number too large for some JSON readers, so it is written as a string.</summary>
        public static ulong ULong(JToken token) =>
            ulong.TryParse(Text(token), NumberStyles.None, CultureInfo.InvariantCulture, out ulong number)
                ? number
                : throw Wrong(token, "a decimal number in a string");

        /// <summary>By the exact name: <see cref="Enum.Parse(Type, string)"/> alone would take numbers too.</summary>
        public static T Enum<T>(JToken token)
            where T : struct, Enum
        {
            string name = Text(token);
            return System.Enum.GetNames(typeof(T)).Contains(name)
                ? (T)System.Enum.Parse(typeof(T), name)
                : throw Wrong(token, "one of " + string.Join(", ", System.Enum.GetNames(typeof(T))));
        }

        public static T[] List<T>(JToken token, Func<JToken, T> read) =>
            (token as JArray ?? throw Wrong(token, "a list")).Select(read).ToArray();

        /// <summary>The value of a field.</summary>
        public T Get<T>(string name, Func<JToken, T> read)
        {
            JToken token = _object[name] ?? throw new FormatException("There is no field \"" + name + "\".");
            _unread.Remove(name);
            return read(token);
        }

        public int Int(string name) => Get(name, Int);

        public string Text(string name) => Get(name, Text);

        public T Enum<T>(string name)
            where T : struct, Enum => Get(name, Enum<T>);

        public T[] List<T>(string name, Func<JToken, T> read) => Get(name, token => List(token, read));

        private static FormatException Wrong(JToken token, string expected)
        {
            string text = token.ToString(Formatting.None);
            return new FormatException(
                "Expected " + expected + (token.Path.Length > 0 ? " in \"" + token.Path + "\"" : string.Empty)
                + ", not " + (text.Length > 100 ? text.Substring(0, 100) + "…" : text) + ".");
        }
    }
}
