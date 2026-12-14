// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.IO;
using System.Text;
using Moq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Testing;
using osu.Game.Audio;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Visual;

namespace osu.Game.Tests.Skins
{
    [TestFixture]
    public class RitsuResultsLayoutStoreTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage("ritsu-results-layout-store");

        [TearDown]
        public void TearDown() => storage.Dispose();

        [Test]
        public void TestResultsLayoutRoundTrips()
        {
            var sets = new RitsuInterfaceSetStore(storage);
            var results = new RitsuInterfaceStore(sets, RitsuInterfaceScreen.Results);
            var version = layout(RitsuComponentVersion.Stable);

            string id = results.Save(version);
            sets.ActiveID = id;

            var reopened = new RitsuInterfaceSetStore(storage);
            var saved = reopened.Active.ResultsLayout!;

            Assert.That(saved.StartingPoint, Is.EqualTo(RitsuComponentVersion.Stable));
            Assert.That(JsonConvert.SerializeObject(saved.Layers), Is.EqualTo(JsonConvert.SerializeObject(version.Layers)));
            Assert.That(reopened.Active.PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Lazer));
        }

        [Test]
        public void TestOldSetHasNoResultsLayout()
        {
            var folder = storage.GetStorageForDirectory("ritsu/interfaces/sets");

            using (var writer = new StreamWriter(folder.GetStream("old.json", FileAccess.Write, FileMode.Create)))
                writer.Write("""{"FormatVersion":1,"ID":"old","Name":"Old","PlayMenuStart":1,"Results":2}""");

            var sets = new RitsuInterfaceSetStore(storage);
            var old = sets.Get("old")!;

            Assert.That(old.ResultsLayout, Is.Null);
            Assert.That(old.PlayMenuStart, Is.EqualTo(RitsuComponentVersion.Stable));
            Assert.That(JsonConvert.SerializeObject(old), Does.Not.Contain("ResultsLayout"));
        }

        [Test]
        public void TestCopyKeepsBothLayouts()
        {
            var original = new RitsuInterfaceSet { PlayMenu = layout(RitsuComponentVersion.Lazer), ResultsLayout = layout(RitsuComponentVersion.Stable) };

            var copy = original.Copy("Copy");

            Assert.That(copy.PlayMenu, Is.Not.SameAs(original.PlayMenu));
            Assert.That(copy.ResultsLayout, Is.Not.SameAs(original.ResultsLayout));
            Assert.That(copy.PlayMenu!.StartingPoint, Is.EqualTo(RitsuComponentVersion.Lazer));
            Assert.That(copy.ResultsLayout!.StartingPoint, Is.EqualTo(RitsuComponentVersion.Stable));
            Assert.That(copy.PlayMenu.Layers[0], Is.Not.SameAs(original.PlayMenu.Layers[0]));
            Assert.That(copy.ResultsLayout.Layers[0], Is.Not.SameAs(original.ResultsLayout.Layers[0]));
            Assert.That(copy.ResultsLayout.Layers[0].Elements, Has.Count.EqualTo(1));
        }

        private static RitsuInterfaceVersion layout(RitsuComponentVersion start)
        {
            var layer = new RitsuInterfaceLayer { Name = "Main" };
            layer.Add(RitsuMainComponent.For("results.rank", start).CreateSerialisedInfo(), false);
            return new RitsuInterfaceVersion { Name = "Layout", StartingPoint = start, Layers = { layer } };
        }
    }

    [HeadlessTest]
    public partial class RitsuResultsLayoutStoreSkinTest : OsuTestScene
    {
        [Test]
        public void TestSkinResultsLayoutIsNeverRead()
        {
            var resources = new Mock<IResourceStore<byte[]>>();
            resources.Setup(r => r.Get("Results.json")).Returns(Encoding.UTF8.GetBytes("[]"));

            TestSkin skin = null!;
            SkinnableContainer zone = null!;
            var lookup = new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.Results);

            AddStep("load skin and Results container", () =>
            {
                skin = new TestSkin(resources.Object);
                Child = new SkinProvidingContainer(skin) { Child = zone = new SkinnableContainer(lookup) };
            });
            AddUntilStep("Results container loaded", () => zone.ComponentsLoaded);
            AddAssert("skin file was never read", () =>
            {
                resources.Verify(r => r.Get("Results.json"), Times.Never);
                return !skin.LayoutInfos.ContainsKey(GlobalSkinnableContainers.Results);
            });
            AddAssert("no skin fallback and no components", () => skin.ResultsLookups == 0 && zone.Components.Count == 0);
        }

        private class TestSkin : Skin
        {
            public int ResultsLookups { get; private set; }

            public TestSkin(IResourceStore<byte[]> resources)
                : base(new SkinInfo(), null, resources)
            {
            }

            public override Drawable? GetDrawableComponent(ISkinComponentLookup lookup)
            {
                if ((lookup is UserSkinComponentLookup user ? user.Component : lookup) is GlobalSkinnableContainerLookup
                    { Lookup: GlobalSkinnableContainers.Results })
                {
                    ResultsLookups++;
                    return new Container { Child = RitsuMainComponent.For("results.rank", RitsuComponentVersion.Lazer) };
                }

                return base.GetDrawableComponent(lookup);
            }

            public override ISample? GetSample(ISampleInfo sampleInfo) => null;

            public override IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup) => null;

            public override Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT) => null;
        }
    }
}
