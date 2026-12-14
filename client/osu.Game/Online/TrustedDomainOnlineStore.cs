// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.
using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using osu.Framework.IO.Stores;

namespace osu.Game.Online
{
    public sealed class TrustedDomainOnlineStore : OnlineStore, IResourceStore<byte[]>
    {
        private static readonly HttpClient sharedMedia = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        private readonly HttpClient media;

        public TrustedDomainOnlineStore(HttpClient? client = null) => media = client ?? sharedMedia;

        public static bool IsCatalogueMedia(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https") return false;
            return (uri.Host == "assets.ppy.sh" && uri.AbsolutePath.StartsWith("/beatmaps/", StringComparison.Ordinal))
                || (uri.Host == "b.ppy.sh" && uri.AbsolutePath.StartsWith("/preview/", StringComparison.Ordinal))
                || (uri.Host == "api.toriinova.com" && (uri.AbsolutePath.StartsWith("/file/beatmapsets/", StringComparison.Ordinal)
                    || (uri.IsDefaultPort && Regex.IsMatch(uri.AbsolutePath, @"\A/api/v2/beatmapsets/[0-9]+/covers/(?:cover|card|list|slimcover)(?:@2x)?\.jpg\z"))));
        }

        public override byte[] Get(string url) => GetAsync(url).GetAwaiter().GetResult();

        public new async Task<byte[]> GetAsync(string url, CancellationToken cancellationToken = default)
        {
            if (!IsCatalogueMedia(url)) return null!;
            try
            {
                // Ritsu: the media hosts see the same User-Agent as the catalogues.
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                RitsuUserAgent.Apply(request);
                using var response = await media.SendAsync(request, cancellationToken).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException) { return null!; }
            catch (OperationCanceledException) { return null!; }
        }
    }
}
