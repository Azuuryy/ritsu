// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.LocalPriority;
using osuTK;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.NonVisual
{
    public class RitsuLocalBannerTest
    {
        private const float tolerance = 0.001f;

        [Test]
        public void TestBannerIsStoredPerProfileAndSurvivesReload()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var first = store.CreateProfile("First");
            var second = store.CreateProfile("Second");

            string file = store.ImportBannerFile(first.Id, writePng(storage, "source.png", 800, 400));
            store.SetBanner(first.Id, new LocalProfileBanner { File = file, X = 0.2f, Y = 0.8f, Zoom = 2 });
            store.Flush();

            var reopened = new LocalProfileStore(storage);
            var banner = reopened.GetProfile(first.Id)?.Banner;

            Assert.That(banner, Is.Not.Null);
            Assert.That(banner!.File, Is.EqualTo(file));
            Assert.That(banner.X, Is.EqualTo(0.2f).Within(tolerance));
            Assert.That(banner.Y, Is.EqualTo(0.8f).Within(tolerance));
            Assert.That(banner.Zoom, Is.EqualTo(2f).Within(tolerance));
            Assert.That(reopened.GetProfile(second.Id)?.Banner, Is.Null);
        }

        [Test]
        public void TestLargeImageIsScaledDownToFit()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var profile = store.CreateProfile("Large");

            string file = store.ImportBannerFile(profile.Id, writePng(storage, "large.png", 4000, 3000));

            var info = SixLabors.ImageSharp.Image.Identify(Path.Combine(store.BannerStorage.GetFullPath(string.Empty), file));
            Assert.That(info.Width, Is.EqualTo(1920));
            Assert.That(info.Height, Is.EqualTo(1440));
        }

        [Test]
        public void TestSmallImageIsNotUpscaled()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var profile = store.CreateProfile("Small");

            string file = store.ImportBannerFile(profile.Id, writePng(storage, "small.png", 300, 200));

            var info = SixLabors.ImageSharp.Image.Identify(Path.Combine(store.BannerStorage.GetFullPath(string.Empty), file));
            Assert.That(info.Width, Is.EqualTo(300));
            Assert.That(info.Height, Is.EqualTo(200));
        }

        [Test]
        public void TestUnreadableImageThrowsAndLeavesNothing()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var profile = store.CreateProfile("Broken");

            var broken = new FileInfo(storage.GetFullPath("broken.png"));
            File.WriteAllText(broken.FullName, "this is not an image");

            Assert.That(() => store.ImportBannerFile(profile.Id, broken), Throws.Exception);
            Assert.That(bannerFiles(store), Is.Empty);
        }

        [Test]
        public void TestDiscardRemovesOnlyUnusedFile()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var profile = store.CreateProfile("Discard");

            string used = store.ImportBannerFile(profile.Id, writePng(storage, "used.png", 100, 100));
            string unused = store.ImportBannerFile(profile.Id, writePng(storage, "unused.png", 100, 100));
            store.SetBanner(profile.Id, new LocalProfileBanner { File = used });

            store.DiscardBannerFile(used);
            Assert.That(bannerFiles(store), Does.Contain(used));

            store.DiscardBannerFile(unused);
            Assert.That(bannerFiles(store), Does.Not.Contain(unused));
            Assert.That(bannerFiles(store), Does.Contain(used));
        }

        [Test]
        public void TestFileBeingReadIsDeletedOnceReleased()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var profile = store.CreateProfile("Locked");

            string file = store.ImportBannerFile(profile.Id, writePng(storage, "locked.png", 100, 100));

            // Cancelled while the picture is still being loaded: Windows refuses to delete an open file.
            using (File.OpenRead(store.BannerStorage.GetFullPath(file)))
                store.DiscardBannerFile(file);

            Assert.That(() => bannerFiles(store), Does.Not.Contain(file).After(5000, 100));
        }

        [Test]
        public void TestReplacingAndRemovingDeleteOldFile()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var profile = store.CreateProfile("Replace");

            string first = store.ImportBannerFile(profile.Id, writePng(storage, "first.png", 100, 100));
            store.SetBanner(profile.Id, new LocalProfileBanner { File = first });

            string second = store.ImportBannerFile(profile.Id, writePng(storage, "second.png", 100, 100));
            store.SetBanner(profile.Id, new LocalProfileBanner { File = second });

            Assert.That(bannerFiles(store), Does.Not.Contain(first));
            Assert.That(bannerFiles(store), Does.Contain(second));

            store.SetBanner(profile.Id, null);
            Assert.That(store.GetProfile(profile.Id)?.Banner, Is.Null);
            Assert.That(bannerFiles(store), Is.Empty);
        }

        [Test]
        public void TestFileUsedByAnotherProfileIsKept()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var first = store.CreateProfile("Shared A");
            var second = store.CreateProfile("Shared B");

            string file = store.ImportBannerFile(first.Id, writePng(storage, "shared.png", 100, 100));
            store.SetBanner(first.Id, new LocalProfileBanner { File = file });
            store.SetBanner(second.Id, new LocalProfileBanner { File = file });

            store.SetBanner(first.Id, null);
            Assert.That(bannerFiles(store), Does.Contain(file));

            store.SetBanner(second.Id, null);
            Assert.That(bannerFiles(store), Is.Empty);
        }

        [Test]
        public void TestDeleteProfileRemovesItsBanner()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var doomed = store.CreateProfile("Doomed");
            var kept = store.CreateProfile("Kept");

            string own = store.ImportBannerFile(doomed.Id, writePng(storage, "own.png", 100, 100));
            store.SetBanner(doomed.Id, new LocalProfileBanner { File = own });

            string shared = store.ImportBannerFile(kept.Id, writePng(storage, "shared.png", 100, 100));
            store.SetBanner(kept.Id, new LocalProfileBanner { File = shared });
            store.SetBanner(doomed.Id, new LocalProfileBanner { File = shared });
            store.SetBanner(doomed.Id, new LocalProfileBanner { File = own });

            store.DeleteProfile(doomed.Id);
            Assert.That(bannerFiles(store), Does.Not.Contain(own));
            Assert.That(bannerFiles(store), Does.Contain(shared));

            store.DeleteProfile(kept.Id);
            Assert.That(bannerFiles(store), Is.Empty);
        }

        [Test]
        public void TestCloneKeepsBannerAndCopiesIt()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var profile = store.CreateProfile("Clone");

            string file = store.ImportBannerFile(profile.Id, writePng(storage, "clone.png", 100, 100));
            store.SetBanner(profile.Id, new LocalProfileBanner { File = file, X = 0.3f, Y = 0.6f, Zoom = 3 });

            var copy = store.GetProfile(profile.Id)!.Clone();
            Assert.That(copy.Banner, Is.Not.Null);
            Assert.That(copy.Banner, Is.Not.SameAs(store.GetProfile(profile.Id)!.Banner));
            Assert.That(copy.Banner!.File, Is.EqualTo(file));
            Assert.That(copy.Banner.Zoom, Is.EqualTo(3f).Within(tolerance));

            copy.Banner.X = 0.9f;
            Assert.That(store.GetProfile(profile.Id)!.Banner!.X, Is.EqualTo(0.3f).Within(tolerance));
        }

        [Test]
        public void TestFramingValuesAreClamped()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);
            var profile = store.CreateProfile("Clamp");

            store.SetBanner(profile.Id, new LocalProfileBanner { X = -1, Y = 3, Zoom = 10 });
            var banner = store.GetProfile(profile.Id)!.Banner!;
            Assert.That(banner.X, Is.EqualTo(0f).Within(tolerance));
            Assert.That(banner.Y, Is.EqualTo(1f).Within(tolerance));
            Assert.That(banner.Zoom, Is.EqualTo(LocalBannerFraming.MAX_ZOOM).Within(tolerance));

            store.SetBanner(profile.Id, new LocalProfileBanner { X = 0.4f, Y = 0.4f, Zoom = 0.2f });
            Assert.That(store.GetProfile(profile.Id)!.Banner!.Zoom, Is.EqualTo(1f).Within(tolerance));

            store.SetBanner(profile.Id, new LocalProfileBanner { X = float.NaN, Y = float.PositiveInfinity, Zoom = float.NaN });
            banner = store.GetProfile(profile.Id)!.Banner!;
            Assert.That(banner.X, Is.EqualTo(0.5f).Within(tolerance));
            Assert.That(banner.Y, Is.EqualTo(0.5f).Within(tolerance));
            Assert.That(banner.Zoom, Is.EqualTo(1f).Within(tolerance));
        }

        [Test]
        public void TestBannerForMissingProfileDeletesNewFile()
        {
            using var storage = new TemporaryNativeStorage(nameof(RitsuLocalBannerTest));
            var store = new LocalProfileStore(storage);

            string file = store.ImportBannerFile(Guid.NewGuid(), writePng(storage, "orphan.png", 100, 100));
            store.SetBanner(Guid.NewGuid(), new LocalProfileBanner { File = file });

            Assert.That(bannerFiles(store), Is.Empty);
        }

        [Test]
        public void TestLayoutNeverLeavesAnEmptyEdge()
        {
            var areas = new[] { new Vector2(1000, 250), new Vector2(1600, 250), new Vector2(250, 250) };
            var images = new[] { new Vector2(1920, 1080), new Vector2(600, 1600), new Vector2(8, 6) };
            float[] zooms = { 1, 4 };
            float[] focals = { 0, 0.5f, 1 };

            foreach (var area in areas)
            {
                foreach (var image in images)
                {
                    foreach (float zoom in zooms)
                    {
                        foreach (float x in focals)
                        {
                            foreach (float y in focals)
                            {
                                var (position, size) = LocalBannerFraming.Layout(area, image, x, y, zoom);
                                string context = $"area {area}, image {image}, zoom {zoom}, x {x}, y {y}";

                                Assert.That(position.X, Is.LessThanOrEqualTo(tolerance), context);
                                Assert.That(position.Y, Is.LessThanOrEqualTo(tolerance), context);
                                Assert.That(position.X + size.X, Is.GreaterThanOrEqualTo(area.X - tolerance), context);
                                Assert.That(position.Y + size.Y, Is.GreaterThanOrEqualTo(area.Y - tolerance), context);
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void TestLayoutAnchorsFocalPoint()
        {
            // 1920x1080 in a 1000x250 area at zoom 1: width-filled, 562.5 high.
            var (position, size) = LocalBannerFraming.Layout(new Vector2(1000, 250), new Vector2(1920, 1080), 0.5f, 0.5f, 1);
            Assert.That(size.X, Is.EqualTo(1000).Within(tolerance));
            Assert.That(size.Y, Is.EqualTo(562.5f).Within(tolerance));
            Assert.That(position.X, Is.EqualTo(0).Within(tolerance));
            Assert.That(position.Y, Is.EqualTo(-156.25f).Within(tolerance));

            // The left edge of the picture at x = 0 sits at the left edge of the area.
            (position, _) = LocalBannerFraming.Layout(new Vector2(1000, 250), new Vector2(1920, 1080), 0, 0.5f, 2);
            Assert.That(position.X, Is.EqualTo(0).Within(tolerance));
        }

        [Test]
        public void TestLayoutZeroSizeReturnsArea()
        {
            var area = new Vector2(1000, 250);

            var (position, size) = LocalBannerFraming.Layout(area, Vector2.Zero, 0.5f, 0.5f, 1);
            Assert.That(position, Is.EqualTo(Vector2.Zero));
            Assert.That(size, Is.EqualTo(area));

            (position, size) = LocalBannerFraming.Layout(Vector2.Zero, new Vector2(1920, 1080), 0.5f, 0.5f, 1);
            Assert.That(position, Is.EqualTo(Vector2.Zero));
            Assert.That(size, Is.EqualTo(Vector2.Zero));
        }

        [Test]
        public void TestDragMovesFocalPointOppositeToDelta()
        {
            var area = new Vector2(1000, 250);
            var image = new Vector2(1920, 1080);

            // Zoom 2: the picture is 2000 wide, so horizontal movement is free. Dragging right moves the focal point left.
            var (x, _) = LocalBannerFraming.Drag(area, image, 0.5f, 0.5f, 2, new Vector2(100, 0));
            Assert.That(x, Is.EqualTo(0.45f).Within(tolerance));

            // Zoom 1: the picture is 562.5 high, so dragging up moves the focal point down.
            var (_, y) = LocalBannerFraming.Drag(area, image, 0.5f, 0.5f, 1, new Vector2(0, -100));
            Assert.That(y, Is.EqualTo(0.5f + 100f / 562.5f).Within(tolerance));
        }

        [Test]
        public void TestDragIsClampedAndRespondsImmediatelyAfterwards()
        {
            var area = new Vector2(1000, 250);
            var image = new Vector2(1920, 1080);

            // Range where the picture is not clamped at zoom 2: 0.25 to 0.75 horizontally.
            var (x, _) = LocalBannerFraming.Drag(area, image, 0.5f, 0.5f, 2, new Vector2(-10000, 0));
            Assert.That(x, Is.EqualTo(0.75f).Within(tolerance));

            // Dragging back moves at once, without a dead zone.
            (x, _) = LocalBannerFraming.Drag(area, image, x, 0.5f, 2, new Vector2(100, 0));
            Assert.That(x, Is.EqualTo(0.7f).Within(tolerance));

            // The picture at the clamped point fills the area exactly.
            var (position, size) = LocalBannerFraming.Layout(area, image, 0.75f, 0.5f, 2);
            Assert.That(position.X + size.X, Is.EqualTo(area.X).Within(tolerance));
        }

        private static FileInfo writePng(TemporaryNativeStorage storage, string name, int width, int height)
        {
            string path = storage.GetFullPath(name);

            using (var image = new SixLabors.ImageSharp.Image<Rgba32>(width, height))
                image.SaveAsPng(path);

            return new FileInfo(path);
        }

        private static string[] bannerFiles(LocalProfileStore store)
        {
            string directory = store.BannerStorage.GetFullPath(string.Empty);

            return Directory.Exists(directory)
                ? Directory.GetFiles(directory).Select(Path.GetFileName).Select(name => name!).ToArray()
                : Array.Empty<string>();
        }
    }
}
