// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osu.Game.Graphics.Containers;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.RankingV2.Legacy;
using osu.Game.Skinning;
using osu.Game.Screens.Ranking.Arranged;
using osu.Game.Screens.Ranking.Expanded;
using osu.Game.Screens.Ranking.Expanded.Accuracy;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Resources;
using osuTK;
using LegacyRankingPanel = osu.Game.Screens.RankingV2.Legacy.LegacyRankingPanel;

namespace osu.Game.Tests.Visual.Ranking
{
    [HeadlessTest]
    public partial class TestSceneRitsuArrangedResults : OsuTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private RitsuArrangedResults view = null!;
        private Bindable<ScoreInfo> score = null!;

        [Test]
        public void TestLazerBlocksHaveASlot()
        {
            show();
            AddAssert("one Lazer part for every Lazer block", () =>
            {
                var ids = RitsuResultsBlocks.All.Where(id => id is not (RitsuResultsBlocks.PERFECT or RitsuResultsBlocks.PLAYER));
                return view.Slots.Keys.ToHashSet().SetEquals(RitsuResultsBlocks.All) && ids.All(id => part(id) != null);
            });
        }

        [Test]
        public void TestDefaultPlacesAreOnScreen()
        {
            show();
            AddAssert("shown blocks have positive bounds within the view", () =>
            {
                var area = view.Zone.ScreenSpaceDrawQuad.AABBFloat;
                var shown = view.Slots.Values.Where(s => s.ShownByDefault.Value).ToArray();
                return shown.Length == 7 && shown.All(slot =>
                {
                    var bounds = slot.DefaultScreenBounds;
                    const float tolerance = 0.1f;
                    return bounds.Width > 0 && bounds.Height > 0
                           && bounds.Left >= area.Left - tolerance && bounds.Top >= area.Top - tolerance
                           && bounds.Right <= area.Right + tolerance && bounds.Bottom <= area.Bottom + tolerance;
                });
            });
        }

        [Test]
        public void TestGraphHiddenByDefaultInLazer()
        {
            show();
            AddAssert("the Lazer graph part starts hidden", () => part(RitsuResultsBlocks.GRAPH).Alpha, () => Is.Zero);
        }

        [Test]
        public void TestScoreChangeUpdatesBlocks()
        {
            show();
            AddAssert("initial score", () => displayedScore(), () => Is.EqualTo(284537L.ToString("N0", CultureInfo.CurrentCulture)));
            AddAssert("initial accuracy", () => accuracy(), () => Is.EqualTo(0.919).Within(0.00001));

            AddStep("select a different score", () =>
            {
                var other = TestResources.CreateTestScoreInfo(score.Value.BeatmapInfo);
                other.TotalScore = 712345;
                other.Accuracy = 0.77;
                other.Rank = ScoreRank.B;
                score.Value = other;
            });
            AddAssert("new total appears instantly", () => displayedScore(), () => Is.EqualTo(712345L.ToString("N0", CultureInfo.CurrentCulture)));
            AddAssert("the circle uses the new accuracy", () => accuracy(), () => Is.EqualTo(0.769).Within(0.00001));
        }

        [Test]
        public void TestScoreWithoutHitEvents()
        {
            show();
            AddStep("show the graph for a score with no hit events", () =>
            {
                Assert.That(score.Value.HitEvents, Is.Empty);
                view.Slots[RitsuResultsBlocks.GRAPH].ShownByDefault.Value = true;
            });
            AddUntilStep("graph block becomes visible", () => part(RitsuResultsBlocks.GRAPH).Alpha == 1);
            AddAssert("score remains drawable", () => displayedScore(), () => Is.EqualTo(284537L.ToString("N0", CultureInfo.CurrentCulture)));
        }

        [Test]
        public void TestStableStartShowsStableBlocks()
        {
            show(RitsuComponentVersion.Stable);
            AddAssert("every block but Other scores and Player has a stable version", () => RitsuResultsBlocks.All.Where(id => id is not (RitsuResultsBlocks.OTHER_SCORES or RitsuResultsBlocks.PLAYER))
                                                                                              .All(id => view.Slots[id].PartOf(RitsuComponentVersion.Stable) != null));
            AddAssert("Perfect has no lazer version", () => view.Slots[RitsuResultsBlocks.PERFECT].PartOf(RitsuComponentVersion.Lazer), () => Is.Null);
            AddAssert("Other scores and Player are hidden", () => !view.Slots[RitsuResultsBlocks.OTHER_SCORES].ShownByDefault.Value
                                                                  && !view.Slots[RitsuResultsBlocks.PLAYER].ShownByDefault.Value);
            AddAssert("the others show their stable version", () => view.Slots.Values.Where(s => s.ID is not (RitsuResultsBlocks.OTHER_SCORES or RitsuResultsBlocks.PLAYER))
                                                                        .All(s => s.ShownByDefault.Value && s.Version.Value == RitsuComponentVersion.Stable));
        }

        [Test]
        public void TestLazerStartKeepsStableVersionsAvailable()
        {
            show();
            AddAssert("a block offers all three", () => view.Slots[RitsuResultsBlocks.SCORE].Versions,
                () => Is.EqualTo(new[] { RitsuComponentVersion.Lazer, RitsuComponentVersion.Stable, RitsuComponentVersion.G0v0 }));
            AddAssert("Perfect is hidden", () => view.Slots[RitsuResultsBlocks.PERFECT].ShownByDefault.Value, () => Is.False);
        }

        [Test]
        public void TestStableBlocksSitWherePiecesDo()
        {
            StableResultsPieces reference = null!;

            show(RitsuComponentVersion.Stable);
            AddStep("draw the unarranged pieces beside it", () => Add(new DrawSizePreservingFillContainer
            {
                TargetDrawSize = new Vector2(1366, 768),
                Child = new SkinProvidingContainer(skins.DefaultClassicSkin)
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new SkinProvidingContainer(skins.CurrentSkin.Value)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = reference = new StableResultsPieces(score.Value, false),
                    },
                },
            }));
            AddUntilStep("both are loaded", () => reference.IsLoaded && part(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Stable).ChildrenOfType<LegacyRankingPanel>().Any());
            AddWaitStep("let them settle", 3);
            AddAssert("the panel is at its place", () => sameQuad<LegacyRankingPanel>(reference, RitsuResultsBlocks.SCORE));
            AddAssert("the grade is at its place", () => sameQuad<LegacyRankingGrade>(reference, RitsuResultsBlocks.RANK));
            AddAssert("the graph is at its place", () => sameQuad<LegacyRankingHealthGraph>(reference, RitsuResultsBlocks.GRAPH));
            AddAssert("the retry button is at its place", () => sameQuad<LegacyRankingRetryButton>(reference, RitsuResultsBlocks.BUTTONS));
            AddAssert("the outline covers the panel", () => view.Slots[RitsuResultsBlocks.SCORE].DefaultScreenBounds.Width > 0);
        }

        [Test]
        public void TestScoreChangeUpdatesStableBlocks()
        {
            LegacyRankingPanel first = null!;

            show(RitsuComponentVersion.Stable);
            AddUntilStep("panel drawn", () => part(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Stable).ChildrenOfType<LegacyRankingPanel>().Any());
            AddStep("remember it", () => first = part(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Stable).ChildrenOfType<LegacyRankingPanel>().Single());
            AddStep("select a different score", () => score.Value = TestResources.CreateTestScoreInfo(score.Value.BeatmapInfo));
            AddUntilStep("a new panel is drawn", () => part(RitsuResultsBlocks.SCORE, RitsuComponentVersion.Stable).ChildrenOfType<LegacyRankingPanel>().SingleOrDefault() is { } panel && panel != first);
        }

        [TestCase(ScoreRank.A, 0)]
        [TestCase(ScoreRank.D, 1)]
        public void TestEntranceLeavesTheApplauseToTheStableRank(ScoreRank rank, int expected)
        {
            int applause = 0;

            AddStep("enter a stable arrangement", () =>
            {
                applause = 0;
                var first = TestResources.CreateTestScoreInfo();
                first.Rank = rank;
                Child = view = new RitsuArrangedResults(RitsuComponentVersion.Stable, new Bindable<ScoreInfo>(first), Array.Empty<ScoreInfo>())
                {
                    Animate = true,
                    Applaud = () => applause++,
                };
            });
            AddUntilStep("the rank animates in", () => part(RitsuResultsBlocks.RANK, RitsuComponentVersion.Stable)
                                                        .ChildrenOfType<LegacyRankingGrade>().SingleOrDefault()?.ChildrenOfType<Sprite>().Any(s => s.Alpha < 1) == true);
            AddWaitStep("let it run", 5);
            AddAssert("applauded as needed", () => applause, () => Is.EqualTo(expected));
        }

        [Test]
        public void TestSecondPageIsReachedByScrolling()
        {
            AddStep("show a stable arrangement with a second page", () =>
            {
                var first = TestResources.CreateTestScoreInfo();
                Child = view = new RitsuArrangedResults(RitsuComponentVersion.Stable, new Bindable<ScoreInfo>(first), Array.Empty<ScoreInfo>())
                {
                    SecondPage = _ => new Box { RelativeSizeAxes = Axes.X, Height = 500 },
                };
            });
            AddUntilStep("loaded", () => view.ChildrenOfType<OsuScrollContainer>().Any(s => s.ScrollableExtent > 400));
            AddAssert("back leaves from the blocks", () => view.HandleBackScroll(), () => Is.False);
            AddStep("scroll down", () => view.ChildrenOfType<OsuScrollContainer>().First(s => s.ScrollableExtent > 400).ScrollToEnd(false));
            AddUntilStep("scrolled", () => view.ChildrenOfType<OsuScrollContainer>().First(s => s.ScrollableExtent > 400).Current > 400);
            AddAssert("back returns to the blocks first", () => view.HandleBackScroll(), () => Is.True);
        }

        private bool sameQuad<T>(Drawable reference, string id)
            where T : Drawable
        {
            var expected = reference.ChildrenOfType<T>().Single().ScreenSpaceDrawQuad.TopLeft;
            var actual = part(id, RitsuComponentVersion.Stable).ChildrenOfType<T>().Single().ScreenSpaceDrawQuad.TopLeft;
            return Vector2.Distance(expected, actual) < 1;
        }

        private RitsuSlotPart part(string id, RitsuComponentVersion version) => view.Slots[id].PartOf(version)!;

        private string displayedScore() => ((SpriteText)part(RitsuResultsBlocks.SCORE).ChildrenOfType<TotalScoreCounter>().Single().DrawableCount).Text.ToString();

        private double accuracy() => part(RitsuResultsBlocks.RANK).ChildrenOfType<AccuracyCircle>().Single()
                                                                .ChildrenOfType<CircularProgress>().Single(d => d.Name == "Accuracy circle").Progress;

        private RitsuSlotPart part(string id) => view.Slots[id].PartOf(RitsuComponentVersion.Lazer)!;

        private void show(RitsuComponentVersion start = RitsuComponentVersion.Lazer) => AddStep($"show arranged {start} results", () =>
        {
            var first = TestResources.CreateTestScoreInfo();
            first.Accuracy = 0.92;
            first.Rank = ScoreRank.A;
            first.HitEvents = [];
            score = new Bindable<ScoreInfo>(first);
            Child = view = new RitsuArrangedResults(start, score, Array.Empty<ScoreInfo>());
        });
    }
}
