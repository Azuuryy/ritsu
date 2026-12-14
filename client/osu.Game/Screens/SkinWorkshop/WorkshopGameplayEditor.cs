// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Screens.Play;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the centre of the Gameplay category (Skin Workshop interfaces, part 1). Autoplay runs the current osu! map with its HUD,
    /// and the skin editor's layout tools sit on it: elements are selected and moved on the preview itself, in every gameplay zone.
    /// </summary>
    public partial class WorkshopGameplayEditor : WorkshopInterfaceEditor
    {
        public readonly Bindable<Live<SkinInfo>> EditedSkin = new Bindable<Live<SkinInfo>>();
        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());

        [Resolved]
        private RitsuInterfaceLayouts layouts { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private osu.Framework.Platform.Storage storage { get; set; } = null!;

        [Resolved]
        private RitsuInterfacePieceStore? pieces { get; set; }

        /// <summary>The component library's tab, kept while the workshop is open.</summary>
        public readonly Bindable<WorkshopInterfaceTab> LibraryTab = new Bindable<WorkshopInterfaceTab>();

        protected override RitsuInterfaceLayouts Layouts => layouts;

        public override string DefaultName => "Gameplay";

        public WorkshopHudPreview Preview { get; private set; } = null!;

        private Container screenFrame = null!;

        /// <summary>Shades what lies past the edge of the screen: elements there are cut off in game.</summary>
        public Container ScreenEdge { get; private set; } = null!;

        private Player? target => (Player?)AttachedPreview;

        public WorkshopGameplayEditor(RitsuInterfaceVersion? draft = null, bool edited = false)
            : base(draft, edited)
        {
        }

        protected override Drawable CreatePreview()
        {
            var preview = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    // Gameplay is laid out with the screen's shape, so the HUD sits and scales as it will in game.
                    screenFrame = new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        FillMode = FillMode.Fit,
                        FillAspectRatio = 16f / 9,
                        Child = Preview = new WorkshopHudPreview(),
                    },
                    ScreenEdge = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = new Drawable[]
                        {
                            edgeShade(Anchor.TopLeft), edgeShade(Anchor.BottomRight),
                        },
                    },
                },
            };

            Preview.EditedSkin.BindTo(EditedSkin);
            Preview.Draft.BindTo(Draft);
            return preview;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Previewing.BindValueChanged(p => ScreenEdge.FadeTo(p.NewValue ? 0 : 1, 100, Easing.OutQuint));
        }

        // The component library covers the preview while it is shown; it borrows the screen HUD's dependencies to list what can be placed there.
        protected override Drawable? CreateLibrary()
        {
            if (PlacementTarget is not SkinnableContainer hud)
                return null;

            var library = new WorkshopComponentLibrary(hud);
            library.SelectedTab.BindTo(LibraryTab);
            library.Picked += entry =>
            {
                ShowLibrary.Value = false;
                Place(entry);
            };
            return library;
        }

        // The library marks the tile of the one selected element.
        protected override void UpdateLibrarySelection(Drawable drawable)
        {
            if (drawable is not WorkshopComponentLibrary library)
                return;

            library.MarkedKey.Value = SelectedComponents.Count == 1 && SelectedComponents[0] is Drawable selected
                ? WorkshopComponentLibrary.KeyOf(selected, pieces)
                : null;
        }

        private static Box edgeShade(Anchor side) => new Box
        {
            Anchor = side,
            Origin = side,
            Colour = Colour4.Black,
            Alpha = 0.6f,
        };

        /// <summary>The width-to-height ratio the preview is laid out with.</summary>
        internal float ScreenAspect => screenFrame.FillAspectRatio;

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        // The player plays on the screen stack the workshop sits in, but with the toolbar hidden:
        // the area above the workshop that the toolbar takes belongs to gameplay too.
        private void updateScreenFrame()
        {
            var screen = this.FindClosestParent<Screens.OsuScreen>();
            if (screen == null || screen.DrawHeight <= 0)
                return;

            var area = screen.ScreenSpaceDrawQuad.AABBFloat;
            float top = game != null ? Math.Min(area.Top, game.ScreenSpaceDrawQuad.AABBFloat.Top) : area.Top;

            if (area.Bottom - top > 0)
                screenFrame.FillAspectRatio = area.Width / (area.Bottom - top);

            // Two shades cover the bands left by the frame, on its sides or above and below it.
            var frame = screenFrame.DrawSize;
            bool sideBands = DrawWidth - frame.X > DrawHeight - frame.Y;
            var band = sideBands ? new Vector2((DrawWidth - frame.X) / 2, DrawHeight) : new Vector2(DrawWidth, (DrawHeight - frame.Y) / 2);

            foreach (var shade in ScreenEdge.Children)
                shade.Size = Vector2.ComponentMax(band, Vector2.Zero);
        }

        protected override SkinnableContainer? PlacementTarget
            => Targets().FirstOrDefault(z => RitsuInterfaceZones.For(z.Lookup) == RitsuInterfaceZone.RulesetHud);

        protected override IEnumerable<SkinnableContainer> Targets()
            => target?.ChildrenOfType<SkinnableContainer>().Where(c => RitsuInterfaceZones.For(c.Lookup) != null) ?? Enumerable.Empty<SkinnableContainer>();

        protected override void Update()
        {
            base.Update();

            updateScreenFrame();

            // The tools leave a player as soon as it is replaced, so nothing edits or captures zones on their way out.
            if (target != null && Preview.PlaybackPlayer != target)
                DetachTargets();

            if (Preview.PlaybackPlayer is not { IsLoaded: true } player || player == target)
                return;

            var found = player.ChildrenOfType<SkinnableContainer>().Where(c => RitsuInterfaceZones.For(c.Lookup) != null).ToArray();
            if (found.Length == 0 || found.Any(z => !z.ComponentsLoaded))
                return;

            AttachTargets(player);
        }

        /// <summary>Stops the preview and gives the draft back to the game; call before removing the editor.</summary>
        public override void Stop()
        {
            // Null if the editor never loaded.
            Preview?.Stop();
            base.Stop();
        }

        /// <summary>
        /// Adds what a library entry places: a generic component, a code-drawn skin's component with its settings, or a legacy skin's element
        /// copied as a <see cref="RitsuSkinPiece"/> (its files go to Ritsu's interface storage; the skin is only read).
        /// </summary>
        public bool Place(WorkshopInterfaceEntry entry)
        {
            if (!CanPlace(out _))
                return false;

            ISerialisableDrawable? component;

            try
            {
                component = entry switch
                {
                    GenericEntry generic => Activator.CreateInstance(generic.Component) as ISerialisableDrawable,
                    CodeEntry code => CreateFromInfo(code.Info) as ISerialisableDrawable,
                    LegacyEntry legacy => createPiece(legacy),
                    _ => null,
                };
            }
            catch (Exception e)
            {
                osu.Framework.Logging.Logger.Error(e, $"Ritsu: could not place {entry.Name}.");
                return false;
            }

            return component != null && Place(component);
        }

        /// <summary>A code-drawn skin's component with its settings, without the place it had in that skin.</summary>
        public static Drawable CreateFromInfo(SerialisedDrawableInfo info)
        {
            var drawable = info.CreateInstance();
            drawable.Position = Vector2.Zero;
            drawable.Rotation = 0;
            drawable.Scale = Vector2.One;
            drawable.Anchor = Anchor.Centre;
            drawable.Origin = Anchor.Centre;
            return drawable;
        }

        /// <summary>A legacy skin's element files (with saved retouches) and the skin.ini values a piece keeps, its Version included.</summary>
        public static (IReadOnlyDictionary<string, byte[]> Files, IReadOnlyDictionary<string, string> Config) ReadPiece(LegacyEntry entry, SkinManager skins,
                                                                                                                     osu.Framework.Platform.Storage storage)
        {
            var info = entry.Skin.Skin.PerformRead(s => s.Detach());
            var retouches = skins.RetouchStore.Load(info.ID);
            var reader = new SkinComponentReader(info, retouches, skins, storage);
            var (files, config) = reader.Read(entry.ImageSet);

            // A legacy health bar is drawn by the skin that has its background: without one, the game draws the classic bar, so that is what is copied.
            if (entry.ImageSet == LibraryComponentType.HealthBar && !files.Keys.Any(f => f.StartsWith("scorebar-bg", StringComparison.OrdinalIgnoreCase)))
            {
                var classic = skins.DefaultClassicSkin.SkinInfo.PerformRead(s => s.Detach());
                reader = new SkinComponentReader(classic, new Skinning.Retouches.SkinRetouches(), skins, storage);
                (files, config) = reader.Read(entry.ImageSet);
            }

            return (files, RitsuPieceSkin.ConfigFor(entry.ImageSet, config, reader.Version, retouches));
        }

        private RitsuSkinPiece? createPiece(LegacyEntry entry)
        {
            if (pieces == null)
                return null;

            var (files, config) = ReadPiece(entry, skins, storage);
            string id = pieces.Create(entry.Component, entry.ImageSet, entry.Skin.Skin.ID, entry.Skin.Name, RitsuPieceSkin.Normalise(entry.ImageSet, files), config);
            return pieces.Get(id) is RitsuInterfacePiece piece ? RitsuSkinPiece.For(piece) : null;
        }
    }

    /// <summary>Ritsu: the workshop preview with its HUD and gameplay layouts shown, for the layout tools to sit on.</summary>
    public partial class WorkshopHudPreview : WorkshopPreview
    {
        protected override bool ShowsHud => true;

        public WorkshopHudPreview()
        {
            // Elements placed past the screen's edge stay visible (shaded by the editor) so they can still be grabbed.
            Masking = false;
            CornerRadius = 0;
        }
    }
}
