// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Select;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRitsuStableResultsToolbar : OsuGameTestScene
    {
        [Test]
        public void TestToolbarStaysClosedFromTheStablePlayMenu()
        {
            SoloSongSelect songSelect = null!;
            SoloResultsScreen results = null!;
            int opened = 0;

            AddStep("choose the Stable set", () => Game.Dependencies.Get<RitsuInterfaceSetSync>().StableSwitch.Value = true);
            AddStep("open Song Select", () => Game.ScreenStack.Push(songSelect = new SoloSongSelect()));
            AddUntilStep("Song Select is current", () => songSelect.IsCurrentScreen() && songSelect.IsLoaded);
            AddUntilStep("its set removes the toolbar", () => Game.Toolbar.RemovedByInterface && Game.Toolbar.State.Value == Visibility.Hidden);
            AddStep("open results", () =>
            {
                Game.Toolbar.State.BindValueChanged(state => opened += state.NewValue == Visibility.Visible ? 1 : 0);
                songSelect.Push(results = new SoloResultsScreen(TestResources.CreateTestScoreInfo()));
            });
            AddUntilStep("results are current", () => results.IsCurrentScreen());
            AddWaitStep("let the details settle", 10);
            AddAssert("the toolbar never opened", () => opened, () => Is.Zero);
        }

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
