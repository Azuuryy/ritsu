// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics.Carousel;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osu.Game.Screens.Select.Stable;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneBeatmapCarouselStablePanels : BeatmapCarouselTestScene
    {
        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        private void useMovement(RitsuStableListMovement movement)
            => AddStep($"{movement} movement", () => config.SetValue(OsuSetting.RitsuStableListMovement, movement));

        // How far right the panel nearest the middle of the list and the one furthest from it are.
        private (float middle, float edge) offsets()
        {
            float centre = Carousel.ScreenSpaceDrawQuad.Centre.Y;
            var byDistance = stablePanels().Where(p => Carousel.ScreenSpaceDrawQuad.AABBFloat.Contains(Carousel.ScreenSpaceDrawQuad.Centre.X, p.ScreenSpaceDrawQuad.Centre.Y))
                                           .OrderBy(p => System.Math.Abs(p.ScreenSpaceDrawQuad.Centre.Y - centre)).ToArray();
            return (byDistance.First().X, byDistance.Last().X);
        }

        [Test]
        public void StableStyleCurvesFromTheMiddle()
        {
            useStable();
            AddBeatmaps(30, 1);
            WaitForDrawablePanels();
            AddStep("scroll into the list", () => Scroll.ScrollTo(500, false));

            AddUntilStep("the middle is on the left", () => offsets().middle, () => Is.LessThan(15));
            AddAssert("an edge is further right", () => offsets().edge, () => Is.GreaterThan(30));
        }

        [Test]
        public void MovementSettingAppliesLive()
        {
            useStable();
            AddBeatmaps(30, 1);
            WaitForDrawablePanels();
            BeatmapInfo selected = null!;
            AddStep("select a difficulty", () => Carousel.CurrentBeatmap = selected = BeatmapSets[15].Beatmaps[0]);
            AddWaitStep("let it settle", 30);

            useMovement(RitsuStableListMovement.Stable);
            AddUntilStep("the list glides longer", () => Carousel.ScrollDecay, () => Is.EqualTo(0.006));
            AddAssert("still selected", () => Carousel.CurrentBeatmap, () => Is.EqualTo(selected));

            double before = 0;
            AddStep("scroll with the wheel", () =>
            {
                before = Scroll.Current;
                InputManager.MoveMouseTo(Carousel);
                InputManager.ScrollVerticalBy(-3);
            });
            AddUntilStep("the list scrolled", () => Scroll.Current, () => Is.GreaterThan(before + 20));
        }

        [Test]
        public void LazerListIgnoresTheMovement()
        {
            useMovement(RitsuStableListMovement.Stable);
            AddBeatmaps(10, 3);
            WaitForDrawablePanels();

            AddAssert("lazer's scroll", () => Carousel.ScrollDecay, () => Is.EqualTo(0.01));
            useStable();
            AddAssert("stable's scroll", () => Carousel.ScrollDecay, () => Is.EqualTo(0.006));
        }

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("lazer movement", () => config.SetValue(OsuSetting.RitsuStableListMovement, RitsuStableListMovement.Lazer));
            RemoveAllBeatmaps();
            CreateCarousel();
        }

        private void useStable() => AddStep("stable panels", () => Carousel.PanelStyle = RitsuListStyle.Stable);

        private StableCarouselPanel[] stablePanels() => Carousel.ChildrenOfType<StableCarouselPanel>().Where(p => p.Item?.IsVisible == true && !(p is StablePanelSet && p.Expanded.Value))
                                                                .OrderBy(p => p.Item!.CarouselYPosition).ToArray();

        [Test]
        public void StableStyleDrawsStablePanels()
        {
            useStable();
            AddBeatmaps(10, 3);
            WaitForDrawablePanels();

            AddUntilStep("stable panels are shown", () => stablePanels().Length, () => Is.GreaterThan(3));
            AddAssert("and no lazer panel", () => Carousel.ChildrenOfType<Panel>().Any(p => p.Alpha > 0 && p.Item != null), () => Is.False);
            AddUntilStep("they are a pitch apart", () => stablePanels().Zip(stablePanels().Skip(1), (a, b) => b.Item!.CarouselYPosition - a.Item!.CarouselYPosition).Distinct().ToArray(),
                () => Is.EqualTo(new double[] { StableCarouselPanel.PITCH }));
        }

        [Test]
        public void OthersMakeRoomForTheSelectedPanel()
        {
            useStable();
            AddBeatmaps(10, 3);
            WaitForDrawablePanels();
            AddStep("select a difficulty", () => Carousel.CurrentBeatmap = BeatmapSets[5].Beatmaps[1]);
            AddStep("point away", () => InputManager.MoveMouseTo(Carousel.ScreenSpaceDrawQuad.TopLeft - new Vector2(20)));

            AddUntilStep("the one above moves up", () => neighbour(-1).Body.Y, () => Is.EqualTo(-StableCarouselPanel.SPREAD).Within(0.5f));
            AddUntilStep("the one below moves down", () => neighbour(1).Body.Y, () => Is.EqualTo(StableCarouselPanel.SPREAD).Within(0.5f));
            AddAssert("itself stays", () => neighbour(0).Body.Y, () => Is.EqualTo(0).Within(0.5f));

            AddStep("point at it", () => InputManager.MoveMouseTo(neighbour(0).Body.ScreenSpaceDrawQuad.TopLeft + new Vector2(150, 40)));
            AddUntilStep("they move twice as far", () => neighbour(1).Body.Y, () => Is.EqualTo(2 * StableCarouselPanel.SPREAD).Within(0.5f));
        }

        private StableCarouselPanel neighbour(int step)
        {
            var panels = stablePanels();
            return panels[System.Array.FindIndex(panels, p => p.Selected.Value) + step];
        }

        [Test]
        public void ScrollbarKeepsToTheShownList()
        {
            useStable();
            AddAssert("below the header", () => Carousel.ScrollbarPadding.top, () => Is.EqualTo(Screens.Select.SongSelect.LEGACY_LIST_TOP + 5));
            AddAssert("above the footer", () => Carousel.ScrollbarPadding.bottom, () => Is.EqualTo(101));
            AddStep("lazer panels", () => Carousel.PanelStyle = RitsuListStyle.Lazer);
            AddAssert("lazer's again", () => Carousel.ScrollbarPadding.bottom, () => Is.EqualTo(70));
        }

        [Test]
        public void StylesKeepSelection()
        {
            AddBeatmaps(10, 3);
            WaitForDrawablePanels();
            BeatmapInfo selected = null!;
            AddStep("select a difficulty", () =>
            {
                selected = BeatmapSets[6].Beatmaps[1];
                Carousel.CurrentBeatmap = selected;
            });

            useStable();
            WaitForFiltering();
            AddAssert("still selected", () => Carousel.CurrentBeatmap, () => Is.EqualTo(selected));
            AddUntilStep("and on screen", () => stablePanels().Count(p => p.Selected.Value), () => Is.EqualTo(1));

            AddStep("lazer panels", () => Carousel.PanelStyle = RitsuListStyle.Lazer);
            WaitForFiltering();
            AddAssert("still selected", () => Carousel.CurrentBeatmap, () => Is.EqualTo(selected));
            AddUntilStep("and on screen", () => Carousel.ChildrenOfType<Panel>().Count(p => p.Item != null && p.Selected.Value), () => Is.EqualTo(1));
        }

        [Test]
        public void ClickAndKeyboardSelect()
        {
            useStable();
            AddBeatmaps(10, 3);
            WaitForDrawablePanels();

            AddUntilStep("panels shown", () => stablePanels().Length, () => Is.GreaterThan(3));
            AddWaitStep("let them settle", 10);
            AddStep("click a set", () =>
            {
                InputManager.MoveMouseTo(stablePanels().OfType<StablePanelSet>().ElementAt(1));
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("its difficulties are shown", () => stablePanels().OfType<StablePanelBeatmap>().Count(), () => Is.EqualTo(3));
            CheckHasSelection();

            SelectNextPanel();
            Select();
            AddUntilStep("the next difficulty is selected", () => Carousel.CurrentBeatmap, () => Is.EqualTo(Carousel.CurrentBeatmap!.BeatmapSet!.Beatmaps[1]));
        }

        [Test]
        public void GroupsOpenAndClose()
        {
            useStable();
            AddBeatmaps(10, 3);
            WaitForDrawablePanels();
            SortAndGroupBy(SortMode.Title, GroupMode.Title);
            AddUntilStep("group panels are stable", () => Carousel.ChildrenOfType<StablePanelGroup>().Count(), () => Is.GreaterThan(0));

            AddWaitStep("let them settle", 10);
            AddStep("open a group", () =>
            {
                InputManager.MoveMouseTo(stablePanels().OfType<StablePanelGroup>().First());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("its sets are shown", () => stablePanels().OfType<StablePanelSet>().Any());
        }

        [Test]
        public void LazerStyleIsUnchanged()
        {
            AddBeatmaps(10, 3);
            WaitForDrawablePanels();

            AddAssert("no stable panel", () => Carousel.ChildrenOfType<StableCarouselPanel>().Any(), () => Is.False);
        }
    }
}
