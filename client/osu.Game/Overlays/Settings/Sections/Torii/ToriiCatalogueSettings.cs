// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Localisation;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.BeatmapListing;

namespace osu.Game.Overlays.Settings.Sections.Torii
{
    public partial class ToriiCatalogueSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Catalogues";

        public ToriiCatalogueSettings()
        {
            Add(new SettingsItemV2(new FormEnumDropdown<RitsuCatalogueProvider>
            {
                Caption = "Beatmap catalogue",
                Current = RitsuCatalogueSources.Preference,
                HintText = "Beatmap updates may try the other catalogue if the selected one cannot provide a verified revision.",
            })
            {
                Keywords = new[] { "mirror", "downloads", "torii", "hinai" },
            });
        }
    }
}
