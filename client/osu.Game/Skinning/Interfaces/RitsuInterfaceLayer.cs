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

        /// <summary>
        /// The elements, back to front, in the skin layout format (<see cref="SerialisedDrawableInfo"/>). Kept as raw JSON so an element whose
        /// type no longer exists stays in the file.
        /// </summary>
        public List<JObject> Elements { get; set; } = new List<JObject>();

        internal static JsonSerializer Serializer => JsonSerializer.Create(JsonSerializableExtensions.CreateGlobalSettings());

        public void Add(SerialisedDrawableInfo element) => Elements.Add(JObject.FromObject(element, Serializer));

        /// <summary>The elements this build can create, skipping the others.</summary>
        public IEnumerable<SerialisedDrawableInfo> Readable()
        {
            foreach (var element in Elements)
            {
                SerialisedDrawableInfo? info;

                try
                {
                    info = element.ToObject<SerialisedDrawableInfo>(Serializer);
                }
                catch (Exception e)
                {
                    Logger.Log($"Ritsu: skipped an interface element that cannot be read ({e.Message}).");
                    continue;
                }

                if (info?.Type != null)
                    yield return info;
            }
        }

        public RitsuInterfaceLayer Copy() => new RitsuInterfaceLayer
        {
            Name = Name,
            Hidden = Hidden,
            Locked = Locked,
            Elements = Elements.ConvertAll(e => (JObject)e.DeepClone()),
        };
    }
}
