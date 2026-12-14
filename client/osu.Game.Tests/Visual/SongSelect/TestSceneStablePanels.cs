// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Testing;
using osu.Game.Audio;
using osu.Game.Beatmaps;
using osu.Game.Graphics.Carousel;
using osu.Game.Graphics.Sprites;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Stable;
using osu.Game.Skinning;
using osu.Game.Tests.Resources;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneStablePanels : OsuManualInputManagerTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        private BeatmapSetInfo set = null!;
        private StablePanelSet setPanel = null!;
        private StablePanelBeatmap difficultyPanel = null!;

        private void show(bool argon)
        {
            AddStep("show panels", () =>
            {
                set = TestResources.CreateTestBeatmapSetInfo(3);
                set.Beatmaps[0].StarRating = 5.5;

                Child = new SkinProvidingContainer(argon ? new ArgonSkin(skins) : skins.DefaultClassicSkin)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new FillFlowContainer
                    {
                        Position = new Vector2(100),
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Children = new Drawable[]
                        {
                            setPanel = new StablePanelSet { Item = new CarouselItem(new GroupedBeatmapSet(null, set)) },
                            difficultyPanel = new StablePanelBeatmap { Item = new CarouselItem(new GroupedBeatmap(null, set.Beatmaps[0])) },
                        }
                    }
                };
            });

            AddUntilStep("loaded", () => setPanel.IsLoaded && difficultyPanel.IsLoaded);

            // Panels not taken from a pool are not prepared for use by one.
            AddStep("prepare", () =>
            {
                setPanel.Prepare();
                difficultyPanel.Prepare();
            });
            AddWaitStep("settle", 3);
        }

        private string[] texts(StableCarouselPanel panel) => panel.ChildrenOfType<OsuSpriteText>().Select(t => t.Text.ToString()).ToArray();

        [Test]
        public void PanelsShowTheirBeatmap()
        {
            show(false);

            AddAssert("the set's title and mapper", () => texts(setPanel).Any(t => t.Contains(set.Metadata.Title, StringComparison.Ordinal))
                                                          && texts(setPanel).Any(t => t.EndsWith($"// {set.Metadata.Author.Username}", StringComparison.Ordinal)));
            AddAssert("the difficulty's name", () => texts(difficultyPanel), () => Does.Contain(set.Beatmaps[0].DifficultyName));
        }

        [Test]
        public void TintFollowsState()
        {
            show(false);

            AddAssert("a set not played is pink", () => (Color4)setPanel.Background.Colour, () => Is.EqualTo(StableCarouselPanel.NOT_PLAYED));
            AddAssert("a difficulty is blue", () => (Color4)difficultyPanel.Background.Colour, () => Is.EqualTo(StableCarouselPanel.OF_OPEN_SET));
            AddStep("play it", () => set.Beatmaps[1].LastPlayed = DateTimeOffset.Now);
            AddAssert("a closed set rests to the right", () => setPanel.BodyX, () => Is.EqualTo(StableCarouselPanel.REST_OFFSET + StableCarouselPanel.CLOSED_OFFSET));
            AddStep("open the set", () => setPanel.Expanded.Value = true);
            AddUntilStep("the open set comes back to the arc", () => setPanel.BodyX, () => Is.EqualTo(StableCarouselPanel.REST_OFFSET).Within(0.5f));
            AddAssert("a played set is orange", () => (Color4)setPanel.Background.Colour, () => Is.EqualTo(StableCarouselPanel.PLAYED));
            AddStep("select the difficulty", () => difficultyPanel.Selected.Value = true);
            AddAssert("the selected panel is white", () => (Color4)difficultyPanel.Background.Colour, () => Is.EqualTo(Color4.White));
            AddAssert("with the active text colour", () => (Color4)difficultyPanel.ChildrenOfType<OsuSpriteText>().First().Colour, () => Is.EqualTo(Color4.Black));
            AddAssert("and stays where it rests", () => difficultyPanel.BodyX, () => Is.EqualTo(StableCarouselPanel.REST_OFFSET));
            AddStep("point at it", () => InputManager.MoveMouseTo(difficultyPanel.Body));
            AddUntilStep("selected, it comes out further still", () => difficultyPanel.BodyX,
                () => Is.EqualTo(StableCarouselPanel.REST_OFFSET + StableCarouselPanel.HOVERED_OFFSET).Within(0.5f));
            AddStep("unselect it", () => difficultyPanel.Selected.Value = false);
            AddUntilStep("it sticks out to the left", () => difficultyPanel.BodyX,
                () => Is.EqualTo(StableCarouselPanel.REST_OFFSET + StableCarouselPanel.HOVERED_OFFSET).Within(0.5f));
            AddAssert("the whole image slid with it", () => difficultyPanel.Background.Child.DrawWidth, () => Is.EqualTo(StableCarouselPanel.WIDTH));
        }

        [Test]
        public void PanelLetGoBeforeItsFirstFrameIsSkipped()
        {
            StablePanelGroup group = null!;

            AddStep("show a group", () => Child = group = new StablePanelGroup());
            AddUntilStep("loaded", () => group.IsLoaded);
            AddStep("prepare it without an item", () => group.Prepare());
            AddAssert("nothing broke", () => group.Item, () => Is.Null);
        }

        [Test]
        public void SkinWithoutImagesUsesClassic()
        {
            show(true);

            AddAssert("panels are drawn", () => new StableCarouselPanel[] { setPanel, difficultyPanel }.All(p => p.Background.ChildrenOfType<Sprite>().Any(s => s.Texture != null)));
        }

        [Test]
        public void SkinImageDrawsThePanels()
        {
            Texture image = null!;

            AddStep("a skin with its own panel image", () => image = renderer.WhitePixel);
            AddStep("show a set", () => Child = new SkinProvidingContainer(new PanelSkin(image))
            {
                RelativeSizeAxes = Axes.Both,
                Child = setPanel = new StablePanelSet { Item = new CarouselItem(new GroupedBeatmapSet(null, TestResources.CreateTestBeatmapSetInfo())) },
            });
            AddUntilStep("loaded", () => setPanel.IsLoaded);
            AddAssert("it draws the panel", () => setPanel.Background.ChildrenOfType<Sprite>().Single().Texture, () => Is.SameAs(image));
        }

        private class PanelSkin : ISkin
        {
            private readonly Texture image;

            public PanelSkin(Texture image)
            {
                this.image = image;
            }

            public Drawable? GetDrawableComponent(ISkinComponentLookup lookup) => null;

            public Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT) => componentName == "menu-button-background" ? image : null;

            public ISample? GetSample(ISampleInfo sampleInfo) => null;

            public IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup)
                where TLookup : notnull
                where TValue : notnull => null;
        }

        [Test]
        public void StarRowMatchesRating()
        {
            show(false);

            AddUntilStep("ten places", () => difficultyPanel.Stars.Count, () => Is.EqualTo(10));
            AddAssert("six filled", () => difficultyPanel.Stars.Children.Count(s => s.Alpha == 1), () => Is.EqualTo(6));
            AddAssert("the sixth half size", () => difficultyPanel.Stars.Children[5].ChildrenOfType<Sprite>().Single().Scale.X, () => Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void SetMenuIsTheLazerOne()
        {
            show(false);

            AddUntilStep("the menu has what it needs", () => setPanel.ChildrenOfType<RitsuSetPanelMenu>().SingleOrDefault()?.IsLoaded == true);
            AddAssert("a closed set can be expanded and deleted", () => setPanel.ContextMenuItems!.Length, () => Is.GreaterThanOrEqualTo(2));
        }
    }
}
