// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Game.Beatmaps;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Screens.Select;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestScenePanelUpdateBeatmapButton : OsuTestScene
    {
        private PanelUpdateBeatmapButton button = null!;
        private readonly DateTimeOffset publishedAt = new DateTimeOffset(2026, 11, 26, 18, 10, 46, TimeSpan.Zero);

        [SetUp]
        public void SetUp() => Schedule(() =>
        {
            Child = button = new PanelUpdateBeatmapButton
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                CatalogueRevision = new APIBeatmapSet
                {
                    OnlineID = 10,
                    Beatmaps = new[] { new APIBeatmap { OnlineID = 75, Checksum = "online", LastUpdated = publishedAt } },
                },
            };
        });

        [Test]
        public void TestNonUpdatedBeatmap()
        {
            AddStep("non-updated beatmap", () => button.BeatmapSet = new BeatmapSetInfo
            {
                OnlineID = 10,
                Beatmaps =
                {
                    new BeatmapInfo
                    {
                        OnlineID = 75,
                        MD5Hash = "previous",
                        OnlineMD5Hash = "previous",
                        LastOnlineUpdate = publishedAt.AddDays(-1),
                    }
                }
            });

            AddAssert("button visible", () => button.Alpha == 1f);
        }

        [Test]
        public void TestNullBeatmap()
        {
            AddStep("null beatmap", () => button.BeatmapSet = null);
            AddAssert("button invisible", () => button.Alpha == 0f);
        }

        [Test]
        public void TestUpdatedBeatmap()
        {
            AddStep("updated beatmap", () => button.BeatmapSet = new BeatmapSetInfo
            {
                OnlineID = 10,
                Beatmaps = { new BeatmapInfo { OnlineID = 75, MD5Hash = "online", OnlineMD5Hash = "online", LastOnlineUpdate = publishedAt } },
            });
            AddAssert("button invisible", () => button.Alpha == 0f);
        }
    }
}
