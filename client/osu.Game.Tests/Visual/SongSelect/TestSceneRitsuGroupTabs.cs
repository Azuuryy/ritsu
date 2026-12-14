// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osuTK;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneRitsuGroupTabs : OsuManualInputManagerTestScene
    {
        private LegacyGroupTabs tabs = null!;
        private DrawSizePreservingFillContainer screen = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("show the tabs in the stable space", () => Child = screen = new DrawSizePreservingFillContainer
            {
                TargetDrawSize = new Vector2(1366, 768),
                Child = tabs = new LegacyGroupTabs { Position = LegacyGroupTabs.POSITION, Current = { Value = GroupMode.Difficulty } },
            });
            AddUntilStep("loaded", () => tabs.IsLoaded);
        }

        // From the screen's top, over the whole right part of the header.
        [TestCase(1360, 5, GroupMode.None)]
        [TestCase(735, 75, GroupMode.Collections)]
        [TestCase(1000, 10, GroupMode.Artist)]
        [TestCase(1000, 100, GroupMode.Artist)]
        public void TestTabsAnswerOverTheHeader(float x, float y, GroupMode expected)
        {
            AddStep("click there", () =>
            {
                InputManager.MoveMouseTo(tabs.Parent!.ToScreenSpace(new Vector2(x, y)));
                InputManager.Click(osuTK.Input.MouseButton.Left);
            });
            AddAssert("that tab is chosen", () => tabs.Current.Value, () => Is.EqualTo(expected));
        }
    }
}
