// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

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
using osu.Game.Skinning;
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

        private Container layersHolder = null!;
        private WorkshopGameplayEditor? editor;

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
                            layersHolder = new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                            },
                            Element = new ElementSection(),
                        },
                    },
                },
            };
        }

        /// <summary>Shows the versions, layers and selection of <paramref name="value"/>, or nothing.</summary>
        public void Attach(WorkshopGameplayEditor? value)
        {
            detach();
            editor = value;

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

            private OsuSpriteText summary = null!;
            private OsuSpriteText hint = null!;
            private FillFlowContainer content = null!;
            private Container settings = null!;
            private WorkshopGameplayEditor? editor;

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
                                Follows = new FollowsSwitch(),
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
                Follows.Changed = follows =>
                {
                    if (Shown != null)
                        editor?.Session?.SetFollowsPlayfield(new[] { Shown }, follows);
                };
                Show(null, null);
            }

            public void Show(WorkshopGameplayEditor? owner, Drawable? element)
            {
                editor = owner;
                Shown = element;

                if (!IsLoaded && content == null)
                    return;

                settings.Clear();

                bool shown = element != null && owner?.Session != null;
                content.Alpha = shown ? 1 : 0;
                hint.Alpha = shown ? 0 : 1;
                summary.Text = shown ? element!.GetType().Name : string.Empty;

                if (!shown)
                    return;

                Follows.Current.Value = owner!.Session!.FollowsPlayfield(element!);
                // Anchor and origin stay in the right-click menu on the preview, as in the skin editor.
                settings.Child = new SkinSettingsToolbox(element!);
            }
        }

        /// <summary>"Follows: the screen / the playfield", a two-way switch.</summary>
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
