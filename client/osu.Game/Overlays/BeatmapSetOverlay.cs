// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Logging;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapListing;
using osu.Game.Overlays.BeatmapSet;
using osu.Game.Overlays.Notifications;
using osu.Game.Overlays.BeatmapSet.Scores;
using osu.Game.Overlays.Comments;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays
{
    public partial class BeatmapSetOverlay : OnlineOverlay<BeatmapSetHeader>
    {
        protected override bool AllowOfflineDisplay => true;

        public const float Y_PADDING = 25;
        public const float RIGHT_WIDTH = 275;

        private readonly Bindable<APIBeatmapSet> beatmapSet = new Bindable<APIBeatmapSet>();

        [Resolved]
        private IAPIProvider api { get; set; }

        [Resolved]
        private RulesetStore rulesets { get; set; }

        private IBindable<APIUser> apiUser;

        [Resolved(canBeNull: true)]
        private INotificationOverlay notifications { get; set; }

        private (BeatmapSetLookupType type, int id)? lastLookup;

        // ritsu: sin sesion los detalles se piden al catalogo publico de Torii.
        private RitsuCatalogueClient catalogue;
        private CancellationTokenSource catalogueFetchCancellation;

        public BeatmapSetOverlay()
            : base(OverlayColourScheme.Blue, requiresSignIn: !Offline.RitsuOffline.Enabled)
        {
            Info info;
            CommentsSection comments;

            Child = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 20),
                Children = new Drawable[]
                {
                    info = new Info
                    {
                        Beatmap = { BindTarget = Header.HeaderContent.Picker.Beatmap }
                    },
                    Offline.RitsuOffline.Enabled ? new Container() : new ScoresContainer
                    {
                        Beatmap = { BindTarget = Header.HeaderContent.Picker.Beatmap }
                    },
                    comments = new CommentsSection { Alpha = Offline.RitsuOffline.Enabled ? 0 : 1 }
                }
            };

            Header.BeatmapSet.BindTo(beatmapSet);
            info.BeatmapSet.BindTo(beatmapSet);
            if (!Offline.RitsuOffline.Enabled) comments.BeatmapSet.BindTo(beatmapSet);

            Header.HeaderContent.Picker.Beatmap.ValueChanged += _ => ScrollFlow.ScrollToStart();
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            apiUser = api.LocalUser.GetBoundCopy();
            apiUser.BindValueChanged(_ => Schedule(() =>
            {
                if (api.IsLoggedIn)
                    performFetch();
            }));
        }

        protected override BeatmapSetHeader CreateHeader() => new BeatmapSetHeader();

        protected override Color4 BackgroundColour => ColourProvider.Background6;

        protected override void PopOut()
        {
            cancelCatalogueFetch();
            base.PopOut();
        }

        protected override void PopOutComplete()
        {
            base.PopOutComplete();
            beatmapSet.Value = null;
        }

        public void FetchAndShowBeatmap(int beatmapId)
        {
            lastLookup = (BeatmapSetLookupType.BeatmapId, beatmapId);
            beatmapSet.Value = null;

            performFetch();
            Show();
        }

        public void FetchAndShowBeatmapSet(int beatmapSetId)
        {
            lastLookup = (BeatmapSetLookupType.SetId, beatmapSetId);

            beatmapSet.Value = null;

            performFetch();
            Show();
        }

        /// <summary>
        /// Show an already fully-populated beatmap set.
        /// </summary>
        /// <param name="set">The set to show.</param>
        public void ShowBeatmapSet(APIBeatmapSet set)
        {
            beatmapSet.Value = set;
            if (Offline.RitsuOffline.Enabled && set.Beatmaps.Length > 0)
            {
                Header.RulesetSelector.Current.Value = rulesets.GetRuleset(set.Beatmaps[0].RulesetID);
                Header.HeaderContent.Picker.Beatmap.Value = set.Beatmaps[0];
            }
            Show();
        }

        private void performFetch()
        {
            if (lastLookup == null)
                return;

            if (Offline.RitsuOffline.Enabled)
            {
                _ = fetchFromCatalogueAsync(lastLookup.Value);
                return;
            }

            if (!api.IsLoggedIn)
                return;

            var req = new GetBeatmapSetRequest(lastLookup.Value.id, lastLookup.Value.type);
            req.Success += res =>
            {
                beatmapSet.Value = res;
                if (lastLookup.Value.type == BeatmapSetLookupType.BeatmapId)
                    Header.HeaderContent.Picker.Beatmap.Value = Header.BeatmapSet.Value.Beatmaps.First(b => b.OnlineID == lastLookup.Value.id);
            };
            API.Queue(req);
        }

        private async Task fetchFromCatalogueAsync((BeatmapSetLookupType type, int id) lookup)
        {
            cancelCatalogueFetch();

            var cancellation = catalogueFetchCancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            catalogue ??= CreateCatalogueClient();

            Loading.Show();

            try
            {
                var set = lookup.type == BeatmapSetLookupType.BeatmapId
                    ? await catalogue.GetBeatmapSetByBeatmapIdAsync(lookup.id, token).ConfigureAwait(false)
                    : await catalogue.GetBeatmapSetAsync(lookup.id, token).ConfigureAwait(false);

                Schedule(() =>
                {
                    if (token.IsCancellationRequested || lastLookup != lookup)
                        return;

                    Loading.Hide();
                    ShowBeatmapSet(set);

                    if (lookup.type == BeatmapSetLookupType.BeatmapId && set.Beatmaps.FirstOrDefault(b => b.OnlineID == lookup.id) is APIBeatmap difficulty)
                    {
                        Header.RulesetSelector.Current.Value = rulesets.GetRuleset(difficulty.RulesetID);
                        Header.HeaderContent.Picker.Beatmap.Value = difficulty;
                    }
                });
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Could not load beatmap details ({lookup.type} {lookup.id}) from the Torii catalogue.");

                Schedule(() =>
                {
                    if (token.IsCancellationRequested || lastLookup != lookup)
                        return;

                    Loading.Hide();
                    Hide();
                    notifications?.Post(new SimpleErrorNotification { Text = "Could not load the beatmap details from the Torii catalogue. Check your connection and try again." });
                });
            }
        }

        protected virtual RitsuCatalogueClient CreateCatalogueClient() => new RitsuCatalogueClient();

        private void cancelCatalogueFetch()
        {
            catalogueFetchCancellation?.Cancel();
            catalogueFetchCancellation?.Dispose();
            catalogueFetchCancellation = null;
            Loading.Hide();
        }

        protected override void Dispose(bool isDisposing)
        {
            catalogueFetchCancellation?.Cancel();
            catalogueFetchCancellation?.Dispose();
            catalogue?.Dispose();
            base.Dispose(isDisposing);
        }

        private partial class CommentsSection : BeatmapSetLayoutSection
        {
            public readonly Bindable<APIBeatmapSet> BeatmapSet = new Bindable<APIBeatmapSet>();

            public CommentsSection()
            {
                CommentsContainer comments;

                Add(comments = new CommentsContainer());

                BeatmapSet.BindValueChanged(beatmapSet =>
                {
                    if (beatmapSet.NewValue?.OnlineID > 0)
                    {
                        Show();
                        comments.ShowComments(CommentableType.Beatmapset, beatmapSet.NewValue.OnlineID);
                    }
                    else
                    {
                        Hide();
                    }
                }, true);
            }
        }
    }
}
