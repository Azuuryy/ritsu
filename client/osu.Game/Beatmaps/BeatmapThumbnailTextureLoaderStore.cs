// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace osu.Game.Beatmaps
{
    /// <summary>Ritsu: backgrounds made small, whole, for the stable list's pictures.</summary>
    public class BeatmapThumbnailTextureLoaderStore : IResourceStore<TextureUpload>
    {
        private const int max_height = 256;

        private readonly IResourceStore<TextureUpload>? textureStore;

        public BeatmapThumbnailTextureLoaderStore(IResourceStore<TextureUpload>? textureStore)
        {
            this.textureStore = textureStore;
        }

        public TextureUpload Get(string name)
        {
            var upload = textureStore?.Get(name);
            return upload == null ? null! : shrink(upload);
        }

        public async Task<TextureUpload> GetAsync(string name, CancellationToken cancellationToken = default)
        {
            if (textureStore == null)
                return null!;

            var upload = await textureStore.GetAsync(name, cancellationToken).ConfigureAwait(false);
            return upload == null ? null! : await Task.Run(() => shrink(upload), cancellationToken).ConfigureAwait(false);
        }

        private static TextureUpload shrink(TextureUpload upload)
        {
            if (upload.Height <= max_height)
                return upload;

            var image = Image.LoadPixelData(upload.Data, upload.Width, upload.Height);
            upload.Dispose();
            image.Mutate(i => i.Resize(Math.Max(1, image.Width * max_height / image.Height), max_height));

            return new TextureUpload(image);
        }

        public Stream? GetStream(string name) => textureStore?.GetStream(name);

        public IEnumerable<string> GetAvailableResources() => textureStore?.GetAvailableResources() ?? Array.Empty<string>();

        public void Dispose() => textureStore?.Dispose();
    }
}
