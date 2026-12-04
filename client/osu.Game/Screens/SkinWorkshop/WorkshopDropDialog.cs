// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: shown when files are dropped on the Skin Workshop. Each file gets the element it replaces, guessed from its name
    /// the way skins name their files, and changeable before anything is imported.
    /// </summary>
    public partial class WorkshopDropDialog : VisibilityContainer, IKeyBindingHandler<GlobalAction>
    {
        /// <summary>The "do not import this file" choice.</summary>
        public static readonly WorkshopFileTarget SKIP = new WorkshopFileTarget(WorkshopCategory.Elements, string.Empty, "Skip this file", false);

        private const int max_files = 24;

        private readonly Action<IReadOnlyList<(string Path, WorkshopFileTarget Target)>> import;

        private FillFlowContainer<FileRow> rows = null!;
        private OsuSpriteText summary = null!;
        private DialogAction importAction = null!;

        public IEnumerable<FileRow> Rows => rows;

        protected override bool StartHidden => true;

        public WorkshopDropDialog(Action<IReadOnlyList<(string Path, WorkshopFileTarget Target)>> import)
        {
            this.import = import;
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.Black.Opacity(0.6f) },
                new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Width = 620,
                    AutoSizeAxes = Axes.Y,
                    Masking = true,
                    CornerRadius = 10,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Children = new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Height = 36,
                                    Children = new Drawable[]
                                    {
                                        new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                                        new FillFlowContainer
                                        {
                                            AutoSizeAxes = Axes.Both,
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Direction = FillDirection.Horizontal,
                                            Spacing = new Vector2(8, 0),
                                            Margin = new MarginPadding { Left = 14 },
                                            Children = new Drawable[]
                                            {
                                                new SpriteIcon
                                                {
                                                    Anchor = Anchor.CentreLeft,
                                                    Origin = Anchor.CentreLeft,
                                                    Icon = FontAwesome.Solid.FileImport,
                                                    Size = new Vector2(14),
                                                    Colour = colours.Pink1,
                                                },
                                                new OsuSpriteText
                                                {
                                                    Anchor = Anchor.CentreLeft,
                                                    Origin = Anchor.CentreLeft,
                                                    Text = "Import dropped files",
                                                    Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold),
                                                },
                                                summary = new OsuSpriteText
                                                {
                                                    Anchor = Anchor.CentreLeft,
                                                    Origin = Anchor.CentreLeft,
                                                    Colour = RitsuCollectionStyle.SecondaryText,
                                                    Font = OsuFont.GetFont(size: 14),
                                                },
                                            },
                                        },
                                    },
                                },
                                new OsuScrollContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Height = 300,
                                    Child = rows = new FillFlowContainer<FileRow>
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FillDirection.Vertical,
                                        Padding = new MarginPadding { Horizontal = 14, Vertical = 8 },
                                        Spacing = new Vector2(0, 4),
                                    },
                                },
                                new FillFlowContainer
                                {
                                    AutoSizeAxes = Axes.Both,
                                    Anchor = Anchor.TopRight,
                                    Origin = Anchor.TopRight,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(18, 0),
                                    Margin = new MarginPadding { Right = 16, Top = 4, Bottom = 14 },
                                    Children = new Drawable[]
                                    {
                                        new DialogAction(FontAwesome.Solid.Times, "Cancel", RitsuCollectionStyle.SecondaryText, Hide),
                                        importAction = new DialogAction(FontAwesome.Solid.Check, "Import", colours.Pink1, Confirm),
                                    },
                                },
                            },
                        },
                    },
                },
            };
        }

        /// <summary>Adds dropped files, each with the element its name suggests. Files of an unknown kind for this style are ignored.</summary>
        public void AddFiles(IEnumerable<string> paths, WorkshopSkinStyle style)
        {
            // A new drop after the dialog closed starts a new list; a drop while it is open adds to it.
            if (State.Value == Visibility.Hidden)
                rows.Clear();

            var targets = WorkshopFileTargets.All(style).ToList();

            foreach (string path in paths)
            {
                if (rows.Count >= max_files || rows.Any(r => r.Path == path))
                    continue;

                var choices = targets.Where(t => t.Accepts(path)).ToList();
                if (choices.Count == 0)
                    continue;

                var row = new FileRow(path, choices.Prepend(SKIP), WorkshopFileTargets.Match(path, style) ?? SKIP);
                row.Target.BindValueChanged(_ => updateState());

                // Earlier rows are drawn above later ones, so an open target list covers the rows below it.
                int position = rows.Count;
                rows.Add(row);
                rows.SetLayoutPosition(row, position);
                rows.ChangeChildDepth(row, position);
            }

            updateState();
        }

        public void Confirm()
        {
            // When two files point at the same element, the later one wins, as it would importing them one after the other.
            var chosen = rows.Where(r => r.Target.Value != SKIP)
                             .GroupBy(r => r.Target.Value)
                             .Select(g => (g.Last().Path, g.Key))
                             .ToList();

            if (chosen.Count == 0)
                return;

            Hide();
            import(chosen);
        }

        private void updateState()
        {
            int files = rows.Count;
            int chosen = rows.Count(r => r.Target.Value != SKIP);

            summary.Text = files == 1 ? "1 file" : $"{files} files";
            importAction.Text = chosen <= 1 ? "Import" : $"Import {chosen}";
            importAction.Enabled.Value = chosen > 0;
        }

        protected override void PopIn() => this.FadeIn(200, Easing.OutQuint);

        protected override void PopOut() => this.FadeOut(200, Easing.OutQuint);

        // The dialog takes all input while it is shown.
        protected override bool OnMouseDown(MouseDownEvent e) => true;
        protected override bool OnClick(ClickEvent e) => true;
        protected override bool OnScroll(ScrollEvent e) => true;
        protected override bool OnHover(HoverEvent e) => true;

        // Escape and Enter arrive as the game's Back and Select actions, before the screen sees them.
        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Repeat || State.Value != Visibility.Visible)
                return false;

            switch (e.Action)
            {
                case GlobalAction.Back:
                    Hide();
                    return true;

                case GlobalAction.Select:
                    Confirm();
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        public partial class FileRow : CompositeDrawable
        {
            public readonly string Path;
            public Framework.Bindables.Bindable<WorkshopFileTarget> Target => dropdown.Current;

            private readonly TargetDropdown dropdown;

            public FileRow(string path, IEnumerable<WorkshopFileTarget> choices, WorkshopFileTarget initial)
            {
                Path = path;
                RelativeSizeAxes = Axes.X;
                Height = 44;

                bool image = choices.Any(t => t != SKIP && t.Image);

                InternalChildren = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 6,
                        Child = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 12 },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 24),
                            new Dimension(),
                            new Dimension(GridSizeMode.Absolute, 260),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new SpriteIcon
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Icon = image ? FontAwesome.Regular.Image : FontAwesome.Solid.Music,
                                    Size = new Vector2(14),
                                    Colour = RitsuCollectionStyle.SecondaryText,
                                },
                                new TruncatingSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    RelativeSizeAxes = Axes.X,
                                    Padding = new MarginPadding { Right = 10 },
                                    Text = System.IO.Path.GetFileName(path),
                                    Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                },
                                dropdown = new TargetDropdown
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    RelativeSizeAxes = Axes.X,
                                    Items = choices,
                                    Current = { Value = initial },
                                },
                            },
                        },
                    },
                };
            }
        }

        private partial class TargetDropdown : OsuDropdown<WorkshopFileTarget>
        {
            protected override LocalisableString GenerateItemText(WorkshopFileTarget item)
                => item == SKIP ? item.Name : $"{item.Category.GetLocalisableDescription()}: {item.Name}";

            protected override DropdownMenu CreateMenu() => base.CreateMenu().With(m => m.MaxHeight = 220);
        }

        private partial class DialogAction : OsuClickableContainer
        {
            private readonly OsuSpriteText text;

            public LocalisableString Text
            {
                set => text.Text = value;
            }

            public DialogAction(IconUsage icon, LocalisableString label, Color4 colour, Action action)
            {
                AutoSizeAxes = Axes.Both;
                Action = action;
                Colour = colour;

                Child = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Children = new Drawable[]
                    {
                        new SpriteIcon { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Icon = icon, Size = new Vector2(12) },
                        text = new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = label,
                            Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                        },
                    },
                };

                Enabled.BindValueChanged(e => this.FadeTo(e.NewValue ? 1 : 0.4f, 150), true);
            }
        }
    }
}
