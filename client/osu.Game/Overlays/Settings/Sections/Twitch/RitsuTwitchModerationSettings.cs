// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Twitch
{
    /// <summary>
    /// Viewers whose links are ignored.
    /// </summary>
    public partial class RitsuTwitchModerationSettings : RitsuTwitchDependentSettings
    {
        protected override LocalisableString Header => "Moderation";

        protected override void CreateSettings(OsuConfigManager config)
        {
            var blocked = config.GetBindable<string>(OsuSetting.RitsuTwitchBlockedUsers);

            // Written to the config on commit only, so typing does not reconnect.
            var blockedText = new Bindable<string>(blocked.Value);
            blocked.BindValueChanged(e => blockedText.Value = e.NewValue);
            var blockedField = new FormTextBox
            {
                Caption = "Blocked viewers",
                PlaceholderText = "name1, name2",
                HintText = "Links posted by these viewers are ignored for this session. Separate names with commas.",
                Current = blockedText,
            };
            blockedField.OnCommit += (_, _) => blocked.Value = blockedText.Value;

            Add(new SettingsItemV2(blockedField)
            {
                ShowRevertToDefaultButton = false,
                Keywords = new[] { "twitch", "block", "viewers" },
            }.ShowOnlyWith(REQUIREMENT, Enabled));
        }
    }
}
