// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Input;

namespace osu.Game.Screens.Edit
{
    internal partial class EditorPreviewPanel : Container
    {
        private const float reveal_height = 12;

        public bool CollapseEnabled { get; set; }

        private InputManager? inputManager;
        private ContextMenuContainer? contextMenus;

        protected override void LoadComplete()
        {
            base.LoadComplete();
            inputManager = GetContainingInputManager();
            contextMenus = this.FindClosestParent<ContextMenuContainer>();
        }

        protected override void Update()
        {
            base.Update();

            if (!CollapseEnabled || inputManager == null)
            {
                Child.Show();
                return;
            }

            var mouse = inputManager.CurrentState.Mouse;
            var position = ToLocalSpace(mouse.Position);
            float top = Child.IsPresent || Anchor != Anchor.BottomLeft ? 0 : DrawHeight - reveal_height;
            float bottom = Child.IsPresent || Anchor == Anchor.BottomLeft ? DrawHeight : reveal_height;
            bool inside = mouse.IsPositionValid && position.X >= 0 && position.X <= DrawWidth && position.Y >= top && position.Y <= bottom;

            if (inside || contains(inputManager.FocusedDrawable) || contains(inputManager.DraggedDrawable) || contains(contextMenus?.OpenMenuTarget))
                Child.Show();
            else
                Child.Hide();
        }

        private bool contains(Drawable? drawable)
        {
            while (drawable != null && drawable != this)
                drawable = drawable.Parent;

            return drawable == this;
        }
    }
}
