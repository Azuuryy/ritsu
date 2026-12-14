// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Utils;
using osu.Game.Screens.Edit;
using osu.Game.Screens.Edit.Compose.Components;
using osu.Game.Skinning;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Overlays.SkinEditor
{
    public partial class SkinSelectionScaleHandler : SelectionScaleHandler
    {
        public Action<Drawable, Vector2> UpdatePosition { get; init; } = null!;

        public event Action<Axes>? PerformFlipFromScaleHandles;

        [Resolved]
        private IEditorChangeHandler? changeHandler { get; set; }

        private BindableList<ISerialisableDrawable> selectedItems { get; } = new BindableList<ISerialisableDrawable>();

        [BackgroundDependencyLoader]
        private void load(ISkinLayoutEditor skinEditor)
        {
            selectedItems.BindTo(skinEditor.SelectedComponents);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            selectedItems.CollectionChanged += (_, _) => updateState();
            updateState();
        }

        private void updateState()
        {
            CanScaleX.Value = allSelectedSupportManualSizing(Axes.X);
            CanScaleY.Value = allSelectedSupportManualSizing(Axes.Y);
            CanScaleDiagonally.Value = true;
        }

        private bool allSelectedSupportManualSizing(Axes axis) => selectedItems.All(b => (b as CompositeDrawable)?.AutoSizeAxes.HasFlag(axis) == false);

        private Dictionary<Drawable, OriginalDrawableState>? objectsInScale;
        private Vector2? defaultOrigin;

        private bool isFlippedX;
        private bool isFlippedY;

        public override void Begin()
        {
            if (objectsInScale != null)
                throw new InvalidOperationException($"Cannot {nameof(Begin)} a scale operation while another is in progress!");

            changeHandler?.BeginChange();

            objectsInScale = selectedItems.Cast<Drawable>().ToDictionary(d => d, d => new OriginalDrawableState(d));
            originalScreenArea = surrounding(objectsInScale.Keys.Select(d => d.ScreenSpaceDrawQuad.AABBFloat));
            OriginalSurroundingQuad = ToLocalSpace(GeometryUtils.GetSurroundingQuad(objectsInScale.SelectMany(d => d.Key.ScreenSpaceDrawQuad.GetVertices().ToArray())));
            defaultOrigin = ToLocalSpace(GeometryUtils.MinimumEnclosingCircle(objectsInScale.SelectMany(d => d.Key.ScreenSpaceDrawQuad.GetVertices().ToArray())).Item1);

            isFlippedX = false;
            isFlippedY = false;
        }

        public override void Update(Vector2 scale, Vector2? origin = null, Axes adjustAxis = Axes.Both, float axisRotation = 0)
        {
            if (objectsInScale == null)
                throw new InvalidOperationException($"Cannot {nameof(Update)} a scale operation without calling {nameof(Begin)} first!");

            Debug.Assert(defaultOrigin != null && OriginalSurroundingQuad != null);

            var actualOrigin = ToScreenSpace(origin ?? defaultOrigin.Value);

            if ((adjustAxis == Axes.Y && !allSelectedSupportManualSizing(Axes.Y)) ||
                (adjustAxis == Axes.X && !allSelectedSupportManualSizing(Axes.X)))
                return;

            // If the selection has no area we cannot scale it
            if (OriginalSurroundingQuad.Value.Width == 0 || OriginalSurroundingQuad.Value.Height == 0)
                return;

            // for now aspect lock scale adjustments that occur at corners.
            if (adjustAxis == Axes.Both)
            {
                // project scale vector along diagonal
                scale = new Vector2((scale.X + scale.Y) * 0.5f);
            }
            // If any of the selection have been rotated and the adjust axis is not both,
            // we would require skew logic to achieve a correct image editor-like scale.
            // For now we just ignore, because it would likely not be the user's expected transform anyway.

            bool flippedX = scale.X < 0;
            bool flippedY = scale.Y < 0;
            Axes toFlip = Axes.None;

            if (flippedX != isFlippedX)
            {
                isFlippedX = flippedX;
                toFlip |= Axes.X;
            }

            if (flippedY != isFlippedY)
            {
                isFlippedY = flippedY;
                toFlip |= Axes.Y;
            }

            if (toFlip != Axes.None)
            {
                PerformFlipFromScaleHandles?.Invoke(toFlip);
                return;
            }

            scale = snap(scale, actualOrigin, adjustAxis);

            foreach (var (b, originalState) in objectsInScale)
            {
                UpdatePosition(b, GeometryUtils.GetScaledPosition(scale, actualOrigin, originalState.ScreenSpaceOriginPosition));

                var currentScale = scale;
                if (Precision.AlmostEquals(MathF.Abs(b.Rotation) % 180, 90))
                    currentScale = new Vector2(scale.Y, scale.X);

                switch (adjustAxis)
                {
                    case Axes.X:
                        b.Width = MathF.Abs(originalState.Width * currentScale.X);
                        break;

                    case Axes.Y:
                        b.Height = MathF.Abs(originalState.Height * currentScale.Y);
                        break;

                    case Axes.Both:
                        b.Scale = originalState.Scale * currentScale;
                        break;
                }
            }
        }

        public override void Commit()
        {
            if (objectsInScale == null)
                throw new InvalidOperationException($"Cannot {nameof(Commit)} a scale operation without calling {nameof(Begin)} first!");

            changeHandler?.EndChange();
            this.FindClosestParent<SkinBlueprintContainer>()?.ShowSnapGuides(null, null);

            objectsInScale = null;
            defaultOrigin = null;
        }

        #region Ritsu: snapping while resizing

        private RectangleF originalScreenArea;

        // The moving edges stick to nearby edges and centres, as when dragging; Control resizes freely (Alt already scales from the centre).
        private Vector2 snap(Vector2 scale, Vector2 origin, Axes adjustAxis)
        {
            var container = this.FindClosestParent<SkinBlueprintContainer>();
            if (container == null || objectsInScale == null)
                return scale;

            if (GetContainingInputManager()?.CurrentState.Keyboard.ControlPressed == true)
            {
                container.ShowSnapGuides(null, null);
                return scale;
            }

            var targets = container.SnapTargets(objectsInScale.Keys.ToHashSet());
            var area = originalScreenArea;

            var x = adjustAxis.HasFlag(Axes.X) || adjustAxis == Axes.Both
                ? closestScale(scale.X, origin.X, new[] { area.Left, area.Right }, targets.SelectMany(r => new[] { r.Left, r.Centre.X, r.Right }))
                : null;
            var y = adjustAxis.HasFlag(Axes.Y) || adjustAxis == Axes.Both
                ? closestScale(scale.Y, origin.Y, new[] { area.Top, area.Bottom }, targets.SelectMany(r => new[] { r.Top, r.Centre.Y, r.Bottom }))
                : null;

            if (adjustAxis == Axes.Both)
            {
                // One factor for both axes: the closer line wins.
                var best = x is { } bx && (y is not { } by || bx.distance <= by.distance) ? (x, axis: Axes.X) : (y, axis: Axes.Y);

                if (best.Item1 is not { } chosen)
                {
                    container.ShowSnapGuides(null, null);
                    return scale;
                }

                container.ShowSnapGuides(best.axis == Axes.X ? chosen.line : null, best.axis == Axes.Y ? chosen.line : null);
                return new Vector2(chosen.scale);
            }

            container.ShowSnapGuides(x?.line, y?.line);
            return new Vector2(x?.scale ?? scale.X, y?.scale ?? scale.Y);
        }

        // The factor that puts one of the moving edges on the closest line, if one is near enough.
        private static (float scale, float line, float distance)? closestScale(float scale, float origin, float[] edges, IEnumerable<float> lines)
        {
            (float, float, float)? result = null;
            float best = SkinBlueprintContainer.SNAP_DISTANCE;

            foreach (float edge in edges)
            {
                float reach = edge - origin;

                // An edge on the origin does not move.
                if (MathF.Abs(reach) < 1)
                    continue;

                float position = origin + reach * scale;

                foreach (float line in lines)
                {
                    float distance = MathF.Abs(line - position);
                    float snapped = (line - origin) / reach;

                    if (distance < best && snapped > 0)
                    {
                        best = distance;
                        result = (snapped, line, distance);
                    }
                }
            }

            return result;
        }

        private static RectangleF surrounding(IEnumerable<RectangleF> rectangles)
        {
            var list = rectangles.ToList();
            if (list.Count == 0)
                return RectangleF.Empty;

            float left = list.Min(r => r.Left), top = list.Min(r => r.Top);
            return new RectangleF(left, top, list.Max(r => r.Right) - left, list.Max(r => r.Bottom) - top);
        }

        #endregion

        private struct OriginalDrawableState
        {
            public float Width { get; }
            public float Height { get; }
            public Vector2 Scale { get; }
            public Vector2 ScreenSpaceOriginPosition { get; }

            public OriginalDrawableState(Drawable drawable)
            {
                Width = drawable.Width;
                Height = drawable.Height;
                Scale = drawable.Scale;
                ScreenSpaceOriginPosition = drawable.ToScreenSpace(drawable.OriginPosition);
            }
        }
    }
}
