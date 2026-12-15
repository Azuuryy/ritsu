// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Offline.Ranked;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.RitsuRanked;
using osu.Game.Tests.NonVisual;

namespace osu.Game.Tests.Visual.Online
{
    public partial class TestSceneRitsuRankedOverlay : OsuTestScene
    {
        private const string origin = "https://ranked.test/";
        private const string browser_url = origin + "api/v1/auth/osu/browser/0f8fad5b-d9cb-469f-a165-70867728950e";

        private FakeRankedApi api = null!;
        private RitsuTwitchFakeHandler handler = null!;
        private RitsuRankedAuth auth = null!;
        private RitsuRankedOverlay overlay = null!;
        private TemporaryNativeStorage storage = null!;

        private void load(bool signedIn)
        {
            AddStep(signedIn ? "load signed in" : "load signed out", () =>
            {
                storage?.Dispose();
                storage = new TemporaryNativeStorage("ritsu-ranked-overlay");
                var store = new RitsuRankedSessionStore(storage);

                if (signedIn)
                    store.Save(new RitsuRankedSession(Guid.NewGuid(), 42, "Player", "FR"));

                api = new FakeRankedApi();
                handler = new RitsuTwitchFakeHandler();
                auth = new RitsuRankedAuth(new Uri(origin), handler, store, _ => { },
                    (_, ct) => Task.Delay(Timeout.Infinite, ct), action => Schedule(action));

                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[]
                    {
                        (typeof(RitsuRankedApi), api),
                        (typeof(RitsuRankedAuth), auth),
                    },
                    Child = overlay = new RitsuRankedOverlay(),
                };

                overlay.Show();
            });
        }

        [Test]
        public void TestPlayersTabListsPlayersAndPinsOwnRow()
        {
            load(signedIn: true);
            AddUntilStep("players listed", () => overlay.ChildrenOfType<RitsuRankedPlayersTable>().Any());
            AddStep("scroll to the top", () => overlay.ChildrenOfType<OverlayScrollContainer>().First().ScrollToStart(false));
            AddUntilStep("own row pinned", () => overlay.ChildrenOfType<RitsuRankedPinnedRow>().Single().Alpha, () => Is.EqualTo(1));
            AddStep("scroll the own row to the middle", () =>
            {
                var scroll = overlay.ChildrenOfType<OverlayScrollContainer>().First();
                var row = overlay.ChildrenOfType<RitsuRankedPlayersTable>().Single().OwnRow!;
                scroll.ScrollTo(scroll.GetChildPosInContent(row) - scroll.DrawHeight / 2, false);
            });
            AddUntilStep("pin hidden while the row is in view", () => overlay.ChildrenOfType<RitsuRankedPinnedRow>().Single().Alpha, () => Is.EqualTo(0));
        }

        [Test]
        public void TestPlayerWithoutScoresHasNoPinnedRow()
        {
            load(signedIn: true);
            AddStep("no ranked score", () => api.SelfHasScores = false);
            AddStep("reload", () => overlay.Reload());
            AddUntilStep("players listed", () => overlay.ChildrenOfType<RitsuRankedPlayersTable>().Any());
            AddUntilStep("strip shows no position", () => hasText("â€”"));
            AddAssert("no pin", () => overlay.ChildrenOfType<RitsuRankedPinnedRow>().Single().Alpha, () => Is.EqualTo(0));
        }

        [Test]
        public void TestSignedOutStripOffersConnect()
        {
            load(signedIn: false);
            AddStep("queue the sign-in", () => handler.Respond(origin + "api/v1/auth/osu/start", HttpStatusCode.OK,
                $@"{{""browser_url"":""{browser_url}"",""state"":""s"",""verifier"":""v""}}"));
            AddUntilStep("connect offered", () => button("Connect my osu! account") != null);
            AddStep("connect", () => button("Connect my osu! account")!.TriggerClick());
            AddUntilStep("sign-in started", () => handler.Requests.Any(r => r.Url.EndsWith("auth/osu/start", StringComparison.Ordinal)));
            AddUntilStep("waiting", () => auth.State.Value, () => Is.EqualTo(RitsuRankedState.Waiting));
        }

        [Test]
        public void TestWaitingStripOffersCancel()
        {
            TestSignedOutStripOffersConnect();
            AddUntilStep("cancel offered", () => button("Cancel") != null);
            AddStep("cancel", () => button("Cancel")!.TriggerClick());
            AddUntilStep("signed out", () => auth.State.Value, () => Is.EqualTo(RitsuRankedState.SignedOut));
        }

        [Test]
        public void TestSignInWithTheServerDownOffersToTryAgain()
        {
            load(signedIn: false);
            AddStep("server down", () => handler.Respond(origin + "api/v1/auth/osu/start", HttpStatusCode.ServiceUnavailable, string.Empty));
            AddUntilStep("connect offered", () => button("Connect my osu! account") != null);
            AddStep("connect", () => button("Connect my osu! account")!.TriggerClick());
            AddUntilStep("unreachable", () => auth.State.Value, () => Is.EqualTo(RitsuRankedState.Unreachable));
            AddUntilStep("says so", () => hasText("The Ranked server can't be reached"));
            AddAssert("try again offered", () => button("Try again"), () => Is.Not.Null);
        }

        [Test]
        public void TestUnreachableShowsRetryNotAnEmptyTable()
        {
            load(signedIn: true);
            AddStep("server down", () => api.Unavailable = true);
            AddStep("reload", () => overlay.Reload());
            AddUntilStep("error shown", () => hasText("The Ranked server can't be reached. Your plays stay saved locally."));
            AddAssert("no table", () => !overlay.ChildrenOfType<RitsuRankedPlayersTable>().Any());
            AddStep("server back", () => api.Unavailable = false);
            AddStep("retry", () => button("Retry")!.TriggerClick());
            AddUntilStep("players listed", () => overlay.ChildrenOfType<RitsuRankedPlayersTable>().Any());
        }

        [Test]
        public void TestMyScoresSignedOutAsksToConnect()
        {
            load(signedIn: false);
            AddStep("my scores", () => overlay.Header.Current.Value = RitsuRankedTab.MyScores);
            AddUntilStep("asks to connect", () => hasText("Connect your osu! account to see your ranked scores."));
        }

        [Test]
        public void TestPlayerRowOpensTheirScores()
        {
            load(signedIn: true);
            AddUntilStep("players listed", () => overlay.ChildrenOfType<RitsuRankedPlayersTable>().Any());
            AddStep("open player 3", () => overlay.ShowPlayer(3, "Player 3"));
            AddUntilStep("their scores", () => hasText("Player 3's scores"));
            AddAssert("my scores tab", () => overlay.Header.Current.Value, () => Is.EqualTo(RitsuRankedTab.MyScores));
        }

        [Test]
        public void TestUnknownHashReadsUnknownBeatmap()
        {
            load(signedIn: true);
            AddStep("beatmaps", () => overlay.Header.Current.Value = RitsuRankedTab.Beatmaps);
            AddUntilStep("unknown beatmap", () => hasText("Unknown beatmap"));
        }

        private bool hasText(string text) => overlay.ChildrenOfType<OsuSpriteText>().Any(t => t.IsPresent && t.Text.ToString() == text);

        private OsuButton? button(string text) => overlay.ChildrenOfType<OsuButton>().FirstOrDefault(b => b.IsPresent && b.Text.ToString() == text);

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            storage?.Dispose();
        }

        private class FakeRankedApi : RitsuRankedApi
        {
            public bool Unavailable;
            public bool SelfHasScores = true;

            public FakeRankedApi()
                : base(new Uri(origin), null, () => null)
            {
            }

            private void check()
            {
                if (Unavailable)
                    throw new RitsuRankedUnavailableException();
            }

            private static RitsuRankedPlayer player(int position) =>
                new RitsuRankedPlayer(position, position == 42 ? 42 : 1000 + position, position == 42 ? "Player" : $"Player {position}", "FR",
                    10_000_000 - position * 1000, 0.97, 100, new RitsuRankedGrades(1, 2, 3));

            public override Task<(IReadOnlyList<RitsuRankedPlayer> Players, int Total)> GetPlayersAsync(string mode, int offset, CancellationToken cancellationToken)
            {
                check();
                var players = Enumerable.Range(1, 60).Where(p => SelfHasScores || p != 42).Select(player).ToArray();
                return Task.FromResult<(IReadOnlyList<RitsuRankedPlayer>, int)>((players, players.Length));
            }

            public override Task<RitsuRankedPlayer?> GetPlayerAsync(long osuId, string mode, CancellationToken cancellationToken)
            {
                check();
                return Task.FromResult<RitsuRankedPlayer?>(SelfHasScores
                    ? player(42)
                    : new RitsuRankedPlayer(null, 42, "Player", "FR", 0, 0, 0, new RitsuRankedGrades(0, 0, 0)));
            }

            public override Task<IReadOnlyList<RitsuRankedBest>> GetBestAsync(long osuId, string mode, CancellationToken cancellationToken)
            {
                check();
                return Task.FromResult<IReadOnlyList<RitsuRankedBest>>(new[]
                {
                    new RitsuRankedBest(new string('a', 32), 2, new SoloScoreInfo { TotalScore = 1500, Accuracy = 0.96, Rank = osu.Game.Scoring.ScoreRank.S }),
                });
            }

            public override Task<IReadOnlyList<RitsuRankedSubmission>> GetRecentAsync(CancellationToken cancellationToken)
            {
                check();
                return Task.FromResult<IReadOnlyList<RitsuRankedSubmission>>(new[]
                {
                    new RitsuRankedSubmission(new string('a', 32), 0, 1200, 0.95, "S", new[] { "HD" }, true, DateTimeOffset.Now.AddMinutes(-3)),
                });
            }

            public override Task<IReadOnlyList<RitsuRankedBeatmap>> GetBeatmapsAsync(string mode, CancellationToken cancellationToken)
            {
                check();
                return Task.FromResult<IReadOnlyList<RitsuRankedBeatmap>>(new[]
                {
                    new RitsuRankedBeatmap(new string('f', 32), 31, DateTimeOffset.Now.AddHours(-1), 5),
                });
            }
        }
    }
}
