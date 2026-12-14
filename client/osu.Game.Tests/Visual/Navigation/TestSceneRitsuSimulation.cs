// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Commands;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterface;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Ranking.Expanded;
using osu.Game.Tests.Visual;

namespace osu.Game.Tests.Visual.Navigation
{
    [TestFixture]
    public partial class TestSceneRitsuSimulation : ScreenTestScene
    {
        [Resolved]
        private OsuConfigManager configuration { get; set; } = null!;

        [Test]
        public void TestEditablePerfectScoreFollowsSelectedRuleset()
        {
            RitsuSimulationScreen screen = null!;
            string perfectAccuracy = 1d.ToString("P2");

            AddStep("open simulation in osu!", () =>
            {
                Ruleset.Value = new OsuRuleset().RulesetInfo;
                LoadScreen(screen = new RitsuSimulationScreen(CreateWorkingBeatmap(Ruleset.Value)));
            });
            AddUntilStep("start with a perfect score", () => field("Target accuracy")?.PlaceholderText.ToString() == perfectAccuracy && field("100") != null);

            AddUntilStep("targets share a row above the judgements", () =>
                Math.Abs(field("Target accuracy")!.ScreenSpaceDrawQuad.Centre.Y - field("Maximum combo")!.ScreenSpaceDrawQuad.Centre.Y) < 1
                && Math.Abs(field("100")!.ScreenSpaceDrawQuad.Centre.Y - field("Miss")!.ScreenSpaceDrawQuad.Centre.Y) < 1
                && field("Target accuracy")!.ScreenSpaceDrawQuad.Centre.Y < field("Miss")!.ScreenSpaceDrawQuad.Centre.Y);

            AddStep("enter a miss", () => field("Miss")!.Text = "1");
            AddUntilStep("accuracy updates from the edited judgement", () =>
                field("Target accuracy") is { } accuracy && accuracy.PlaceholderText.ToString() != perfectAccuracy);

            AddStep("reset to perfect with F2", () => InputManager.Key(osuTK.Input.Key.F2));
            AddUntilStep("restore the perfect score", () => field("Target accuracy")?.PlaceholderText.ToString() == perfectAccuracy);
            AddStep("open mods with F1", () => InputManager.Key(osuTK.Input.Key.F1));
            AddUntilStep("mod picker shown", () => screen.ChildrenOfType<osu.Game.Overlays.Mods.UserModSelectOverlay>().Single().State.Value == osu.Framework.Graphics.Containers.Visibility.Visible);
            AddStep("close mods with F1", () => InputManager.Key(osuTK.Input.Key.F1));
            AddUntilStep("mod picker hidden", () => screen.ChildrenOfType<osu.Game.Overlays.Mods.UserModSelectOverlay>().Single().State.Value == osu.Framework.Graphics.Containers.Visibility.Hidden);

            AddStep("change the selected ruleset to taiko", () => Ruleset.Value = new TaikoRuleset().RulesetInfo);
            AddUntilStep("judgements follow the selected ruleset", () => field("Ok") != null && field("100") == null);

            OsuTextBox? field(string name) => screen.ChildrenOfType<OsuTextBox>().SingleOrDefault(input => input.Name == name);
        }

        [TestCase(ResultsScreenStyle.Default)]
        [TestCase(ResultsScreenStyle.V2)]
        [TestCase(ResultsScreenStyle.Legacy)]
        public void TestSimulationFromScoreRestoresOriginalJudgements(ResultsScreenStyle style)
        {
            SoloResultsScreen results = null!;
            RitsuSimulationScreen? screen = null;
            ScoreInfo source = null!;
            AddStep("open results for an existing score", () =>
            {
                var ruleset = new OsuRuleset().RulesetInfo;
                Ruleset.Value = ruleset;
                var working = Beatmap.Value = CreateWorkingBeatmap(ruleset);
                configuration.SetValue(OsuSetting.ToriiStableResults, style == ResultsScreenStyle.Legacy);
                configuration.SetValue(OsuSetting.UseV2ResultsScreen, style == ResultsScreenStyle.V2);
                source = new ScoreInfo(working.BeatmapInfo, ruleset)
                {
                    Accuracy = 0.9,
                    MaxCombo = 1,
                    Statistics = new Dictionary<HitResult, int> { [HitResult.Ok] = 1 },
                };
                LoadScreen(results = new SoloResultsScreen(source));
            });
            AddUntilStep("results are ready", () => results.IsCurrentScreen() && results.IsLoaded);
            AddStep("press the results simulation action", () =>
            {
                if (style == ResultsScreenStyle.Legacy)
                    results.ChildrenOfType<LegacyRankingOverlay>().Single().ChildrenOfType<GrayButton>().Single(button => button.Name == "Simulate score").TriggerClick();
                else if (style == ResultsScreenStyle.Default)
                    results.ChildrenOfType<GrayButton>().First(button => button.Name == "Simulate score").TriggerClick();
                else
                    results.ChildrenOfType<osu.Game.Screens.Footer.ScreenFooterButton>().Single(button => button.Name == "Simulate score").TriggerClick();
            });
            AddUntilStep("the simulation opens from results", () => (screen = Stack.CurrentScreen as RitsuSimulationScreen) != null);
            AddUntilStep("show the original judgements", () => field("100")?.Text == "1");
            AddAssert("use the selected results presentation", () =>
                screen!.ChildrenOfType<ExpandedPanelMiddleContent>().Any() == (style == ResultsScreenStyle.Default));
            AddAssert("use the stable skin panel in Legacy", () =>
                screen!.ChildrenOfType<LegacyRankingPanel>().Any() == (style == ResultsScreenStyle.Legacy));
            AddStep("focus an input with Tab", () => InputManager.Key(osuTK.Input.Key.Tab));
            AddAssert("keyboard focus moves to an editable field", () => InputManager.FocusedDrawable is OsuTextBox);
            AddStep("edit the draft", () => field("100")!.Text = "0");
            AddUntilStep("recalculate the edited score", () => field("Target accuracy")?.PlaceholderText.ToString() == 1d.ToString("P2"));
            AddAssert("the source score is unchanged", () => source.Statistics[HitResult.Ok] == 1 && source.Accuracy == 0.9);
            AddStep("set a lower PP target", () => field("Target PP")!.Text = "0");
            AddUntilStep("the target lowers the simulated accuracy", () =>
                field("50") is { Text: var text } && int.TryParse(text, out int count) && count > 0);
            AddStep("reset to the original score", () => InputManager.Key(osuTK.Input.Key.F2));
            AddUntilStep("restore the original accuracy and judgements", () =>
                field("100")?.Text == "1" && field("Target accuracy")?.PlaceholderText.ToString() == 0.9d.ToString("P2"));
            AddStep("return to results", () => InputManager.Key(osuTK.Input.Key.Escape));
            AddUntilStep("restore the selected score", () => results.IsCurrentScreen() && ReferenceEquals(results.SelectedScore.Value, source));

            OsuTextBox? field(string name) => screen?.ChildrenOfType<OsuTextBox>().SingleOrDefault(input => input.Name == name);
        }
    }
}
