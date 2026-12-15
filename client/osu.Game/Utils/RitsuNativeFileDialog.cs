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
    /// Ritsu: opens the operating system's own "open file" or "open folder" window (through SDL3) instead of the in-game file browser.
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
            => tryOpenFiles(host, filterName, extensions, false, paths => picked(paths.FirstOrDefault()), failed);

        /// <summary>
        /// Lets the user pick one or several files with the system window, or with <paramref name="showInGameBrowser"/> when the system cannot show one.
        /// <paramref name="picked"/> only runs when at least one file was chosen.
        /// </summary>
        public static void ChooseFiles(GameHost host, string filterName, IEnumerable<string> extensions, Action<string[]> picked, Action showInGameBrowser)
        {
            bool opened = tryOpenFiles(host, filterName, extensions, true, paths =>
            {
                if (paths.Length > 0)
                    picked(paths);
            }, showInGameBrowser);

            if (!opened)
                showInGameBrowser();
        }

        private static bool tryOpenFiles(GameHost host, string filterName, IEnumerable<string> extensions, bool several, Action<string[]> picked, Action failed)
        {
            if (!IsAvailable(host))
                return false;

            string pattern = string.Join(';', extensions.Select(e => e.TrimStart('.').ToLowerInvariant()).Distinct());
            var request = new Request(host.UpdateThread.Scheduler, picked, failed);
            request.SetFilter(filterName, pattern);
            request.AllowMany = several;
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
        /// Lets the user pick a folder with the system window, or with <paramref name="showInGameBrowser"/> when the system cannot show one.
        /// </summary>
        /// <param name="host">The game host; results are delivered on its update thread.</param>
        /// <param name="title">The window title, saying what the folder is for.</param>
        /// <param name="startAt">The folder to open the window on, if any.</param>
        /// <param name="picked">Receives the chosen folder; does not run when the user cancels.</param>
        /// <param name="showInGameBrowser">Shows the in-game browser instead.</param>
        public static void ChooseFolder(GameHost host, string title, string? startAt, Action<string> picked, Action showInGameBrowser)
        {
            if (!IsAvailable(host))
            {
                showInGameBrowser();
                return;
            }

            var request = new Request(host.UpdateThread.Scheduler, paths =>
            {
                if (paths.Length > 0)
                    picked(paths[0]);
            }, showInGameBrowser);
            request.SetFolderWindow(title, startAt);
            var handle = GCHandle.Alloc(request);

            if (!SDL_RunOnMainThread(&showFolderOnMainThread, GCHandle.ToIntPtr(handle), false))
            {
                Logger.Log($"Ritsu: could not open the system folder window: {SDL_GetError()}");
                handle.Free();
                request.Dispose();
                showInGameBrowser();
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static void showFolderOnMainThread(IntPtr userdata)
        {
            var request = (Request)GCHandle.FromIntPtr(userdata).Target!;

            SDL_SetPointerProperty(request.Properties, SDL_PROP_FILE_DIALOG_WINDOW_POINTER, (IntPtr)SDL_GetKeyboardFocus());
            SDL_ShowFileDialogWithProperties(SDL_FileDialogType.SDL_FILEDIALOG_OPENFOLDER, &fileChosen, userdata, request.Properties);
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
                request.Complete(failed: true, Array.Empty<string>());
                return;
            }

            // The list ends with a null pointer; it is empty when the user cancelled.
            var paths = new List<string>();

            for (int i = 0; files[i] != null; i++)
                paths.Add(Marshal.PtrToStringUTF8((IntPtr)files[i])!);

            request.Complete(failed: false, paths.ToArray());
        }

        private sealed class Request : IDisposable
        {
            // SDL keeps reading these until the window closes, so they are released with the request.
            public SDL_DialogFileFilter* Filter { get; private set; }

            public SDL_PropertiesID Properties { get; private set; }

            public bool AllowMany { get; set; }

            private readonly Scheduler scheduler;
            private readonly Action<string[]> picked;
            private readonly Action failed;

            public Request(Scheduler scheduler, Action<string[]> picked, Action failed)
            {
                this.scheduler = scheduler;
                this.picked = picked;
                this.failed = failed;
            }

            public void SetFolderWindow(string title, string? startAt)
            {
                Properties = SDL_CreateProperties();
                SDL_SetStringProperty(Properties, SDL_PROP_FILE_DIALOG_TITLE_STRING, title);

                if (startAt != null)
                    SDL_SetStringProperty(Properties, SDL_PROP_FILE_DIALOG_LOCATION_STRING, startAt);
            }

            public void SetFilter(string name, string pattern)
            {
                Filter = (SDL_DialogFileFilter*)NativeMemory.Alloc((nuint)sizeof(SDL_DialogFileFilter));
                Filter->name = (byte*)Marshal.StringToCoTaskMemUTF8(name);
                Filter->pattern = (byte*)Marshal.StringToCoTaskMemUTF8(pattern);
            }

            public void Complete(bool failed, string[] paths)
            {
                Dispose();

                if (failed)
                    scheduler.Add(this.failed);
                else
                    scheduler.Add(() => picked(paths));
            }

            public void Dispose()
            {
                if (Filter != null)
                {
                    Marshal.FreeCoTaskMem((IntPtr)Filter->name);
                    Marshal.FreeCoTaskMem((IntPtr)Filter->pattern);
                    NativeMemory.Free(Filter);
                }

                if (Properties != 0)
                    SDL_DestroyProperties(Properties);
            }
        }
    }
}
