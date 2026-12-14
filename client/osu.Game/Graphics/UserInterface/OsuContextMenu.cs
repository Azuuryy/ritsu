// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using osuTK.Graphics;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.UserInterface;
using osu.Game.Configuration;
using osu.Game.Graphics.Backgrounds;

namespace osu.Game.Graphics.UserInterface
{
    public partial class OsuContextMenu : OsuMenu
    {
        [Resolved]
        private OsuMenuSamples menuSamples { get; set; } = null!;

        // Ritsu: the panel behind the rows, which replaces the menu background while it is shown.
        private RitsuPanelBackdrop? ritsuBackdrop;
        private Drawable? menuBackground;
        private Bindable<RitsuInterfaceStyle>? ritsuStyle;

        // Ritsu: the hover colour of the rows. Items get it when they are created and when the interface style changes.
        private Color4? ritsuRowColour;

        public OsuContextMenu(bool playSamples)
            : base(Direction.Vertical, topLevelMenu: false, playSamples)
        {
            MaskingContainer.CornerRadius = 5;
            MaskingContainer.EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Colour = Color4.Black.Opacity(0.1f),
                Radius = 4,
            };

            ItemsContainer.Padding = new MarginPadding { Vertical = DrawableOsuMenuItem.MARGIN_VERTICAL };

            MaxHeight = 250;
        }

        protected override Drawable CreateMenuBackground() => menuBackground = base.CreateMenuBackground();

        [BackgroundDependencyLoader(true)]
        private void load(OsuColour colours, OsuConfigManager? config)
        {
            BackgroundColour = colours.ContextMenuGray;

            if (config != null)
            {
                ritsuBackdrop = new RitsuPanelBackdrop(compact: true);
                MaskingContainer.Add(ritsuBackdrop);

                ritsuStyle = RitsuInterfacePalette.Track(config, palette =>
                {
                    ritsuRowColour = palette.SelectedRow.Opacity(0.55f);

                    foreach (var item in Children.OfType<DrawableOsuMenuItem>())
                    {
                        if (item is not DrawableSpacer)
                            item.HoverColourOverride = ritsuRowColour;
                    }
                });
            }
        }

        protected override DrawableMenuItem CreateDrawableMenuItem(MenuItem item)
        {
            var drawable = base.CreateDrawableMenuItem(item);

            if (ritsuRowColour != null && drawable is DrawableOsuMenuItem osuItem && drawable is not DrawableSpacer)
                osuItem.HoverColourOverride = ritsuRowColour;

            return drawable;
        }

        protected override void AnimateOpen()
        {
            if (PlaySamples && !WasOpened)
                menuSamples.PlayClickSample();

            activateRitsuBackdrop();
            base.AnimateOpen();
        }

        private void activateRitsuBackdrop()
        {
            if (ritsuBackdrop == null)
                return;

            ritsuBackdrop.CornerRadius = MaskingContainer.CornerRadius;
            ritsuBackdrop.Activate();

            if (menuBackground != null)
                menuBackground.Alpha = 0;
        }

        protected override void Dispose(bool isDisposing)
        {
            ritsuStyle?.UnbindAll();
            base.Dispose(isDisposing);
        }

        protected override Menu CreateSubMenu() => new OsuContextMenu(false); // sub menu samples are handled by OsuMenu.OnSubmenuOpen.
    }
}
