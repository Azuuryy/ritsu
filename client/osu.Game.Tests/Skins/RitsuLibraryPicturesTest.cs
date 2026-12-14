// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Game.Skinning.Interfaces;
using osu.Game.Screens.InterfaceWorkshop;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace osu.Game.Tests.Skins
{
    [TestFixture]
    public class RitsuLibraryPicturesTest
    {
        private const string component = "song-select.beatmap-list";

        private string root = null!;
        private Storage storage = null!;
        private RitsuLibraryPictures pictures = null!;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Environment.CurrentDirectory, ".cache", "library-pictures-test-" + Guid.NewGuid().ToString("N"));
            storage = new NativeStorage(root);
            pictures = new RitsuLibraryPictures(storage);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }

        [Test]
        public void SavedPictureIsCurrentOnlyForItsKey()
        {
            Assert.That(pictures.Save(component, RitsuComponentVersion.Lazer, null, "a", solid(10, 10)), Is.True);

            Assert.That(pictures.IsCurrent(component, RitsuComponentVersion.Lazer, null, "a"), Is.True);
            Assert.That(pictures.IsCurrent(component, RitsuComponentVersion.Lazer, null, "b"), Is.False);
        }

        [Test]
        public void PictureIsCroppedToWhatIsDrawn()
        {
            using var image = new Image<Rgba32>(400, 300);

            for (int y = 100; y < 150; y++)
            {
                for (int x = 150; x < 250; x++)
                    image[x, y] = new Rgba32(255, 255, 255, 255);
            }

            Assert.That(pictures.Save(component, RitsuComponentVersion.Lazer, null, "a", image), Is.True);

            byte[]? bytes = pictures.Read(component, RitsuComponentVersion.Lazer, null);
            Assert.That(bytes, Is.Not.Null);

            using var saved = Image.Load<Rgba32>(bytes!);
            Assert.That(saved.Width, Is.EqualTo(100));
            Assert.That(saved.Height, Is.EqualTo(50));
        }

        [Test]
        public void LargePictureIsScaledDown()
        {
            Assert.That(pictures.Save(component, RitsuComponentVersion.Stable, null, "a", solid(1024, 512)), Is.True);

            using var saved = Image.Load<Rgba32>(pictures.Read(component, RitsuComponentVersion.Stable, null)!);
            Assert.That(saved.Width, Is.EqualTo(RitsuLibraryPictures.SIZE));
            Assert.That(saved.Height, Is.EqualTo(RitsuLibraryPictures.SIZE / 2));
        }

        [Test]
        public void EmptyPictureIsNotKept()
        {
            using var image = new Image<Rgba32>(20, 20);

            Assert.That(pictures.Save(component, RitsuComponentVersion.Lazer, null, "a", image), Is.False);
            Assert.That(pictures.Read(component, RitsuComponentVersion.Lazer, null), Is.Null);
            Assert.That(pictures.IsCurrent(component, RitsuComponentVersion.Lazer, null, "a"), Is.False);
        }

        [Test]
        public void UnreadablePictureIsTakenAgain()
        {
            Assert.That(pictures.Save(component, RitsuComponentVersion.Lazer, null, "a", solid(10, 10)), Is.True);

            string[] files = Directory.GetFiles(root, "*.png", SearchOption.AllDirectories);
            Assert.That(files, Has.Length.EqualTo(1));
            File.WriteAllText(files[0], "this is not a picture");

            Assert.That(pictures.Read(component, RitsuComponentVersion.Lazer, null), Is.Null);
            Assert.That(pictures.IsCurrent(component, RitsuComponentVersion.Lazer, null, "a"), Is.False);
        }

        [Test]
        public void SkinsKeepTheirOwnPicture()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();

            Assert.That(pictures.Save(component, RitsuComponentVersion.Stable, first, "k1", solid(10, 10)), Is.True);
            Assert.That(pictures.Save(component, RitsuComponentVersion.Stable, second, "k2", solid(20, 10)), Is.True);

            Assert.That(pictures.IsCurrent(component, RitsuComponentVersion.Stable, first, "k1"), Is.True);
            Assert.That(pictures.IsCurrent(component, RitsuComponentVersion.Stable, second, "k2"), Is.True);
            Assert.That(pictures.Read(component, RitsuComponentVersion.Stable, first), Is.Not.Null);
            Assert.That(pictures.Read(component, RitsuComponentVersion.Stable, second), Is.Not.Null);
        }

        [Test]
        public void KeyDependsOnEveryPart()
        {
            Assert.That(RitsuLibraryPictures.KeyOf("a", 1), Is.Not.EqualTo(RitsuLibraryPictures.KeyOf("a", 2)));
            Assert.That(RitsuLibraryPictures.KeyOf("a", 1), Is.EqualTo(RitsuLibraryPictures.KeyOf("a", 1)));
        }

        private static Image<Rgba32> solid(int width, int height)
        {
            var image = new Image<Rgba32>(width, height);
            image.Mutate(c => c.BackgroundColor(new Rgba32(255, 0, 0, 255)));
            return image;
        }
    }
}
