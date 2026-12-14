// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Performance;

namespace osu.Game.Overlays.Settings.Sections.DebugSettings
{
    /// <summary>
    /// Controls for the local frame profiler. Captures are written to the profiles folder and never uploaded.
    /// </summary>
    public partial class ProfilerSettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Frame profiler";

        [Resolved]
        private RitsuFrameProfilerController? profiler { get; set; }

        private SettingsButtonV2 captureButton = null!;
        private SettingsButtonV2 continuousButton = null!;
        private SettingsNote status = null!;
        private string? lastStatus;

        [BackgroundDependencyLoader]
        private void load()
        {
            string[] keywords = { @"performance", @"frame", @"stutter", @"lag", @"latency", @"trace", @"capture" };

            Children = new Drawable[]
            {
                captureButton = new SettingsButtonV2
                {
                    Text = $"Capture {RitsuFrameProfiler.CAPTURE_SECONDS} s",
                    Keywords = keywords,
                    Action = () => profiler?.StartCapture(),
                },
                continuousButton = new SettingsButtonV2
                {
                    Text = @"Start continuous recording",
                    Keywords = keywords,
                    Action = toggleContinuous,
                },
                new SettingsButtonV2
                {
                    Text = @"Open profiles folder",
                    Keywords = keywords,
                    Action = () => profiler?.OpenFolder(),
                },
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = SettingsPanel.CONTENT_PADDING,
                    Child = status = new SettingsNote
                    {
                        RelativeSizeAxes = Axes.X,
                        Margin = new MarginPadding { Top = -SettingsSection.ITEM_SPACING_V2 },
                    },
                },
            };
        }

        private void toggleContinuous()
        {
            if (profiler == null)
                return;

            if (profiler.IsRunning && profiler.IsContinuous)
                profiler.Stop();
            else
                profiler.StartContinuous();
        }

        protected override void Update()
        {
            base.Update();

            bool running = profiler?.IsRunning == true;
            bool continuous = running && profiler!.IsContinuous;

            captureButton.Enabled.Value = profiler?.CanStart == true;
            continuousButton.Enabled.Value = continuous || profiler?.CanStart == true;
            continuousButton.Text = continuous ? @"Stop continuous recording" : @"Start continuous recording";

            string text;
            var type = SettingsNote.Type.Informational;

            if (profiler == null || !RitsuFrameProfilerController.IsSupported)
                text = @"The frame profiler is available on Windows and Linux.";
            else if (profiler.Elapsed is TimeSpan elapsed)
            {
                text = continuous
                    ? $"Recording {elapsed:hh\\:mm\\:ss}. Segments and the report are saved at least every minute. Recording stops by itself after 2 hours or 2 GiB."
                    : $"Capturing {elapsed:mm\\:ss} of {RitsuFrameProfiler.CAPTURE_SECONDS} s.";
                type = SettingsNote.Type.Warning;
            }
            else if (!profiler.CanStart)
                text = @"Writing the frame profile…";
            else
                text = @"Records frame times, instrumented operations and memory to local files. Nothing is uploaded.";

            if (text == lastStatus)
                return;

            lastStatus = text;
            status.Current.Value = new SettingsNote.Data(text, type);
        }
    }
}
