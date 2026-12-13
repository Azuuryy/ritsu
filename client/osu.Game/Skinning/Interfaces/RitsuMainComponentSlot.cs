// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osuTK;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: one of a screen's own components, in each of its versions (Interface Workshop, part 1a). Each version lives in a
    /// <see cref="RitsuSlotPart"/> the screen places where that version belongs, so the screen's layout, input order and shear stay as they
    /// are. A frame of the interface moves and scales the part shown, and chooses the version; without a frame, the slot shows its default
    /// version where the screen puts it. The slot itself draws nothing.
    /// </summary>
    public partial class RitsuMainComponentSlot : Component
    {
        public readonly string ID;

        /// <summary>The version shown.</summary>
        public readonly Bindable<RitsuComponentVersion> Version = new Bindable<RitsuComponentVersion>();

        /// <summary>The version shown without a frame, set by the screen.</summary>
        public readonly Bindable<RitsuComponentVersion> DefaultVersion = new Bindable<RitsuComponentVersion>();

        /// <summary>Whether the component shows without a frame, set by the screen. A frame always shows it.</summary>
        public readonly BindableBool ShownByDefault = new BindableBool(true);

        /// <summary>The frame driving this slot, if any.</summary>
        public Drawable? Driver { get; private set; }

        /// <summary>
        /// Whether the slot shows only its current version. Off for a component whose owner decides what shows (the game's footer, part 1b):
        /// its parts stay drawn, and moving and scaling still apply.
        /// </summary>
        public bool ManagesVisibility { get; init; } = true;

        private readonly Dictionary<RitsuComponentVersion, RitsuSlotPart> parts = new Dictionary<RitsuComponentVersion, RitsuSlotPart>();

        public RitsuMainComponentSlot(string id)
        {
            ID = id;
        }

        /// <summary>
        /// Adds a version of the component and gives the part holding it, for the screen to place. <paramref name="bounds"/> is what outlines
        /// the component, when <paramref name="content"/> is larger than what it shows.
        /// </summary>
        public RitsuSlotPart Add(RitsuComponentVersion version, Drawable content, Drawable? bounds = null, Axes autoSizeAxes = Axes.None)
        {
            var part = new RitsuSlotPart(autoSizeAxes) { Alpha = ManagesVisibility ? 0 : 1 };
            part.SetContent(content, bounds);
            parts[version] = part;
            updateShown();
            return part;
        }

        public RitsuSlotPart? PartOf(RitsuComponentVersion version) => parts.GetValueOrDefault(version);

        /// <summary>The content of a version, if the slot has it.</summary>
        public Drawable? DrawableOf(RitsuComponentVersion version) => PartOf(version)?.Held;

        public IEnumerable<RitsuComponentVersion> Versions => parts.Keys.OrderBy(v => v);

        /// <summary>The version to show for <paramref name="wanted"/>: itself if the slot has it, else the first it has.</summary>
        public RitsuComponentVersion Offered(RitsuComponentVersion wanted) => parts.ContainsKey(wanted) || parts.Count == 0 ? wanted : Versions.First();

        protected override void LoadComplete()
        {
            base.LoadComplete();

            DefaultVersion.BindValueChanged(v =>
            {
                if (Driver == null)
                    Version.Value = Offered(v.NewValue);
            }, true);
            ShownByDefault.BindValueChanged(_ => updateShown());
            Version.BindValueChanged(_ =>
            {
                foreach (var (version, part) in parts)
                {
                    if (version != Version.Value)
                        part.Reset();
                }

                updateShown();
            }, true);
        }

        private bool shown => Photographing || Driver != null || ShownByDefault.Value;

        /// <summary>Ritsu: whether a version is being photographed: frames and hidden-layer markers leave the slot alone (part 2c).</summary>
        public bool Photographing { get; private set; }

        /// <summary>
        /// Shows <paramref name="version"/> where the screen puts it, unmoved, opaque and untinted, so its picture can be taken. Disposing
        /// gives the version and visibility back; the frames drive the slot again from then on (part 2c).
        /// </summary>
        public IDisposable Photograph(RitsuComponentVersion version)
        {
            var previous = Version.Value;

            Photographing = true;
            Version.Value = Offered(version);
            updateShown();

            if (current is RitsuSlotPart part)
            {
                part.Reset();
                part.Style(1, Colour4.White);

                // A hidden layer may have hidden it.
                if (!ManagesVisibility)
                    part.Show();
            }

            return new InvokeOnDisposal(() =>
            {
                Photographing = false;
                Version.Value = previous;
                updateShown();
            });
        }

        private void updateShown()
        {
            if (!ManagesVisibility)
                return;

            foreach (var (version, part) in parts)
            {
                float alpha = shown && version == Version.Value ? 1 : 0;

                if (part.IsLoaded)
                    part.FadeTo(alpha, 200, Easing.OutQuint);
                else
                    part.Alpha = alpha;
            }
        }

        private RitsuSlotPart? current => PartOf(Version.Value);

        /// <summary>The component's outline in screen space where the screen puts it, as if no frame moved it.</summary>
        public RectangleF DefaultScreenBounds => current?.DefaultScreenBounds ?? RectangleF.Empty;

        /// <summary>Where the screen puts <paramref name="version"/>, in screen space, whether it is shown or not.</summary>
        public RectangleF DefaultScreenBoundsOf(RitsuComponentVersion version) => PartOf(version)?.DefaultScreenBounds ?? RectangleF.Empty;

        /// <summary>Lets <paramref name="frame"/> drive this slot. Refused while another frame drives it.</summary>
        public bool Claim(Drawable frame)
        {
            if (Driver != null && Driver != frame && Driver.Parent != null)
                return false;

            Driver = frame;
            updateShown();
            return true;
        }

        /// <summary>Moves the shown version by <paramref name="screenOffset"/> and scales it by <paramref name="scale"/> around its outline's top-left.</summary>
        public void Drive(Vector2 screenOffset, Vector2 scale) => current?.Drive(screenOffset, scale);

        /// <summary>Draws every version with <paramref name="opacity"/> and multiplied by <paramref name="tint"/> (part 1b).</summary>
        public void Style(float opacity, Colour4 tint)
        {
            foreach (var part in parts.Values)
                part.Style(opacity, tint);
        }

        /// <summary>Puts the component back where the screen puts it, in the default version.</summary>
        public void Release()
        {
            Driver = null;

            foreach (var part in parts.Values)
            {
                part.Reset();
                part.Style(1, Colour4.White);

                // A hidden layer may have hidden it.
                if (!ManagesVisibility)
                    part.Show();
            }

            Version.Value = Offered(DefaultVersion.Value);
            updateShown();
        }

        protected override void Update()
        {
            base.Update();

            // A frame removed from the interface lets go of its slot.
            if (Driver != null && Driver.Parent == null)
                Release();
        }
    }

    /// <summary>Ritsu: where the screen puts one version of its own component; a frame moves and scales what it holds (Interface Workshop, part 1a).</summary>
    public partial class RitsuSlotPart : Container
    {
        private readonly Container inner;
        private Drawable bounds = null!;

        /// <summary>What this part holds.</summary>
        public Drawable? Held { get; private set; }

        // A part sized by content that starts hidden measures nothing; like ShearAligningWrapper, it must keep updating what it holds so the content can fade in.
        protected override bool ComputeIsMaskedAway(RectangleF maskingBounds) => false;

        public RitsuSlotPart(Axes autoSizeAxes = Axes.None)
        {
            AutoSizeAxes = autoSizeAxes;
            InternalChild = inner = new UnmaskedContainer
            {
                RelativeSizeAxes = Axes.Both & ~autoSizeAxes,
                AutoSizeAxes = autoSizeAxes,
                // A component styled fully transparent still works (the part itself hides the versions not shown).
                AlwaysPresent = true,
            };
        }

        /// <summary>Replaces what this part holds, for example when a skin change rebuilds the component. A frame's move is kept.</summary>
        public void SetContent(Drawable content, Drawable? outline = null)
        {
            inner.Clear();
            inner.Add(content);
            Held = content;
            bounds = outline ?? content;
        }

        /// <summary>The outline in screen space where the screen puts it, as if no frame moved it.</summary>
        public RectangleF DefaultScreenBounds
        {
            get
            {
                var quad = bounds.ScreenSpaceDrawQuad;

                // The held content's own space matches the part's when no frame moves it.
                Vector2 undriven(Vector2 screen) => ToScreenSpace(inner.ToLocalSpace(screen));

                var corners = new[] { undriven(quad.TopLeft), undriven(quad.TopRight), undriven(quad.BottomLeft), undriven(quad.BottomRight) };
                float left = corners.Min(c => c.X), top = corners.Min(c => c.Y);
                return new RectangleF(left, top, corners.Max(c => c.X) - left, corners.Max(c => c.Y) - top);
            }
        }

        public void Drive(Vector2 screenOffset, Vector2 scale)
        {
            var outline = DefaultScreenBounds;
            Vector2 corner = ToLocalSpace(outline.TopLeft);
            Vector2 offset = ToLocalSpace(outline.TopLeft + screenOffset) - corner;

            inner.Scale = scale;
            inner.Position = corner + offset - corner * scale;
        }

        /// <summary>The scale a frame drives what this part holds by; one when no frame moves it (Interface Workshop, part 2b).</summary>
        public Vector2 DrivenScale => inner.Scale;

        private partial class UnmaskedContainer : Container
        {
            protected override bool ComputeIsMaskedAway(RectangleF maskingBounds) => false;
        }

        /// <summary>Draws what this part holds with <paramref name="opacity"/>, multiplied by <paramref name="tint"/>.</summary>
        public void Style(float opacity, Colour4 tint)
        {
            inner.Alpha = opacity;
            inner.Colour = tint;
        }

        public void Reset()
        {
            inner.Position = Vector2.Zero;
            inner.Scale = Vector2.One;
        }
    }
}
