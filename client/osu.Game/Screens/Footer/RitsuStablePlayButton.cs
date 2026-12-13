// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Screens.Footer
{
    /// <summary>
    /// Ritsu: the osu!stable Play button, drawn with the skin's <c>menu-osu</c> image at its size, in the stable 1366x768 space, bottom right
    /// (Interface Workshop, part 2b). Without the image it draws nothing, and the osu! logo stays: <see cref="HasTexture"/> tells which.
    /// A click does what a click on the logo does.
    /// </summary>
    public partial class RitsuStablePlayButton : CompositeDrawable
    {
        private readonly Action clicked;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        private Sprite? sprite;

        /// <summary>Whether the current skin has the image.</summary>
        public bool HasTexture => sprite != null;

        public RitsuStablePlayButton(Action clicked)
        {
            this.clicked = clicked;

            Anchor = Anchor.BottomRight;
            Origin = Anchor.Centre;
            Position = new Vector2(-76, -36);
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            // The skin source says when its skin changed: the button reads the image again, as its consumers should.
            skin.SourceChanged += Rebuild;
            Rebuild();
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (skin != null)
                skin.SourceChanged -= Rebuild;
        }

        /// <summary>Draws the button again from the skin's current image, as a skin change requires.</summary>
        public void Rebuild()
        {
            ClearInternal();
            sprite = null;

            var texture = skin.GetTexture("menu-osu");

            if (texture == null)
            {
                Size = Vector2.Zero;
                return;
            }

            Size = new Vector2(texture.DisplayWidth, texture.DisplayHeight);
            AddInternal(sprite = new Sprite
            {
                RelativeSizeAxes = Axes.Both,
                Texture = texture,
            });
        }

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => HasTexture && ScreenSpaceDrawQuad.Contains(screenSpacePos);

        protected override bool OnClick(ClickEvent e)
        {
            clicked();
            return true;
        }
    }
}
