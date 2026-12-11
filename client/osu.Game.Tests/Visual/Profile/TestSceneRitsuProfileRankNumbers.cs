// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.LocalPriority;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Tests.Resources;
using osu.Game.Tests.Beatmaps.IO;

namespace osu.Game.Tests.Visual.Profile
{
    public partial class TestSceneRitsuProfileRankNumbers : OsuGameTestScene
    {
        private const int copy_count = 7;

        private LocalProfileManager manager => Game.Dependencies.Get<LocalProfileManager>();
        private LocalProfileOverlay overlay => Game.ChildrenOfType<LocalProfileOverlay>().Single();

        private LocalProfile profile = null!;

        // One score per osu! difficulty of the imported copies (the quick test set has more difficulties than there are copies).
        private int scoreCount;

        /// <summary>
        /// The quick test set, with every .osu changed a little (new hashes), so each copy adds a new beatmap.
        /// </summary>
        private static string makeCopy(int copy)
        {
            string source = TestResources.GetQuickTestBeatmapForImport();
            string target = Path.Combine(Path.GetDirectoryName(source)!, $"rank{copy}-{Guid.NewGuid()}.osz");
            using (var input = ZipFile.OpenRead(source))
            using (var output = ZipFile.Open(target, ZipArchiveMode.Create))
            {
                foreach (var entry in input.Entries)
                {
                    using var read = entry.Open();
                    using var memory = new MemoryStream();
                    read.CopyTo(memory);
                    byte[] data = memory.ToArray();

                    if (entry.FullName.EndsWith(".osu", StringComparison.Ordinal))
                    {
                        string text = System.Text.Encoding.UTF8.GetString(data);
                        text = Regex.Replace(text, @"(?m)^Beatmap(Set)?ID:.*$", "");
                        text = Regex.Replace(text, @"(?m)^Version:(.*)$", $"Version:$1 copy {copy}");
                        data = System.Text.Encoding.UTF8.GetBytes(text);
                    }

                    using var write = output.CreateEntry(entry.FullName).Open();
                    write.Write(data);
                }
            }

            File.Delete(source);
            return target;
        }

        private Drawable? scoresPanel() => overlay.ChildrenOfType<Drawable>().FirstOrDefault(d => d.GetType().Name == "ScoresPanel");

        // Null until the page has loaded its statistics: the steps below wait for it.
        private FillFlowContainer? list(string field) => scoresPanel() is Drawable panel
            ? (FillFlowContainer)panel.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel)!
            : null;

        private static List<Drawable> rows(FillFlowContainer? flow) => flow?.Children.Where(d => d.GetType().Name == "ScoreRow").ToList() ?? new List<Drawable>();

        private static string[] numbers(FillFlowContainer? flow) => rows(flow)
                                                                    .Select(r => string.Concat(r.ChildrenOfType<OsuSpriteText>().Where(t => t.Name == "rank position").Select(t => t.Text.ToString())))
                                                                    .ToArray();

        private static string[] expected(int count) => Enumerable.Range(1, count).Select(i => i.ToString()).ToArray();

        [Test]
        public void BestAndRecentPlaysAreNumbered()
        {
            AddStep("create profile", () =>
            {
                profile = manager.CreateDefaultProfile();
                manager.Switch(profile.Id);
            });
            AddStep("import copies of a beatmap set and score each one", () =>
            {
                for (int i = 0; i < copy_count; i++)
                    Game.BeatmapManager.Import(new ImportTask(makeCopy(i))).WaitSafely();

                // Ranked, so the scores give PP.
                Game.Dependencies.Get<RealmAccess>().Write(r =>
                {
                    foreach (var b in r.All<BeatmapInfo>())
                        b.Status = BeatmapOnlineStatus.Ranked;
                });

                var realm = Game.Dependencies.Get<RealmAccess>();
                var ruleset = new OsuRuleset();
                var beatmaps = realm.Run(r => r.All<BeatmapInfo>().AsEnumerable().Where(b => b.Ruleset.ShortName == "osu").Detach().ToArray());

                scoreCount = beatmaps.Length;

                for (int i = 0; i < beatmaps.Length; i++)
                {
                    var beatmap = beatmaps[i];
                    var processor = ruleset.CreateScoreProcessor();
                    var playable = Game.BeatmapManager.GetWorkingBeatmap(beatmap).GetPlayableBeatmap(ruleset.RulesetInfo, Array.Empty<Mod>());
                    processor.ApplyBeatmap(playable);
                    var max = processor.MaximumStatistics;

                    var score = Game.ScoreManager.Import(new ScoreInfo
                    {
                        Hash = Guid.NewGuid().ToString(),
                        BeatmapInfo = beatmap,
                        BeatmapHash = beatmap.Hash,
                        Ruleset = ruleset.RulesetInfo,
                        User = new APIUser { Id = profile.UserId, Username = profile.Name },
                        Statistics = max.Where(k => !k.Key.IsBonus()).ToDictionary(k => k.Key, k => k.Value),
                        MaximumStatistics = new Dictionary<HitResult, int>(max),
                        MaxCombo = 50,
                        Accuracy = 0.95,
                        TotalScore = 500000 + i,
                        Rank = ScoreRank.A,
                        Date = DateTimeOffset.Now.AddMinutes(-i),
                    });

                    manager.Profiles.AssociateNewScore(score!.ID, profile.Id, ruleset.ShortName, 0, "[]", localPlay: true);
                }
            });
            AddUntilStep("page ready", () => Game.ChildrenOfType<LocalProfileOverlay>().SingleOrDefault()?.IsLoaded == true);
            AddStep("open page", () => overlay.Show());
            AddUntilStep("both lists show their compact rows", () => rows(list("bestFlow")).Count + rows(list("recentFlow")).Count, () => Is.EqualTo(10));
            AddAssert("best performance numbered in order", () => numbers(list("bestFlow")), () => Is.EqualTo(expected(5)));
            AddAssert("recent plays numbered in order", () => numbers(list("recentFlow")), () => Is.EqualTo(expected(5)));

            AddStep("show more best performance", () => list("bestFlow").Children.OfType<ShowMoreButton>().Single().Action!.Invoke());
            AddStep("show more recent plays", () => list("recentFlow").Children.OfType<ShowMoreButton>().Single().Action!.Invoke());
            AddUntilStep("best performance expanded", () => rows(list("bestFlow")).Count, () => Is.EqualTo(scoreCount));
            AddUntilStep("recent plays expanded", () => rows(list("recentFlow")).Count, () => Is.EqualTo(scoreCount));
            AddAssert("best performance keeps counting after expanding", () => numbers(list("bestFlow")), () => Is.EqualTo(expected(scoreCount)));
            AddAssert("recent plays keep counting after expanding", () => numbers(list("recentFlow")), () => Is.EqualTo(expected(scoreCount)));
        }
    }
}
