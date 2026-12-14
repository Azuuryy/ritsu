// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Testing;
using osu.Game.Audio;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.RankingV2.Legacy;
using osu.Game.Skinning;
using osu.Game.Tests.Resources;
using osuTK;
using StablePanel = osu.Game.Screens.RankingV2.Legacy.LegacyRankingPanel;

namespace osu.Game.Tests.Visual.Ranking
{
    public partial class TestSceneRitsuStableResultsPieces : OsuTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private StableResultsPieces pieces = null!;

        // lazer's LegacySkin results layout, in stable units (x 1.6 on screen).
        [TestCase(2.5, 64, 380, 260, 200)]
        [TestCase(1.0, 46, 360, 200, 170)]
        public void TestPiecesSitAtStablePlaces(double version, float panelY, float graphY, float perfectX, float gradeY)
        {
            IReadOnlyList<Drawable> placed = null!;

            AddStep("lay them out", () =>
            {
                placed = StableResultsLayout.CreatePieces();
                StableResultsLayout.Apply(placed, new VersionSkin((decimal)version));
            });
            AddAssert("panel", () => placed.OfType<StablePanel>().Single().Position, () => Is.EqualTo(new Vector2(0, panelY) * 1.6f));
            AddAssert("graph", () => placed.OfType<LegacyRankingHealthGraph>().Single().Position, () => Is.EqualTo(new Vector2(160, graphY) * 1.6f));
            AddAssert("perfect", () => placed.OfType<LegacyRankingPerfectIndicator>().Single().Position, () => Is.EqualTo(new Vector2(perfectX, 430) * 1.6f));
            AddAssert("rank", () => placed.OfType<LegacyRankingGrade>().Single().Position, () => Is.EqualTo(new Vector2(-120, gradeY) * 1.6f));
            AddAssert("retry", () => placed.OfType<LegacyRankingRetryButton>().Single().Position, () => Is.EqualTo(new Vector2(0, 360) * 1.6f));
            AddAssert("replay", () => placed.OfType<LegacyRankingWatchReplayButton>().Single().Position, () => Is.EqualTo(new Vector2(0, 420) * 1.6f));
        }

        [Test]
        public void TestFRankShowsTheSkinsD()
        {
            show(s => s.Rank = ScoreRank.F);
            AddAssert("the rank has an image", () => grade().ChildrenOfType<Sprite>().First().Texture, () => Is.Not.Null);
        }

        [Test]
        public void TestPerfectOnlyOnFullCombo()
        {
            show(s => s.Statistics[HitResult.Miss] = 1);
            AddAssert("no perfect", () => perfect().Alpha, () => Is.EqualTo(0));

            show(s =>
            {
                s.Statistics[HitResult.Miss] = 0;
                s.MaxCombo = s.MaximumStatistics.Where(kv => kv.Key.AffectsCombo()).Sum(kv => kv.Value);
                s.Statistics = s.MaximumStatistics.ToDictionary(kv => kv.Key, kv => kv.Value);
            });
            AddAssert("perfect", () => perfect().Alpha, () => Is.EqualTo(1));
        }

        [Test]
        public void TestRetryButtonUsesRankingRetryElsePauseRetry()
        {
            show(_ => { });
            AddAssert("classic has no ranking-retry", () => skins.DefaultClassicSkin.GetTexture("ranking-retry"), () => Is.Null);
            AddAssert("pause-retry is drawn", () => pieces.ChildrenOfType<LegacyRankingRetryButton>().Single().ChildrenOfType<Sprite>().Single().Texture,
                () => Is.Not.Null);
            AddAssert("no retry outside a play", () => pieces.ChildrenOfType<LegacyRankingRetryButton>().Single().Alpha, () => Is.EqualTo(0));
        }

        [Test]
        public void TestNoHitEventsNoCrash()
        {
            show(s => s.HitEvents = new List<HitEvent>());
            AddWaitStep("let the graph try", 5);
            AddAssert("still shown", () => pieces.ChildrenOfType<LegacyRankingHealthGraph>().Single().IsPresent, () => Is.True);
        }

        private void show(System.Action<ScoreInfo> adjust) => AddStep("show the stable pieces", () =>
        {
            var score = TestResources.CreateTestScoreInfo();
            adjust(score);

            Child = new SkinProvidingContainer(skins.DefaultClassicSkin)
            {
                RelativeSizeAxes = Axes.Both,
                Child = new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(1366, 768),
                    Child = pieces = new StableResultsPieces(score, false),
                },
            };
        });

        private LegacyRankingGrade grade() => pieces.ChildrenOfType<LegacyRankingGrade>().Single();

        private Sprite perfect() => pieces.ChildrenOfType<LegacyRankingPerfectIndicator>().Single().ChildrenOfType<Sprite>().Single();

        private class VersionSkin : ISkin
        {
            private readonly decimal version;

            public VersionSkin(decimal version) => this.version = version;

            public Drawable? GetDrawableComponent(ISkinComponentLookup lookup) => null;

            public Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT) => null;

            public ISample? GetSample(ISampleInfo sampleInfo) => null;

            public IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup)
                where TLookup : notnull
                where TValue : notnull
                => lookup is SkinConfiguration.LegacySetting.Version ? (IBindable<TValue>)(object)new Bindable<decimal>(version) : null;
        }
    }
}
