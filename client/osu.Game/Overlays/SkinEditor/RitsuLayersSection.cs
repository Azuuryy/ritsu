// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Overlays.SkinEditor
{
    public partial class RitsuLayersSection : CompositeDrawable
    {
        private readonly RitsuInterfaceEditSession session;
        private readonly BindableList<ISerialisableDrawable> selection;
        private readonly HashSet<string?> expanded = new HashSet<string?>();
        private readonly List<LayerRow> rows = new List<LayerRow>();
        private readonly List<ElementRow> elementRows = new List<ElementRow>();
        private readonly FillFlowContainer content = verticalFlow(2);
        private readonly FillFlowContainer list = verticalFlow(2);
        private readonly Container dragGhost;
        private readonly TruncatingSpriteText dragLabel;

        private (IBindableList<ISerialisableDrawable> Components, bool FollowsPlayfield)[] sources = Array.Empty<(IBindableList<ISerialisableDrawable>, bool)>();
        private LayerRow? dropTarget;
        private ElementRow? elementDropTarget;
        private bool choosingCurrentLayer;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public RitsuLayersSection(RitsuInterfaceEditSession session, BindableList<ISerialisableDrawable> selection)
        {
            this.session = session;
            this.selection = selection.GetBoundCopy();
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            InternalChildren = new Drawable[]
            {
                content,
                dragGhost = new Container
                {
                    Size = new Vector2(144, 26),
                    BypassAutoSizeAxes = Axes.Both,
                    Depth = -1,
                    Alpha = 0,
                    Masking = true,
                    CornerRadius = 4,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.DropTarget },
                        dragLabel = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Padding = new MarginPadding { Horizontal = 7 },
                            Font = OsuFont.GetFont(size: 13),
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            content.Children = new[] { createHeader(), list };

            sources = session.ShownComponents().ToArray();
            foreach (var source in sources)
                source.Components.CollectionChanged += componentsChanged;

            session.DraftChanged += draftChanged;
            session.Reloaded += queueRebuild;
            selection.BindCollectionChanged((_, _) => updateHighlights());
            rebuild();
        }

        private void componentsChanged(object? sender, NotifyCollectionChangedEventArgs args) => queueRebuild();

        private void draftChanged()
        {
            if (choosingCurrentLayer)
                updateHighlights();
            else
                queueRebuild();
        }

        private void queueRebuild() => Scheduler.AddOnce(rebuild);

        private string? shownLayerOf(Drawable drawable) => RitsuInterfaceLayouts.LayerOf(drawable) ?? session.CurrentLayer;

        private void rebuild()
        {
            finishDrag();
            rows.Clear();
            elementRows.Clear();
            list.Clear();

            var layers = session.Draft?.Layers;
            var shown = sources.SelectMany(source => source.Components.OfType<Drawable>()
                                                           .Reverse().OrderBy(d => d.Depth)
                                                           .Select(d => (Drawable: d, source.FollowsPlayfield)))
                               .ToLookup(item => shownLayerOf(item.Drawable));

            if (layers == null || layers.Count == 0)
                addRow(null, 0, 1, shown[null]);
            else
            {
                if (expanded.Remove(null))
                    expanded.Add(layers[0].ID);

                for (int index = layers.Count - 1; index >= 0; index--)
                    addRow(layers[index], index, layers.Count, shown[layers[index].ID]);
            }

            updateHighlights();
        }

        private void addRow(RitsuInterfaceLayer? layer, int index, int count, IEnumerable<(Drawable Drawable, bool FollowsPlayfield)> shown)
        {
            string? id = layer?.ID;
            bool open = expanded.Contains(id);
            int elementCount = layer?.Hidden == true ? layer.Elements.Count : shown.Count();
            var row = new LayerRow(this, layer, index, count, elementCount, open, () =>
            {
                if (!expanded.Add(id))
                    expanded.Remove(id);

                queueRebuild();
            });

            rows.Add(row);
            list.Add(row);

            if (!open)
                return;

            var elements = verticalFlow(1);
            elements.Padding = new MarginPadding { Left = 18 };

            if (layer?.Hidden == true)
            {
                foreach (var (info, followsPlayfield) in layer.Readable().Reverse())
                    elements.Add(addElementRow(new ElementRow(this, info.Type!.Name, row.ID, followsPlayfield, null, null)));
            }
            else
            {
                foreach (var (drawable, followsPlayfield) in shown)
                {
                    var item = (ISerialisableDrawable)drawable;
                    Action? select = item.IsEditable && layer?.Locked != true ? () =>
                    {
                        if (session.ReloadPending || session.IsLocked(drawable))
                            return;

                        selection.Clear();
                        selection.Add(item);
                    } : null;
                    elements.Add(addElementRow(new ElementRow(this, (item as RitsuSkinPiece)?.DisplayName ?? item.GetType().Name, row.ID, followsPlayfield, select, select != null ? drawable : null)));
                }
            }

            list.Add(elements);
        }

        private ElementRow addElementRow(ElementRow row)
        {
            elementRows.Add(row);
            return row;
        }

        private void dragElement(ElementRow source, Vector2 screenPosition)
        {
            dragLabel.Text = source.Label;
            Vector2 position = ToLocalSpace(screenPosition) + new Vector2(10, 8);
            position.X = Math.Clamp(position.X, 0, Math.Max(0, DrawWidth - dragGhost.Width));
            dragGhost.Position = position;
            dragGhost.Show();

            var target = elementRows.FirstOrDefault(row => row != source && row.Item != null && row.ReceivePositionalInputAt(screenPosition));

            if (elementDropTarget != target)
            {
                elementDropTarget?.ShowDropTarget(false);
                elementDropTarget = target;
                elementDropTarget?.ShowDropTarget(true);
            }
        }

        private void dropElement(ElementRow source, Vector2 screenPosition)
        {
            dragElement(source, screenPosition);
            var target = elementDropTarget;
            finishDrag();

            if (target?.Item != null && source.Item != null && !session.ReloadPending)
                session.MoveElement(source.Item, target.Item);
        }

        /// <summary>An element in an open layer. Dragged onto another element, it takes that element's place in the drawing order.</summary>
        private partial class ElementRow : OsuAnimatedButton
        {
            /// <summary>The element, when it can be selected and moved.</summary>
            public readonly Drawable? Item;

            public readonly string Label;

            private readonly RitsuLayersSection section;
            private readonly Box background;

            public ElementRow(RitsuLayersSection section, string name, string layerID, bool followsPlayfield, Action? select, Drawable? item)
            {
                this.section = section;
                Item = item;
                Label = name;
                Name = $"{name} ({layerID})";
                RelativeSizeAxes = Axes.X;
                Height = 23;
                Enabled.Value = select != null;
                Action = select;

                if (item != null)
                    TooltipText = "Drag onto another element to reorder";

                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                    new TruncatingSpriteText
                    {
                        RelativeSizeAxes = Axes.X,
                        Padding = new MarginPadding { Left = 6, Right = followsPlayfield ? 23 : 6 },
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = name,
                        Font = OsuFont.GetFont(size: 13),
                        Colour = RitsuCollectionStyle.SecondaryText,
                    },
                };

                if (followsPlayfield)
                {
                    Add(new SpriteIconWithTooltip
                    {
                        Name = "Playfield mark",
                        TooltipText = "Follows the playfield: drawn under the HUD",
                        Icon = FontAwesome.Solid.Crosshairs,
                        Size = new Vector2(12),
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        X = -6,
                        Colour = RitsuCollectionStyle.SecondaryText,
                    });
                }
            }

            public void ShowDropTarget(bool shown) => background.FadeColour(shown ? RitsuCollectionStyle.DropTarget : RitsuCollectionStyle.Surface, 100, Easing.OutQuint);

            protected override bool OnDragStart(DragStartEvent e) =>
                e.Button == MouseButton.Left && Item != null && !section.session.ReloadPending;

            protected override void OnDrag(DragEvent e) => section.dragElement(this, e.ScreenSpaceMousePosition);

            protected override void OnDragEnd(DragEndEvent e) => section.dropElement(this, e.ScreenSpaceMousePosition);
        }

        private Drawable createHeader() => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = 36,
            Padding = new MarginPadding { Horizontal = 5 },
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Shear = OsuGame.SHEAR,
                    Colour = RitsuCollectionStyle.Raised,
                },
                new SpriteIcon
                {
                    Icon = FontAwesome.Solid.LayerGroup,
                    Size = new Vector2(13),
                    X = 8,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Colour = colours.Pink1,
                },
                new OsuSpriteText
                {
                    Text = "Layers",
                    X = 28,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                },
                new OsuClickableContainer
                {
                    Name = "New layer",
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    X = -8,
                    Colour = colours.Pink1,
                    Action = () =>
                    {
                        if (!session.ReloadPending)
                            session.AddLayer();
                    },
                    Child = new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(5, 0),
                        Children = new Drawable[]
                        {
                            new SpriteIcon { Icon = FontAwesome.Solid.Plus, Size = new Vector2(12), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                            new OsuSpriteText
                            {
                                Text = "New layer",
                                Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                            },
                        },
                    },
                },
            },
        };

        private static FillFlowContainer verticalFlow(float spacing) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, spacing),
        };

        private static IconButton iconButton(IconUsage icon, string label, string id, Action action, Color4 colour) => new IconButton
        {
            Name = $"{label} ({id})",
            TooltipText = label,
            Size = new Vector2(23),
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Icon = icon,
            IconScale = new Vector2(0.65f),
            IconColour = colour,
            Action = action,
        };

        private void updateHighlights()
        {
            var selected = selection.OfType<Drawable>().Select(shownLayerOf).ToHashSet();
            foreach (var row in rows)
                row.UpdateState(row.Layer?.ID == session.CurrentLayer, selected.Contains(row.Layer?.ID), row == dropTarget);
        }

        private void chooseLayer(LayerRow row)
        {
            if (session.ReloadPending || row.Layer == null || session.CurrentLayer == row.ID)
                return;

            choosingCurrentLayer = true;
            try
            {
                session.SetCurrentLayer(row.ID);
            }
            finally
            {
                choosingCurrentLayer = false;
            }
        }

        private void editLayer(LayerRow row, Action<string> action)
        {
            if (session.ReloadPending)
                return;

            if (row.Layer == null)
                session.Capture();

            string? id = row.Layer?.ID ?? session.CurrentLayer;
            if (id != null)
                action(id);
        }

        private Drawable[] movableSelection(LayerRow row)
        {
            if (session.ReloadPending || row.Layer is not { Hidden: false, Locked: false })
                return Array.Empty<Drawable>();

            var shown = sources.SelectMany(source => source.Components).ToHashSet();
            return selection.Where(shown.Contains).OfType<Drawable>()
                            .Where(d => !session.IsLocked(d) && shownLayerOf(d) != row.ID)
                            .ToArray();
        }

        private MenuItem[] contextMenu(LayerRow row) => new MenuItem[]
        {
            new OsuMenuItem("Move selection here", MenuItemType.Standard, () =>
            {
                var chosen = movableSelection(row);
                if (chosen.Length != 0)
                    session.MoveToLayer(chosen, row.ID);
            })
            {
                Action = { Disabled = movableSelection(row).Length == 0 },
            },
            new OsuMenuItem("New layer above", MenuItemType.Standard, () =>
            {
                if (session.ReloadPending)
                    return;

                chooseLayer(row);
                session.AddLayer();
            })
            {
                Action = { Disabled = session.ReloadPending },
            },
            new OsuMenuItem("Delete layer", MenuItemType.Destructive, () => editLayer(row, id => session.DeleteLayer(id)))
            {
                Action = { Disabled = session.ReloadPending || row.LayerCount == 1 },
            },
        };

        private void drag(LayerRow source, Vector2 screenPosition)
        {
            dragLabel.Text = source.Label;
            Vector2 position = ToLocalSpace(screenPosition) + new Vector2(10, 8);
            position.X = Math.Clamp(position.X, 0, Math.Max(0, DrawWidth - dragGhost.Width));
            dragGhost.Position = position;
            dragGhost.Show();
            var target = rows.FirstOrDefault(row => row != source && row.ReceivePositionalInputAt(screenPosition));

            if (dropTarget != target)
            {
                dropTarget = target;
                updateHighlights();
            }
        }

        private void drop(LayerRow source, Vector2 screenPosition)
        {
            drag(source, screenPosition);
            var target = dropTarget;
            finishDrag();
            updateHighlights();

            if (target != null && !session.ReloadPending)
                session.MoveLayer(source.Index, target.Index);
        }

        private void finishDrag()
        {
            dropTarget = null;
            elementDropTarget?.ShowDropTarget(false);
            elementDropTarget = null;
            dragGhost.Hide();
        }

        protected override void Dispose(bool isDisposing)
        {
            session.DraftChanged -= draftChanged;
            session.Reloaded -= queueRebuild;
            selection.UnbindAll();

            foreach (var source in sources)
                source.Components.CollectionChanged -= componentsChanged;

            base.Dispose(isDisposing);
        }

        private partial class LayerRow : OsuClickableContainer, IHasContextMenu
        {
            private readonly RitsuLayersSection section;
            private readonly Box background;
            private readonly RitsuRenameText name;
            private bool current;
            private bool receivingDrop;

            public readonly RitsuInterfaceLayer? Layer;
            public readonly int Index;
            public readonly int LayerCount;

            public string ID => Layer?.ID ?? string.Empty;
            public string Label => Layer?.Name ?? RitsuInterfaceVersion.FIRST_LAYER_NAME;
            public MenuItem[] ContextMenuItems => section.contextMenu(this);

            public LayerRow(RitsuLayersSection section, RitsuInterfaceLayer? layer, int index, int layerCount, int elementCount, bool open, Action toggle)
            {
                this.section = section;
                Layer = layer;
                Index = index;
                LayerCount = layerCount;
                Name = $"Layer ({ID})";
                RelativeSizeAxes = Axes.X;
                Height = 30;
                Masking = true;
                CornerRadius = 5;
                BorderColour = section.colours.Pink1;
                TooltipText = "Double-click the name to rename. Drag to reorder";
                Action = () => section.chooseLayer(this);

                bool hidden = layer?.Hidden == true;
                bool locked = layer?.Locked == true;
                Color4 secondary = RitsuCollectionStyle.SecondaryText;

                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 4 },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 23),
                            new Dimension(),
                            new Dimension(GridSizeMode.Absolute, 26),
                            new Dimension(GridSizeMode.Absolute, 23),
                            new Dimension(GridSizeMode.Absolute, 23),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                iconButton(open ? FontAwesome.Solid.ChevronDown : FontAwesome.Solid.ChevronRight,
                                    open ? "Collapse layer" : "Expand layer", ID, toggle, secondary),
                                name = new RitsuRenameText(OsuFont.GetFont(size: 15), 26)
                                {
                                    Name = $"Layer name ({ID})",
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = Label,
                                    Committed = value => section.editLayer(this, id => section.session.RenameLayer(id, value)),
                                },
                                new OsuSpriteText
                                {
                                    Text = elementCount.ToString(),
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = secondary,
                                },
                                iconButton(hidden ? FontAwesome.Solid.EyeSlash : FontAwesome.Solid.Eye, hidden ? "Show layer" : "Hide layer", ID,
                                    () => section.editLayer(this, id => section.session.SetHidden(id, !hidden)), hidden ? section.colours.Pink1 : secondary),
                                iconButton(locked ? FontAwesome.Solid.Lock : FontAwesome.Solid.Unlock, locked ? "Unlock layer" : "Lock layer", ID,
                                    () => section.editLayer(this, id => section.session.SetLocked(id, !locked)), locked ? section.colours.Pink1 : secondary),
                            },
                        },
                    },
                };
            }

            public void UpdateState(bool isCurrent, bool containsSelection, bool dropHighlight)
            {
                current = isCurrent;
                receivingDrop = dropHighlight;
                BorderThickness = containsSelection || receivingDrop ? 1.5f : 0;
                name.TextColour = current ? section.colours.Pink1 : Color4.White;
                updateBackground();
            }

            private void updateBackground() => background.Colour = receivingDrop ? RitsuCollectionStyle.DropTarget
                : IsHovered || current ? RitsuCollectionStyle.Raised : RitsuCollectionStyle.Surface;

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

            protected override bool OnDoubleClick(DoubleClickEvent e)
            {
                if (section.session.ReloadPending || !name.ReceivePositionalInputAt(e.ScreenSpaceMousePosition))
                    return false;

                name.BeginEdit();
                return true;
            }

            protected override bool OnDragStart(DragStartEvent e) =>
                e.Button == MouseButton.Left && LayerCount > 1 && !name.Editing && !section.session.ReloadPending;

            protected override void OnDrag(DragEvent e) => section.drag(this, e.ScreenSpaceMousePosition);

            protected override void OnDragEnd(DragEndEvent e) => section.drop(this, e.ScreenSpaceMousePosition);
        }
    }
}
