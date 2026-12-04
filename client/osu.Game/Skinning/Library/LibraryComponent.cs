// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// A component of the Skin Workshop library, as stored in <c>ritsu/library/&lt;ID&gt;/component.json</c>.
    /// </summary>
    public sealed class LibraryComponent
    {
        public const int CURRENT_VERSION = 1;

        /// <summary>The component's folder name; the folder, not the file, is the source of truth.</summary>
        [JsonIgnore]
        public Guid ID { get; set; }

        public int Version { get; set; } = CURRENT_VERSION;

        public string Name { get; set; } = string.Empty;

        [JsonConverter(typeof(StringEnumConverter))]
        public LibraryComponentType Type { get; set; }

        /// <summary>The name of the skin it was copied from, for display only.</summary>
        public string? SourceSkin { get; set; }

        /// <summary>
        /// Layer → file name in the component's folder. A layer is a lookup name (<c>hitcircle</c>, <c>hit300-0</c>) or,
        /// for fonts and numbers, a glyph (<c>0</c>, <c>comma</c>), with <c>@2x</c> for the high resolution file.
        /// </summary>
        public Dictionary<string, string> Files { get; set; } = new Dictionary<string, string>();

        /// <summary>skin.ini values that change how the files are drawn, by setting name.</summary>
        public Dictionary<string, string> Config { get; set; } = new Dictionary<string, string>();
    }
}
