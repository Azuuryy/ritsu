// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Overlays.Settings.Sections.General;
using osu.Game.Overlays.Settings.Sections.Torii;

namespace osu.Game.Overlays.Settings.Sections
{
    /// <summary>
    /// Where the player's beatmaps and data are, and how new beatmaps are downloaded.
    /// </summary>
    public partial class LibrarySection : SettingsSection
    {
        public override LocalisableString Header => @"Library";

        public override IEnumerable<LocalisableString> FilterTerms => base.FilterTerms.Concat(new LocalisableString[] { @"beatmaps", @"data" });

        public override Drawable CreateIcon() => new SpriteIcon
        {
            Icon = FontAwesome.Solid.FolderOpen
        };

        public LibrarySection()
        {
            Add(new InstallationSettings());

            if (Offline.RitsuOffline.Enabled)
                Add(new ToriiCatalogueSettings());
        }
    }
}
