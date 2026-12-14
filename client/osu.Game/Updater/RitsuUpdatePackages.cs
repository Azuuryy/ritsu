// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using osu.Framework;

namespace osu.Game.Updater
{
    public static class RitsuUpdatePackages
    {
        public const string APP_ID = "Ritsu.Desktop";
        public const string REPOSITORY = "https://github.com/Azuuryy/ritsu";
        private const string RELEASE_DOWNLOAD_PREFIX = REPOSITORY + "/releases/download/";

        public static string? ChannelFor(RuntimeInfo.Platform platform, Architecture architecture) => (platform, architecture) switch
        {
            (RuntimeInfo.Platform.Windows, Architecture.X64) => "win-x64",
            (RuntimeInfo.Platform.Linux, Architecture.X64) => "linux-x64",
            (RuntimeInfo.Platform.macOS, Architecture.X64) => "osx-x64",
            (RuntimeInfo.Platform.macOS, Architecture.Arm64) => "osx-arm64",
            _ => null,
        };

        public static bool IsNewer(string candidate, string current)
        {
            return tryParseVersion(candidate, out var candidateVersion)
                   && tryParseVersion(current, out var currentVersion)
                   && candidateVersion.CompareTo(currentVersion) > 0;
        }

        public static bool Verify(Stream package, string channel, string version, byte[] signature, string publicKeyPem)
        {
            try
            {
                string hash = Convert.ToHexString(SHA256.HashData(package));
                byte[] data = Encoding.UTF8.GetBytes($"{APP_ID}\n{channel}\n{version}\n{hash}\n");
                using var rsa = RSA.Create();
                rsa.ImportFromPem(publicKeyPem);
                return rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            catch (Exception e) when (e is CryptographicException or ArgumentException or IOException or ObjectDisposedException)
            {
                return false;
            }
        }

        public static RitsuRelease? ParseLatestRelease(string json, string channel)
        {
            try
            {
                // the response of GitHub's "latest release" endpoint: one release object.
                using var document = JsonDocument.Parse(json);
                var release = document.RootElement;

                if (release.ValueKind != JsonValueKind.Object
                    || !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False
                    || !release.TryGetProperty("prerelease", out var prerelease) || prerelease.ValueKind != JsonValueKind.False
                    || !release.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String)
                    return null;

                string tagName = tag.GetString()!;
                if (!tagName.StartsWith('v') || !tryParseVersion(tagName[1..], out _))
                    return null;

                string version = tagName[1..];
                if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                    return null;

                string archiveName = $"Ritsu-{version}-{channel}.zip";
                string signatureName = $"Ritsu-{channel}.update.sig";
                string? archiveUrl = null;
                string? signatureUrl = null;

                foreach (var asset in assets.EnumerateArray())
                {
                    if (asset.ValueKind != JsonValueKind.Object
                        || !asset.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String
                        || !asset.TryGetProperty("browser_download_url", out var url) || url.ValueKind != JsonValueKind.String)
                        continue;

                    string assetName = name.GetString()!;
                    string assetUrl = url.GetString()!;

                    if (assetName == archiveName && isReleaseDownloadUrl(assetUrl))
                        archiveUrl = assetUrl;
                    if (assetName == signatureName && isReleaseDownloadUrl(assetUrl))
                        signatureUrl = assetUrl;
                }

                if (archiveUrl == null || signatureUrl == null)
                    return null;

                string notes = release.TryGetProperty("body", out var body) && body.ValueKind == JsonValueKind.String ? body.GetString()! : string.Empty;
                return new RitsuRelease(version, notes, archiveUrl, signatureUrl);
            }
            catch (JsonException)
            {
            }

            return null;
        }

        private static bool isReleaseDownloadUrl(string url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out var uri)
                   && uri.Scheme == Uri.UriSchemeHttps
                   && url.StartsWith(RELEASE_DOWNLOAD_PREFIX, StringComparison.Ordinal);
        }

        private static bool tryParseVersion(string version, out Version parsed)
        {
            parsed = new Version(0, 0, 0);
            string[] parts = version.Split('.');
            if (parts.Length != 3)
                return false;
            foreach (string part in parts)
            {
                if (part.Length == 0 || (part.Length > 1 && part[0] == '0'))
                    return false;
                foreach (char character in part)
                    if (character < '0' || character > '9')
                        return false;
            }

            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int major)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int minor)
                || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int patch))
                return false;
            parsed = new Version(major, minor, patch);
            return true;
        }
    }

    public record RitsuRelease(string Version, string Notes, string ArchiveUrl, string SignatureUrl);
}
