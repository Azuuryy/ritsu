// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Scoring;
using osu.Game.Screens.Select;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneRitsuSetRank : OsuTestScene
    {
        private BeatmapSetInfo set = null!;
        private PanelLocalRankDisplay display = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("a set with two difficulties", () => Realm.Write(r =>
            {
                r.RemoveAll<ScoreInfo>();
                set = TestResources.CreateTestBeatmapSetInfo(2, new[] { r.Find<RulesetInfo>("osu")! });
                r.Add(set);
            }));
            AddStep("show its rank", () => Child = display = new PanelLocalRankDisplay());
            AddStep("of the set", () => display.BeatmapSet = set);
        }

        [Test]
        public void TestBestRankOfTheDifficulties()
        {
            AddAssert("none yet", () => display.HasRank, () => Is.False);
            AddStep("an A on one", () => addScore(0, ScoreRank.A, 1000));
            AddStep("an S on the other", () => addScore(1, ScoreRank.S, 500));
            AddStep("a lower B above the A's score", () => addScore(0, ScoreRank.B, 2000));
            AddUntilStep("shows the S", () => display.ChildrenOfType<osu.Game.Online.Leaderboards.UpdateableRank>().Single().Rank, () => Is.EqualTo(ScoreRank.S));
        }

        [Resolved]
        private osu.Game.Offline.RitsuProfileManager profiles { get; set; } = null!;

        private void addScore(int difficulty, ScoreRank rank, long total) => Realm.Write(r =>
        {
            var beatmap = r.Find<BeatmapSetInfo>(set.ID)!.Beatmaps.OrderBy(b => b.ID).ElementAt(difficulty);
            r.Add(new ScoreInfo
            {
                ID = Guid.NewGuid(),
                BeatmapInfo = beatmap,
                BeatmapHash = beatmap.Hash,
                Ruleset = r.Find<RulesetInfo>("osu")!,
                Rank = rank,
                TotalScore = total,
                User = new osu.Game.Online.API.Requests.Responses.APIUser { Id = 1 },
            });

            // Ritsu counts a score as the player's only once it belongs to the active profile.
            profiles.AssignStoredScore(r.All<ScoreInfo>().OrderByDescending(s => s.TotalScore).First(s => s.TotalScore == total).ID, profiles.ActiveProfileId);
        });
    }
}
