// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Notifications;

namespace osu.Game.Overlays.Settings.Sections.DebugSettings
{
    /// <summary>
    /// Ritsu: clears the Max PP cache, for example to measure how long a precalculation takes from scratch.
    /// </summary>
    public partial class PerfectPerformanceCacheSettings : SettingsSubsection
    {
        protected override LocalisableString Header => "Max PP";

        [BackgroundDependencyLoader(true)]
        private void load(PerfectPerformanceWarmup? warmup, IDialogOverlay? dialogs, INotificationOverlay? notifications)
        {
            if (warmup == null)
            {
                Hide();
                return;
            }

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
