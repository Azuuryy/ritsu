using osu.Game.Overlays.Notifications;
using osu.Game.Overlays.Dialog;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics;
using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Maintenance
{
    public partial class PerfectPerformanceSettings : SettingsSubsection
    {
        private readonly Bindable<PerfectPerformanceWarmup.RunState> state = new Bindable<PerfectPerformanceWarmup.RunState>();
        private readonly Bindable<string> progress = new Bindable<string>();

        protected override LocalisableString Header => "Max PP";

        [BackgroundDependencyLoader(true)]
        private void load(PerfectPerformanceWarmup? warmup, OsuConfigManager config, IDialogOverlay? dialogs, INotificationOverlay? notifications)
        {
            if (warmup == null)
            {
                Hide();
                return;
            }

            var note = new SettingsNote();
            var toggle = new SettingsButtonV2
            {
                Action = warmup.StopOrStartFull,
                Keywords = new[] { "Precalculate full Max PP grid", "Stop Max PP precalculation", "Resume Max PP precalculation" },
            };
            state.BindTarget = warmup.State;
            state.BindValueChanged(change =>
            {
                toggle.Text = change.NewValue switch
                {
                    PerfectPerformanceWarmup.RunState.Running => "Stop Max PP precalculation",
                    PerfectPerformanceWarmup.RunState.Stopping => "Stopping Max PP precalculation…",
                    PerfectPerformanceWarmup.RunState.Paused => "Resume Max PP precalculation",
                    _ => "Precalculate full Max PP grid",
                };
                toggle.Enabled.Value = change.NewValue != PerfectPerformanceWarmup.RunState.Stopping;
            }, true);

            progress.BindTarget = warmup.Status;
            progress.BindValueChanged(change =>
            {
                note.Current.Value = string.IsNullOrEmpty(change.NewValue)
                    ? null
                    : new SettingsNote.Data(change.NewValue, SettingsNote.Type.Informational);
            }, true);
            Add(toggle);
            Add(note);
            Add(new SettingsItemV2(new FormEnumDropdown<PerfectPerformanceWorkerPriority>
            {
                Caption = "Precalculation priority",
                HintText = "The priority of the separate process that precalculates Max PP. A lower priority leaves more room to the game; "
                           + "a change applies at once to a running precalculation. Frame captures show which priority was active.",
                Current = config.GetBindable<PerfectPerformanceWorkerPriority>(OsuSetting.RitsuPerformanceWorkerPriority),
            })
            {
                Keywords = new[] { "Max PP", "worker", "process", "priority", "smoothness" },
            });

            DangerousSettingsButtonV2 clear = null!;
            Add(clear = new DangerousSettingsButtonV2
            {
                Text = "Clear Max PP cache",
                Keywords = new[] { "Max PP", "wipe", "reset", "precalculation", "benchmark" },
                Action = () => dialogs?.Push(new ClearDialog(() =>
                {
                    clear.Enabled.Value = false;
                    warmup.ClearCache(cleared =>
                    {
                        clear.Enabled.Value = true;
                        notifications?.Post(new SimpleNotification
                        {
                            Text = cleared
                                ? "Max PP cache cleared. Start Settings › Maintenance › Max PP › Precalculate full Max PP grid to calculate everything again."
                                : "The Max PP cache can't be cleared while a precalculation runs. Stop it first.",
                        });
                    });
                })),
            });
            Add(new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = SettingsPanel.CONTENT_PADDING,
                Child = new SettingsNote
                {
                    RelativeSizeAxes = Axes.X,
                    Margin = new MarginPadding { Top = -SettingsSection.ITEM_SPACING_V2 },
                    Current =
                    {
                        Value = new SettingsNote.Data("Removes every calculated Max PP value, so the next precalculation starts from scratch. "
                                                      + "Scores and their PP are not affected.", SettingsNote.Type.Informational)
                    }
                },
            });
        }

        private partial class ClearDialog : DangerousActionDialog
        {
            public ClearDialog(Action clear)
            {
                BodyText = "Clear every calculated Max PP value? They are calculated again by the next precalculation.";
                DangerousAction = clear;
            }
        }
    }
}
