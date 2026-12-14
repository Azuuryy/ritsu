// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using osu.Framework;
using osu.Framework.Logging;
using osu.Game.Updater;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace osu.Desktop.Updater
{
    internal sealed partial class RitsuVelopackUpdateManager : RitsuUpdateManager
    {
        private static readonly Lazy<IVelopackLocator?> installation = new Lazy<IVelopackLocator?>(createLocator);

        internal static bool ManagedInstallation => installation.Value is { AppId: RitsuUpdatePackages.APP_ID, IsPortable: false };

        internal static RitsuVelopackUpdateManager? TryCreate() => ManagedInstallation ? new RitsuVelopackUpdateManager() : null;

        protected override async Task<RitsuPendingUpdate?> Download(CancellationToken cancellationToken)
        {
            if (!ManagedInstallation || installation.Value is not { } locator)
                return null;

            string? channel = RitsuUpdatePackages.ChannelFor(RuntimeInfo.OS, RuntimeInformation.ProcessArchitecture);
            if (channel == null)
                return null;

            var trialFeed = typeof(RitsuVelopackUpdateManager).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
                .OfType<System.Reflection.AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute => attribute.Key == "RitsuTrialFeed")?.Value;
            if (string.IsNullOrWhiteSpace(trialFeed))
                trialFeed = null;
            var source = string.IsNullOrWhiteSpace(trialFeed)
                ? (IUpdateSource)new GithubSource(RitsuUpdatePackages.REPOSITORY, null, false)
                : new SimpleFileSource(new DirectoryInfo(trialFeed));
            var updater = new Velopack.UpdateManager(source, new UpdateOptions { ExplicitChannel = channel }, locator);
            var update = await updater.CheckForUpdatesAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (update == null)
                return null;

            var package = update.TargetFullRelease;
            if (package.PackageId != RitsuUpdatePackages.APP_ID || updater.CurrentVersion == null || package.Version <= updater.CurrentVersion || package.Version.IsPrerelease
                || Path.GetFileName(package.FileName) != package.FileName || locator.PackagesDir == null)
                return null;

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            byte[] signature = trialFeed == null
                ? await client.GetByteArrayAsync($"{RitsuUpdatePackages.REPOSITORY}/releases/download/v{package.Version}/Ritsu-{channel}.update.sig", cancellationToken).ConfigureAwait(false)
                : await File.ReadAllBytesAsync(Path.Combine(trialFeed, $"Ritsu-{channel}.update.sig"), cancellationToken).ConfigureAwait(false);
            await updater.DownloadUpdatesAsync(new UpdateInfo(package, false, null, Array.Empty<VelopackAsset>()), cancelToken: cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            string path = Path.Combine(locator.PackagesDir, package.FileName);
            bool signatureValid;
            using (var file = File.OpenRead(path))
                signatureValid = RitsuUpdatePackages.Verify(file, channel, package.Version.ToString(), signature, PublicKey!);
            if (!signatureValid)
            {
                File.Delete(path);
                throw new CryptographicException("Ritsu update package signature is invalid.");
            }

            return new RitsuPendingUpdate(package.Version.ToString(), package.NotesMarkdown ?? string.Empty, () => updater.WaitExitThenApplyUpdates(package));
        }

        private static IVelopackLocator? createLocator()
        {
            if (Environment.ProcessPath is not { } path)
                return null;

            try
            {
                if (OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64)
                    return new WindowsVelopackLocator(path, (uint)Environment.ProcessId, null!);
                if (OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.X64)
                    return new LinuxVelopackLocator(path, (uint)Environment.ProcessId, null!);
            }
            catch (Exception error)
            {
                Logger.Log($"Could not detect a managed Velopack installation: {error.Message}");
            }

            return null;
        }
    }
}
