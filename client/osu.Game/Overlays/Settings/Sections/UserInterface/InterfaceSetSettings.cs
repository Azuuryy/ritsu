// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Localisation;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Overlays.Settings.Sections.UserInterface
{
    public partial class InterfaceSetSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Appearance";

        private FormDropdown<SetOption> dropdown = null!;
        private bool refreshing;

        [Resolved]
        private RitsuInterfaceSetStore sets { get; set; } = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            dropdown = new FormDropdown<SetOption>
            {
                Caption = "Interface set",
                HintText = "Chooses how every screen looks: Lazer, Stable, g0v0 or one of your sets from the workshops.",
            };

            Add(new SettingsItemV2(dropdown)
            {
                Keywords = new[] { "stable", "legacy", "results", "footer", "song select", "interface", "set" },
            });
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            sets.Changed += scheduleRefresh;
            refresh();
            dropdown.Current.BindValueChanged(e =>
            {
                if (!refreshing && sets.Get(e.NewValue.ID) != null)
                {
                    sets.RequestActivation(e.NewValue.ID);
                    scheduleRefresh();
                }
            });
        }

        private void scheduleRefresh() => Scheduler.AddOnce(refresh);

        private void refresh()
        {
            var options = sets.Sets.Select(set => new SetOption(set.ID, set.Name)).ToArray();
            refreshing = true;
            try
            {
                if (!dropdown.Items.SequenceEqual(options))
                    dropdown.Items = options;

                dropdown.Current.Default = options[0];
                dropdown.Current.Value = options.First(option => option.ID == sets.ActiveID);
            }
            finally
            {
                refreshing = false;
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && sets != null)
                sets.Changed -= scheduleRefresh;

            base.Dispose(isDisposing);
        }

        private readonly record struct SetOption(string ID, string Name)
        {
            public override string ToString() => Name;
        }
    }
}
