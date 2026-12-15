// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Configuration;

namespace osu.Game.Overlays.Settings.Sections.Twitch
{
    /// <summary>
    /// Twitch settings which only apply while requests are read: a line says what to turn on in their place.
    /// </summary>
    public abstract partial class RitsuTwitchDependentSettings : SettingsSubsection
    {
        protected const string REQUIREMENT = "Read requests from Twitch chat";

        [Resolved(canBeNull: true)]
        private SettingsPanel? panel { get; set; }

        protected Bindable<bool> Enabled { get; private set; } = null!;

        private IBindable<bool>? searching;
        private Container turnOnNote = null!;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Enabled = config.GetBindable<bool>(OsuSetting.RitsuTwitchEnabled);

            Add(turnOnNote = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = SettingsPanel.CONTENT_PADDING,
                Child = new SettingsNote
                {
                    RelativeSizeAxes = Axes.X,
                    Current = { Value = new SettingsNote.Data($"Turn on \u201c{REQUIREMENT}\u201d to change these.", SettingsNote.Type.Informational) },
                },
            });

            CreateSettings(config);

            searching = panel?.Searching.GetBoundCopy();
            searching?.BindValueChanged(_ => updateNote());
            Enabled.BindValueChanged(_ => updateNote(), true);
        }

        protected abstract void CreateSettings(OsuConfigManager config);

        private void updateNote() => turnOnNote.Alpha = Enabled.Value || searching?.Value == true ? 0 : 1;
    }
}
