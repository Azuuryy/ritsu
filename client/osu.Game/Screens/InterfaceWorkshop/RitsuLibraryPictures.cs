// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using osu.Framework.Platform;
using osu.Game.Skinning.Interfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: the pictures of the Interface Workshop library's components (part 2c). Each picture is kept with the key it was made from,
    /// so a picture is only shown while the component looks as it did when it was taken. Pictures live in Ritsu's own storage and never
    /// touch skins, the realm or linked lazer data.
    /// </summary>
    public class RitsuLibraryPictures
    {
        /// <summary>The longest side of a kept picture, in pixels.</summary>
        public const int SIZE = 256;

        private const string directory = "cache/ritsu-library-pictures";

        private readonly Storage storage;

        /// <summary>Raised after a picture has been kept.</summary>
        public event Action<string, RitsuComponentVersion>? Saved;

        public RitsuLibraryPictures(Storage gameStorage)
        {
            storage = gameStorage.GetStorageForDirectory(directory);
        }

        /// <summary>Whether a kept picture exists for this component version and skin, and was made from <paramref name="key"/>.</summary>
        public bool IsCurrent(string componentID, RitsuComponentVersion version, Guid? skin, string key)
        {
            if (readKey(componentID, version, skin) != key)
                return false;

            return Read(componentID, version, skin) != null;
        }

        /// <summary>The kept PNG bytes, or null if there is none or the file cannot be read as a picture.</summary>
        public byte[]? Read(string componentID, RitsuComponentVersion version, Guid? skin)
        {
            string path = pathOf(componentID, version, skin, ".png");

            if (!File.Exists(path))
                return null;

            try
            {
                byte[] bytes = File.ReadAllBytes(path);

                using (Image.Load<Rgba32>(bytes))
                    return bytes;
            }
            catch (Exception e) when (e is ImageFormatException || e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>
        /// Crops the image to the pixels that are not fully transparent, scales it down to <see cref="SIZE"/> and keeps it as a PNG with
        /// <paramref name="key"/>. Returns false, and writes nothing, for an empty image. The image itself is not disposed.
        /// </summary>
        public bool Save(string componentID, RitsuComponentVersion version, Guid? skin, string key, Image<Rgba32> image)
        {
            if (!tryGetContentBounds(image, out Rectangle bounds))
                return false;

            using var picture = image.Clone(context =>
            {
                context.Crop(bounds);

                if (bounds.Width > SIZE || bounds.Height > SIZE)
                    context.Resize(new ResizeOptions { Size = new Size(SIZE, SIZE), Mode = ResizeMode.Max });
            });

            string path = pathOf(componentID, version, skin, ".png");
            string keyPath = pathOf(componentID, version, skin, ".key");
            string temporaryPng = path + ".tmp";
            string temporaryKey = keyPath + ".tmp";

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // The picture is replaced before its key, so a key on disk always belongs to a picture at least as new.
            picture.SaveAsPng(temporaryPng);
            File.Move(temporaryPng, path, true);

            File.WriteAllText(temporaryKey, key);
            File.Move(temporaryKey, keyPath, true);

            Saved?.Invoke(componentID, version);
            return true;
        }

        /// <summary>A stable hexadecimal key for the given parts, the same for the same parts in the same order.</summary>
        public static string KeyOf(params object[] parts)
        {
            string text = string.Join("\u001f", Array.ConvertAll(parts, part => Convert.ToString(part, CultureInfo.InvariantCulture) ?? string.Empty));
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));

            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private string? readKey(string componentID, RitsuComponentVersion version, Guid? skin)
        {
            string keyPath = pathOf(componentID, version, skin, ".key");

            if (!File.Exists(keyPath))
                return null;

            try
            {
                return File.ReadAllText(keyPath);
            }
            catch (IOException)
            {
                return null;
            }
        }

        private string pathOf(string componentID, RitsuComponentVersion version, Guid? skin, string extension)
        {
            string skinPart = skin?.ToString("N") ?? "lazer";
            return storage.GetFullPath($"{componentID}.{version}.{skinPart}{extension}");
        }

        private static bool tryGetContentBounds(Image<Rgba32> image, out Rectangle bounds)
        {
            int minX = image.Width;
            int minY = image.Height;
            int maxX = -1;
            int maxY = -1;

            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                {
                    if (image[x, y].A == 0)
                        continue;

                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                }
            }

            if (maxX < 0)
            {
                bounds = default;
                return false;
            }

            bounds = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
            return true;
        }
    }
}
