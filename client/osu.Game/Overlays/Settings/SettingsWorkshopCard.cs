// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;

namespace osu.Game.Overlays.Settings
{
    /// <summary>
    /// A large entry to a screen of its own, weightier than a button.
    /// </summary>
    public partial class SettingsWorkshopCard : OsuClickableContainer, IFilterable
    {
        public readonly LocalisableString Title;

        private readonly LocalisableString description;
        private readonly IconUsage icon;

        public IEnumerable<string> Keywords { get; init; } = Enumerable.Empty<string>();

        public IEnumerable<LocalisableString> FilterTerms => Keywords.Select(k => (LocalisableString)k).Prepend(description).Prepend(Title);

        private bool matchingFilter = true;

        public bool MatchingFilter
        {
            set
            {
                if (value == matchingFilter)
                    return;

                matchingFilter = value;
                Invalidate(Invalidation.Presence);
            }
        }

        public override bool IsPresent => base.IsPresent && matchingFilter;

        public bool FilteringActive { get; set; }

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        private Box background = null!;
        private Container body = null!;
        private SpriteIcon iconSprite = null!;

        public SettingsWorkshopCard(LocalisableString title, LocalisableString description, IconUsage icon)
            : base(HoverSampleSet.Button)
        {
            Title = title;
            this.description = description;
            this.icon = icon;

            Height = 112;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            OsuTextFlowContainer text;

            Child = body = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 8,
                BorderThickness = 2,
                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding { Horizontal = 12 },
                        Spacing = new Vector2(0, 7),
                        Children = new Drawable[]
                        {
                            iconSprite = new SpriteIcon { Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, Icon = icon, Size = new Vector2(20) },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Text = Title,
                                Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
                            },
                            text = new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 12))
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                TextAnchor = Anchor.TopCentre,
                            },
                        },
                    },
                },
            };

            text.AddText(description);
            updateColours();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            colourProvider.ColoursChanged += updateColours;
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateColours();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateColours();
            base.OnHoverLost(e);
        }

        private void updateColours()
        {
            background.FadeColour(IsHovered ? colourProvider.Colour4 : colourProvider.Dark3, 200, Easing.OutQuint);
            body.BorderColour = IsHovered ? colourProvider.Content1 : colourProvider.Highlight1;
            iconSprite.Colour = colourProvider.Light1;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && colourProvider != null)
                colourProvider.ColoursChanged -= updateColours;

            base.Dispose(isDisposing);
        }
    }
}
