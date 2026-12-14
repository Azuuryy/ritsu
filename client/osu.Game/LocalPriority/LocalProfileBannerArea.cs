// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.IO;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.LocalPriority
{
    /// <summary>
    /// The cover at the top of a local profile's page: its banner, or a gradient without one.
    /// Click: choose a picture. Right-click: change / reposition / remove.
    /// While framing, the picture is dragged and zoomed in place, then saved or cancelled.
    /// </summary>
    public partial class LocalProfileBannerArea : OsuClickableContainer, IHasPopover, IHasContextMenu
    {
        private static readonly string[] image_extensions = { @".png", @".jpg", @".jpeg" };

        private readonly Guid profileId;
        private readonly LocalProfileManager manager;
        private readonly Bindable<FileInfo?> chosen = new Bindable<FileInfo?>();

        private readonly BindableFloat zoom = new BindableFloat(1)
        {
            MinValue = 1,
            MaxValue = LocalBannerFraming.MAX_ZOOM,
            Precision = 0.01f,
        };

        /// <summary>
        /// The banner the profile has.
        /// </summary>
        private LocalProfileBanner? saved;

        /// <summary>
        /// The banner being framed, or null when not framing.
        /// </summary>
        private LocalProfileBanner? framing;

        private Container pictureHolder = null!;
        private Container hoverLayer = null!;
        private Container controls = null!;
        private BannerPicture? picture;
        private string? shownFile;

        public bool IsFraming => framing != null;

        public LocalProfileBannerArea(Guid profileId, LocalProfileBanner? banner, LocalProfileManager manager)
        {
            this.profileId = profileId;
            this.manager = manager;
            saved = banner;

            Action = choosePicture;
        }

        [Resolved]
        private GameHost host { get; set; } = null!;

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colours)
        {
            Child = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ColourInfo.GradientVertical(colours.Dark1, colours.Background3),
                    },
                    pictureHolder = new Container { RelativeSizeAxes = Axes.Both },
                    hoverLayer = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.Black.Opacity(0.4f),
                            },
                            new SpriteIcon
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Size = new Vector2(26),
                                Icon = FontAwesome.Solid.Camera,
                            },
                        },
                    },
                    controls = new Container
                    {
                        Anchor = Anchor.BottomCentre,
                        Origin = Anchor.BottomCentre,
                        Y = -12,
                        AutoSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 10,
                        Alpha = 0,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = colours.Background5.Opacity(0.9f),
                            },
                            new FillFlowContainer
                            {
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Padding = new MarginPadding(8),
                                Spacing = new Vector2(10),
                                Children = new Drawable[]
                                {
                                    new OsuSpriteText
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Text = @"Drag to move, scroll to zoom",
                                        Font = OsuFont.GetFont(size: 14),
                                    },
                                    new RoundedSliderBar<float>
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Width = 200,
                                        KeyboardStep = 0.1f,
                                        Current = zoom,
                                    },
                                    new RoundedButton
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Size = new Vector2(90, 30),
                                        Text = @"Cancel",
                                        BackgroundColour = colours.Background3,
                                        Action = Cancel,
                                    },
                                    new RoundedButton
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Size = new Vector2(90, 30),
                                        Text = @"Save",
                                        Action = Save,
                                    },
                                },
                            },
                        },
                    },
                },
            };

            chosen.BindValueChanged(file =>
            {
                if (file.NewValue != null)
                    ChooseFile(file.NewValue);
            });

            show(saved?.File);
        }

        /// <summary>
        /// Imports a picture and starts framing it. Nothing is stored in the profile before <see cref="Save"/>.
        /// </summary>
        public void ChooseFile(FileInfo image)
        {
            this.HidePopover();

            string file;

            try
            {
                file = manager.Store.ImportBannerFile(profileId, image);
            }
            catch (Exception e)
            {
                Logger.Error(e, @"Ritsu: could not use that image as a banner.");
                return;
            }

            Cancel();
            startFraming(new LocalProfileBanner { File = file });
        }

        /// <summary>
        /// Frames the current banner again.
        /// </summary>
        public void Reposition()
        {
            if (saved == null || framing != null)
                return;

            startFraming(new LocalProfileBanner { File = saved.File, X = saved.X, Y = saved.Y, Zoom = saved.Zoom });
        }

        public void Save()
        {
            if (framing == null)
                return;

            framing.Zoom = zoom.Value;
            manager.Store.SetBanner(profileId, framing);
            saved = framing;
            endFraming();
        }

        public void Cancel()
        {
            if (framing == null)
                return;

            // Does nothing for a file a profile uses, so only a newly imported one is deleted.
            manager.Store.DiscardBannerFile(framing.File);
            endFraming();
        }

        public void Remove()
        {
            Cancel();
            manager.Store.SetBanner(profileId, null);
            saved = null;
            show(null);
        }

        private void choosePicture()
        {
            // The same file chosen twice in a row must still be noticed.
            chosen.Value = null;
            RitsuNativeFileDialog.ChooseFile(host, @"Images", image_extensions, path => chosen.Value = new FileInfo(path), this.ShowPopover);
        }

        public Popover GetPopover() => new FormFileSelector.FileChooserPopover(image_extensions, chosen, null, false);

        public MenuItem[] ContextMenuItems
        {
            get
            {
                if (framing != null)
                    return Array.Empty<MenuItem>();

                var items = new List<MenuItem>
                {
                    new OsuMenuItem(@"Change banner", MenuItemType.Standard, choosePicture),
                };

                if (saved != null)
                {
                    items.Add(new OsuMenuItem(@"Reposition", MenuItemType.Standard, Reposition));
                    items.Add(new OsuMenuItem(@"Remove banner", MenuItemType.Destructive, Remove));
                }

                return items.ToArray();
            }
        }

        private void startFraming(LocalProfileBanner banner)
        {
            framing = banner;
            zoom.Value = banner.Zoom;
            Enabled.Value = false;

            hoverLayer.FadeOut(150, Easing.OutQuint);
            controls.FadeIn(150, Easing.OutQuint);
            show(banner.File);
        }

        private void endFraming()
        {
            framing = null;
            Enabled.Value = true;

            controls.FadeOut(150, Easing.OutQuint);

            if (IsHovered)
                hoverLayer.FadeIn(150, Easing.OutQuint);

            show(saved?.File);
        }

        private void show(string? file)
        {
            if (file == shownFile)
                return;

            shownFile = file;
            picture = null;
            pictureHolder.Clear();

            if (file == null)
                return;

            // Decoding a large picture must not stall the page.
            LoadComponentAsync(new BannerPicture(file, manager), loaded =>
            {
                if (loaded.File == shownFile && picture == null)
                    pictureHolder.Add(picture = loaded);
                else
                    loaded.Dispose();
            });
        }

        private Vector2? pictureSize => picture?.Texture is { } texture ? new Vector2(texture.Width, texture.Height) : null;

        protected override void Update()
        {
            base.Update();

            var banner = framing ?? saved;

            if (banner == null || picture == null || pictureSize is not Vector2 size)
                return;

            // The area's width follows the window, so the picture is placed around the focal point every frame.
            var (position, drawSize) = LocalBannerFraming.Layout(DrawSize, size, banner.X, banner.Y, framing != null ? zoom.Value : banner.Zoom);
            picture.Position = position;
            picture.Size = drawSize;
        }

        protected override bool OnDragStart(DragStartEvent e) => framing != null && e.Button == MouseButton.Left;

        protected override void OnDrag(DragEvent e)
        {
            if (framing == null || pictureSize is not Vector2 size)
                return;

            var delta = ToLocalSpace(e.ScreenSpaceMousePosition) - ToLocalSpace(e.ScreenSpaceLastMousePosition);
            (framing.X, framing.Y) = LocalBannerFraming.Drag(DrawSize, size, framing.X, framing.Y, zoom.Value, delta);
        }

        protected override bool OnScroll(ScrollEvent e)
        {
            // Outside framing, the wheel scrolls the page.
            if (framing == null)
                return false;

            zoom.Value += e.ScrollDelta.Y * 0.1f;
            return true;
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (framing == null)
                hoverLayer.FadeIn(150, Easing.OutQuint);

            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hoverLayer.FadeOut(300, Easing.OutQuint);
            base.OnHoverLost(e);
        }

        protected override void Dispose(bool isDisposing)
        {
            // Rebuilt (another profile shown) while framing: the imported file is not kept.
            if (framing != null)
                manager.Store.DiscardBannerFile(framing.File);

            base.Dispose(isDisposing);
        }

        private partial class BannerPicture : Sprite
        {
            public readonly string File;
            private readonly LocalProfileManager manager;

            public BannerPicture(string file, LocalProfileManager manager)
            {
                File = file;
                this.manager = manager;
            }

            [BackgroundDependencyLoader]
            private void load() => Texture = manager.GetBannerTexture(File);
        }
    }
}
