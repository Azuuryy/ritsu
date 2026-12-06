// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// The left side of the Skin Workshop: the categories which apply to the selected skin.
    /// A pink dot marks a category whose values differ from the skin.
    /// </summary>
    public partial class WorkshopCategoryList : CompositeDrawable
    {
        public readonly Bindable<WorkshopCategory> Current = new Bindable<WorkshopCategory>();
        public readonly Bindable<WorkshopSkinStyle> Style = new Bindable<WorkshopSkinStyle>();
        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());

        /// <summary>Ritsu: whether the Gameplay category is offered (needs the interface store). Set before loading.</summary>
        public bool GameplayAvailable { get; init; } = true;

        private FillFlowContainer<CategoryRow> flow = null!;

        /// <summary>The categories shown for the current style.</summary>
        public WorkshopCategory[] VisibleCategories => flow.Where(r => r.IsPresent).Select(r => r.Category).ToArray();

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(10),
                    Spacing = new Vector2(0, 10),
                    Children = new Drawable[]
                    {
                        CreateHeader(out _, out var headerTitle, out _, colours, FontAwesome.Solid.ThList),
                        flow = new FillFlowContainer<CategoryRow>
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 5),
                            ChildrenEnumerable = Enum.GetValues<WorkshopCategory>().Select(c => new CategoryRow(c) { Action = () => Current.Value = c }),
                        },
                    },
                },
            };

            headerTitle.Text = "Categories";
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Style.BindValueChanged(_ => updateVisibility(), true);
            Current.BindValueChanged(_ => updateState(), true);
            Draft.BindValueChanged(_ => updateState(), true);
        }

        private void updateVisibility()
        {
            // Ritsu: imported sample replacements are available for every skin family.
            foreach (var row in flow)
                // Ritsu: Sounds contains imported sample replacements for every skin family.
                row.Alpha = row.Category == WorkshopCategory.Gameplay ? (GameplayAvailable ? 1 : 0)
                    : row.Category == WorkshopCategory.Sounds || WorkshopSettingsPanel.HasContent(row.Category, Style.Value) ? 1 : 0;

            // The selected category may not apply to the new style: fall back to the first retouch category shown.
            if (!WorkshopSettingsPanel.HasContent(Current.Value, Style.Value) || (Current.Value == WorkshopCategory.Gameplay && !GameplayAvailable))
                Current.Value = Enum.GetValues<WorkshopCategory>().First(c => c != WorkshopCategory.Gameplay && WorkshopSettingsPanel.HasContent(c, Style.Value));
        }

        private void updateState()
        {
            foreach (var row in flow)
                row.UpdateState(row.Category == Current.Value, WorkshopSettingsPanel.HasValues(Draft.Value, row.Category));
        }

        public static IconUsage IconFor(WorkshopCategory category)
        {
            switch (category)
            {
                case WorkshopCategory.Gameplay:
                    return FontAwesome.Solid.Gamepad;

                case WorkshopCategory.Circles:
                    return FontAwesome.Regular.Circle;

                case WorkshopCategory.Sliders:
                    return FontAwesome.Solid.ArrowsAltH;

                case WorkshopCategory.Spinners:
                    return FontAwesome.Solid.Sync;

                case WorkshopCategory.Cursor:
                    return FontAwesome.Solid.MousePointer;

                case WorkshopCategory.Sounds:
                    return FontAwesome.Solid.VolumeUp;

                case WorkshopCategory.Elements:
                default:
                    return FontAwesome.Solid.LayerGroup;
            }
        }

        /// <summary>
        /// The sheared 36 px header of the Ritsu list panels: pink icon, name, then a short summary in secondary text.
        /// </summary>
        internal static Drawable CreateHeader(out SpriteIcon icon, out OsuSpriteText title, out OsuSpriteText summary, OsuColour colours, IconUsage? iconUsage = null)
            => new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 36,
                Masking = true,
                CornerRadius = 6,
                Shear = OsuGame.SHEAR,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Shear = -OsuGame.SHEAR,
                        Direction = FillDirection.Horizontal,
                        Padding = new MarginPadding { Horizontal = 14 },
                        Spacing = new Vector2(10, 0),
                        Children = new Drawable[]
                        {
                            icon = new SpriteIcon
                            {
                                Size = new Vector2(14),
                                Colour = colours.Pink1,
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Icon = iconUsage ?? FontAwesome.Solid.Circle,
                            },
                            title = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold),
                            },
                            summary = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Font = OsuFont.GetFont(size: 14),
                                Colour = RitsuCollectionStyle.SecondaryText,
                            },
                        },
                    },
                },
            };

        public partial class CategoryRow : OsuClickableContainer
        {
            public readonly WorkshopCategory Category;

            /// <summary>The pink dot shown while the category's values differ from the skin.</summary>
            public Drawable ChangedDot { get; private set; } = null!;

            public bool Selected { get; private set; }

            private Box background = null!;
            private Container border = null!;

            public CategoryRow(WorkshopCategory category)
            {
                Category = category;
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
                        Icon = IconFor(Category),
                        Colour = RitsuCollectionStyle.SecondaryText,
                    },
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        X = 40,
                        Text = Category.GetLocalisableDescription(),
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

                TooltipText = "A pink dot means this category differs from the skin";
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
}
