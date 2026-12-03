// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Collections
{
    /// <summary>
    /// Colours of the collection manager, shared with the play queue panel so both read as one family.
    /// </summary>
    internal static class RitsuCollectionStyle
    {
        public static readonly Color4 Background = new Color4(25, 24, 34, 255);
        public static readonly Color4 Surface = new Color4(35, 33, 47, 255);
        public static readonly Color4 Raised = new Color4(42, 40, 56, 255);
        public static readonly Color4 Control = new Color4(58, 55, 80, 255);
        public static readonly Color4 SecondaryText = new Color4(157, 153, 179, 255);

        /// <summary>A collection or folder which contains the difficulty the manager was opened for.</summary>
        public static readonly Color4 Contains = new Color4(31, 58, 42, 255);

        public static readonly Color4 ContainsControl = new Color4(46, 90, 62, 255);
        public static readonly Color4 ContainsText = new Color4(159, 230, 182, 255);
        public static readonly Color4 DropTarget = new Color4(61, 34, 53, 255);
    }

    /// <summary>
    /// A name which turns into a text box for renaming. Enter or clicking elsewhere keeps the new name, Escape keeps the old one.
    /// The owner starts editing, typically on a double-click.
    /// </summary>
    internal partial class RitsuRenameText : CompositeDrawable
    {
        private readonly TruncatingSpriteText text;
        private readonly RenameBox box;
        private string current = string.Empty;

        /// <summary>Called with the new name when it was changed.</summary>
        public Action<string>? Committed;

        public bool Editing => box.Alpha > 0;

        public RitsuRenameText(FontUsage font, float boxHeight)
        {
            RelativeSizeAxes = Axes.X;
            Height = boxHeight;
            InternalChildren = new Drawable[]
            {
                text = new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Font = font,
                },
                box = new RenameBox
                {
                    RelativeSizeAxes = Axes.X,
                    Height = boxHeight,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    CommitOnFocusLost = true,
                    Alpha = 0,
                },
            };
            box.OnCommit += (_, _) => endEdit();
        }

        public string Text
        {
            get => current;
            set
            {
                current = value;
                text.Text = value;
            }
        }

        public Color4 TextColour
        {
            set => text.Colour = value;
        }

        public void BeginEdit()
        {
            if (Editing)
                return;

            box.Original = current;
            box.Text = current;
            text.Alpha = 0;
            box.Alpha = 1;
            Schedule(() =>
            {
                GetContainingFocusManager()?.ChangeFocus(box);
                box.SelectAll();
            });
        }

        private void endEdit()
        {
            if (!Editing)
                return;

            box.Alpha = 0;
            text.Alpha = 1;
            string name = box.Text.Trim();
            if (name.Length > 0 && name != current)
            {
                Text = name;
                Committed?.Invoke(name);
            }
        }

        private partial class RenameBox : OsuTextBox
        {
            public string Original = string.Empty;

            protected override bool OnKeyDown(KeyDownEvent e)
            {
                // Escape gives up the edit: the old name is committed when the box loses focus.
                if (e.Key == Key.Escape)
                    Text = Original;

                return base.OnKeyDown(e);
            }
        }
    }
}
