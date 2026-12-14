// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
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
using osu.Game.Online.Chat;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Play;
using osu.Game.Updater;

namespace osu.Desktop.Updater
{
    internal abstract partial class RitsuUpdateManager : osu.Game.Updater.UpdateManager
    {
        protected static string? PublicKey { get; } = loadPublicKey();

        public static bool IsManagedInstallation => OperatingSystem.IsMacOS() ? RitsuMacUpdateManager.ManagedInstallation : RitsuVelopackUpdateManager.ManagedInstallation;

        public static RitsuUpdateManager? Create()
        {
            if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
                return null;

            return RitsuVelopackUpdateManager.TryCreate();
        }

        public override bool CanCheckForUpdate => IsManagedInstallation && PublicKey != null;
        public override bool UsesRitsuReleaseFeed => true;

        [Resolved]
        protected OsuGame game { get; set; } = null!;

        [Resolved]
        private IDialogOverlay dialogs { get; set; } = null!;

        private Bindable<bool> automatic = null!;
        private readonly object transferLock = new object();
        private CancellationTokenSource? transfer;
        private volatile bool busy = true;
        private volatile bool ready;
        private bool retryOnReturn;

        // set while the check about to run was not asked for by the player: it fails silently.
        private volatile bool automaticCheck;

        protected abstract Task<RitsuPendingUpdate?> Download(CancellationToken cancellationToken);

        protected void PostNotification(string text)
        {
            Schedule(() => Notifications.Post(new SimpleNotification { Text = text }));
        }

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            automatic = config.GetBindable<bool>(OsuSetting.RitsuAutomaticUpdateCheck);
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
                {
                    automaticCheck = true;
                    CheckForUpdate();
                }
            }
        }

        protected override async Task<bool> PerformUpdateCheck(CancellationToken cancellationToken)
        {
            bool quiet = automaticCheck;
            automaticCheck = false;

            using var current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            lock (transferLock)
            {
                if (busy || transfer != null)
                    return true;
                transfer = current;
            }

            try
            {
                var update = await Download(current.Token).ConfigureAwait(false);
                current.Token.ThrowIfCancellationRequested();
                if (update == null)
                    return false;

                ready = true;
                Schedule(() => Notifications.Post(new SimpleNotification
                {
                    Text = $"Ritsu {update.Version} is ready to install.",
                    Activated = () =>
                    {
                        if (busy)
                            return false;
                        dialogs.Push(new InstallDialog(update, () => game.PerformFromScreen(menu =>
                        {
                            game.RestartOnExitAction = update.Apply;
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
                // playing offline is normal: no message at startup or every 15 minutes.
                if (quiet)
                {
                    Logger.Log($"Could not check for or download a Ritsu update: {error.Message}");
                    return true;
                }

                Logger.Error(error, "Could not check for or download a Ritsu update");
                Schedule(() => Notifications.Post(new SimpleNotification
                {
                    Text = "Ritsu could not check for or download the update. Try again later.",
                    Activated = () =>
                    {
                        game.OpenUrlExternally(osu.Game.Updater.RitsuUpdatePackages.REPOSITORY + "/releases/latest", LinkWarnMode.NeverWarn);
                        return true;
                    },
                }));
                return true;
            }
            finally
            {
                lock (transferLock)
                    transfer = null;
            }
        }

        private static string? loadPublicKey()
        {
            using var stream = typeof(RitsuUpdateManager).Assembly.GetManifestResourceStream("Ritsu.UpdatePublicKey.pem");
            if (stream == null)
                return null;

            using var reader = new System.IO.StreamReader(stream);
            return reader.ReadToEnd();
        }

        private partial class InstallDialog : PopupDialog
        {
            public InstallDialog(RitsuPendingUpdate update, Action install)
            {
                HeaderText = $"Install Ritsu {update.Version}?";
                BodyText = update.Notes.Length > 1200 ? update.Notes[..1200] + "…" : update.Notes;
                Buttons = new PopupDialogButton[]
                {
                    new PopupDialogOkButton { Text = "Restart and install", Action = install },
                    new PopupDialogCancelButton { Text = "Later" },
                };
            }
        }
    }

    internal record RitsuPendingUpdate(string Version, string Notes, Action Apply);
}
