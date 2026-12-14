// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Screens.Ranking;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRitsuStableResultsToolbar : OsuGameTestScene
    {
        [TestCase(true)]
        [TestCase(false)]
        public void TestToolbarOnEnteringResults(bool stable)
        {
            SoloResultsScreen results = null!;
            bool shownAtEntry = false;

            AddStep("choose the style", () => Game.LocalConfig.SetValue(OsuSetting.ToriiStableResults, stable));
            AddStep("open results", () =>
            {
                Game.ScreenStack.Push(results = new SoloResultsScreen(TestResources.CreateTestScoreInfo()));
                shownAtEntry = Game.Toolbar.State.Value == Visibility.Visible;
            });
            AddUntilStep("results are current", () => results.IsCurrentScreen());
            AddAssert("the toolbar was never opened for the stable ranking", () => shownAtEntry, () => Is.EqualTo(!stable));
            AddWaitStep("let the details settle", 5);
            AddAssert("toolbar state", () => Game.Toolbar.State.Value, () => Is.EqualTo(stable ? Visibility.Hidden : Visibility.Visible));
        }
    }
}
