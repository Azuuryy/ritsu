// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets.Edit;
using osu.Game.Screens.Edit;
using osu.Game.Screens.Edit.Compose.Components;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Input;

namespace osu.Game.Overlays.SkinEditor
{
    public partial class SkinBlueprintContainer : BlueprintContainer<ISerialisableDrawable>
    {
        // Ritsu: several targets, so one set of tools spans every gameplay zone of the workshop's preview (Skin Workshop interfaces, part 1).
        private readonly ISerialisableDrawableContainer[] targetContainers;

        private readonly List<BindableList<ISerialisableDrawable>> targetComponents = new List<BindableList<ISerialisableDrawable>>();

        private RitsuInterfaceEditSession? interfaceSession;

        [Resolved]
        private ISkinLayoutEditor editor { get; set; } = null!;

        public SkinBlueprintContainer(params ISerialisableDrawableContainer[] targetContainers)
        {
            this.targetContainers = targetContainers;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            AddInternal(zoneOutlines = new Container { RelativeSizeAxes = Axes.Both });
            AddInternal(guides = new Container { RelativeSizeAxes = Axes.Both });

            SelectedItems.BindTo(editor.SelectedComponents);

            // Ritsu: a locked interface layer supplies no selectable blueprints.
            interfaceSession = editor.InterfaceSession;
            if (interfaceSession != null)
                interfaceSession.DraftChanged += refreshLockedComponents;

            foreach (var targetContainer in targetContainers)
            {
                var bindableList = new BindableList<ISerialisableDrawable> { BindTarget = targetContainer.Components };
                bindableList.BindCollectionChanged(componentsChanged, true);

                targetComponents.Add(bindableList);
            }
        }

        private void componentsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Schedule(() =>
        {
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add:
                    Debug.Assert(e.NewItems != null);

                    foreach (var item in e.NewItems.Cast<ISerialisableDrawable>())
                        AddBlueprintFor(item);
                    break;

                case NotifyCollectionChangedAction.Remove:
                case NotifyCollectionChangedAction.Reset:
                    Debug.Assert(e.OldItems != null);

                    foreach (var item in e.OldItems.Cast<ISerialisableDrawable>())
                        RemoveBlueprintFor(item);
                    break;

                case NotifyCollectionChangedAction.Replace:
                    Debug.Assert(e.NewItems != null);
                    Debug.Assert(e.OldItems != null);

                    foreach (var item in e.OldItems.Cast<ISerialisableDrawable>())
                        RemoveBlueprintFor(item);

                    foreach (var item in e.NewItems.Cast<ISerialisableDrawable>())
                        AddBlueprintFor(item);
                    break;
            }
        });

        protected override void AddBlueprintFor(ISerialisableDrawable item)
        {
            if (isLocked(item))
            {
                SelectedItems.Remove(item);
                return;
            }

            if (item.IsEditable)
                base.AddBlueprintFor(item);
        }

        private bool isLocked(ISerialisableDrawable item) => item is Drawable drawable && interfaceSession?.IsLocked(drawable) == true;

        private void refreshLockedComponents() => Schedule(() =>
        {
            foreach (var item in targetContainers.SelectMany(c => c.Components))
            {
                if (isLocked(item))
                {
                    SelectedItems.Remove(item);
                    RemoveBlueprintFor(item);
                }
                else
                    AddBlueprintFor(item);
            }
        });

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            switch (e.Key)
            {
                case Key.Left:
                    moveSelection(new Vector2(-1, 0));
                    return true;

                case Key.Right:
                    moveSelection(new Vector2(1, 0));
                    return true;

                case Key.Up:
                    moveSelection(new Vector2(0, -1));
                    return true;

                case Key.Down:
                    moveSelection(new Vector2(0, 1));
                    return true;
            }

            return false;
        }

        protected override void SelectAll()
        {
            SelectedItems.AddRange(targetComponents.SelectMany(list => list).Where(item => !isLocked(item)).Except(SelectedItems).ToArray());
        }

        protected override bool TryMoveBlueprints(DragEvent e, IList<(SelectionBlueprint<ISerialisableDrawable> blueprint, Vector2[] originalSnapPositions)> blueprints)
        {
            Vector2 distanceTravelled = e.ScreenSpaceMousePosition - e.ScreenSpaceMouseDownPosition;

            // The final movement position, relative to movementBlueprintOriginalPosition.
            var referenceBlueprint = blueprints.First().blueprint;
            Vector2 movePosition = blueprints.First().originalSnapPositions.First() + distanceTravelled;
            Vector2 delta = movePosition - referenceBlueprint.ScreenSpaceSelectionPoint;

            // Ritsu: the selection sticks to nearby edges and centres; Alt places it freely. The zones it can go to are outlined meanwhile.
            delta = e.AltPressed ? clearGuides(delta) : snap(delta);
            showZoneOutlines();

            return SelectionHandler.HandleMovement(new MoveSelectionEvent<ISerialisableDrawable>(referenceBlueprint, delta));
        }

        #region Ritsu: snapping while dragging

        /// <summary>How close, in screen pixels, an edge or centre must come to a line to stick to it.</summary>
        private const float snap_distance = 8;

        private Container guides = null!;

        /// <summary>The lines the selection is aligned to while it is dragged.</summary>
        public IEnumerable<Drawable> SnapGuides => guides.Children;

        private Vector2 clearGuides(Vector2 delta)
        {
            guides.Clear();
            return delta;
        }

        protected override void OnDragEnd(DragEndEvent e)
        {
            base.OnDragEnd(e);
            guides.Clear();
            zoneOutlines.Clear();
        }

        private Container zoneOutlines = null!;

        /// <summary>The outlines of the zones (the screen, the playfield) shown while the selection is dragged.</summary>
        public IEnumerable<Drawable> ZoneOutlines => zoneOutlines.Children;

        private void showZoneOutlines()
        {
            if (zoneOutlines.Count > 0)
                return;

            var shown = new List<RectangleF>();

            foreach (var container in targetContainers.OfType<Drawable>().Where(c => c.IsPresent))
            {
                var area = container.ScreenSpaceDrawQuad.AABBFloat;

                // The shared HUD and the ruleset HUD both cover the screen: one outline.
                if (shown.Any(r => Vector2.Distance(r.TopLeft, area.TopLeft) < 1 && Vector2.Distance(r.BottomRight, area.BottomRight) < 1))
                    continue;

                shown.Add(area);

                string? name = container is SkinnableContainer skinnable && RitsuInterfaceZones.For(skinnable.Lookup) is RitsuInterfaceZone zone
                    ? zone == RitsuInterfaceZone.Playfield ? "Playfield" : "Screen"
                    : null;

                Vector2 topLeft = zoneOutlines.ToLocalSpace(area.TopLeft), bottomRight = zoneOutlines.ToLocalSpace(area.BottomRight);

                zoneOutlines.Add(new Container
                {
                    Position = topLeft,
                    Size = bottomRight - topLeft,
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            BorderThickness = 2,
                            BorderColour = Colour4.White,
                            Alpha = 0.5f,
                            Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true },
                        },
                        new OsuSpriteText
                        {
                            Text = name ?? string.Empty,
                            Margin = new MarginPadding(4),
                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                            Alpha = 0.7f,
                        },
                    },
                });
            }
        }

        private Vector2 snap(Vector2 delta)
        {
            guides.Clear();

            var selected = SelectedItems.OfType<Drawable>().ToHashSet();
            if (selected.Count == 0)
                return delta;

            var moved = surrounding(selected.Select(d => d.ScreenSpaceDrawQuad.AABBFloat));
            moved.Location += delta;

            var targets = SnapTargets(selected);

            var (offsetX, lineX) = closest(new[] { moved.Left, moved.Centre.X, moved.Right }, targets.SelectMany(r => new[] { r.Left, r.Centre.X, r.Right }));
            var (offsetY, lineY) = closest(new[] { moved.Top, moved.Centre.Y, moved.Bottom }, targets.SelectMany(r => new[] { r.Top, r.Centre.Y, r.Bottom }));

            ShowSnapGuides(lineX, lineY);
            return delta + new Vector2(offsetX, offsetY);
        }

        /// <summary>
        /// The screen-space areas elements stick to, apart from <paramref name="excluded"/>: the zones give the screen (and the playfield),
        /// other shown elements give their own edges and centres.
        /// </summary>
        internal List<RectangleF> SnapTargets(IReadOnlySet<Drawable> excluded)
            => targetContainers.OfType<Drawable>().Where(c => c.IsPresent).Select(c => c.ScreenSpaceDrawQuad.AABBFloat)
                               .Concat(targetContainers.SelectMany(c => c.Components).OfType<Drawable>()
                                                       .Where(d => d.IsPresent && !excluded.Contains(d))
                                                       .Select(d => d.ScreenSpaceDrawQuad.AABBFloat))
                               .ToList();

        /// <summary>How close, in screen pixels, an edge must come to a line to stick to it.</summary>
        internal const float SNAP_DISTANCE = snap_distance;

        /// <summary>Shows the screen-space lines the selection sticks to (a vertical line at <paramref name="x"/>, a horizontal one at <paramref name="y"/>).</summary>
        internal void ShowSnapGuides(float? x, float? y)
        {
            guides.Clear();

            if (x is float lineX)
                addGuide(new Vector2(lineX, ScreenSpaceDrawQuad.TopLeft.Y), new Vector2(lineX, ScreenSpaceDrawQuad.BottomLeft.Y));
            if (y is float lineY)
                addGuide(new Vector2(ScreenSpaceDrawQuad.TopLeft.X, lineY), new Vector2(ScreenSpaceDrawQuad.TopRight.X, lineY));
        }

        private static (float offset, float? line) closest(float[] edges, IEnumerable<float> lines)
        {
            float best = snap_distance;
            (float, float?) result = (0, null);

            foreach (float line in lines)
            {
                foreach (float edge in edges)
                {
                    float distance = System.Math.Abs(line - edge);

                    if (distance < best)
                    {
                        best = distance;
                        result = (line - edge, line);
                    }
                }
            }

            return result;
        }

        private static RectangleF surrounding(IEnumerable<RectangleF> rectangles)
        {
            var list = rectangles.ToList();
            float left = list.Min(r => r.Left), top = list.Min(r => r.Top);
            return new RectangleF(left, top, list.Max(r => r.Right) - left, list.Max(r => r.Bottom) - top);
        }

        private void addGuide(Vector2 screenStart, Vector2 screenEnd)
        {
            Vector2 start = guides.ToLocalSpace(screenStart), end = guides.ToLocalSpace(screenEnd);

            guides.Add(new Box
            {
                Position = start,
                Size = new Vector2(System.Math.Max(end.X - start.X, 1), System.Math.Max(end.Y - start.Y, 1)),
                Colour = colours.Pink1,
                Alpha = 0.8f,
            });
        }

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        #endregion

        /// <summary>
        /// Move the current selection spatially by the specified delta, in screen coordinates (ie. the same coordinates as the blueprints).
        /// </summary>
        /// <param name="delta"></param>
        private void moveSelection(Vector2 delta)
        {
            var firstBlueprint = SelectionHandler.SelectedBlueprints.FirstOrDefault();

            if (firstBlueprint == null)
                return;

            // convert to game space coordinates
            delta = firstBlueprint.ToScreenSpace(delta) - firstBlueprint.ToScreenSpace(Vector2.Zero);

            // Ritsu: a nudge is an edit like a drag, recorded in the undo history.
            changeHandler?.BeginChange();
            SelectionHandler.HandleMovement(new MoveSelectionEvent<ISerialisableDrawable>(firstBlueprint, delta));
            changeHandler?.EndChange();
        }

        [Resolved(canBeNull: true)]
        private IEditorChangeHandler? changeHandler { get; set; }

        protected override SelectionHandler<ISerialisableDrawable> CreateSelectionHandler() => new SkinSelectionHandler();

        protected override SelectionBlueprint<ISerialisableDrawable> CreateBlueprintFor(ISerialisableDrawable component)
            => new SkinBlueprint(component);

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (interfaceSession != null)
                interfaceSession.DraftChanged -= refreshLockedComponents;

            foreach (var list in targetComponents)
                list.UnbindAll();
        }
    }
}
