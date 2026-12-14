// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics.Primitives;
using osu.Game.Skinning.Library;
using osuTK;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class LibraryPictureFrameTest
    {
        private static Rgba32[] pixels(int width, int height, params (int X, int Y, byte Alpha)[] visible)
        {
            var data = Enumerable.Repeat(new Rgba32(255, 255, 255, 0), width * height).ToArray();

            foreach (var (x, y, alpha) in visible)
                data[y * width + x] = new Rgba32(255, 255, 255, alpha);

            return data;
        }

        [Test]
        public void VisibleAreaIsTheOpaquePart()
        {
            var area = LibraryPictureFrame.VisibleArea(pixels(4, 4, (1, 2, 255)), 4, 4);
            Assert.That(area, Is.EqualTo(new RectangleF(0.25f, 0.5f, 0.25f, 0.25f)));

            area = LibraryPictureFrame.VisibleArea(pixels(4, 2, (0, 0, 255), (3, 1, 200)), 4, 2);
            Assert.That(area, Is.EqualTo(new RectangleF(0, 0, 1, 1)));
        }

        [Test]
        public void TransparentImageHasNoVisibleArea()
        {
            Assert.That(LibraryPictureFrame.VisibleArea(pixels(4, 4), 4, 4), Is.Null);
            // Almost invisible pixels (a faint glow's last ring, noise) do not count.
            Assert.That(LibraryPictureFrame.VisibleArea(pixels(4, 4, (2, 2, 3)), 4, 4), Is.Null);
        }

        [Test]
        public void FrameCoversEveryLayerCentredTogether()
        {
            // A 100 px image and a 50 px one, both fully visible and centred on each other: the larger one sets the frame.
            var frame = LibraryPictureFrame.Frame(new[]
            {
                (new Vector2(100), new RectangleF(0, 0, 1, 1)),
                (new Vector2(50), new RectangleF(0, 0, 1, 1)),
            });
            Assert.That(frame, Is.EqualTo(new RectangleF(-50, -50, 100, 100)));

            // Only the top-left quarter of a 100 px image is drawn: the frame is that quarter, off centre.
            frame = LibraryPictureFrame.Frame(new[] { (new Vector2(100), new RectangleF(0, 0, 0.5f, 0.5f)) });
            Assert.That(frame, Is.EqualTo(new RectangleF(-50, -50, 50, 50)));
        }

        [Test]
        public void OpaqueAreaLeavesTheGlowOut()
        {
            // Cursors are framed on their opaque part (about 25 % alpha and above), so a soft glow does not make them look small.
            Assert.That(LibraryPictureFrame.VisibleArea(pixels(4, 4, (0, 0, 60), (2, 2, 100)), 4, 4, opaque: true), Is.EqualTo(new RectangleF(0.5f, 0.5f, 0.25f, 0.25f)));
            // Without it, the glow counts.
            Assert.That(LibraryPictureFrame.VisibleArea(pixels(4, 4, (0, 0, 60), (2, 2, 100)), 4, 4), Is.EqualTo(new RectangleF(0, 0, 0.75f, 0.75f)));
            // An image that is only a soft glow (many cursor trails) is framed on that glow rather than left empty.
            Assert.That(LibraryPictureFrame.VisibleArea(pixels(4, 4, (2, 2, 60)), 4, 4, opaque: true), Is.EqualTo(new RectangleF(0.5f, 0.5f, 0.25f, 0.25f)));
        }

        [Test]
        public void CursorScaleNeverEnlargesPastTheImage()
        {
            // A 128 px opaque part of a 1x image is reduced to the 64 px frame.
            Assert.That(LibraryPictureFrame.CursorScale(new RectangleF(-64, -64, 128, 128), 1), Is.EqualTo(0.5f));
            // A 20 px one stays at its own size instead of being enlarged to 64.
            Assert.That(LibraryPictureFrame.CursorScale(new RectangleF(-10, -10, 20, 20), 1), Is.EqualTo(1));
            // An @2x image has twice the pixels of its size in game, so it can be drawn up to twice as large.
            Assert.That(LibraryPictureFrame.CursorScale(new RectangleF(-10, -10, 20, 20), 2), Is.EqualTo(2));
            Assert.That(LibraryPictureFrame.CursorScale(new RectangleF(-20, -20, 40, 40), 2), Is.EqualTo(1.6f));
        }

        [Test]
        public void NoVisibleLayerHasNoFrame()
        {
            Assert.That(LibraryPictureFrame.Frame(System.Array.Empty<(Vector2, RectangleF)>()), Is.Null);
        }
    }
}
