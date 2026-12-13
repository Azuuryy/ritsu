// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Testing;
using osu.Game.Resources;
using osu.Game.Screens.Select;

namespace osu.Game.Tests.Skins
{
    [TestFixture]
    public class LegacyDigitGlyphStoreTest
    {
        private const string font = "Fonts/Aller/Aller-Regular";

        [TestCase('6')]
        [TestCase('1')]
        public async Task TestDigitIsShorterAndStaysOnItsBaseline(char digit)
        {
            var (plain, squashed, baseline) = await load(digit);

            Assert.That(squashed.height, Is.EqualTo(plain.height * 0.85f).Within(2));
            Assert.That(squashed.top, Is.GreaterThan(plain.top));
            Assert.That(squashed.bottom, Is.EqualTo(baseline + (plain.bottom - baseline) * 0.85f).Within(2));
        }

        [Test]
        public async Task TestLetterIsUnchanged()
        {
            var (plain, squashed, _) = await load('S');

            Assert.That(squashed, Is.EqualTo(plain));
        }

        // The rows holding ink, and the baseline's row in the glyph's image.
        private static async Task<((int top, int bottom, int height) plain, (int top, int bottom, int height) squashed, float baseline)> load(char character)
        {
            var resources = new ResourceStore<byte[]>(new DllResourceStore(OsuResources.ResourceAssembly));
            var plain = new GlyphStore(resources, font);
            var squashed = new LegacyDigitGlyphStore(resources, font);
            using var cache = new TemporaryNativeStorage($"ritsu-glyphs-{System.Guid.NewGuid()}");

            // The game's font store gives each glyph store its cache folder; here the test does.
            typeof(RawCachingGlyphStore).GetProperty("CacheStorage", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(squashed, cache);
            await plain.LoadFontAsync();
            await squashed.LoadFontAsync();

            float baseline = plain.Baseline!.Value - plain.Get(character)!.YOffset;
            return (ink(plain.Get(character.ToString())), ink(squashed.Get(character.ToString())), baseline);
        }

        private static (int top, int bottom, int height) ink(TextureUpload upload)
        {
            using (upload)
            {
                int top = -1, bottom = -1;

                for (int y = 0; y < upload.Height; y++)
                {
                    for (int x = 0; x < upload.Width; x++)
                    {
                        if (upload.Data[y * upload.Width + x].A <= 127)
                            continue;

                        if (top < 0)
                            top = y;
                        bottom = y + 1;
                    }
                }

                return (top, bottom, bottom - top);
            }
        }
    }
}
