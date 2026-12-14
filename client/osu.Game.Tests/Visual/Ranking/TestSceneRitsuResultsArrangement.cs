// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Rooms;
using osu.Game.Online;
using osu.Game.Rulesets.Mods;
using osu.Framework.Graphics.Shapes;
using osu.Game.Scoring;
using osu.Game.Screens;
using osu.Game.Screens.OnlinePlay.Playlists;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Ranking.Contracted;
using osu.Game.Screens.Ranking.Expanded.Accuracy;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.Ranking.Expanded;
using osu.Framework.Graphics.Containers;
using osu.Game.Screens.Ranking.Arranged;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Resources;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Ranking
{
    [HeadlessTest]
    public partial class TestSceneRitsuResultsArrangement : ScreenTestScene
    {
        [Resolved]
        private RitsuInterfaceLayoutSet interfaces { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Cached(typeof(Player))]
        private readonly Player player = new TestPlayer();

        [Cached(typeof(LocalUserStatisticsProvider))]
        private readonly Online.TestSceneUserPanel.TestUserStatisticsProvider statisticsProvider = new Online.TestSceneUserPanel.TestUserStatisticsProvider();

        private ResultsScreen screen = null!;

        [Test]
        public void TestNoLayoutKeepsTheScreen()
        {
            show();
            AddAssert("original score card is present", () => screen.ChildrenOfType<ScorePanelList>().Single().IsPresent);
            AddAssert("no arrangement", () => screen.Arranged, () => Is.Null);
        }

        [Test]
        public void TestLayoutShowsBlocksWhereSaved()
        {
            var frame = RitsuMainComponent.For(RitsuResultsBlocks.TITLE, RitsuComponentVersion.Lazer);
            frame.FollowsDefault.Value = false;
            frame.Position = new Vector2(70, 55);
            show(layoutWith(frame));
            AddUntilStep("saved position drives the title", () =>
            {
                var view = screen.Arranged;
                if (view?.Slots[RitsuResultsBlocks.TITLE].PartOf(RitsuComponentVersion.Lazer)?.Held is not { IsLoaded: true } title)
                    return false;

                return Vector2.Distance(view.Zone.ToLocalSpace(title.ScreenSpaceDrawQuad.TopLeft), frame.Position) < 0.1f;
            });
            AddUntilStep("original score card is hidden", () => !screen.StockContent.IsPresent);
        }

        [Test]
        public void TestNoModsLeavesNoEmptyPanel()
        {
            show(layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.MODS, RitsuComponentVersion.Lazer)));
            AddUntilStep("the block is laid out", () => screen.Arranged?.Slots[RitsuResultsBlocks.MODS].Driver != null);
            AddStep("select a score without mods", () =>
            {
                var score = TestResources.CreateTestScoreInfo(screen.Score!.BeatmapInfo);
                score.Mods = Array.Empty<Mod>();
                screen.SelectedScore.Value = score;
            });
            AddStep("show the same score in the view", () => screen.Arranged!.Show(screen.SelectedScore.Value!));
            AddUntilStep("no panel is drawn", () => !screen.Arranged!.Slots[RitsuResultsBlocks.MODS].PartOf(RitsuComponentVersion.Lazer)!.ChildrenOfType<Box>().Any());
        }

        [Test]
        public void TestSwitchingToStableWhileOpenShowsTheStableRanking()
        {
            show();
            AddAssert("no stable ranking", () => !screen.ChildrenOfType<LegacyRankingOverlay>().Any());
            switchTo(null, ResultsScreenStyle.Legacy);
            AddUntilStep("the stable ranking is shown", () => screen.ChildrenOfType<LegacyRankingOverlay>().SingleOrDefault()?.ChildrenOfType<StableResultsPieces>().Any() == true);
        }

        [Test]
        public void TestSwitchingToStableAfterTheApplauseDoesNotReplayIt()
        {
            PoolableSkinnableSample[] applause() => screen.ChildrenOfType<PoolableSkinnableSample>()
                                                          .Where(s => ReferenceEquals(s.Parent, screen)).ToArray();

            PoolableSkinnableSample first = null!;

            show();
            AddStep("play the applause", () => screen.PlayApplause(ScoreRank.A));
            AddUntilStep("it plays", () => applause().Length == 1);
            AddStep("remember it", () => first = applause().Single());
            switchTo(null, ResultsScreenStyle.Legacy);
            AddUntilStep("the stable ranking is shown", () => screen.ChildrenOfType<LegacyRankingOverlay>().Any());
            AddWaitStep("let it run", 5);
            AddAssert("the applause was not played again", () => applause().SequenceEqual(new[] { first }));
            AddStep("play it again", () => screen.PlayApplause(ScoreRank.A));
            AddWaitStep("let it run", 5);
            AddAssert("only the new one is left", () => applause().Length == 1 && applause().Single() != first);
        }

        [Test]
        public void TestSwitchingFromStableWhileOpenRemovesTheStableRanking()
        {
            show(style: ResultsScreenStyle.Legacy);
            AddUntilStep("the stable ranking is shown", () => screen.ChildrenOfType<LegacyRankingOverlay>().Any());
            AddWaitStep("let the details settle", 5);
            switchTo(null, ResultsScreenStyle.V2);
            AddUntilStep("Modern V2 is on screen", () => !screen.ChildrenOfType<LegacyRankingOverlay>().Any()
                && screen.ChildrenOfType<V2ResultsPanel>().SingleOrDefault()?.IsPresent == true);
            switchTo(null, ResultsScreenStyle.Default);
            AddUntilStep("the score card is on screen", () => screen.ChildrenOfType<ScorePanelList>().Single().IsPresent
                && screen.ChildrenOfType<ScorePanel>().Any(panel => panel.IsPresent));
            AddAssert("the statistics are closed", () => screen.DetailsVisibility, () => Is.EqualTo(Visibility.Hidden));
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("Escape leaves", () => !screen.IsCurrentScreen());
        }

        [Test]
        public void TestSwitchingSetsWhileOpenAppliesTheLayout()
        {
            show();
            switchTo(layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.TITLE, RitsuComponentVersion.Lazer)), ResultsScreenStyle.Default);
            AddUntilStep("the blocks are shown", () => screen.Arranged?.IsLoaded == true);
            AddUntilStep("the score card is hidden", () => !screen.StockContent.IsPresent);
            switchTo(null, ResultsScreenStyle.Default);
            AddUntilStep("the blocks are gone", () => screen.Arranged == null && !screen.ChildrenOfType<RitsuArrangedResults>().Any());
            AddUntilStep("the score card is back", () => screen.ChildrenOfType<ScorePanel>().Any(panel => panel.IsPresent));
        }

        [Test]
        public void TestUnknownBlockIsIgnored()
        {
            show(layoutWith(RitsuMainComponent.For("results.unknown", RitsuComponentVersion.Lazer),
                            RitsuMainComponent.For(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Lazer)));
            AddUntilStep("known block is laid out", () => screen.Arranged?.Slots[RitsuResultsBlocks.SCORE].Driver != null);
            AddAssert("unknown block has no slot", () => !screen.Arranged!.Slots.ContainsKey("results.unknown"));
        }

        [Test]
        public void TestOtherScoresSelectTheScoreForResultsActions()
        {
            show(layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.TITLE, RitsuComponentVersion.Lazer)), otherScores: true);
            AddUntilStep("other scores are displayed", () => scoreCards().Length == 2);
            AddStep("select the fetched score", () =>
            {
                GC.Collect();
                InputManager.MoveMouseTo(scoreCards()[1].ScreenSpaceDrawQuad.Centre);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("the results actions use the fetched score", () => screen.SelectedScore.Value?.User.Username == "Other player");

            ContractedPanelMiddleContent[] scoreCards() => screen.Arranged?.Slots[RitsuResultsBlocks.OTHER_SCORES]
                                                                 .PartOf(RitsuComponentVersion.Lazer)?.ChildrenOfType<ContractedPanelMiddleContent>().ToArray()
                                                         ?? Array.Empty<ContractedPanelMiddleContent>();
        }

        [TestCase(ResultsScreenStyle.Default, RitsuComponentVersion.Stable)]
        [TestCase(ResultsScreenStyle.Legacy, RitsuComponentVersion.Lazer)]
        public void TestOtherStyleIgnoresLayout(ResultsScreenStyle style, RitsuComponentVersion start)
        {
            var layout = layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.TITLE, RitsuComponentVersion.Lazer));
            layout.StartingPoint = start;
            show(layout, style);
            AddAssert("layout is ignored", () => screen.Arranged, () => Is.Null);
        }

        [Test]
        public void TestStableLayoutShowsStableBlocks()
        {
            show(stableLayout(), ResultsScreenStyle.Legacy);
            AddUntilStep("the stable blocks are shown", () => screen.Arranged?.Slots[RitsuResultsBlocks.SCORE] is { Version.Value: RitsuComponentVersion.Stable }
                                                              && screen.Arranged.ChildrenOfType<StableResultsPieces>().Any());
            AddAssert("in place of the unarranged ranking", () => !screen.ChildrenOfType<LegacyRankingOverlay>().Any());
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("Escape leaves", () => !screen.IsCurrentScreen());
        }

        [Test]
        public void TestLeavingTheStableArrangementShowsTheScoreCard()
        {
            show(stableLayout(), ResultsScreenStyle.Legacy);
            AddUntilStep("the blocks are shown", () => screen.Arranged?.IsLoaded == true);
            switchTo(null, ResultsScreenStyle.Default);
            AddUntilStep("the blocks are gone", () => screen.Arranged == null && !screen.ChildrenOfType<RitsuArrangedResults>().Any());
            AddUntilStep("the score card is back", () => screen.ChildrenOfType<ScorePanel>().Any(panel => panel.IsPresent));
        }

        [Test]
        public void TestLazerBlockInAStableArrangement()
        {
            var layout = layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Lazer));
            layout.StartingPoint = RitsuComponentVersion.Stable;
            show(layout, ResultsScreenStyle.Legacy);
            AddUntilStep("the score block is lazer's", () => screen.Arranged?.Slots[RitsuResultsBlocks.SCORE] is { Driver: not null, Version.Value: RitsuComponentVersion.Lazer });
            AddAssert("the rank block is stable's", () => screen.Arranged!.Slots[RitsuResultsBlocks.RANK].Version.Value, () => Is.EqualTo(RitsuComponentVersion.Stable));
        }

        [TestCase(RitsuResultsBlocks.PERFECT, RitsuComponentVersion.Stable, ResultsScreenStyle.Default)]
        [TestCase(RitsuResultsBlocks.OTHER_SCORES, RitsuComponentVersion.Lazer, ResultsScreenStyle.Legacy)]
        public void TestBlockWithoutTheStartingVersionIsKept(string id, RitsuComponentVersion version, ResultsScreenStyle style)
        {
            var layout = layoutWith(RitsuMainComponent.For(id, version));
            layout.StartingPoint = style == ResultsScreenStyle.Legacy ? RitsuComponentVersion.Stable : RitsuComponentVersion.Lazer;
            show(layout, style);
            AddUntilStep("the block is laid out", () => screen.Arranged?.Slots[id].Driver != null);
        }

        [Test]
        public void TestG0v0LayoutShowsItsBlocks()
        {
            show(g0v0Layout(), ResultsScreenStyle.V2);
            AddUntilStep("the g0v0 blocks are shown", () => screen.Arranged?.Slots[RitsuResultsBlocks.SCORE] is { Version.Value: RitsuComponentVersion.G0v0 }
                                                            && blockPanel(RitsuResultsBlocks.SCORE) is { IsLoaded: true, IsPresent: true });
            AddAssert("each panel draws its block alone", () => blockPanel(RitsuResultsBlocks.SCORE)!.ChildrenOfType<AccuracyCircle>().Count() == 0
                                                                 && blockPanel(RitsuResultsBlocks.RANK)!.ChildrenOfType<AccuracyCircle>().Count() == 1
                                                                 && !blockPanel(RitsuResultsBlocks.RANK)!.ChildrenOfType<TotalScoreCounter>().Any());
            AddAssert("in place of the Modern V2 screen", () => !screen.StockContent.IsPresent);
            AddUntilStep("the blocks have an outline", () => new[] { RitsuResultsBlocks.TITLE, RitsuResultsBlocks.SCORE, RitsuResultsBlocks.RANK, RitsuResultsBlocks.PLAYER,
                    RitsuResultsBlocks.BUTTONS, RitsuResultsBlocks.BACK }
                .All(id => screen.Arranged!.Slots[id].DefaultScreenBounds is { Width: > 10, Height: > 10 }));
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("Escape leaves", () => !screen.IsCurrentScreen());
        }

        [Test]
        public void TestG0v0DetailsOpenOverTheRank()
        {
            show(g0v0Layout(), ResultsScreenStyle.V2);
            AddUntilStep("the blocks are shown", () => screen.Arranged?.IsLoaded == true && blockPanel(RitsuResultsBlocks.RANK)?.IsLoaded == true);
            AddAssert("no details", () => !screen.Arranged!.Slots[RitsuResultsBlocks.GRAPH].ShownByDefault.Value);
            AddStep("click the circle", () =>
            {
                InputManager.MoveMouseTo(blockPanel(RitsuResultsBlocks.RANK)!.ChildrenOfType<AccuracyCircle>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("the details are open", () => screen.Arranged!.Slots[RitsuResultsBlocks.GRAPH].ShownByDefault.Value
                                                       && !screen.Arranged.Slots[RitsuResultsBlocks.RANK].ShownByDefault.Value);
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("the details close", () => !screen.Arranged!.Slots[RitsuResultsBlocks.GRAPH].ShownByDefault.Value
                                                    && screen.Arranged.Slots[RitsuResultsBlocks.RANK].ShownByDefault.Value);
            AddAssert("the screen stays", () => screen.IsCurrentScreen());
        }

        [Test]
        public void TestG0v0PlayerPicksAnotherScore()
        {
            show(g0v0Layout(), ResultsScreenStyle.V2, otherScores: true);
            AddUntilStep("the blocks are shown", () => blockPanel(RitsuResultsBlocks.PLAYER)?.IsLoaded == true);
            AddStep("open the list from the buttons", () => screen.Arranged!.ToggleLeaderboard());
            AddUntilStep("the list opens", () => screen.Arranged!.ChildrenOfType<V2ResultsScoreButton>().Single().LeaderboardVisible.Value);
            AddStep("select the other score", () => screen.Arranged!.Show(screen.GetOverviewScores().First()));
            AddUntilStep("the blocks show it", () => blockPanel(RitsuResultsBlocks.PLAYER)?.IsLoaded == true);
        }

        [Test]
        public void TestG0v0BlockInALazerArrangement()
        {
            var layout = layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.SCORE, RitsuComponentVersion.G0v0));
            show(layout);
            AddUntilStep("the score block is g0v0's", () => screen.Arranged?.Slots[RitsuResultsBlocks.SCORE] is { Driver: not null, Version.Value: RitsuComponentVersion.G0v0 }
                                                            && blockPanel(RitsuResultsBlocks.SCORE) is { IsLoaded: true, IsPresent: true });
            AddAssert("the rank block is lazer's", () => screen.Arranged!.Slots[RitsuResultsBlocks.RANK].Version.Value, () => Is.EqualTo(RitsuComponentVersion.Lazer));
        }

        private V2ResultsPanel? blockPanel(string id)
            => (screen.Arranged?.Slots[id].DrawableOf(RitsuComponentVersion.G0v0) as G0v0ResultsBlock)?.Panel;

        private static RitsuInterfaceVersion g0v0Layout()
        {
            var layout = layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.TITLE, RitsuComponentVersion.G0v0));
            layout.StartingPoint = RitsuComponentVersion.G0v0;
            return layout;
        }

        [Test]
        public void TestOwnScoreKeepsTheOnlineRankingPage()
        {
            show(stableLayout(), ResultsScreenStyle.Legacy, ownScore: true);
            AddUntilStep("the second page is there", () => screen.Arranged?.ChildrenOfType<LegacyOnlineRanking>().Any() == true);
        }

        private static RitsuInterfaceVersion stableLayout()
        {
            var layout = layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.TITLE, RitsuComponentVersion.Stable));
            layout.StartingPoint = RitsuComponentVersion.Stable;
            return layout;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestV2AndPlaylistIgnoreLayout(bool v2)
        {
            show(layoutWith(RitsuMainComponent.For(RitsuResultsBlocks.TITLE, RitsuComponentVersion.Lazer)),
                v2 ? ResultsScreenStyle.V2 : ResultsScreenStyle.Default, playlist: !v2);
            AddAssert("layout is ignored", () => screen.Arranged, () => Is.Null);
        }

        [Test]
        public void TestEscapeLeavesWithBackHidden()
        {
            showHidden(RitsuResultsBlocks.BACK);
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("left results", () => !screen.IsCurrentScreen());
        }

        [Test]
        public void TestRetryHotkeyWithButtonsHidden()
        {
            bool confirmed = false;
            showHidden(RitsuResultsBlocks.BUTTONS);
            AddStep("observe retry confirmation", () => screen.ChildrenOfType<HotkeyRetryOverlay>().Single().Action = () => confirmed = true);
            AddStep("hold quick retry", () => InputManager.PressKey(Key.Tilde));
            AddUntilStep("the retry overlay confirms", () => confirmed);
            AddStep("release quick retry", () => InputManager.ReleaseKey(Key.Tilde));
        }

        protected override void BackButtonPressed()
        {
            if (Stack.CurrentScreen is OsuScreen current && current.OnBackButton())
                return;

            base.BackButtonPressed();
        }

        private void showHidden(string id)
        {
            var frame = RitsuMainComponent.For(id, RitsuComponentVersion.Lazer);
            frame.Opacity.Value = 0;
            show(layoutWith(frame));
            AddUntilStep("frame hides the block", () =>
                screen.Arranged?.Slots[id].Driver is RitsuMainComponent driver && driver.Opacity.Value == 0
                && driver.Slot?.PartOf(RitsuComponentVersion.Lazer)?.Children.Single().Alpha == 0);
        }

        private void switchTo(RitsuInterfaceVersion? layout, ResultsScreenStyle style) => AddStep($"switch to {style}{(layout == null ? "" : " with a layout")}", () => select(layout, style));

        private void select(RitsuInterfaceVersion? layout, ResultsScreenStyle style)
        {
            var sets = interfaces.Results.Store.Sets;
            sets.ActiveID = sets.Edit(Guid.NewGuid().ToString(), set =>
            {
                set.Name = "Results test";
                set.Results = style;
                set.ResultsLayout = layout;
            });
            config.SetValue(OsuSetting.ToriiStableResults, style == ResultsScreenStyle.Legacy);
            config.SetValue(OsuSetting.UseV2ResultsScreen, style == ResultsScreenStyle.V2);
        }

        private void show(RitsuInterfaceVersion? layout = null, ResultsScreenStyle style = ResultsScreenStyle.Default, bool playlist = false, bool otherScores = false, bool ownScore = false)
        {
            AddStep("open results with the selected set", () =>
            {
                var sets = interfaces.Results.Store.Sets;
                sets.ActiveID = layout == null ? RitsuBuiltInSets.LAZER : sets.Edit(Guid.NewGuid().ToString(), set =>
                {
                    set.Name = "Results test";
                    set.Results = style;
                    set.ResultsLayout = layout;
                });
                config.SetValue(OsuSetting.UseV2ResultsScreen, style == ResultsScreenStyle.V2);
                config.SetValue(OsuSetting.ToriiStableResults, style == ResultsScreenStyle.Legacy);
                config.SetValue(OsuSetting.ToriiResultsNoticeSeen, true);

                var score = TestResources.CreateTestScoreInfo();
                score.PP = 200;
                if (ownScore)
                    score.User = API.LocalUser.Value;
                if (playlist)
                    score.OnlineID = -1;

                screen = playlist
                    ? new PlaylistItemScoreResultsScreen(score, 1, new PlaylistItem(score.BeatmapInfo!))
                    : new TestSoloResults(score, otherScores) { AllowRetry = true };

                LoadScreen(screen);
            });
            AddUntilStep("results are current", () => screen.IsCurrentScreen());
        }

        private static RitsuInterfaceVersion layoutWith(params RitsuMainComponent[] frames)
        {
            var layer = new RitsuInterfaceLayer { Name = RitsuInterfaceVersion.FIRST_LAYER_NAME };
            foreach (var frame in frames)
                layer.Add(frame.CreateSerialisedInfo(), false);

            return new RitsuInterfaceVersion { StartingPoint = RitsuComponentVersion.Lazer, Layers = { layer } };
        }

        private partial class TestSoloResults : SoloResultsScreen
        {
            private readonly bool otherScores;

            public TestSoloResults(ScoreInfo score, bool otherScores)
                : base(score)
            {
                this.otherScores = otherScores;
            }

            protected override Task<ScoreInfo[]> FetchScores()
            {
                if (!otherScores)
                    return Task.FromResult(Array.Empty<ScoreInfo>());

                var score = TestResources.CreateTestScoreInfo(Score!.BeatmapInfo);
                score.User = new APIUser { Username = "Other player" };
                score.PP = 180;
                return Task.FromResult(new[] { score });
            }
        }
    }
}
