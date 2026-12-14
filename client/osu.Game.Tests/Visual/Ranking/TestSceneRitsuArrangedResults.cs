// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking.Arranged;
using osu.Game.Screens.Ranking.Expanded;
using osu.Game.Screens.Ranking.Expanded.Accuracy;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.Ranking
{
    [HeadlessTest]
    public partial class TestSceneRitsuArrangedResults : OsuTestScene
    {
        private RitsuArrangedResults view = null!;
        private Bindable<ScoreInfo> score = null!;

        [Test]
        public void TestLazerBlocksHaveASlot()
        {
            show();
            AddAssert("one Lazer part for every Lazer block", () =>
            {
                var ids = RitsuResultsBlocks.All.Where(id => id != RitsuResultsBlocks.PERFECT);
                return view.Slots.Keys.ToHashSet().SetEquals(ids) && ids.All(id => part(id) != null);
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

        private string displayedScore() => ((SpriteText)part(RitsuResultsBlocks.SCORE).ChildrenOfType<TotalScoreCounter>().Single().DrawableCount).Text.ToString();

        private double accuracy() => part(RitsuResultsBlocks.RANK).ChildrenOfType<AccuracyCircle>().Single()
                                                                .ChildrenOfType<CircularProgress>().Single(d => d.Name == "Accuracy circle").Progress;

        private RitsuSlotPart part(string id) => view.Slots[id].PartOf(RitsuComponentVersion.Lazer)!;

        private void show() => AddStep("show arranged Lazer results", () =>
        {
            var first = TestResources.CreateTestScoreInfo();
            first.Accuracy = 0.92;
            first.Rank = ScoreRank.A;
            first.HitEvents = [];
            score = new Bindable<ScoreInfo>(first);
            Child = view = new RitsuArrangedResults(RitsuComponentVersion.Lazer, score, Array.Empty<ScoreInfo>());
        });
    }
}
