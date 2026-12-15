// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Localisation;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.BeatmapListing;

namespace osu.Game.Overlays.Settings.Sections.Torii
{
    public partial class ToriiCatalogueSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Downloads";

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

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Add(new SettingsItemV2(new FormCheckBox
            {
                Caption = OnlineSettingsStrings.PreferNoVideo,
                Current = config.GetBindable<bool>(OsuSetting.PreferNoVideo),
            })
            {
                Keywords = new[] { @"no-video" },
            });
            Add(new SettingsItemV2(new FormCheckBox
            {
                Caption = OnlineSettingsStrings.ShowExplicitContent,
                Current = config.GetBindable<bool>(OsuSetting.ShowOnlineExplicitContent),
            })
            {
                Keywords = new[] { @"nsfw", @"18+", @"offensive" },
            });
        }
    }
}
