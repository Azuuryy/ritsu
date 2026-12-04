// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using osu.Framework;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Threading;
using SDL;
using static SDL.SDL3;

namespace osu.Game.Utils
{
    /// <summary>
    /// Ritsu: opens the operating system's own "open file" window (through SDL3) instead of the in-game file browser.
    /// Unavailable on SDL2 windows (macOS by default) and outside desktop windows; callers then fall back to the in-game browser.
    /// </summary>
    public static unsafe class RitsuNativeFileDialog
    {
        public static bool IsAvailable(GameHost host) => RuntimeInfo.IsDesktop && FrameworkEnvironment.UseSDL3 && host.Window != null;

        /// <summary>
        /// Opens the system file window. Returns false when it cannot be requested, so the caller can show the in-game browser instead.
        /// </summary>
        /// <param name="host">The game host; results are delivered on its update thread.</param>
        /// <param name="filterName">The filter label, such as "Images".</param>
        /// <param name="extensions">Accepted extensions, with or without the leading dot.</param>
        /// <param name="picked">Receives the chosen path, or null when the user cancelled.</param>
        /// <param name="failed">Called when the system window could not be shown after all.</param>
        public static bool TryOpenFile(GameHost host, string filterName, IEnumerable<string> extensions, Action<string?> picked, Action failed)
            => tryOpen(host, filterName, extensions, false, paths => picked(paths.FirstOrDefault()), failed);

        private static bool tryOpen(GameHost host, string filterName, IEnumerable<string> extensions, bool allowMany, Action<IReadOnlyList<string>> picked, Action failed)
        {
            if (!IsAvailable(host))
                return false;

            string pattern = string.Join(';', extensions.Select(e => e.TrimStart('.').ToLowerInvariant()).Distinct());
            var request = new Request(host.UpdateThread.Scheduler, filterName, pattern, allowMany, picked, failed);
            var handle = GCHandle.Alloc(request);

            if (!SDL_RunOnMainThread(&showOnMainThread, GCHandle.ToIntPtr(handle), false))
            {
                Logger.Log($"Ritsu: could not open the system file window: {SDL_GetError()}");
                handle.Free();
                request.Dispose();
                return false;
            }

            return true;
        }

        /// <summary>
        /// Lets the user pick a file with the system window, or with <paramref name="showInGameBrowser"/> when the system cannot show one.
        /// <paramref name="picked"/> only runs when a file was chosen.
        /// </summary>
        public static void ChooseFile(GameHost host, string filterName, IEnumerable<string> extensions, Action<string> picked, Action showInGameBrowser)
        {
            bool opened = TryOpenFile(host, filterName, extensions, path =>
            {
                if (path != null)
                    picked(path);
            }, showInGameBrowser);

            if (!opened)
                showInGameBrowser();
        }

        /// <summary>
        /// Lets the user pick one or more files with the system window, or with <paramref name="showInGameBrowser"/> when the system cannot
        /// show one. <paramref name="picked"/> only runs when at least one file was chosen.
        /// </summary>
        public static void ChooseFiles(GameHost host, string filterName, IEnumerable<string> extensions, Action<IReadOnlyList<string>> picked, Action showInGameBrowser)
        {
            bool opened = tryOpen(host, filterName, extensions, true, paths =>
            {
                if (paths.Count > 0)
                    picked(paths);
            }, showInGameBrowser);

            if (!opened)
                showInGameBrowser();
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static void showOnMainThread(IntPtr userdata)
        {
            var request = (Request)GCHandle.FromIntPtr(userdata).Target!;

            // The focused game window parents the system window, so it stays in front of the game.
            SDL_ShowOpenFileDialog(&fileChosen, userdata, SDL_GetKeyboardFocus(), request.Filter, 1, (byte*)null, request.AllowMany);
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static void fileChosen(IntPtr userdata, byte** files, int filter)
        {
            var handle = GCHandle.FromIntPtr(userdata);
            var request = (Request)handle.Target!;
            handle.Free();

            if (files == null)
            {
                Logger.Log($"Ritsu: the system file window failed: {SDL_GetError()}");
                request.Complete(failed: true, null);
                return;
            }

            var paths = new List<string>();
            for (int i = 0; files[i] != null; i++)
                paths.Add(Marshal.PtrToStringUTF8((IntPtr)files[i])!);

            request.Complete(failed: false, paths);
        }

        private sealed class Request : IDisposable
        {
            public readonly SDL_DialogFileFilter* Filter;
            public readonly bool AllowMany;

            private readonly Scheduler scheduler;
            private readonly Action<IReadOnlyList<string>> picked;
            private readonly Action failed;

            public Request(Scheduler scheduler, string name, string pattern, bool allowMany, Action<IReadOnlyList<string>> picked, Action failed)
            {
                this.scheduler = scheduler;
                AllowMany = allowMany;
                this.picked = picked;
                this.failed = failed;

                // SDL keeps reading the filter until the window closes, so it lives in unmanaged memory until then.
                Filter = (SDL_DialogFileFilter*)NativeMemory.Alloc((nuint)sizeof(SDL_DialogFileFilter));
                Filter->name = (byte*)Marshal.StringToCoTaskMemUTF8(name);
                Filter->pattern = (byte*)Marshal.StringToCoTaskMemUTF8(pattern);
            }

            public void Complete(bool failed, IReadOnlyList<string>? paths)
            {
                Dispose();

                if (failed)
                    scheduler.Add(this.failed);
                else
                    scheduler.Add(() => picked(paths ?? Array.Empty<string>()));
            }

            public void Dispose()
            {
                Marshal.FreeCoTaskMem((IntPtr)Filter->name);
                Marshal.FreeCoTaskMem((IntPtr)Filter->pattern);
                NativeMemory.Free(Filter);
            }
        }
    }
}
