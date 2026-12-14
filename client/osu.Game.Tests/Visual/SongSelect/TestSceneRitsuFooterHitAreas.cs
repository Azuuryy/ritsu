// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.OpenGL.Textures;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.Testing;
using osu.Game.Audio;
using osu.Game.Skinning;
using osu.Game.Skinning.Select;
using osuTK;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Image = SixLabors.ImageSharp.Image;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneRitsuFooterHitAreas : OsuTestScene
    {
        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        private Container footer = null!;
        private LegacyFooterButton[] buttons = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("add the buttons of a skin with wide images", () =>
            {
                var skin = new ImageSkin(renderer);
                skin.Add("selection-mode-over", 115, 93, new Rectangle(8, 3, 107, 66));
                skin.Add("selection-mods-over", 175, 93, new Rectangle(0, 3, 175, 68));
                skin.Add("selection-random-over", 170, 93, new Rectangle(0, 2, 141, 61));
                skin.Add("selection-options-over", 93, 54, new Rectangle(0, 0, 93, 54));
                foreach (string kind in new[] { "mode", "mods", "random", "options" })
                    skin.Add($"selection-{kind}", 1, 1, default);

                buttons = new LegacyFooterButton[]
                {
                    new LegacyRulesetFooterButton { TextureSource = skin },
                    new LegacyFooterButton("mods") { X = 92, TextureSource = skin },
                    new LegacyFooterButton("random") { X = 169, TextureSource = skin },
                    new LegacyFooterButton("options") { X = 246, TextureSource = skin },
                };
                LegacyFooterButton.ShareOverlaps(buttons[0], buttons[1], buttons[2], buttons[3]);

                Child = footer = new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(400, 100),
                    Children = buttons,
                };
            });
            AddUntilStep("loaded", () => buttons.All(b => b.IsLoaded));
        }

        // x from the left of the row, height above its bottom; the button expected there, or -1.
        [TestCase(40, 60, 0)]
        [TestCase(100, 60, 1)]
        [TestCase(240, 60, 1)]
        [TestCase(290, 60, 2)]
        [TestCase(290, 10, 3)]
        // Beyond the paint, the nearest button still answers, but not from too far.
        [TestCase(320, 80, 2)]
        [TestCase(150, 10, 1)]
        [TestCase(360, 20, 3)]
        [TestCase(200, 140, -1)]
        [TestCase(385, 20, -1)]
        public void TestClickGoesToTheButtonPaintedThere(int x, int up, int expected)
        {
            AddAssert("only that button answers", () =>
            {
                var at = footer.ToScreenSpace(new Vector2(x, footer.DrawHeight - up));
                return buttons.Select((b, i) => b.ReceivePositionalInputAt(at) ? i : -1).Where(i => i >= 0).ToArray();
            }, () => Is.EqualTo(expected < 0 ? System.Array.Empty<int>() : new[] { expected }));
        }

        private class ImageSkin : IImageDataSkin
        {
            private readonly IRenderer renderer;
            private readonly Dictionary<string, (Texture texture, byte[] data)> images = new Dictionary<string, (Texture, byte[])>();

            public ImageSkin(IRenderer renderer)
            {
                this.renderer = renderer;
            }

            public void Add(string name, int width, int height, Rectangle painted)
            {
                using var image = new Image<Rgba32>(width, height);

                for (int y = painted.Top; y < painted.Bottom; y++)
                {
                    for (int x = painted.Left; x < painted.Right; x++)
                        image[x, y] = new Rgba32(255, 255, 255, 255);
                }

                using var stream = new MemoryStream();
                image.SaveAsPng(stream);
                images[name] = (renderer.CreateTexture(width, height), stream.ToArray());
            }

            public byte[]? ReadImage(string componentName) => images.TryGetValue(componentName, out var image) ? image.data : null;

            public Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT)
                => images.TryGetValue(componentName, out var image) ? image.texture : null;

            public Drawable? GetDrawableComponent(ISkinComponentLookup lookup) => null;

            public ISample? GetSample(ISampleInfo sampleInfo) => null;

            public IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup)
                where TLookup : notnull
                where TValue : notnull
                => null;
        }
    }
}
