// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Users;
using osuTK;

namespace osu.Game.Overlays.RitsuRanked
{
    /// <summary>
    /// Ranked rows name a beatmap by its MD5 hash; this finds it among the player's own beatmaps.
    /// </summary>
    internal static class RitsuRankedBeatmapLookup
    {
        public const string UNKNOWN = "Unknown beatmap";

        public static BeatmapInfo? Find(BeatmapManager? beatmaps, string hash)
            => beatmaps?.QueryBeatmap(b => b.MD5Hash == hash);

        public static string Title(BeatmapInfo? beatmap) => beatmap?.GetDisplayTitle() ?? UNKNOWN;

        /// <summary>
        /// Opens the beatmap in Song Select with the Ranked scope, if the player has it.
        /// </summary>
        public static void Present(OsuGame? game, OsuConfigManager? config, BeatmapInfo? beatmap)
        {
            if (game == null || beatmap?.BeatmapSet == null)
                return;

            config?.SetValue(OsuSetting.RitsuLeaderboardScope, BeatmapLeaderboardScope.Global);
            game.PresentBeatmap(beatmap.BeatmapSet, b => b.ID == beatmap.ID);
        }

        public static CountryCode Country(string code) => Enum.TryParse(code, true, out CountryCode country) ? country : CountryCode.Unknown;
    }

    /// <summary>
    /// A message in place of the content: an error, an empty list or a missing sign-in, with an optional action.
    /// </summary>
    internal partial class RitsuRankedMessage : FillFlowContainer
    {
        public RitsuRankedMessage(LocalisableString text, LocalisableString? actionText = null, Action? action = null)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Vertical;
            Spacing = new Vector2(0, 15);
            Padding = new MarginPadding { Vertical = 60, Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING };

            Add(new OsuSpriteText
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Text = text,
                Font = OsuFont.GetFont(size: 16),
            });

            if (actionText != null && action != null)
            {
                Add(new RoundedButton
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Width = 160,
                    Text = actionText.Value,
                    Action = action,
                });
            }
        }
    }

    /// <summary>
    /// A rounded row like the rankings table's, for score and beatmap lists. Clickable when given an action.
    /// </summary>
    internal partial class RitsuRankedRow : OsuClickableContainer
    {
        private readonly Box background;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public RitsuRankedRow(Dimension[] columns, Drawable[] cells, Action? action)
        {
            RelativeSizeAxes = Axes.X;
            Height = 36;
            CornerRadius = 6;
            Masking = true;
            Action = action;
            Enabled.Value = action != null;

            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = 10 },
                    ColumnDimensions = columns,
                    Content = new[] { cells },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            background.Colour = colourProvider.Background4;
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (Enabled.Value)
                background.FadeColour(colourProvider.Background3, 200, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(colourProvider.Background4, 200, Easing.OutQuint);
            base.OnHoverLost(e);
        }

        public static OsuSpriteText Text(LocalisableString text, bool dim = false, Anchor anchor = Anchor.CentreLeft) => new TruncatingSpriteText
        {
            Anchor = anchor,
            Origin = anchor,
            RelativeSizeAxes = Axes.X,
            Padding = new MarginPadding { Horizontal = 6 },
            Text = text,
            Font = OsuFont.GetFont(size: 13),
            Alpha = dim ? 0.6f : 1,
        };
    }

    /// <summary>
    /// Text with a tooltip, for values that need a short explanation.
    /// </summary>
    internal partial class RitsuRankedTooltipText : OsuSpriteText, IHasTooltip
    {
        public LocalisableString TooltipText { get; init; }
    }
}
