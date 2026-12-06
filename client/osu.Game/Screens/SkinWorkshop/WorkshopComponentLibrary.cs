// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    public partial class WorkshopComponentLibrary : CompositeDrawable
    {
        public event Action<Type>? Picked;

        public IEnumerable<ComponentTile> Tiles => grid.Where(tile => tile.IsPresent);

        private readonly SkinnableContainer dependencySource;
        private readonly Bindable<string> search = new Bindable<string>(string.Empty);
        private FillFlowContainer<ComponentTile> grid = null!;

        public WorkshopComponentLibrary(SkinnableContainer dependencySource)
        {
            this.dependencySource = dependencySource;
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 8;

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding(12),
                    RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize), new Dimension() },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 36,
                                Margin = new MarginPadding { Bottom = 12 },
                                Child = new SearchTextBox
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Width = 220,
                                    HoldFocus = false,
                                    PlaceholderText = "Search components",
                                    Current = search,
                                },
                            },
                        },
                        new Drawable[]
                        {
                            new OsuScrollContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                ScrollbarOverlapsContent = false,
                                Child = grid = new FillFlowContainer<ComponentTile>
                                {
                                    Anchor = Anchor.TopCentre,
                                    Origin = Anchor.TopCentre,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Full,
                                    Spacing = new Vector2(10),
                                },
                            },
                        },
                    },
                },
            };

            var ruleset = dependencySource.Lookup.Ruleset;
            IEnumerable<Type> types = SerialisedDrawableInfo.GetAllToriiSkinComponents(ruleset);

            if (ruleset != null)
                types = types.Concat(SerialisedDrawableInfo.GetAllAvailableDrawables(ruleset));

            foreach (var type in types.Concat(SerialisedDrawableInfo.GetAllAvailableDrawables()))
                SkinComponentToolbox.TryAddComponent(type, addComponent);

            search.BindValueChanged(_ => applySearch(), true);
        }

        private void addComponent(Drawable component)
            => grid.Add(new ComponentTile(component, dependencySource, type => Picked?.Invoke(type)));

        private void applySearch()
        {
            string query = search.Value.Trim();

            foreach (var tile in grid)
                tile.Alpha = tile.ComponentType.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (grid.Parent is not Drawable content)
                return;

            float spacing = grid.Spacing.X;
            int columns = Math.Max(1, (int)((content.DrawWidth + spacing) / (WorkshopSkinTile.WIDTH + spacing)));
            grid.Width = columns * (WorkshopSkinTile.WIDTH + spacing) - spacing;
        }

        public partial class ComponentTile : OsuClickableContainer
        {
            private const float padding = 6;
            private const float name_height = 20;

            public Type ComponentType { get; }

            private readonly SkinComponentToolbox.ComponentPreview preview;
            private readonly Box background;

            internal ComponentTile(Drawable component, SkinnableContainer dependencySource, Action<Type> pick)
            {
                ComponentType = component.GetType();
                Size = new Vector2(WorkshopSkinTile.WIDTH, WorkshopSkinTile.PICTURE_SIZE + padding * 2 + name_height);
                Masking = true;
                CornerRadius = 6;
                TooltipText = ComponentType.Name;
                Action = () => pick(ComponentType);

                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                    new Container
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Y = padding,
                        Size = new Vector2(WorkshopSkinTile.PICTURE_SIZE),
                        Masking = true,
                        Child = preview = new SkinComponentToolbox.ComponentPreview(component, dependencySource, cacheSkinEditor: false),
                    },
                    new TruncatingSpriteText
                    {
                        Anchor = Anchor.BottomCentre,
                        Origin = Anchor.BottomCentre,
                        RelativeSizeAxes = Axes.X,
                        Padding = new MarginPadding { Horizontal = padding },
                        Y = -4,
                        Text = ComponentType.Name,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        Colour = RitsuCollectionStyle.SecondaryText,
                    },
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                preview.CentreComponent();
            }

            protected override void UpdateAfterChildren()
            {
                base.UpdateAfterChildren();
                preview.FitComponent();
            }

            protected override bool OnHover(HoverEvent e)
            {
                background.FadeColour(RitsuCollectionStyle.Control, 150, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                background.FadeColour(RitsuCollectionStyle.Raised, 150, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }
    }
}
