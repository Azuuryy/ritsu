// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>Ritsu: one saved arrangement of the gameplay interface, chosen apart from the skin (Skin Workshop interfaces, part 1).</summary>
    public class RitsuInterfaceVersion
    {
        /// <summary>2: one list of layers whose elements say what they follow. 1 (the first build): layers per zone, read and converted.</summary>
        public const int CURRENT_FORMAT = 2;

        public int FormatVersion { get; set; } = CURRENT_FORMAT;

        public string ID { get; set; } = Guid.NewGuid().ToString();

        public string Name { get; set; } = string.Empty;

        /// <summary>The layers, back to front.</summary>
        public List<RitsuInterfaceLayer> Layers { get; set; } = new List<RitsuInterfaceLayer>();

        public const string FIRST_LAYER_NAME = "Layer 1";

        /// <summary>The order format 1's zones are drawn in, back to front: the playfield, then the shared HUD, then the osu! HUD above it.</summary>
        private static readonly RitsuInterfaceZone[] drawing_order = { RitsuInterfaceZone.Playfield, RitsuInterfaceZone.SharedHud, RitsuInterfaceZone.RulesetHud };

        /// <summary>Format 1's layers per zone, converted to one list when read. Never written.</summary>
        [JsonProperty("Zones")]
        private Dictionary<RitsuInterfaceZone, List<FormatOneLayer>>? formatOneZones
        {
            get => null;
            set
            {
                if (value == null)
                    return;

                foreach (var zone in drawing_order)
                {
                    if (!value.TryGetValue(zone, out var layers))
                        continue;

                    foreach (var old in layers)
                    {
                        Layers.Add(new RitsuInterfaceLayer
                        {
                            ID = old.ID,
                            Name = old.Name,
                            Hidden = old.Hidden,
                            Locked = old.Locked,
                            Elements = old.Elements.ConvertAll(e => new RitsuInterfaceElement { FollowsPlayfield = zone == RitsuInterfaceZone.Playfield, Info = e }),
                        });
                    }
                }
            }
        }

        public bool ShouldSerializeformatOneZones() => false;

        /// <summary>A version holding what each zone shows, in one layer.</summary>
        public static RitsuInterfaceVersion CreateFrom(string name, IReadOnlyDictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]> shown)
        {
            var layer = new RitsuInterfaceLayer { Name = FIRST_LAYER_NAME };

            foreach (var zone in drawing_order)
            {
                if (!shown.TryGetValue(zone, out var elements))
                    continue;

                foreach (var element in elements)
                    layer.Add(element, zone == RitsuInterfaceZone.Playfield);
            }

            return new RitsuInterfaceVersion { Name = name, Layers = { layer } };
        }

        /// <summary>A copy with new IDs for the version and its layers.</summary>
        public RitsuInterfaceVersion Duplicate(string name) => new RitsuInterfaceVersion
        {
            Name = name,
            Layers = Layers.ConvertAll(l => l.Copy()),
        };

        /// <summary>Elements of every layer, with their layer, back to front.</summary>
        public IEnumerable<(RitsuInterfaceLayer layer, RitsuInterfaceElement element)> AllElements()
            => Layers.SelectMany(l => l.Elements.Select(e => (l, e)));

        private class FormatOneLayer
        {
            public string ID { get; set; } = Guid.NewGuid().ToString();
            public string Name { get; set; } = string.Empty;
            public bool Hidden { get; set; }
            public bool Locked { get; set; }
            public List<JObject> Elements { get; set; } = new List<JObject>();
        }
    }
}
