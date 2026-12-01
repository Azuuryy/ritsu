// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Logging;
using osu.Framework.Screens;
using osu.Game;
using osu.Game.Configuration;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Notifications;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Play;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace osu.Desktop.Updater
{
    internal partial class RitsuWindowsUpdateManager : osu.Game.Updater.UpdateManager
    {
        private const string app_id = "Ritsu.Desktop";
        private const string channel = "win-x64";
        private const string repository = "https://github.com/Azuuryy/ritsu";
        private static readonly string? signingKey = loadSigningKey();
        private static readonly Lazy<IVelopackLocator?> installation = new Lazy<IVelopackLocator?>(() =>
            OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64 && Environment.ProcessPath is { } path
                ? new WindowsVelopackLocator(path, (uint)Environment.ProcessId, null!)
                : null);

        public static bool IsManagedInstallation => installation.Value is { AppId: app_id, IsPortable: false };

        public override bool CanCheckForUpdate => IsManagedInstallation && signingKey != null;
        public override bool UsesRitsuReleaseFeed => true;

        [Resolved]
        private OsuGame game { get; set; } = null!;

        [Resolved]
        private IDialogOverlay dialogs { get; set; } = null!;

        private Bindable<bool> automatic = null!;
        private readonly object transferLock = new object();
        private CancellationTokenSource? transfer;
        private volatile bool busy = true;
        private volatile bool ready;
        private bool retryOnReturn;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            automatic = config.GetBindable<bool>(OsuSetting.RitsuAutomaticUpdates);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            automatic.BindValueChanged(change =>
            {
                if (change.NewValue)
                    retryOnReturn = true;
            }, true);
            Scheduler.AddDelayed(() => retryOnReturn |= automatic.Value && !ready, TimeSpan.FromMinutes(15).TotalMilliseconds, true);
        }

        protected override void Update()
        {
            base.Update();
            bool blocked = game.ScreenStack?.CurrentScreen is null or Player or PlayerLoader;
            if (blocked && !busy)
            {
                lock (transferLock)
                {
                    if (transfer != null)
                    {
                        transfer.Cancel();
                        retryOnReturn = automatic.Value;
                    }
                }
            }

            busy = blocked;
            if (!busy && retryOnReturn)
            {
                retryOnReturn = false;
                if (automatic.Value && !ready)
                    CheckForUpdate();
            }
        }

        protected override async Task<bool> PerformUpdateCheck(CancellationToken cancellationToken)
        {
            using var current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            lock (transferLock)
            {
                if (busy || transfer != null)
                    return true;
                transfer = current;
            }

            try
            {
                var locator = installation.Value!;
                var updater = new Velopack.UpdateManager(new GithubSource(repository, null, false), new UpdateOptions { ExplicitChannel = channel }, locator);
                var update = await updater.CheckForUpdatesAsync().ConfigureAwait(false);
                current.Token.ThrowIfCancellationRequested();
                if (update == null)
                    return false;

                var package = update.TargetFullRelease;
                if (package.PackageId != app_id || updater.CurrentVersion == null || package.Version <= updater.CurrentVersion || package.Version.IsPrerelease
                    || Path.GetFileName(package.FileName) != package.FileName || locator.PackagesDir == null)
                    return false;

                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
                byte[] signature = await client.GetByteArrayAsync($"{repository}/releases/download/v{package.Version}/Ritsu-win-x64.update.sig", current.Token).ConfigureAwait(false);
                await updater.DownloadUpdatesAsync(new UpdateInfo(package, false, null, Array.Empty<VelopackAsset>()), cancelToken: current.Token).ConfigureAwait(false);
                current.Token.ThrowIfCancellationRequested();
                string path = Path.Combine(locator.PackagesDir, package.FileName);
                if (!verifyPackage(path, package.Version.ToString(), signature))
                {
                    File.Delete(path);
                    throw new CryptographicException("Ritsu update package signature is invalid.");
                }

                current.Token.ThrowIfCancellationRequested();
                ready = true;
                Schedule(() => Notifications.Post(new SimpleNotification
                {
                    Text = $"Ritsu {package.Version} is ready to install.",
                    Activated = () =>
                    {
                        if (busy)
                            return false;
                        dialogs.Push(new InstallDialog(package, () => game.PerformFromScreen(menu =>
                        {
                            game.RestartOnExitAction = () => updater.WaitExitThenApplyUpdates(package);
                            menu.Exit();
                        }, new[] { typeof(MainMenu) })));
                        return true;
                    },
                }));
                return true;
            }
            catch (OperationCanceledException) when (current.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception error)
            {
                Logger.Error(error, "Could not check for or download a Ritsu update");
                Schedule(() => Notifications.Post(new SimpleNotification { Text = "Ritsu could not check for or download the update. Try again later." }));
                return true;
            }
            finally
            {
                lock (transferLock)
                    transfer = null;
            }
        }

        private static bool verifyPackage(string path, string version, byte[] signature)
        {
            using var file = File.OpenRead(path);
            string hash = Convert.ToHexString(SHA256.HashData(file));
            byte[] data = Encoding.UTF8.GetBytes($"{app_id}\n{channel}\n{version}\n{hash}\n");
            using var rsa = RSA.Create();
            rsa.ImportFromPem(signingKey);
            return rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }

        private static string? loadSigningKey()
        {
            using var stream = typeof(RitsuWindowsUpdateManager).Assembly.GetManifestResourceStream("Ritsu.UpdatePublicKey.pem");
            if (stream == null)
                return null;

            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        private partial class InstallDialog : PopupDialog
        {
            public InstallDialog(VelopackAsset package, Action install)
            {
                HeaderText = $"Install Ritsu {package.Version}?";
                string notes = package.NotesMarkdown ?? string.Empty;
                BodyText = notes.Length > 1200 ? notes[..1200] + "…" : notes;
                Buttons = new PopupDialogButton[]
                {
                    new PopupDialogOkButton { Text = "Restart and install", Action = install },
                    new PopupDialogCancelButton { Text = "Later" },
                };
            }
        }
    }
}
