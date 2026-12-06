// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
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
    internal partial class RitsuLayersPanel : CompositeDrawable
    {
        private static readonly (RitsuInterfaceZone zone, string title)[] zones =
        {
            (RitsuInterfaceZone.SharedHud, "Shared HUD"),
            (RitsuInterfaceZone.RulesetHud, "osu! HUD"),
            (RitsuInterfaceZone.Playfield, "Playfield"),
        };

        private readonly RitsuInterfaceEditSession session;
        private readonly BindableList<ISerialisableDrawable> selection;
        private readonly Dictionary<RitsuInterfaceZone, IBindableList<ISerialisableDrawable>> components = new Dictionary<RitsuInterfaceZone, IBindableList<ISerialisableDrawable>>();
        private readonly HashSet<(RitsuInterfaceZone zone, string? id)> expanded = new HashSet<(RitsuInterfaceZone zone, string? id)>();
        private readonly List<LayerRow> rows = new List<LayerRow>();
        private readonly FillFlowContainer sections;
        private readonly Container dragGhost;
        private readonly TruncatingSpriteText dragLabel;

        private LayerRow? dropTarget;
        private bool choosingCurrentLayer;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        internal IEnumerable<SkinnableContainer> Targets { get; init; } = Array.Empty<SkinnableContainer>();

        public RitsuLayersPanel(RitsuInterfaceEditSession session, BindableList<ISerialisableDrawable> selection)
        {
            this.session = session;
            this.selection = selection.GetBoundCopy();
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            InternalChildren = new Drawable[]
            {
                sections = verticalFlow(8),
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

            foreach (var target in Targets)
            {
                if (RitsuInterfaceZones.For(target.Lookup) is not RitsuInterfaceZone zone || components.ContainsKey(zone))
                    continue;

                var items = new BindableList<ISerialisableDrawable> { BindTarget = target.Components };
                items.BindCollectionChanged((_, _) => queueRebuild());
                components.Add(zone, items);
            }

            session.DraftChanged += draftChanged;
            session.Reloaded += queueRebuild;
            selection.BindCollectionChanged((_, _) => updateHighlights());
            rebuild();
        }

        private void draftChanged()
        {
            if (choosingCurrentLayer)
                updateHighlights();
            else
                queueRebuild();
        }

        private void queueRebuild() => Scheduler.AddOnce(rebuild);

        private void rebuild()
        {
            finishDrag();
            rows.Clear();
            sections.Clear();

            foreach (var (zone, title) in zones)
            {
                var section = verticalFlow(2);
                section.Name = title;
                section.Add(createHeader(zone, title));

                var layers = session.Draft?.Zones.GetValueOrDefault(zone);
                var items = components.GetValueOrDefault(zone) ?? Enumerable.Empty<ISerialisableDrawable>();
                string? currentLayer = session.CurrentLayer(zone);
                var byLayer = items.ToLookup(item => RitsuInterfaceLayouts.LayerOf((Drawable)item) ?? currentLayer);

                if (layers == null || layers.Count == 0)
                    addRow(section, zone, null, 0, 1, items);
                else
                {
                    for (int index = layers.Count - 1; index >= 0; index--)
                        addRow(section, zone, layers[index], index, layers.Count, byLayer[layers[index].ID]);
                }

                sections.Add(section);
            }

            updateHighlights();
        }

        private void addRow(FillFlowContainer section, RitsuInterfaceZone zone, RitsuInterfaceLayer? layer, int index, int count,
                            IEnumerable<ISerialisableDrawable> items)
        {
            var key = (zone, layer?.ID);
            var contents = items.Reverse().ToArray();
            int elementCount = layer?.Hidden == true ? layer.Elements.Count : contents.Length;
            bool open = expanded.Contains(key);
            var row = new LayerRow(this, zone, layer, index, count, elementCount, open, () =>
            {
                if (!expanded.Add(key))
                    expanded.Remove(key);

                queueRebuild();
            });

            rows.Add(row);
            section.Add(row);

            if (!open)
                return;

            var elements = verticalFlow(1);
            elements.Padding = new MarginPadding { Left = 18 };
            if (layer?.Hidden == true)
            {
                foreach (var element in layer.Readable().Reverse())
                    elements.Add(elementRow(element.Type!.Name, row.ID, null));
            }
            else
            {
                foreach (var item in contents)
                {
                    var drawable = (Drawable)item;
                    Action? select = item.IsEditable && !session.IsLocked(drawable) ? () =>
                    {
                        selection.Clear();
                        selection.Add(item);
                    } : null;
                    elements.Add(elementRow(item.GetType().Name, row.ID, select));
                }
            }

            section.Add(elements);
        }

        private static Drawable elementRow(string name, string layerID, Action? select)
        {
            var title = new TruncatingSpriteText
            {
                RelativeSizeAxes = Axes.X,
                Padding = new MarginPadding { Horizontal = 6 },
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Text = name,
                Font = OsuFont.GetFont(size: 13),
                Colour = RitsuCollectionStyle.SecondaryText,
            };

            return new OsuAnimatedButton
            {
                Name = $"{name} ({layerID})",
                RelativeSizeAxes = Axes.X,
                Height = 23,
                Enabled = { Value = select != null },
                Action = select,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                    title,
                },
            };
        }

        private Drawable createHeader(RitsuInterfaceZone zone, string title)
        {
            var add = iconButton(FontAwesome.Solid.Plus, "Add layer", title, () =>
            {
                if (!session.ReloadPending)
                    session.AddLayer(zone);
            }, colours.Pink1);
            add.Anchor = Anchor.CentreRight;
            add.Origin = Anchor.CentreRight;

            return new Container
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
                        Text = title,
                        X = 28,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                    },
                    add,
                },
            };
        }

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
            var selected = selection.ToHashSet();

            foreach (var row in rows)
            {
                bool current = session.CurrentLayer(row.Zone) == row.Layer?.ID;
                bool containsSelection = components.TryGetValue(row.Zone, out var items) && items.Any(item => selected.Contains(item)
                    && (RitsuInterfaceLayouts.LayerOf((Drawable)item) ?? session.CurrentLayer(row.Zone)) == row.Layer?.ID);
                row.UpdateState(current, containsSelection, row == dropTarget);
            }
        }

        private void chooseLayer(LayerRow row)
        {
            if (session.ReloadPending || row.Layer == null || session.CurrentLayer(row.Zone) == row.Layer.ID)
                return;

            choosingCurrentLayer = true;
            try
            {
                session.SetCurrentLayer(row.Zone, row.Layer.ID);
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

            var layer = row.Layer;
            if (layer == null)
            {
                session.Capture();
                layer = session.Draft?.Zones.GetValueOrDefault(row.Zone)?.FirstOrDefault();

                if (layer == null)
                    return;
            }

            action(layer.ID);
        }

        private Drawable[] movableSelection(LayerRow row)
        {
            if (row.Layer is { Hidden: true } or { Locked: true } || !components.TryGetValue(row.Zone, out var items))
                return Array.Empty<Drawable>();

            return selection.Where(items.Contains).OfType<Drawable>()
                            .Where(item => !session.IsLocked(item) && (row.Layer == null || RitsuInterfaceLayouts.LayerOf(item) != row.Layer.ID))
                            .ToArray();
        }

        private MenuItem[] contextMenu(LayerRow row)
        {
            return new MenuItem[]
            {
                new OsuMenuItem("Move selection here", MenuItemType.Standard, () =>
                {
                    var chosen = movableSelection(row);
                    if (chosen.Length != 0)
                        editLayer(row, id => session.MoveToLayer(chosen, id));
                })
                {
                    Action = { Disabled = session.ReloadPending || movableSelection(row).Length == 0 },
                },
                new OsuMenuItem("New layer above", MenuItemType.Standard, () =>
                {
                    if (!session.ReloadPending && session.AddLayer(row.Zone) != null)
                        session.MoveLayer(row.Zone, row.LayerCount, row.Index + 1);
                })
                {
                    Action = { Disabled = session.ReloadPending },
                },
                new OsuMenuItem("Delete layer", MenuItemType.Destructive, () => editLayer(row, id => session.DeleteLayer(row.Zone, id)))
                {
                    Action = { Disabled = session.ReloadPending || row.LayerCount == 1 },
                },
            };
        }

        private void drag(LayerRow source, Vector2 screenPosition)
        {
            dragLabel.Text = source.Label;
            Vector2 position = ToLocalSpace(screenPosition) + new Vector2(10, 8);
            position.X = Math.Clamp(position.X, 0, Math.Max(0, DrawWidth - dragGhost.Width));
            dragGhost.Position = position;
            dragGhost.Show();
            var target = rows.FirstOrDefault(row => row != source && row.Zone == source.Zone && row.ReceivePositionalInputAt(screenPosition));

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
                session.MoveLayer(source.Zone, source.Index, target.Index);
        }

        private void finishDrag()
        {
            dropTarget = null;
            dragGhost.Hide();
        }

        protected override void Dispose(bool isDisposing)
        {
            session.DraftChanged -= draftChanged;
            session.Reloaded -= queueRebuild;
            selection.UnbindAll();

            foreach (var items in components.Values)
                items.UnbindAll();

            base.Dispose(isDisposing);
        }

        private partial class LayerRow : OsuClickableContainer, IHasContextMenu
        {
            private readonly RitsuLayersPanel panel;
            private readonly Box background;
            private readonly RitsuRenameText name;

            private bool current;
            private bool selected;
            private bool receivingDrop;

            public readonly RitsuInterfaceZone Zone;
            public readonly RitsuInterfaceLayer? Layer;
            public readonly int Index;
            public readonly int LayerCount;

            public string ID => Layer?.ID ?? Zone.ToString();
            public string Label => Layer?.Name ?? RitsuInterfaceVersion.FIRST_LAYER_NAME;
            public MenuItem[] ContextMenuItems => panel.contextMenu(this);

            public LayerRow(RitsuLayersPanel panel, RitsuInterfaceZone zone, RitsuInterfaceLayer? layer, int index, int layerCount, int elementCount,
                            bool open, Action toggle)
            {
                this.panel = panel;
                Zone = zone;
                Layer = layer;
                Index = index;
                LayerCount = layerCount;
                Name = $"Layer ({ID})";
                RelativeSizeAxes = Axes.X;
                Height = 30;
                Masking = true;
                CornerRadius = 5;
                BorderColour = panel.colours.Pink1;
                TooltipText = "Double-click to rename. Drag to reorder within this zone";
                Action = () => panel.chooseLayer(this);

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
                                    Committed = value => panel.editLayer(this, id => panel.session.RenameLayer(Zone, id, value)),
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
                                    () => panel.editLayer(this, id => panel.session.SetHidden(Zone, id, !hidden)), hidden ? panel.colours.Pink1 : secondary),
                                iconButton(locked ? FontAwesome.Solid.Lock : FontAwesome.Solid.Unlock, locked ? "Unlock layer" : "Lock layer", ID,
                                    () => panel.editLayer(this, id => panel.session.SetLocked(Zone, id, !locked)), locked ? panel.colours.Pink1 : secondary),
                            },
                        },
                    },
                };
            }

            public void UpdateState(bool isCurrent, bool containsSelection, bool dropHighlight)
            {
                current = isCurrent;
                selected = containsSelection;
                receivingDrop = dropHighlight;
                updateAppearance();
            }

            private void updateAppearance()
            {
                BorderThickness = selected || receivingDrop ? 1.5f : 0;
                name.TextColour = current ? panel.colours.Pink1 : Color4.White;
                background.Colour = receivingDrop ? RitsuCollectionStyle.DropTarget
                    : IsHovered || current ? RitsuCollectionStyle.Raised : RitsuCollectionStyle.Surface;
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateAppearance();
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateAppearance();
                base.OnHoverLost(e);
            }

            protected override bool OnDoubleClick(DoubleClickEvent e)
            {
                if (!panel.session.ReloadPending)
                    name.BeginEdit();

                return true;
            }

            protected override bool OnDragStart(DragStartEvent e) =>
                e.Button == MouseButton.Left && LayerCount > 1 && !name.Editing && !panel.session.ReloadPending;

            protected override void OnDrag(DragEvent e) => panel.drag(this, e.ScreenSpaceMousePosition);

            protected override void OnDragEnd(DragEndEvent e) => panel.drop(this, e.ScreenSpaceMousePosition);
        }
    }
}
