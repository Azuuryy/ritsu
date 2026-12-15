// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Library.Twitch;

namespace osu.Game.Overlays.Settings.Sections.Twitch
{
    /// <summary>
    /// Which requests are accepted.
    /// </summary>
    public partial class RitsuTwitchRequestSettings : RitsuTwitchDependentSettings
    {
        protected override LocalisableString Header => "Requests";

        // Bound to the configuration: the same values as the play queue's Twitch settings.
        private readonly BindableNumber<int> queueLimit = new BindableNumber<int> { MinValue = 1, MaxValue = RitsuTwitchRequests.MAX_PENDING };
        private readonly BindableNumber<int> viewerLimit = new BindableNumber<int> { MinValue = 1, MaxValue = RitsuTwitchRules.MAX_VIEWER_LIMIT };
        private readonly BindableNumber<double> starMinimum = new BindableNumber<double> { MinValue = 0, MaxValue = RitsuTwitchRules.NO_MAXIMUM_STARS, Precision = 0.1 };
        private readonly BindableNumber<double> starMaximum = new BindableNumber<double> { MinValue = 0, MaxValue = RitsuTwitchRules.NO_MAXIMUM_STARS, Precision = 0.1 };

        protected override void CreateSettings(OsuConfigManager config)
        {
            Add(new SettingsItemV2(new FormCheckBox
            {
                Caption = "Add requests automatically",
                HintText = "Requests whose difficulty is installed join the play queue without a click. Nothing is downloaded automatically.",
                Current = config.GetBindable<bool>(OsuSetting.RitsuTwitchAutoAdd),
            })
            {
                Keywords = new[] { "twitch", "queue", "automatic" },
            }.ShowOnlyWith(REQUIREMENT, Enabled));

            queueLimit.BindTo(config.GetBindable<int>(OsuSetting.RitsuTwitchQueueLimit));
            viewerLimit.BindTo(config.GetBindable<int>(OsuSetting.RitsuTwitchViewerLimit));
            starMinimum.BindTo(config.GetBindable<double>(OsuSetting.RitsuTwitchStarMinimum));
            starMaximum.BindTo(config.GetBindable<double>(OsuSetting.RitsuTwitchStarMaximum));

            Add(new SettingsItemV2(new FormSliderBar<int>
            {
                Caption = "Queue limit",
                HintText = "How many requests can wait in the play queue, pending or queued from Twitch. Up to 50.",
                Current = queueLimit,
                KeyboardStep = 1,
            })
            {
                Keywords = new[] { "twitch", "queue", "limit" },
            }.ShowOnlyWith(REQUIREMENT, Enabled));

            Add(new SettingsItemV2(new FormSliderBar<int>
            {
                Caption = "Requests per viewer",
                HintText = "How many requests one viewer can have at once, pending or still in the play queue. Up to 10.",
                Current = viewerLimit,
                KeyboardStep = 1,
            })
            {
                Keywords = new[] { "twitch", "viewer", "limit" },
            }.ShowOnlyWith(REQUIREMENT, Enabled));

            Add(new SettingsItemV2(new FormSliderBar<double>
            {
                Caption = "Minimum star rating",
                HintText = "Requests below this star rating are refused.",
                Current = starMinimum,
                KeyboardStep = 0.1f,
                LabelFormat = v => $"{v:0.0} stars",
            })
            {
                Keywords = new[] { "twitch", "stars", "minimum" },
            }.ShowOnlyWith(REQUIREMENT, Enabled));

            Add(new SettingsItemV2(new FormSliderBar<double>
            {
                Caption = "Maximum star rating",
                HintText = "Requests above this star rating are refused. At 10, there is no maximum.",
                Current = starMaximum,
                KeyboardStep = 0.1f,
                LabelFormat = v => v >= RitsuTwitchRules.NO_MAXIMUM_STARS ? "No maximum" : $"{v:0.0} stars",
            })
            {
                Keywords = new[] { "twitch", "stars", "maximum" },
            }.ShowOnlyWith(REQUIREMENT, Enabled));
        }
    }
}
