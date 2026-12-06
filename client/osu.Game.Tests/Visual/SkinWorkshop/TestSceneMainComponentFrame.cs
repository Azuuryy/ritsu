// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Testing;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>Ritsu: a screen's own components driven by the frames of an interface (Interface Workshop, part 1a).</summary>
    public partial class TestSceneMainComponentFrame : OsuTestScene
    {
        private Host host = null!;
        private Container frames = null!;
        private Box lazerBox = null!;
        private Box stableBox = null!;
        private RitsuMainComponentSlot search = null!;
        private RitsuMainComponentSlot list = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create host", () =>
            {
                Child = host = new Host
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        search = new RitsuMainComponentSlot(RitsuSongSelectComponents.SEARCH),
                        list = new RitsuMainComponentSlot(RitsuSongSelectComponents.BEATMAP_LIST),
                    },
                };

                // The two versions of the search live in different places, as on Song Select.
                host.Add(search.Add(RitsuComponentVersion.Lazer, lazerBox = new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.Red })
                               .With(p =>
                               {
                                   p.Position = new Vector2(100, 50);
                                   p.Size = new Vector2(200, 40);
                               }));
                host.Add(search.Add(RitsuComponentVersion.Stable, stableBox = new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.Blue })
                               .With(p =>
                               {
                                   p.Position = new Vector2(150, 300);
                                   p.Size = new Vector2(120, 60);
                               }));
                host.Add(list.Add(RitsuComponentVersion.Lazer, new Box { RelativeSizeAxes = Axes.Both })
                             .With(p =>
                             {
                                 p.Position = new Vector2(400, 50);
                                 p.Size = new Vector2(100, 300);
                             }));
                host.Add(frames = new Container { RelativeSizeAxes = Axes.Both });
            });
        }

        private RitsuMainComponent frame = null!;

        private void addFrame(string id, RitsuComponentVersion version)
        {
            AddStep($"add {id} frame", () => frames.Add(frame = RitsuMainComponent.For(id, version)));
            AddUntilStep("frame loaded", () => frame.IsLoaded);
        }

        private static void assertNear(RectangleF actual, RectangleF expected)
        {
            Assert.That(actual.X, Is.EqualTo(expected.X).Within(1));
            Assert.That(actual.Y, Is.EqualTo(expected.Y).Within(1));
            Assert.That(actual.Width, Is.EqualTo(expected.Width).Within(1));
            Assert.That(actual.Height, Is.EqualTo(expected.Height).Within(1));
        }

        [Test]
        public void NewFrameTakesItsSlotsPlace()
        {
            addFrame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer);
            AddAssert("frame covers the slot", () =>
            {
                assertNear(frame.ScreenSpaceDrawQuad.AABBFloat, search.DefaultScreenBounds);
                return true;
            });
        }

        [Test]
        public void MovingTheFrameMovesTheSlot()
        {
            addFrame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer);
            RectangleF before = default;
            AddStep("move frame 100 px right", () =>
            {
                before = lazerBox.ScreenSpaceDrawQuad.AABBFloat;
                frame.X += frames.ToLocalSpace(new Vector2(100, 0)).X - frames.ToLocalSpace(Vector2.Zero).X;
            });
            AddUntilStep("content moved 100 px", () => Precision(lazerBox.ScreenSpaceDrawQuad.AABBFloat.X - before.X, 100));
            AddAssert("part itself did not move", () => Precision(search.PartOf(RitsuComponentVersion.Lazer)!.ScreenSpaceDrawQuad.AABBFloat.X, before.X));
        }

        [Test]
        public void ScalingTheFrameScalesTheSlot()
        {
            addFrame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer);
            float width = 0;
            AddStep("scale frame 2x", () =>
            {
                width = lazerBox.ScreenSpaceDrawQuad.AABBFloat.Width;
                frame.Scale = new Vector2(2);
            });
            AddUntilStep("content twice as wide", () => Precision(lazerBox.ScreenSpaceDrawQuad.AABBFloat.Width, width * 2));
        }

        [Test]
        public void FrameChoosesTheVersion()
        {
            addFrame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Stable);
            AddUntilStep("stable shown", () => search.PartOf(RitsuComponentVersion.Stable)!.Alpha == 1 && !search.PartOf(RitsuComponentVersion.Lazer)!.IsPresent);
            AddAssert("slot version is stable", () => search.Version.Value == RitsuComponentVersion.Stable);
        }

        [Test]
        public void UnofferedVersionFallsBack()
        {
            addFrame(RitsuSongSelectComponents.BEATMAP_LIST, RitsuComponentVersion.Stable);
            AddAssert("list stays lazer", () => list.Version.Value == RitsuComponentVersion.Lazer);
        }

        [Test]
        public void RemovingTheFrameReleasesTheSlot()
        {
            addFrame(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Stable);
            AddStep("move frame", () => frame.X += 80);
            AddUntilStep("content moved", () => !Precision(stableBox.ScreenSpaceDrawQuad.AABBFloat.X, search.PartOf(RitsuComponentVersion.Stable)!.ScreenSpaceDrawQuad.AABBFloat.X));
            AddStep("remove frame", () => frames.Remove(frame, true));
            AddUntilStep("content back in place", () => Precision(stableBox.ScreenSpaceDrawQuad.AABBFloat.X, search.PartOf(RitsuComponentVersion.Stable)!.ScreenSpaceDrawQuad.AABBFloat.X));
            AddAssert("default version back", () => search.Version.Value == RitsuComponentVersion.Lazer);
        }

        [Test]
        public void FrameWithoutHostDrawsNothing()
        {
            AddStep("frame outside any host", () => Child = frame = RitsuMainComponent.For(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer));
            AddUntilStep("loaded", () => frame.IsLoaded);
            AddAssert("drives nothing", () => frame.Slot == null && frame.ChildrenOfType<Drawable>().Count() == 1);
        }

        [Test]
        public void DuplicateFrameIsSkipped()
        {
            AddAssert("one frame per component", () =>
            {
                var version = new RitsuInterfaceVersion { Name = "Twice" };
                var layer = new RitsuInterfaceLayer { Name = RitsuInterfaceVersion.FIRST_LAYER_NAME };
                layer.Add(new SerialisedDrawableInfo(RitsuMainComponent.For(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer)), false);
                layer.Add(new SerialisedDrawableInfo(RitsuMainComponent.For(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Stable)), false);
                version.Layers.Add(layer);

                var built = RitsuInterfaceLayouts.Build(version.Layers, false).OfType<RitsuMainComponent>().ToList();
                return built.Count == 1 && built[0].Version.Value == RitsuComponentVersion.Lazer;
            });
        }

        [Test]
        public void HiddenFrameOwnsItsComponentBeforeAVisibleDuplicate()
        {
            AddAssert("the visible duplicate is skipped", () =>
            {
                var hidden = new RitsuInterfaceLayer { Hidden = true };
                var visible = new RitsuInterfaceLayer();
                hidden.Add(new SerialisedDrawableInfo(RitsuMainComponent.For(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer)), false);
                visible.Add(new SerialisedDrawableInfo(RitsuMainComponent.For(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Stable)), false);

                return RitsuInterfaceLayouts.Build(new List<RitsuInterfaceLayer> { hidden, visible }, false).OfType<RitsuMainComponent>().Count();
            }, () => Is.Zero);
        }

        [Test]
        public void FrameIsNotAGenericComponent()
        {
            AddAssert("not listed", () => !SerialisedDrawableInfo.GetAllAvailableDrawables().Contains(typeof(RitsuMainComponent)));
            AddAssert("not pasted into a skin", () => !osu.Game.Overlays.SkinEditor.SkinEditor.Pastable(
                new[] { new SerialisedDrawableInfo(RitsuMainComponent.For(RitsuSongSelectComponents.SEARCH, RitsuComponentVersion.Lazer)) }, false).Any());
        }

        private static bool Precision(float a, float b) => System.Math.Abs(a - b) < 1;

        [Cached(typeof(IRitsuMainComponentHost))]
        private partial class Host : Container, IRitsuMainComponentHost
        {
            public RitsuMainComponentSlot? SlotFor(string id) => Children.OfType<RitsuMainComponentSlot>().FirstOrDefault(s => s.ID == id);
        }
    }
}
