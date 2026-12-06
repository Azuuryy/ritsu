// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using osu.Framework.Logging;
using osu.Game.IO.Serialization;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: a named group of elements in an interface version, drawn in order (Skin Workshop interfaces, part 1).</summary>
    public class RitsuInterfaceLayer
    {
        public string ID { get; set; } = Guid.NewGuid().ToString();

        public string Name { get; set; } = string.Empty;

        public bool Hidden { get; set; }

        /// <summary>Its elements cannot be selected or moved in the editor.</summary>
        public bool Locked { get; set; }

        /// <summary>The elements, back to front.</summary>
        public List<RitsuInterfaceElement> Elements { get; set; } = new List<RitsuInterfaceElement>();

        internal static JsonSerializer Serializer => JsonSerializer.Create(JsonSerializableExtensions.CreateGlobalSettings());

        public void Add(SerialisedDrawableInfo element, bool followsPlayfield)
            => Elements.Add(new RitsuInterfaceElement { FollowsPlayfield = followsPlayfield, Info = JObject.FromObject(element, Serializer) });

        /// <summary>Reads an element, or null when this build cannot create it.</summary>
        public static SerialisedDrawableInfo? Read(RitsuInterfaceElement element)
        {
            try
            {
                var info = element.Info.ToObject<SerialisedDrawableInfo>(Serializer);
                return info?.Type != null ? info : null;
            }
            catch (Exception e)
            {
                Logger.Log($"Ritsu: skipped an interface element that cannot be read ({e.Message}).");
                return null;
            }
        }

        /// <summary>The elements this build can create, skipping the others.</summary>
        public IEnumerable<(SerialisedDrawableInfo info, bool followsPlayfield)> Readable()
        {
            foreach (var element in Elements)
            {
                if (Read(element) is SerialisedDrawableInfo info)
                    yield return (info, element.FollowsPlayfield);
            }
        }

        public RitsuInterfaceLayer Copy() => new RitsuInterfaceLayer
        {
            Name = Name,
            Hidden = Hidden,
            Locked = Locked,
            Elements = Elements.ConvertAll(e => e.Copy()),
        };
    }
}
