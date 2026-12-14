// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using osu.Framework;
using osu.Game.Updater;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuUpdatePackagesTest
    {
        [Test]
        public void ChannelPerPlatform()
        {
            Assert.That(RitsuUpdatePackages.ChannelFor(RuntimeInfo.Platform.Windows, Architecture.X64), Is.EqualTo("win-x64"));
            Assert.That(RitsuUpdatePackages.ChannelFor(RuntimeInfo.Platform.Linux, Architecture.X64), Is.EqualTo("linux-x64"));
            Assert.That(RitsuUpdatePackages.ChannelFor(RuntimeInfo.Platform.macOS, Architecture.X64), Is.EqualTo("osx-x64"));
            Assert.That(RitsuUpdatePackages.ChannelFor(RuntimeInfo.Platform.macOS, Architecture.Arm64), Is.EqualTo("osx-arm64"));
            Assert.That(RitsuUpdatePackages.ChannelFor(RuntimeInfo.Platform.Windows, Architecture.Arm64), Is.Null);
            Assert.That(RitsuUpdatePackages.ChannelFor(RuntimeInfo.Platform.Linux, Architecture.Arm64), Is.Null);
            Assert.That(RitsuUpdatePackages.ChannelFor(RuntimeInfo.Platform.Android, Architecture.X64), Is.Null);
        }

        [TestCase("0.8.0", "0.7.0", true)]
        [TestCase("0.10.0", "0.9.1", true)]
        [TestCase("0.7.0", "0.7.0", false)]
        [TestCase("0.6.9", "0.7.0", false)]
        [TestCase("0.8.0-beta", "0.7.0", false)]
        [TestCase("abc", "0.7.0", false)]
        public void OnlyNewerStableVersions(string candidate, string current, bool expected)
        {
            Assert.That(RitsuUpdatePackages.IsNewer(candidate, current), Is.EqualTo(expected));
        }

        [Test]
        public void SignatureAcceptsOnlyTheSignedPackage()
        {
            byte[] package = Encoding.UTF8.GetBytes("package bytes");
            using var rsa = RSA.Create(2048);
            string publicKey = rsa.ExportSubjectPublicKeyInfoPem();
            byte[] signature = sign(package, "osx-arm64", "0.8.0", rsa);
            Assert.That(RitsuUpdatePackages.Verify(new MemoryStream(package), "osx-arm64", "0.8.0", signature, publicKey), Is.True);
            byte[] changedPackage = (byte[])package.Clone();
            changedPackage[0] ^= 1;
            Assert.That(RitsuUpdatePackages.Verify(new MemoryStream(changedPackage), "osx-arm64", "0.8.0", signature, publicKey), Is.False);
            Assert.That(RitsuUpdatePackages.Verify(new MemoryStream(package), "osx-x64", "0.8.0", signature, publicKey), Is.False);
            Assert.That(RitsuUpdatePackages.Verify(new MemoryStream(package), "osx-arm64", "0.8.1", signature, publicKey), Is.False);
            using var other = RSA.Create(2048);
            Assert.That(RitsuUpdatePackages.Verify(new MemoryStream(package), "osx-arm64", "0.8.0", signature, other.ExportSubjectPublicKeyInfoPem()), Is.False);
        }

        [Test]
        public void LatestReleaseOfTheChannel()
        {
            string json = """{"tag_name":"v0.8.0","body":"Release notes","draft":false,"prerelease":false,"html_url":"https://github.com/Azuuryy/ritsu/releases/tag/v0.8.0","assets":[{"name":"Ritsu-0.8.0-osx-arm64.zip","browser_download_url":"https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-0.8.0-osx-arm64.zip"},{"name":"Ritsu-osx-arm64.update.sig","browser_download_url":"https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-osx-arm64.update.sig"}]}""";
            var release = RitsuUpdatePackages.ParseLatestRelease(json, "osx-arm64");
            Assert.That(release, Is.Not.Null);
            Assert.That(release!.Version, Is.EqualTo("0.8.0"));
            Assert.That(release.Notes, Is.EqualTo("Release notes"));
            Assert.That(release.ArchiveUrl, Is.EqualTo("https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-0.8.0-osx-arm64.zip"));
            Assert.That(release.SignatureUrl, Is.EqualTo("https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-osx-arm64.update.sig"));
        }

        [Test]
        public void UnusableReleaseIsIgnored()
        {
            Assert.That(parse("true", "false", "true", "true", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-0.8.0-osx-arm64.zip", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-osx-arm64.update.sig", "osx-arm64"), Is.Null);
            Assert.That(parse("false", "true", "true", "true", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-0.8.0-osx-arm64.zip", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-osx-arm64.update.sig", "osx-arm64"), Is.Null);
            Assert.That(parse("false", "false", "false", "true", "", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-osx-arm64.update.sig", "osx-arm64"), Is.Null);
            Assert.That(parse("false", "false", "true", "false", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-0.8.0-osx-arm64.zip", "", "osx-arm64"), Is.Null);
            Assert.That(parse("false", "false", "true", "true", "https://example.com/archive.zip", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-osx-arm64.update.sig", "osx-arm64"), Is.Null);
            Assert.That(RitsuUpdatePackages.ParseLatestRelease("{invalid", "osx-arm64"), Is.Null);
            Assert.That(parse("false", "false", "true", "true", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-0.8.0-osx-arm64.zip", "https://github.com/Azuuryy/ritsu/releases/download/v0.8.0/Ritsu-osx-arm64.update.sig", "osx-x64"), Is.Null);
        }

        private static byte[] sign(byte[] package, string channel, string version, RSA rsa)
        {
            string hash = Convert.ToHexString(SHA256.HashData(package));
            return rsa.SignData(Encoding.UTF8.GetBytes($"Ritsu.Desktop\n{channel}\n{version}\n{hash}\n"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }

        private static osu.Game.Updater.RitsuRelease? parse(string draft, string prerelease, string hasArchive, string hasSignature, string archive, string signature, string channel)
        {
            string assets = "";
            if (hasArchive == "true") assets += $"{{\"name\":\"{Path.GetFileName(new Uri(archive).AbsolutePath)}\",\"browser_download_url\":\"{archive}\"}},";
            if (hasSignature == "true") assets += $"{{\"name\":\"{Path.GetFileName(new Uri(signature).AbsolutePath)}\",\"browser_download_url\":\"{signature}\"}},";
            string json = $"{{\"tag_name\":\"v0.8.0\",\"body\":\"notes\",\"draft\":{draft},\"prerelease\":{prerelease},\"assets\":[{assets.TrimEnd(',')} ]}}";
            return RitsuUpdatePackages.ParseLatestRelease(json, channel);
        }
    }
}
