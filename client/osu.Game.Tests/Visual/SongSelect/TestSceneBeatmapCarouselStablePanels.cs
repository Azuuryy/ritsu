// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Graphics.Carousel;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osu.Game.Screens.Select.Stable;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneBeatmapCarouselStablePanels : BeatmapCarouselTestScene
    {
        [SetUpSteps]
        public void SetUpSteps()
        {
            RemoveAllBeatmaps();
            CreateCarousel();
        }

        private void useStable() => AddStep("stable panels", () => Carousel.PanelStyle = RitsuListStyle.Stable);

        private StableCarouselPanel[] stablePanels() => Carousel.ChildrenOfType<StableCarouselPanel>().Where(p => p.Item?.IsVisible == true)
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
