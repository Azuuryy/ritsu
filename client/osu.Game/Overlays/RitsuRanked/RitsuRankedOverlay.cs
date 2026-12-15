// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Offline.Ranked;
using osu.Game.Rulesets;

namespace osu.Game.Overlays.RitsuRanked
{
    /// <summary>
    /// Ritsu's private ranking, opened from the top bar. Every read is started by the player: opening it, changing tab or mode, or Retry.
    /// </summary>
    public partial class RitsuRankedOverlay : OnlineOverlay<RitsuRankedHeader>
    {
        // Ranked is Ritsu's own server: it opens while the Torii services stay offline, and needs no Torii sign-in.
        protected override bool AllowOfflineDisplay => true;

        [Resolved(canBeNull: true)]
        private RitsuRankedApi? api { get; set; }

        [Resolved(canBeNull: true)]
        private RitsuRankedAuth? auth { get; set; }

        [Resolved]
        private IBindable<RulesetInfo> parentRuleset { get; set; } = null!;

        [Cached]
        private readonly Bindable<RulesetInfo> ruleset = new Bindable<RulesetInfo>();

        private readonly IBindable<RitsuRankedSession?> session = new Bindable<RitsuRankedSession?>();

        private RitsuRankedPinnedRow pinnedRow = null!;
        private RitsuRankedPlayersTable? playersTable;
        private RitsuRankedPlayer? ownStanding;

        private CancellationTokenSource? loading;
        private bool displayUpdateRequired = true;
        private bool requiresRulesetUpdate = true;
        private bool choosingPlayer;
        private (long OsuId, string Username)? viewedPlayer;

        public RitsuRankedOverlay()
            : base(OverlayColourScheme.Pink, requiresSignIn: false)
        {
        }

        protected override RitsuRankedHeader CreateHeader() => new RitsuRankedHeader();

        [BackgroundDependencyLoader]
        private void load()
        {
            // Bound before the first display: an overlay shown while loading reads its tab from base.LoadComplete.
            if (auth != null)
                session.BindTo(auth.Session);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Header.Ruleset.BindTo(ruleset);

            Header.Current.BindValueChanged(_ =>
            {
                if (!choosingPlayer)
                    viewedPlayer = null;

                Scheduler.AddOnce(Reload);
            });

            ruleset.BindValueChanged(_ => Scheduler.AddOnce(Reload));

            session.BindValueChanged(_ => Scheduler.AddOnce(Reload));

            AddInternal(pinnedRow = new RitsuRankedPinnedRow
            {
                Anchor = Anchor.BottomCentre,
                Origin = Anchor.BottomCentre,
            });
        }

        /// <summary>
        /// Shows a player's best scores in the scores tab.
        /// </summary>
        public void ShowPlayer(long osuId, string username)
        {
            viewedPlayer = (osuId, username);

            if (Header.Current.Value == RitsuRankedTab.MyScores)
            {
                Reload();
                return;
            }

            choosingPlayer = true;
            Header.Current.Value = RitsuRankedTab.MyScores;
            choosingPlayer = false;
        }

        protected override void PopIn()
        {
            if (requiresRulesetUpdate)
            {
                ruleset.Value = parentRuleset.Value;
                requiresRulesetUpdate = false;
            }

            base.PopIn();

            if (displayUpdateRequired)
            {
                displayUpdateRequired = false;
                Reload();
            }
        }

        protected override void PopOutComplete()
        {
            base.PopOutComplete();

            loading?.Cancel();
            playersTable = null;
            Child = Empty();
            displayUpdateRequired = true;
        }

        /// <summary>
        /// Reads the current tab again from the server.
        /// </summary>
        public void Reload()
        {
            if (State.Value != Visibility.Visible)
            {
                displayUpdateRequired = true;
                return;
            }

            loading?.Cancel();
            var cancellation = loading = new CancellationTokenSource();

            Loading.Show();
            playersTable = null;

            if (api == null)
            {
                show(new RitsuRankedMessage("Ranked isn't configured in this build."), cancellation.Token);
                return;
            }

            var tab = Header.Current.Value;
            string mode = ruleset.Value?.ShortName ?? "osu";
            var current = session.Value;
            var viewed = viewedPlayer;

            Header.Strip.Player.Value = null;
            ownStanding = null;

            if (current != null)
                _ = readStanding(api, current.OsuId, mode, cancellation.Token);

            _ = read(api, tab, mode, current, viewed, cancellation.Token);
        }

        private async Task readStanding(RitsuRankedApi api, long osuId, string mode, CancellationToken cancellationToken)
        {
            try
            {
                var standing = await api.GetPlayerAsync(osuId, mode, cancellationToken).ConfigureAwait(false);

                Schedule(() =>
                {
                    if (cancellationToken.IsCancellationRequested)
                        return;

                    ownStanding = standing;
                    Header.Strip.Player.Value = standing;

                    if (standing?.Position != null)
                        pinnedRow.SetPlayer(standing);
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (RitsuRankedUnavailableException)
            {
                // The main read shows the error.
            }
            catch (RitsuRankedExpiredException)
            {
                Schedule(() => auth?.MarkExpired());
            }
        }

        private async Task read(RitsuRankedApi api, RitsuRankedTab tab, string mode, RitsuRankedSession? current, (long OsuId, string Username)? viewed,
                                CancellationToken cancellationToken)
        {
            Drawable display;

            try
            {
                display = await createDisplay(api, tab, mode, current, viewed, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (RitsuRankedExpiredException)
            {
                Schedule(() => auth?.MarkExpired());
                display = new RitsuRankedMessage("Your Ranked session expired. Sign in again to see your scores.");
            }
            catch (RitsuRankedUnavailableException)
            {
                display = new RitsuRankedMessage("The Ranked server can't be reached. Your plays stay saved locally.", "Retry", Reload);
            }

            Schedule(() => show(display, cancellationToken));
        }

        private async Task<Drawable> createDisplay(RitsuRankedApi api, RitsuRankedTab tab, string mode, RitsuRankedSession? current,
                                                   (long OsuId, string Username)? viewed, CancellationToken cancellationToken)
        {
            switch (tab)
            {
                case RitsuRankedTab.MyScores:
                {
                    if (viewed is { } other && other.OsuId != current?.OsuId)
                        return new RitsuRankedScoresView($"{other.Username}'s scores", await api.GetBestAsync(other.OsuId, mode, cancellationToken).ConfigureAwait(false), null);

                    if (current == null)
                        return new RitsuRankedMessage("Connect your osu! account to see your ranked scores.");

                    var best = await api.GetBestAsync(current.OsuId, mode, cancellationToken).ConfigureAwait(false);
                    var recent = await api.GetRecentAsync(cancellationToken).ConfigureAwait(false);
                    return new RitsuRankedScoresView("Your scores", best, recent);
                }

                case RitsuRankedTab.Beatmaps:
                    return new RitsuRankedBeatmapsView(await api.GetBeatmapsAsync(mode, cancellationToken).ConfigureAwait(false));

                default:
                {
                    var (players, _) = await api.GetPlayersAsync(mode, 0, cancellationToken).ConfigureAwait(false);

                    if (players.Count == 0)
                        return new RitsuRankedMessage("Nobody has a ranked score in this mode yet.");

                    return new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding { Top = 16, Bottom = 60 },
                        Children = new Drawable[]
                        {
                            new RitsuRankedCaption("Best score per difficulty, mode and mods, added up."),
                            new RitsuRankedPlayersTable(players, current?.OsuId, ShowPlayer),
                        },
                    };
                }
            }
        }

        private void show(Drawable display, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            ScrollFlow.ScrollToStart();

            LoadComponentAsync(display, loaded =>
            {
                Loading.Hide();
                Child = loaded;
                playersTable = (loaded as FillFlowContainer)?.Children.OfType<RitsuRankedPlayersTable>().FirstOrDefault();
            }, cancellationToken);
        }

        protected override void Update()
        {
            base.Update();

            if (pinnedRow == null)
                return;

            bool pin = Header.Current.Value == RitsuRankedTab.Players
                       && playersTable != null
                       && ownStanding?.Position != null
                       && !inView(playersTable.OwnRow);

            pinnedRow.Alpha = pin ? 1 : 0;
        }

        private bool inView(Drawable? row)
        {
            if (row == null)
                return false;

            var rowQuad = row.ScreenSpaceDrawQuad;
            var viewQuad = ScrollFlow.ScreenSpaceDrawQuad;

            // Leave room for the pinned row itself at the bottom.
            return rowQuad.TopLeft.Y >= viewQuad.TopLeft.Y && rowQuad.BottomLeft.Y <= viewQuad.BottomLeft.Y - pinnedRow.DrawHeight;
        }

        protected override void Dispose(bool isDisposing)
        {
            loading?.Cancel();
            base.Dispose(isDisposing);
        }

        private partial class RitsuRankedCaption : Game.Graphics.Sprites.OsuSpriteText
        {
            public RitsuRankedCaption(string text)
            {
                Text = text;
                Font = Game.Graphics.OsuFont.GetFont(size: 13);
                Margin = new MarginPadding { Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING, Bottom = 10 };
            }

            [BackgroundDependencyLoader]
            private void load(OverlayColourProvider colourProvider) => Colour = colourProvider.Content2;
        }
    }
}
