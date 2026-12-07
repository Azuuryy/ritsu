// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Screens.Edit;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the right column of the Gameplay category (Skin Workshop interfaces, part 1): the interface versions, the draft's layers,
    /// and the settings of the selected element.
    /// </summary>
    public partial class WorkshopGameplayPanel : CompositeDrawable
    {
        public WorkshopInterfaceVersionList Versions { get; private set; } = null!;

        /// <summary>The draft's layers, while an editor is attached.</summary>
        public RitsuLayersSection? Layers { get; private set; }

        public ElementSection Element { get; private set; } = null!;

        /// <summary>The Play menu's starting point, while an editor with one is attached (interface sets, part 2a).</summary>
        public WorkshopOptionSwitch<RitsuComponentVersion>? StartingPoint { get; private set; }

        /// <summary>Whether the layout's sections show: a category without a layout (Results) shows <see cref="Extra"/> instead.</summary>
        public readonly BindableBool ShowsLayout = new BindableBool(true);

        private Container layersHolder = null!;
        private Container startHolder = null!;
        private Container extraHolder = null!;
        private FillFlowContainer layoutSections = null!;
        private WorkshopInterfaceEditor? editor;

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                new OsuScrollContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding(10),
                        Spacing = new Vector2(0, 14),
                        Children = new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 190,
                                Masking = true,
                                CornerRadius = 6,
                                Child = Versions = new WorkshopInterfaceVersionList { RelativeSizeAxes = Axes.Both },
                            },
                            extraHolder = new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                            },
                            layoutSections = new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 14),
                                Children = new Drawable[]
                                {
                                    startHolder = new Container
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                    },
                                    layersHolder = new Container
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                    },
                                    Element = new ElementSection(),
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            ShowsLayout.BindValueChanged(s =>
            {
                layoutSections.Alpha = s.NewValue ? 1 : 0;
                extraHolder.Alpha = s.NewValue ? 0 : 1;
            }, true);
        }

        /// <summary>What shows below the sets in place of the layout's sections, while <see cref="ShowsLayout"/> is off.</summary>
        public Drawable? Extra
        {
            get => extraHolder.Children.FirstOrDefault();
            set
            {
                extraHolder.Clear(false);

                if (value != null)
                    extraHolder.Add(value);
            }
        }

        protected override void Update()
        {
            base.Update();

            // The draft has no bindable (undo replaces it): follow it here.
            if (StartingPoint != null && editor?.StartingPoint is RitsuComponentVersion start)
                StartingPoint.Current.Value = start;
        }

        /// <summary>Shows the versions, layers and selection of <paramref name="value"/>, or nothing.</summary>
        public void Attach(WorkshopInterfaceEditor? value)
        {
            detach();
            editor = value;

            startHolder.Clear();
            StartingPoint = null;

            if (editor?.StartingPoint is RitsuComponentVersion current)
            {
                var attached = editor;

                startHolder.Child = StartingPoint = new WorkshopOptionSwitch<RitsuComponentVersion>("Starting point", new[]
                {
                    (RitsuComponentVersion.Lazer, "lazer", "Show every component in its lazer version, where the screen puts it"),
                    (RitsuComponentVersion.Stable, "stable", "Show every component in its stable version, where the screen puts it"),
                })
                {
                    Picked = v => attached.SetStartingPoint(v),
                };
                StartingPoint.Current.Value = current;
            }

            if (editor != null)
            {
                editor.SessionChanged += rebuildLayers;
                editor.SelectedComponents.CollectionChanged += selectionChanged;
                Versions.ActivateRequested += editor.Activate;
                Versions.NewVersionRequested += editor.NewVersion;
                Versions.RenameRequested += editor.Rename;
                Versions.DuplicateRequested += editor.Duplicate;
                Versions.DeleteConfirmed += editor.Delete;
            }

            rebuildLayers();
            selectionChanged(null, null!);
        }

        private void detach()
        {
            if (editor != null)
            {
                editor.SessionChanged -= rebuildLayers;
                editor.SelectedComponents.CollectionChanged -= selectionChanged;
                Versions.ActivateRequested -= editor.Activate;
                Versions.NewVersionRequested -= editor.NewVersion;
                Versions.RenameRequested -= editor.Rename;
                Versions.DuplicateRequested -= editor.Duplicate;
                Versions.DeleteConfirmed -= editor.Delete;
            }

            editor = null;
        }

        private void rebuildLayers()
        {
            layersHolder.Clear();
            Layers = null;

            if (editor?.Session is RitsuInterfaceEditSession session)
                layersHolder.Child = Layers = new RitsuLayersSection(session, editor.SelectedComponents);

            Element.Show(editor, null);
        }

        private void selectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
            => Scheduler.AddOnce(() => Element.Show(editor, editor?.SelectedComponents.Count == 1 ? editor.SelectedComponents[0] as Drawable : null));

        protected override void Dispose(bool isDisposing)
        {
            detach();
            base.Dispose(isDisposing);
        }

        /// <summary>The selected element: its name, what it follows, and its own settings.</summary>
        public partial class ElementSection : CompositeDrawable
        {
            /// <summary>The element shown, if one is selected alone.</summary>
            public Drawable? Shown { get; private set; }

            public FollowsSwitch Follows { get; private set; } = null!;

            /// <summary>The version of one of the screen's own components, shown first when its frame is selected.</summary>
            public VersionSwitch VersionChoice { get; private set; } = null!;

            /// <summary>Where the element is anchored; null for the closest point.</summary>
            public PositionGrid AnchorChoice { get; private set; } = null!;

            public PositionGrid OriginChoice { get; private set; } = null!;

            // Set while the controls show the selected element, so showing it is not taken as an edit.
            private bool showing;

            private OsuSpriteText summary = null!;
            private OsuSpriteText hint = null!;
            private FillFlowContainer content = null!;
            private Container settings = null!;
            private WorkshopInterfaceEditor? editor;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public ElementSection()
            {
                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                InternalChild = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 10),
                    Children = new Drawable[]
                    {
                        WorkshopCategoryList.CreateHeader(out _, out var title, out summary, colours, FontAwesome.Solid.MousePointer),
                        hint = new OsuSpriteText
                        {
                            Text = "Select an element on the preview",
                            Font = OsuFont.GetFont(size: 14),
                            Colour = RitsuCollectionStyle.SecondaryText,
                        },
                        content = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 10),
                            Children = new Drawable[]
                            {
                                VersionChoice = new VersionSwitch(),
                                Follows = new FollowsSwitch(),
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(24, 0),
                                    Children = new Drawable[]
                                    {
                                        AnchorChoice = new PositionGrid("Anchor", "The point of the screen (or playfield) the element keeps its distance from", allowsClosest: true),
                                        OriginChoice = new PositionGrid("Origin", "The point of the element its position and rotation refer to", allowsClosest: false),
                                    },
                                },
                                settings = new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                },
                            },
                        },
                    },
                };

                title.Text = "Element";
                VersionChoice.Changed = version =>
                {
                    if (Shown is RitsuMainComponent frame)
                        editor?.SetVersion(frame.ComponentID.Value, version);
                };
                Follows.Changed = follows =>
                {
                    if (Shown != null)
                        editor?.Session?.SetFollowsPlayfield(new[] { Shown }, follows);
                };
                AnchorChoice.Current.BindValueChanged(c => edit(item => SkinSelectionHandler.SetAnchor(item, c.NewValue)));
                OriginChoice.Current.BindValueChanged(c =>
                {
                    if (c.NewValue is Anchor origin)
                        edit(item => SkinSelectionHandler.SetOrigin(item, origin));
                });
                Show(null, null);
            }

            private void edit(System.Action<ISerialisableDrawable> change)
            {
                if (showing || editor == null || Shown is not ISerialisableDrawable item)
                    return;

                editor.BeginChange();
                change(item);
                editor.EndChange();
            }


            public void Show(WorkshopInterfaceEditor? owner, Drawable? element)
            {
                editor = owner;
                Shown = element;

                if (!IsLoaded && content == null)
                    return;

                settings.Clear();

                bool shown = element != null && owner?.Session != null;
                content.Alpha = shown ? 1 : 0;
                hint.Alpha = shown ? 0 : 1;
                summary.Text = !shown ? string.Empty : element is RitsuMainComponent frame ? frame.DisplayName : element!.GetType().Name;

                if (!shown)
                    return;

                Follows.Current.Value = owner!.Session!.FollowsPlayfield(element!);
                Follows.Alpha = owner.HasPlayfield ? 1 : 0;

                if (element is RitsuMainComponent shownFrame)
                {
                    VersionChoice.Alpha = 1;
                    VersionChoice.Show(RitsuSongSelectComponents.VersionsOf(shownFrame.ComponentID.Value), shownFrame.Version.Value);
                }
                else
                    VersionChoice.Alpha = 0;

                showing = true;
                AnchorChoice.Current.Value = element is ISerialisableDrawable { UsesFixedAnchor: true } ? element.Anchor : null;
                OriginChoice.Current.Value = element!.Origin;
                showing = false;

                // The settings record their changes in the interface's undo history.
                settings.Child = new ChangeHandlerScope(owner)
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Child = new SkinSettingsToolbox(element!),
                };
            }
        }

        /// <summary>A 3×3 grid picking one of the nine points of a box; for an anchor, also "Closest" (null), which follows the element as it moves.</summary>
        public partial class PositionGrid : CompositeDrawable
        {
            public static readonly Anchor[] POSITIONS =
            {
                Anchor.TopLeft, Anchor.TopCentre, Anchor.TopRight,
                Anchor.CentreLeft, Anchor.Centre, Anchor.CentreRight,
                Anchor.BottomLeft, Anchor.BottomCentre, Anchor.BottomRight,
            };

            private const float cell_size = 18;
            private const float cell_spacing = 5;

            public readonly Bindable<Anchor?> Current = new Bindable<Anchor?>();

            /// <summary>The "Closest" choice, for an anchor.</summary>
            public OsuClickableContainer? ClosestButton { get; private set; }

            private readonly string caption;
            private readonly string tooltip;
            private readonly bool allowsClosest;
            private readonly Dictionary<Anchor, Cell> cells = new Dictionary<Anchor, Cell>();

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public PositionGrid(string caption, string tooltip, bool allowsClosest)
            {
                this.caption = caption;
                this.tooltip = tooltip;
                this.allowsClosest = allowsClosest;
                AutoSizeAxes = Axes.Both;
            }

            public Cell CellFor(Anchor position) => cells[position];

            [BackgroundDependencyLoader]
            private void load()
            {
                var grid = new Container
                {
                    Size = new Vector2(cell_size * 3 + cell_spacing * 4),
                    Masking = true,
                    CornerRadius = 6,
                    Child = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                };

                for (int i = 0; i < POSITIONS.Length; i++)
                {
                    var position = POSITIONS[i];
                    var cell = cells[position] = new Cell(position)
                    {
                        Position = new Vector2(cell_spacing + i % 3 * (cell_size + cell_spacing), cell_spacing + i / 3 * (cell_size + cell_spacing)),
                        Size = new Vector2(cell_size),
                        Action = () => Current.Value = position,
                    };
                    grid.Add(cell);
                }

                var flow = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Text = caption,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                        },
                        new OsuClickableContainer { AutoSizeAxes = Axes.Both, Child = grid, TooltipText = tooltip },
                    },
                };

                if (allowsClosest)
                {
                    OsuSpriteText label;

                    flow.Add(ClosestButton = new OsuClickableContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Child = label = new OsuSpriteText { Text = "Closest", Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold) },
                        TooltipText = "Follows the element as it moves: the nearest point of the nine",
                        Action = () => Current.Value = null,
                    });

                    Current.BindValueChanged(c => label.FadeColour(c.NewValue == null ? colours.Pink1 : RitsuCollectionStyle.SecondaryText, 100), true);
                }

                InternalChild = flow;

                Current.BindValueChanged(c =>
                {
                    foreach (var (position, cell) in cells)
                        cell.SetSelected(c.NewValue == position, colours.Pink1);
                }, true);
            }

            public partial class Cell : OsuClickableContainer
            {
                public readonly Anchor Point;

                private readonly Box box;

                public Cell(Anchor position)
                {
                    Point = position;
                    Masking = true;
                    CornerRadius = 4;
                    Child = box = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Control };
                }

                public void SetSelected(bool selected, Colour4 accent) => box.FadeColour(selected ? accent : RitsuCollectionStyle.Control, 100);

                protected override bool OnHover(Framework.Input.Events.HoverEvent e)
                {
                    box.FadeTo(0.75f, 100);
                    return base.OnHover(e);
                }

                protected override void OnHoverLost(Framework.Input.Events.HoverLostEvent e)
                {
                    box.FadeTo(1, 100);
                    base.OnHoverLost(e);
                }
            }
        }

        /// <summary>Gives its content the editor as the undo history, which this column does not sit under.</summary>
        private partial class ChangeHandlerScope : Container
        {
            private readonly IEditorChangeHandler handler;

            public ChangeHandlerScope(IEditorChangeHandler handler)
            {
                this.handler = handler;
            }

            protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
            {
                var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
                dependencies.CacheAs(handler);
                return dependencies;
            }
        }

        /// <summary>"Follows: the screen / the playfield", a two-way switch.</summary>
        /// <summary>Ritsu: the versions of one of a screen's own components, the shown one in pink (Interface Workshop, part 1a).</summary>
        public partial class VersionSwitch : CompositeDrawable
        {
            /// <summary>Called when the player picks another version.</summary>
            public System.Action<RitsuComponentVersion>? Changed;

            private FillFlowContainer options = null!;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public VersionSwitch()
            {
                RelativeSizeAxes = Axes.X;
                Height = 26;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                InternalChild = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(12, 0),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = "Version",
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                        },
                        options = new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(12, 0),
                        },
                    },
                };
            }

            /// <summary>The version buttons, in order (tests).</summary>
            public IEnumerable<OsuClickableContainer> Options => options.OfType<OsuClickableContainer>();

            public void Show(IReadOnlyList<RitsuComponentVersion> versions, RitsuComponentVersion shown)
            {
                options.Clear();

                foreach (var version in versions)
                {
                    options.Add(new OsuClickableContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        AutoSizeAxes = Axes.Both,
                        Child = new OsuSpriteText
                        {
                            Text = version == RitsuComponentVersion.Lazer ? "lazer" : "stable",
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                            Colour = version == shown ? colours.Pink1 : RitsuCollectionStyle.SecondaryText,
                        },
                        Action = () =>
                        {
                            if (version != shown)
                                Changed?.Invoke(version);
                        },
                        TooltipText = versions.Count > 1 ? $"Show the {version.ToString().ToLowerInvariant()} version, where the screen puts it" : "The only version of this component",
                    });
                }
            }
        }

        public partial class FollowsSwitch : CompositeDrawable
        {
            /// <summary>True when the element follows the playfield.</summary>
            public readonly Bindable<bool> Current = new Bindable<bool>();

            /// <summary>Called when the player picks the other side.</summary>
            public System.Action<bool>? Changed;

            public OsuClickableContainer ScreenButton { get; private set; } = null!;
            public OsuClickableContainer PlayfieldButton { get; private set; } = null!;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public FollowsSwitch()
            {
                RelativeSizeAxes = Axes.X;
                Height = 26;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                InternalChild = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(12, 0),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = "Follows",
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                        },
                        ScreenButton = option("the screen", false),
                        PlayfieldButton = option("the playfield", true),
                    },
                };
            }

            private OsuClickableContainer option(string text, bool playfield)
            {
                OsuSpriteText label;

                var button = new OsuClickableContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Child = label = new OsuSpriteText
                    {
                        Text = text,
                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                    },
                    Action = () =>
                    {
                        if (Current.Value != playfield)
                            Changed?.Invoke(playfield);
                    },
                    TooltipText = playfield ? "Drawn under the HUD; keeps its size relative to the playfield" : "Drawn with the HUD; keeps its size on screen",
                };

                Current.BindValueChanged(c => label.FadeColour(c.NewValue == playfield ? colours.Pink1 : RitsuCollectionStyle.SecondaryText, 100), true);
                return button;
            }
        }
    }
}
