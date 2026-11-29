// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Diagnostics;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osuTK;
using osuTK.Graphics;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Screens.Select
{
    public partial class PanelUpdateBeatmapButton : OsuAnimatedButton
    {
        private BeatmapSetInfo? beatmapSet;

        public BeatmapSetInfo? BeatmapSet
        {
            get => beatmapSet;
            set
            {
                beatmapSet = value;

                if (IsLoaded)
                    beatmapChanged();
            }
        }

        private SpriteIcon icon = null!;
        private Box progressFill = null!;
        private OsuSpriteText buttonLabel = null!;
        private string? catalogueStatus;
        internal APIBeatmapSet? CatalogueRevision { get; init; }
        private (BeatmapSetInfo Local, BeatmapModelDownloader.CatalogueUpdate Result)? availableUpdate;

        [Resolved]
        private BeatmapManager beatmapManager { get; set; } = null!;

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        [Resolved]
        private BeatmapModelDownloader beatmapDownloader { get; set; } = null!;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private LoginOverlay? loginOverlay { get; set; }

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        public PanelUpdateBeatmapButton()
        {
            AutoSizeAxes = Axes.X;
            Height = 22f;
        }

        private Bindable<bool> preferNoVideo = null!;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            const float icon_size = 12;

            preferNoVideo = config.GetBindable<bool>(OsuSetting.PreferNoVideo);

            Content.Anchor = Anchor.Centre;
            Content.Origin = Anchor.Centre;

            Content.AddRange(new Drawable[]
            {
                progressFill = new Box
                {
                    Colour = Color4.White,
                    Alpha = 0.2f,
                    Blending = BlendingParameters.Additive,
                    RelativeSizeAxes = Axes.Both,
                    Width = 0,
                },
                new FillFlowContainer
                {
                    Padding = new MarginPadding { Horizontal = 5, Vertical = 3 },
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4),
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            Size = new Vector2(icon_size),
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Children = new Drawable[]
                            {
                                icon = new SpriteIcon
                                {
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Icon = FontAwesome.Solid.SyncAlt,
                                    Size = new Vector2(icon_size),
                                },
                            }
                        },
                        buttonLabel = new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Font = OsuFont.Style.Body.With(weight: FontWeight.SemiBold),
                            Text = WebCommonStrings.ButtonsUpdate,
                        }
                    }
                },
            });

            Action = performUpdate;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            beatmapChanged();
        }

        private void beatmapChanged()
        {
            if (Offline.RitsuOffline.Enabled)
            {
                Alpha = beatmapSet?.OnlineID > 0 ? 1 : 0;
                buttonLabel.Text = "Check for update";
                catalogueStatus = null;
                availableUpdate = null;
                Enabled.Value = true;
                if (CatalogueRevision != null && beatmapSet is { OnlineID: > 0 })
                    showCatalogueStatus(beatmapSet, BeatmapModelDownloader.CompareCatalogueRevision(beatmapSet, CatalogueRevision));
            }
            else
                Alpha = beatmapSet?.AllBeatmapsUpToDate == false ? 1 : 0;
            icon.Spin(4000, RotationDirection.Clockwise);
        }

        protected override bool OnHover(HoverEvent e)
        {
            icon.Spin(400, RotationDirection.Clockwise, icon.Rotation);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            icon.Spin(4000, RotationDirection.Clockwise, icon.Rotation);
            base.OnHoverLost(e);
        }

        public override LocalisableString TooltipText => catalogueStatus ?? (Enabled.Value ? SongSelectStrings.UpdateBeatmapTooltip : string.Empty);

        private bool updateConfirmed;

        private void performUpdate()
        {
            Debug.Assert(beatmapSet != null);

            if (Offline.RitsuOffline.Enabled)
            {
                if (availableUpdate is { } update)
                    downloadCatalogueUpdate(update.Local, update.Result);
                else
                    _ = checkCatalogueUpdate();
                return;
            }

            if (!api.IsLoggedIn)
            {
                loginOverlay?.Show();
                return;
            }

            if (dialogOverlay != null && beatmapSet.Status == BeatmapOnlineStatus.LocallyModified && !updateConfirmed)
            {
                dialogOverlay.Push(new UpdateLocalConfirmationDialog(() =>
                {
                    updateConfirmed = true;
                    performUpdate();
                }));

                return;
            }

            updateConfirmed = false;

            beatmapDownloader.DownloadAsUpdate(beatmapSet, preferNoVideo.Value);
            attachExistingDownload();
        }

        private async Task checkCatalogueUpdate()
        {
            var selected = beatmapSet;
            if (selected == null || selected.OnlineID <= 0 || beatmapDownloader.GetExistingDownload(selected) != null)
                return;

            var id = selected.ID;
            var original = beatmapManager.QueryBeatmapSet(set => set.ID == id && !set.DeletePending)?.PerformRead(set => set.Detach());
            if (original == null)
                return;

            Enabled.Value = false;
            var result = await beatmapDownloader.CheckCatalogueUpdateAsync(original, CatalogueRevision).ConfigureAwait(false);
            Schedule(() =>
            {
                if (!ReferenceEquals(beatmapSet, selected))
                    return;

                Enabled.Value = true;
                showCatalogueStatus(original, result);
                notifications?.Post(new SimpleNotification { Text = result.Message });
            });
        }

        private void showCatalogueStatus(BeatmapSetInfo original, BeatmapModelDownloader.CatalogueUpdate result)
        {
            catalogueStatus = result.Message;
            if (result.Revision != null)
            {
                availableUpdate = (original, result);
                buttonLabel.Text = "Update beatmap";
            }
        }

        private void downloadCatalogueUpdate(BeatmapSetInfo original, BeatmapModelDownloader.CatalogueUpdate update)
        {
            if (update.Revision is not { } revision)
                return;

            void download()
            {
                if (beatmapSet?.ID != original.ID)
                    return;

                availableUpdate = null;
                buttonLabel.Text = "Check for update";
                if (beatmapDownloader.DownloadCatalogueUpdate(original, revision, preferNoVideo.Value, beatmapManager, onCompleted))
                    attachExistingDownload();
                else
                    notifications?.Post(new SimpleNotification { Text = "The local beatmap changed or an update is already running. Check again for an update." });
            }

            void onCompleted() => Schedule(() =>
            {
                if (beatmapSet?.ID == original.ID)
                    attachExistingDownload();
            });

            if (update.RequiresConfirmation)
                dialogOverlay?.Push(new UpdateLocalConfirmationDialog(download));
            else
                download();
        }

        private void attachExistingDownload()
        {
            Debug.Assert(beatmapSet != null);
            var download = beatmapDownloader.GetExistingDownload(beatmapSet);

            if (download != null)
            {
                Enabled.Value = false;

                download.DownloadProgressed += progress => progressFill.ResizeWidthTo(progress, 100, Easing.OutQuint);
                download.Failure += _ => attachExistingDownload();
            }
            else
            {
                Enabled.Value = true;

                progressFill.ResizeWidthTo(0, 100, Easing.OutQuint);
            }
        }
    }
}
