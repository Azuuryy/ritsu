// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: one saved arrangement of the gameplay interface, chosen apart from the skin (Skin Workshop interfaces, part 1).</summary>
    public class RitsuInterfaceVersion
    {
        public const int CURRENT_FORMAT = 1;

        public int FormatVersion { get; set; } = CURRENT_FORMAT;

        public string ID { get; set; } = Guid.NewGuid().ToString();

        public string Name { get; set; } = string.Empty;

        /// <summary>Each zone's layers, back to front. A zone missing here is left to the skin.</summary>
        public Dictionary<RitsuInterfaceZone, List<RitsuInterfaceLayer>> Zones { get; set; } = new Dictionary<RitsuInterfaceZone, List<RitsuInterfaceLayer>>();

        public const string FIRST_LAYER_NAME = "Layer 1";

        /// <summary>A version holding what each zone shows, in one layer per zone.</summary>
        public static RitsuInterfaceVersion CreateFrom(string name, IReadOnlyDictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]> shown)
        {
            var version = new RitsuInterfaceVersion { Name = name };

            foreach (var (zone, elements) in shown)
            {
                var layer = new RitsuInterfaceLayer { Name = FIRST_LAYER_NAME };

                foreach (var element in elements)
                    layer.Add(element);

                version.Zones[zone] = new List<RitsuInterfaceLayer> { layer };
            }

            return version;
        }

        /// <summary>A copy with new IDs for the version and its layers.</summary>
        public RitsuInterfaceVersion Duplicate(string name) => new RitsuInterfaceVersion
        {
            Name = name,
            Zones = Zones.ToDictionary(z => z.Key, z => z.Value.ConvertAll(l => l.Copy())),
        };
    }
}
