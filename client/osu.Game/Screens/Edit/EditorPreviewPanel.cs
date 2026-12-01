// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Input;

namespace osu.Game.Screens.Edit
{
    /// <summary>
    /// A part of the editor interface (top bar, timeline, playback controls) which is hidden while mods are previewed in Compose.
    /// The panels are hidden and revealed together: the whole interface comes back as soon as the cursor enters the area of one of them,
    /// and hides again once the cursor is back over the playfield (see <see cref="Editor.UpdatePreviewInterface"/>).
    /// </summary>
    internal partial class EditorPreviewPanel : Container
    {
        private const double fade_duration = 120;

        /// <summary>
        /// Whether this panel takes part in the preview: hidden until the interface is revealed.
        /// </summary>
        public bool CollapseEnabled { get; set; }

        /// <summary>
        /// Whether the interface is revealed. Set by the editor for every panel at once.
        /// </summary>
        public bool Revealed { get; set; } = true;

        [Resolved(canBeNull: true)]
        private Editor? editor { get; set; }

        private InputManager? inputManager;
        private ContextMenuContainer? contextMenus;
        private bool shown = true;

        // an auto-sized panel (the timeline) has no height while hidden, so the area it occupied when shown is kept for revealing it.
        private float shownHeight;

        protected override void LoadComplete()
        {
            base.LoadComplete();
            inputManager = GetContainingInputManager();
            contextMenus = this.FindClosestParent<ContextMenuContainer>();
            editor?.RegisterPreviewPanel(this);
        }

        protected override void Update()
        {
            base.Update();

            bool show = !CollapseEnabled || Revealed;
            if (show != shown)
            {
                shown = show;
                if (show)
                    Child.FadeIn(fade_duration, Easing.OutQuint);
                else
                    Child.FadeOut(fade_duration, Easing.OutQuint);
            }

            if (Child.IsPresent && DrawHeight > 0)
                shownHeight = DrawHeight;
        }

        /// <summary>
        /// Whether the cursor or the user's interaction is on this part of the interface.
        /// </summary>
        internal bool WantsReveal
        {
            get
            {
                if (inputManager == null)
                    return false;

                var mouse = inputManager.CurrentState.Mouse;
                if (mouse.IsPositionValid)
                {
                    var position = ToLocalSpace(mouse.Position);
                    float height = Child.IsPresent ? DrawHeight : shownHeight;
                    float top = Anchor.HasFlag(Anchor.y2) ? DrawHeight - height : 0;

                    if (position.X >= 0 && position.X <= DrawWidth && position.Y >= top && position.Y <= top + height)
                        return true;
                }

                // menus opened from the panel extend beyond its area, and dragging or typing in it must not hide it.
                return inputManager.HoveredDrawables.Any(contains) || contains(inputManager.FocusedDrawable) || contains(inputManager.DraggedDrawable)
                       || contains(contextMenus?.OpenMenuTarget);
            }
        }

        private bool contains(Drawable? drawable)
        {
            while (drawable != null && drawable != this)
                drawable = drawable.Parent;

            return drawable == this;
        }

        protected override void Dispose(bool isDisposing)
        {
            editor?.UnregisterPreviewPanel(this);
            base.Dispose(isDisposing);
        }
    }
}
