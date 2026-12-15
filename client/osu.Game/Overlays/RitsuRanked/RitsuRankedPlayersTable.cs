// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Offline.Ranked;
using osu.Game.Overlays.Rankings.Tables;
using osu.Game.Resources.Localisation.Web;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Overlays.RitsuRanked
{
    /// <summary>
    /// The Ranked players, ordered by ranked score, in the rankings table's layout.
    /// </summary>
    internal partial class RitsuRankedPlayersTable : RankingsTable<RitsuRankedPlayer>
    {
        private readonly long? ownOsuId;
        private readonly Action<long, string> select;

        /// <summary>
        /// The player's own row, once loaded, if they are in the list.
        /// </summary>
        public Drawable? OwnRow { get; private set; }

        public RitsuRankedPlayersTable(IReadOnlyList<RitsuRankedPlayer> players, long? ownOsuId, Action<long, string> select)
            : base(1, players)
        {
            this.ownOsuId = ownOsuId;
            this.select = select;
        }

        protected override RankingsTableColumn[] CreateAdditionalHeaders() => new[]
        {
            new RankingsTableColumn(RankingsStrings.StatAccuracy, Anchor.Centre, new Dimension(GridSizeMode.AutoSize)),
            new RankingsTableColumn(RankingsStrings.StatPlayCount, Anchor.Centre, new Dimension(GridSizeMode.AutoSize)),
            new RankingsTableColumn(RankingsStrings.StatRankedScore, Anchor.Centre, new Dimension(GridSizeMode.AutoSize), true),
            new RankingsTableColumn("SS", Anchor.Centre, new Dimension(GridSizeMode.AutoSize)),
            new RankingsTableColumn("S", Anchor.Centre, new Dimension(GridSizeMode.AutoSize)),
            new RankingsTableColumn("A", Anchor.Centre, new Dimension(GridSizeMode.AutoSize)),
        };

        protected override Drawable[] CreateAdditionalContent(RitsuRankedPlayer item) => new Drawable[]
        {
            new ColouredRowText { Text = item.Accuracy.FormatAccuracy() },
            new ColouredRowText { Text = item.PlayCount.ToLocalisableString(@"N0") },
            new RowText { Text = item.RankedScore.ToLocalisableString(@"N0") },
            new ColouredRowText { Text = item.Grades.Ss.ToLocalisableString(@"N0") },
            new ColouredRowText { Text = item.Grades.S.ToLocalisableString(@"N0") },
            new ColouredRowText { Text = item.Grades.A.ToLocalisableString(@"N0") },
        };

        protected override CountryCode GetCountryCode(RitsuRankedPlayer item) => RitsuRankedBeatmapLookup.Country(item.CountryCode);

        protected override Drawable[] CreateFlagContent(RitsuRankedPlayer item)
        {
            var name = new OsuHoverContainer
            {
                AutoSizeAxes = Axes.Both,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Action = () => select(item.OsuId, item.Username),
                TooltipText = "See this player's scores",
                Child = new OsuSpriteText
                {
                    Text = item.Username,
                    Font = OsuFont.GetFont(size: TEXT_SIZE, weight: item.OsuId == ownOsuId ? FontWeight.Bold : FontWeight.Regular, italics: true),
                },
            };

            if (item.OsuId == ownOsuId)
                OwnRow = name;

            return new Drawable[] { name };
        }
    }

    /// <summary>
    /// The player's own line, pinned at the bottom of the players tab while their row is out of view.
    /// </summary>
    internal partial class RitsuRankedPinnedRow : CompositeDrawable
    {
        private readonly FillFlowContainer content;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public RitsuRankedPinnedRow()
        {
            RelativeSizeAxes = Axes.X;
            Height = 36;
            Alpha = 0;
            Padding = new MarginPadding { Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING, Bottom = 8 };

            InternalChild = new Container
            {
                RelativeSizeAxes = Axes.Both,
                CornerRadius = 6,
                Masking = true,
                EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                {
                    Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                    Colour = osuTK.Graphics.Color4.Black.Opacity(0.4f),
                    Radius = 8,
                },
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.Black },
                    content = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(16, 0),
                        Padding = new MarginPadding { Horizontal = 12 },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            ((Box)((Container)InternalChild).Children[0]).Colour = colourProvider.Background3;
        }

        public void SetPlayer(RitsuRankedPlayer player)
        {
            content.Children = new Drawable[]
            {
                text($"#{player.Position}", FontWeight.Bold),
                new UpdateableFlag(RitsuRankedBeatmapLookup.Country(player.CountryCode)) { Size = new Vector2(28, 20), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                text(player.Username, FontWeight.Bold),
                text(player.Accuracy.FormatAccuracy().ToString(), FontWeight.Regular),
                text($"{player.PlayCount:N0} plays", FontWeight.Regular),
                text($"{player.RankedScore:N0}", FontWeight.SemiBold),
            };
        }

        private static OsuSpriteText text(string value, FontWeight weight) => new OsuSpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Text = value,
            Font = OsuFont.GetFont(size: 13, weight: weight),
        };
    }
}
