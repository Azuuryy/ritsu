// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Platform;
using osu.Game.IO;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;

namespace osu.Game.Performance
{
    /// <summary>
    /// The single frame profiler shared by Settings › Debug and the command palette. Files stay in the local profiles folder.
    /// </summary>
    public partial class RitsuFrameProfilerController : Component
    {
        public const string PROFILES_DIRECTORY = "ritsu/profiles/frame";

        [Resolved]
        private Storage storage { get; set; } = null!;

        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        private Storage profileStorage = null!;
        private RitsuFrameProfiler profiler = null!;

        /// <summary>
        /// The profiler has only been validated on Windows.
        /// </summary>
        public static bool IsSupported => OperatingSystem.IsWindows();

        public bool CanStart => IsSupported && profiler.CanStart;

        public bool IsRunning => profiler.IsRunning;

        public bool IsContinuous => profiler.IsContinuous;

        /// <summary>
        /// Time since the running capture started, or null when nothing is recording.
        /// </summary>
        public TimeSpan? Elapsed => IsRunning && profiler.StartedAt is long start ? System.Diagnostics.Stopwatch.GetElapsedTime(start) : null;

        [BackgroundDependencyLoader]
        private void load()
        {
            var root = storage is OsuStorage osuStorage ? host.GetStorage(osuStorage.DefaultStoragePath) : storage;
            profileStorage = root.GetStorageForDirectory(PROFILES_DIRECTORY);
            profiler = new RitsuFrameProfiler(profileStorage, host);
        }

        public void StartCapture() =>
            run(() => profiler.Start(action => Scheduler.Add(action)), $"Frame capture started ({RitsuFrameProfiler.CAPTURE_SECONDS} s).");

        public void StartContinuous() =>
            run(() => profiler.StartContinuous(action => Scheduler.Add(action)), "Continuous frame recording started. Stop it from Settings › Debug or /profiler stop.");

        public void StartDrawSpikes() =>
            run(() => profiler.StartContinuous(action => Scheduler.Add(action), spikesOnly: true), "Draw spike recording started. Use /profiler stop to finish.");

        public void Stop() => profiler.Stop();

        public void OpenFolder() => profileStorage.PresentExternally();

        /// <summary>
        /// Tags recorded frames with the screen shown from now on. Call from the update thread.
        /// </summary>
        public void SetScreen(string name) => profiler?.SetScreen(name);

        /// <summary>
        /// Tags recorded frames with background work running from now on, or null when it stops. Call from the update thread.
        /// </summary>
        public void SetActivity(string key, string? name) => profiler?.SetActivity(key, name);

        private async void run(Func<Task<string>> start, string started)
        {
            if (!CanStart)
                return;

            try
            {
                var pending = start();
                if (!pending.IsCompleted)
                    post(started, false);

                string message = await pending.ConfigureAwait(false);
                Scheduler.Add(() => post(message, true));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Scheduler.Add(() => post($"Could not export the frame profile: {e.Message}", false));
            }
        }

        private void post(string text, bool openFolder) => notifications?.Post(new SimpleNotification
        {
            Text = text,
            Activated = () =>
            {
                if (openFolder)
                    OpenFolder();
                return true;
            },
        });

        /// <summary>
        /// Stops recording and gives the export a few seconds to finish before the game exits.
        /// </summary>
        public void StopAndWait() => profiler?.StopAndWait(TimeSpan.FromSeconds(10));

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
                StopAndWait();

            base.Dispose(isDisposing);
        }
    }
}
