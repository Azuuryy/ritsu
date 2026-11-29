// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace osu.Game.Beatmaps
{
    /// <summary>
    /// Runs a Max PP job in the separate worker process (see <see cref="PerfectPerformanceWorker"/>) until it completes:
    /// starts the process, stops it while <see cref="IsPaused"/> is true (during gameplay) and starts it again afterwards,
    /// and reports the progress it writes. A restarted worker skips what is already stored, so stopping loses only the variants in progress.
    /// </summary>
    internal sealed class PerfectPerformanceWorkerRunner
    {
        private const int poll_interval = 250;

        private readonly string jobPath;

        /// <summary>
        /// Whether the worker must not run now. Checked every 250 ms.
        /// </summary>
        public Func<bool> IsPaused { get; init; } = () => false;

        /// <summary>
        /// The priority to start the worker with.
        /// </summary>
        public Func<PerfectPerformanceWorkerPriority> Priority { get; init; } = () => PerfectPerformanceWorkerPriority.Low;

        /// <summary>
        /// Starts the worker process for a job. Replaceable for tests.
        /// </summary>
        public Func<string, PerfectPerformanceWorkerPriority, Process?> StartProcess { get; init; } = PerfectPerformanceWorker.Start;

        /// <summary>
        /// Raised with the running process, or null when it has exited. Raised on a background thread.
        /// </summary>
        public event Action<Process?>? ProcessChanged;

        /// <summary>
        /// Raised with the variants done (including those already stored) and unavailable so far. Raised on a background thread.
        /// </summary>
        public event Action<int, int>? ProgressChanged;

        /// <summary>
        /// Raised when the worker was stopped because of <see cref="IsPaused"/>.
        /// </summary>
        public event Action? Paused;

        public PerfectPerformanceWorkerRunner(string jobPath)
        {
            this.jobPath = jobPath;
        }

        /// <summary>
        /// Runs the job until the worker completes it. Returns false when the worker process cannot be started at all.
        /// </summary>
        /// <exception cref="InvalidOperationException">The worker failed.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="token"/> was cancelled; the worker is stopped.</exception>
        public async Task<bool> RunAsync(CancellationToken token)
        {
            while (true)
            {
                while (IsPaused())
                    await Task.Delay(poll_interval, token).ConfigureAwait(false);

                using var process = StartProcess(jobPath, Priority());
                if (process == null)
                    return false;

                ProcessChanged?.Invoke(process);

                string? lastError = null;
                process.OutputDataReceived += (_, e) =>
                {
                    if (TryParseProgress(e.Data, out int done, out int unavailable))
                        ProgressChanged?.Invoke(done, unavailable);
                };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrWhiteSpace(e.Data))
                        lastError = e.Data;
                };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                bool paused = await waitForExit(process, token).ConfigureAwait(false);
                ProcessChanged?.Invoke(null);
                token.ThrowIfCancellationRequested();

                if (paused)
                {
                    Paused?.Invoke();
                    continue;
                }

                if (process.ExitCode != 0)
                    throw new InvalidOperationException($"The Max PP worker exited with code {process.ExitCode}: {lastError}");

                return true;
            }
        }

        /// <summary>
        /// Waits for the worker to exit, or stops it when the run is cancelled or paused. Returns whether it was stopped for a pause.
        /// </summary>
        private async Task<bool> waitForExit(Process process, CancellationToken token)
        {
            bool paused = false;

            while (!process.HasExited)
            {
                if (token.IsCancellationRequested || IsPaused())
                {
                    paused = !token.IsCancellationRequested;
                    stop(process);
                    break;
                }

                await Task.Delay(poll_interval, CancellationToken.None).ConfigureAwait(false);
            }

            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            return paused;
        }

        private static void stop(Process process)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // already exited.
            }
        }

        /// <summary>
        /// Reads a progress line written by the worker (see <see cref="PerfectPerformanceWorker.PROGRESS_PREFIX"/>).
        /// </summary>
        internal static bool TryParseProgress(string? line, out int done, out int unavailable)
        {
            done = unavailable = 0;
            if (line?.StartsWith(PerfectPerformanceWorker.PROGRESS_PREFIX, StringComparison.Ordinal) != true)
                return false;

            string[] parts = line[PerfectPerformanceWorker.PROGRESS_PREFIX.Length..].Split(' ');
            return parts.Length == 3 && int.TryParse(parts[0], out done) && int.TryParse(parts[2], out unavailable);
        }
    }
}
