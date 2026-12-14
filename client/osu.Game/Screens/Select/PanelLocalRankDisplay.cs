// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Leaderboards;
using osu.Game.Rulesets;
using osu.Game.Scoring;
using osuTK;
using Realms;

namespace osu.Game.Screens.Select
{
    public partial class PanelLocalRankDisplay : CompositeDrawable
    {
        private BeatmapInfo? beatmap;

        public BeatmapInfo? Beatmap
        {
            get => beatmap;
            set
            {
                if (beatmap?.Equals(value) == true)
                    return;

                beatmap = value;

                if (IsLoaded)
                    updateSubscription();
            }
        }

        private BeatmapSetInfo? beatmapSet;

        /// <summary>Ritsu: instead of one beatmap, the best rank among a set's difficulties (a closed set's panel).</summary>
        public BeatmapSetInfo? BeatmapSet
        {
            get => beatmapSet;
            set
            {
                if (beatmapSet?.Equals(value) == true)
                    return;

                beatmapSet = value;

                if (IsLoaded)
                    updateSubscription();
            }
        }

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private osu.Game.Offline.RitsuProfileManager? ritsuProfiles { get; set; }

        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();

        private IDisposable? scoreSubscription;

        private readonly UpdateableRank updateable;

        public bool HasRank => updateable.Rank != null;

        public PanelLocalRankDisplay(BeatmapInfo? beatmap = null)
        {
            AutoSizeAxes = Axes.Both;

            InternalChild = updateable = new UpdateableRank(animate: false)
            {
                Size = new Vector2(40, 20),
                Alpha = 0,
            };

            Beatmap = beatmap;
        }

        [BackgroundDependencyLoader]
        private void load(IAPIProvider api)
        {
            localUser.BindTo(api.LocalUser);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            ruleset.BindValueChanged(_ => updateSubscription());
            localUser.BindValueChanged(_ => updateSubscription(), true);
            if (ritsuProfiles != null) ritsuProfiles.Changed += onProfileChanged;
        }

        private void onProfileChanged() => Schedule(updateSubscription);

        private void updateSubscription()
        {
            scoreSubscription?.Dispose();
            setRankFromScore(null);

            if (beatmapSet != null)
            {
                // Scores still on the version of each difficulty the set has now.
                Guid setId = beatmapSet.ID;
                scoreSubscription = realm.RegisterForNotifications(r => r.All<ScoreInfo>().Filter(
                    $@"{nameof(ScoreInfo.BeatmapInfo)}.{nameof(BeatmapInfo.BeatmapSet)}.{nameof(BeatmapSetInfo.ID)} == $0"
                    + $@" AND {nameof(ScoreInfo.BeatmapInfo)}.{nameof(BeatmapInfo.Hash)} == {nameof(ScoreInfo.BeatmapHash)}"
                    + $@" AND {nameof(ScoreInfo.DeletePending)} == false", setId), localScoresChanged);
                return;
            }

            if (beatmap == null)
                return;

            scoreSubscription = realm.RegisterForNotifications(r => r.All<ScoreInfo>().Where(s => s.BeatmapHash == beatmap.Hash && !s.DeletePending), localScoresChanged);
        }

        private void localScoresChanged(IRealmCollection<ScoreInfo> sender, ChangeSet? changes)
        {
            // This subscription may fire from changes to linked beatmaps, which we don't care about.
            // It's currently not possible for a score to be modified after insertion, so we can safely ignore callbacks with only modifications.
            if (changes?.HasCollectionChanges() == false)
                return;

            var mine = sender
                       // doing these post realm filter is most efficient.
                       .Where(s => ritsuProfiles?.BelongsToActiveProfile(s.ID)
                                   ?? (s.UserID == localUser.Value.Id || s.UserID <= 1))
                       .Where(s => ruleset.Value.Equals(s.Ruleset));

            // Ritsu: for a set, each difficulty's own rank (that of its top score), and the best of them.
            if (beatmapSet != null)
            {
                ShowRank(mine.GroupBy(s => s.BeatmapHash)
                             .Select(g => g.MaxBy(info => (info.TotalScore, -info.Date.UtcDateTime.Ticks))!.Rank)
                             .Select(r => (ScoreRank?)r)
                             .Max());
                return;
            }

            ScoreInfo? topScore = mine.MaxBy(info => (info.TotalScore, -info.Date.UtcDateTime.Ticks));

            setRankFromScore(topScore);
        }

        private void setRankFromScore(ScoreInfo? topScore) => ShowRank(topScore?.Rank);

        /// <summary>Ritsu: how the best local rank is drawn; the stable panels use the skin's letter.</summary>
        protected virtual void ShowRank(ScoreRank? rank)
        {
            updateable.Rank = rank;
            updateable.Alpha = rank != null ? 1 : 0;
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            scoreSubscription?.Dispose();
            if (ritsuProfiles != null) ritsuProfiles.Changed -= onProfileChanged;
        }
    }
}
