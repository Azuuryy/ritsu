// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Platform;
using osu.Game.Updater;

namespace osu.Desktop.Updater
{
    internal sealed partial class RitsuMacUpdateManager : RitsuUpdateManager
    {
        private const string RELEASES_LATEST = "https://api.github.com/repos/Azuuryy/ritsu/releases/latest";
        private static readonly HttpClient client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

        private static string? appPath => getAppPath();

        [Resolved]
        private Storage storage { get; set; } = null!;

        private static string? getAppPath()
        {
            string? executable = Environment.ProcessPath;
            if (executable == null)
                return null;

            string? macOS = Path.GetDirectoryName(executable);
            if (macOS == null || !string.Equals(Path.GetFileName(macOS), "MacOS", StringComparison.Ordinal))
                return null;
            string? contents = Directory.GetParent(macOS)?.FullName;
            if (contents == null || !string.Equals(Path.GetFileName(contents), "Contents", StringComparison.Ordinal))
                return null;
            string? app = Directory.GetParent(contents)?.FullName;
            return app != null && app.EndsWith(".app", StringComparison.OrdinalIgnoreCase) ? app : null;
        }

        internal static bool ManagedInstallation
        {
            get
            {
                string? app = appPath;
                string? channel = RitsuUpdatePackages.ChannelFor(RuntimeInfo.OS, RuntimeInformation.ProcessArchitecture);
                return OperatingSystem.IsMacOS() && channel != null && app != null;
            }
        }

        internal static RitsuMacUpdateManager? TryCreate() => ManagedInstallation ? new RitsuMacUpdateManager() : null;

        protected override async Task<RitsuPendingUpdate?> Download(CancellationToken cancellationToken)
        {
            string? app = appPath;
            string? channel = RitsuUpdatePackages.ChannelFor(RuntimeInfo.OS, RuntimeInformation.ProcessArchitecture);
            if (!ManagedInstallation || app == null || channel == null)
                return null;

            string parent = Directory.GetParent(app)?.FullName ?? throw new IOException("Could not find the application parent directory.");
            if (app.Contains("/AppTranslocation/", StringComparison.Ordinal) || !canWrite(parent))
            {
                PostNotification("Move Ritsu to your Applications folder to update it.");
                return null;
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, RELEASES_LATEST);
            request.Headers.UserAgent.ParseAdd("Ritsu");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            RitsuRelease? release = RitsuUpdatePackages.ParseLatestRelease(json, channel);
            if (release == null || !RitsuUpdatePackages.IsNewer(release.Version, normalizeVersion(game.Version)))
                return null;

            string cache = storage.GetFullPath("updates/mac", true);
            Directory.CreateDirectory(cache);
            string archive = Path.Combine(cache, $"Ritsu-{release.Version}-{channel}.zip");
            string signaturePath = Path.Combine(cache, $"Ritsu-{release.Version}-{channel}.update.sig");
            try
            {
                using (var signatureResponse = await client.GetAsync(release.SignatureUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    signatureResponse.EnsureSuccessStatusCode();
                    await using var signatureFile = new FileStream(signaturePath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
                    await signatureResponse.Content.CopyToAsync(signatureFile, cancellationToken).ConfigureAwait(false);
                }

                using (var archiveResponse = await client.GetAsync(release.ArchiveUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    archiveResponse.EnsureSuccessStatusCode();
                    await using var source = await archiveResponse.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                    await using var destination = new FileStream(archive, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 1024, true);
                    await source.CopyToAsync(destination, 1024 * 1024, cancellationToken).ConfigureAwait(false);
                }

                byte[] signature = await File.ReadAllBytesAsync(signaturePath, cancellationToken).ConfigureAwait(false);
                using (var package = File.OpenRead(archive))
                {
                    if (!RitsuUpdatePackages.Verify(package, channel, release.Version, signature, PublicKey!))
                        throw new System.Security.Cryptography.CryptographicException("Ritsu update package signature is invalid.");
                }

                foreach (string oldArchive in Directory.EnumerateFiles(cache, "Ritsu-*.zip").Where(path => path != archive))
                    File.Delete(oldArchive);

                return new RitsuPendingUpdate(release.Version, release.Notes, () => apply(archive, app));
            }
            catch
            {
                TryDelete(archive);
                TryDelete(signaturePath);
                throw;
            }
        }

        private static bool canWrite(string directory)
        {
            string probe = Path.Combine(directory, $".ritsu-write-test-{Guid.NewGuid():N}");
            try
            {
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
                File.Delete(probe);
                return true;
            }
            catch
            {
                TryDelete(probe);
                return false;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
            }
        }

        private static string normalizeVersion(string version) => version.TrimStart('v', 'V').Split('-', '+')[0];

        private static void apply(string archive, string app)
        {
            using var resource = typeof(RitsuMacUpdateManager).Assembly.GetManifestResourceStream("Ritsu.MacUpdate.sh")
                                 ?? throw new InvalidOperationException("The macOS updater script is missing.");
            string script = Path.Combine(Path.GetTempPath(), $"ritsu-update-{Guid.NewGuid():N}.sh");
            using (var output = File.Create(script))
                resource.CopyTo(output);

            try
            {
                var start = new System.Diagnostics.ProcessStartInfo("/bin/bash") { UseShellExecute = false };
                start.ArgumentList.Add(script);
                start.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                start.ArgumentList.Add(archive);
                start.ArgumentList.Add(app);
                System.Diagnostics.Process.Start(start);
            }
            catch
            {
                TryDelete(script);
                throw;
            }
        }
    }
}
