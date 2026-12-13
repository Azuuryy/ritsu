// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osu.Game.Graphics.Carousel;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays;
using osu.Game.Screens.Select;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestScenePanelMenus : OsuTestScene
    {
        [Cached]
        private readonly OverlayColourProvider colours = new OverlayColourProvider(OverlayColourScheme.Aquamarine);

        private PanelBeatmapSet panel = null!;

        [SetUpSteps]
        public void SetUpSteps() => AddStep("show a set panel", () => Child = panel = new PanelBeatmapSet
        {
            Item = new CarouselItem(new GroupedBeatmapSet(null, TestResources.CreateTestBeatmapSetInfo())),
        });

        [Test]
        public void SetMenu()
        {
            AddUntilStep("panel loaded", () => panel.IsLoaded);
            AddAssert("a closed set can be expanded", () => texts().First(), () => Is.EqualTo("Expand"));
            AddAssert("and deleted", () => panel.ContextMenuItems!.OfType<OsuMenuItem>().Last().Type, () => Is.EqualTo(MenuItemType.Destructive));
            AddStep("open the set", () => panel.Expanded.Value = true);
            AddAssert("an open set is not expanded again", () => texts(), () => Does.Not.Contain("Expand"));
        }

        private string[] texts() => panel.ContextMenuItems!.OfType<OsuMenuItem>().Where(i => i is not OsuMenuItemSpacer).Select(i => i.Text.Value.ToString()).ToArray();
    }
}
