// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>Ritsu: a row of the workshops' category lists: icon, name, a pink border while selected and a pink dot while changed.</summary>
    public partial class WorkshopListRow : OsuClickableContainer
    {
        /// <summary>The pink dot shown while what the row stands for differs from its default.</summary>
        public Drawable ChangedDot { get; private set; } = null!;

        public bool Selected { get; private set; }

        private Box background = null!;
        private Container border = null!;

        private readonly IconUsage icon;
        private readonly LocalisableString text;

        public WorkshopListRow(IconUsage icon, LocalisableString text)
        {
            this.icon = icon;
            this.text = text;
            RelativeSizeAxes = Axes.X;
            Height = 40;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            Masking = true;
            CornerRadius = 6;

            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                new SpriteIcon
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    X = 14,
                    Size = new Vector2(14),
                    Icon = icon,
                    Colour = RitsuCollectionStyle.SecondaryText,
                },
                new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    X = 40,
                    Text = text,
                    Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                },
                ChangedDot = new Circle
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    X = -14,
                    Size = new Vector2(8),
                    Colour = colours.Pink1,
                    Alpha = 0,
                },
                border = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 6,
                    BorderThickness = 2,
                    BorderColour = colours.Pink1,
                    Alpha = 0,
                    Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true },
                },
            };
        }

        public void UpdateState(bool selected, bool changed)
        {
            Selected = selected;
            border.FadeTo(selected ? 1 : 0, 150, Easing.OutQuint);
            ChangedDot.FadeTo(changed ? 1 : 0, 150, Easing.OutQuint);
            updateBackground();
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateBackground();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateBackground();
            base.OnHoverLost(e);
        }

        private void updateBackground() => background.FadeColour(IsHovered || Selected ? RitsuCollectionStyle.Control : RitsuCollectionStyle.Raised, 150, Easing.OutQuint);
    }
}
