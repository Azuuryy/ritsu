// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osuTK.Graphics;

namespace osu.Game.Skinning.Retouches
{
    public sealed class RitsuColourJsonConverter : JsonConverter<RitsuColour>
    {
        public override RitsuColour? ReadJson(JsonReader reader, Type objectType, RitsuColour? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            JToken token;

            try
            {
                token = JToken.Load(reader);
            }
            catch (JsonException)
            {
                return null;
            }

            if (token.Type == JTokenType.String)
                return RitsuColour.TryParseHex((string?)token, out var fixedColour) ? fixedColour : null;

            if (token is not JObject obj || !tryReadName(obj["Kind"], out RitsuColourKind kind)
                || obj["Stops"] is not JArray stops || stops.Count is < RitsuColour.MIN_STOPS or > RitsuColour.MAX_STOPS)
                return null;

            var colours = new Color4[stops.Count];

            for (int i = 0; i < stops.Count; i++)
            {
                if (stops[i].Type != JTokenType.String || !Colour4.TryParseHex(((string)stops[i]!).Trim(), out var colour))
                    return null;

                colours[i] = colour;
            }

            switch (kind)
            {
                case RitsuColourKind.Gradient:
                    if (!tryReadName(obj["Type"], out RitsuGradientType type))
                        return null;

                    double angle = 0;
                    if (RitsuColour.HasAngle(type) && (!tryReadNumber(obj["Angle"], 0, out angle) || !float.IsFinite((float)angle)))
                        return null;

                    // A rotation that does not read is dropped; the gradient stays.
                    return RitsuColour.Gradient(type, (float)angle, colours, readRotation(obj["Rotation"]));

                case RitsuColourKind.Dynamic:
                    if (!tryReadName(obj["Source"], out RitsuColourSource source))
                        return null;

                    if (source == RitsuColourSource.Progression)
                        return RitsuColour.Dynamic(source, 0, colours);

                    double defaultUntil = source == RitsuColourSource.Accuracy ? RitsuColour.DEFAULT_ACCURACY_UNTIL : RitsuColour.DEFAULT_MISSES_UNTIL;
                    return tryReadNumber(obj["Until"], defaultUntil, out double until) ? RitsuColour.Dynamic(source, until, colours) : null;

                default:
                    return null;
            }
        }

        public override void WriteJson(JsonWriter writer, RitsuColour? value, JsonSerializer serializer)
        {
            if (value == null)
            {
                writer.WriteNull();
                return;
            }

            if (value.Kind == RitsuColourKind.Fixed)
            {
                writer.WriteValue(value.Rest.ToHex());
                return;
            }

            var obj = new JObject
            {
                ["Kind"] = value.Kind.ToString(),
            };

            if (value.Kind == RitsuColourKind.Gradient)
            {
                obj["Type"] = value.Type.ToString();

                if (RitsuColour.HasAngle(value.Type))
                    obj["Angle"] = value.Angle;

                if (value.Rotation is { } rotation)
                {
                    obj["Rotation"] = new JObject
                    {
                        ["Drive"] = rotation.Drive.ToString(),
                        ["Turns"] = rotation.Turns,
                    };
                }
            }
            else
            {
                obj["Source"] = value.Source.ToString();

                if (value.Source != RitsuColourSource.Progression)
                    obj["Until"] = value.Until;
            }

            obj["Stops"] = new JArray(value.Stops.Select(stop => stop.ToHex()));
            obj.WriteTo(writer);
        }

        private static RitsuGradientRotation? readRotation(JToken? token)
        {
            if (token is not JObject rotation || !tryReadName(rotation["Drive"], out RitsuRotationDrive drive) || rotation["Turns"] == null
                || !tryReadNumber(rotation["Turns"], 0, out double turns))
                return null;

            return new RitsuGradientRotation(drive, turns);
        }

        private static bool tryReadName<T>(JToken? token, out T value)
            where T : struct, Enum
        {
            value = default;
            return token?.Type == JTokenType.String && Enum.TryParse((string?)token, out value) && value.ToString() == (string?)token;
        }

        private static bool tryReadNumber(JToken? token, double fallback, out double value)
        {
            value = fallback;
            return token == null || (token.Type is JTokenType.Float or JTokenType.Integer
                                     && double.TryParse(token.ToString(Formatting.None), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                                     && double.IsFinite(value));
        }
    }
}
