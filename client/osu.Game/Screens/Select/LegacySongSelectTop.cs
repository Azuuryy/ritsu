// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Localisation;
using osu.Game.Collections;
using osu.Game.Library;
using osu.Game.Configuration;
using osu.Game.Offline;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Screens.Select.Filter;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// torii: el panel de arriba del song select estilo osu!stable para la UI legacy. dibuja la
    /// textura "songselect-top" del skin y encima el bloque de info del beatmap (izquierda) y los
    /// dropdowns Group/Sort, los tabs de grouping y el search (derecha). todo va en las coords
    /// exactas de stable x1.6 (la UI legacy vive en un container 1366x768 = espacio stable-480 x1.6),
    /// asi queda alineado con stable y con las texturas de skin.
    /// </summary>
    public partial class LegacySongSelectTop : CompositeDrawable
    {
        // colores de highlight de stable (SongSelection.cs:634/623).
        private static readonly Color4 group_colour = new Color4(146 / 255f, 195 / 255f, 230 / 255f, 1f);
        private static readonly Color4 sort_colour = new Color4(174 / 255f, 210 / 255f, 139 / 255f, 1f);

        private const float dropdown_width = 193;

        // alto de la franja songselect-top de stable en el espacio logico 1366x768 (el art stock es 1366x155).
        private const float panel_height = PANEL_HEIGHT;

        /// <summary>Ritsu: the height of the top strip, which outlines the stable search component (Interface Workshop, part 1a).</summary>
        public const float PANEL_HEIGHT = 155;

        /// <summary>Ritsu: Song Select draws the beatmap info as its own component (Interface Workshop, part 1a).</summary>
        public bool ShowsBeatmapInfo { get; init; } = true;

        // ancho logico del espacio de la UI legacy (el TargetDrawSize.X del DrawSizePreservingFillContainer).
        private const float logical_width = 1366;

        /// <summary>
        /// el filter control del song select que manejan estos controles legacy (el search query).
        /// Group/Sort van por config asi quedan sincronizados con los dropdowns modernos (escondidos).
        /// </summary>
        public FilterControl FilterControl { get; init; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        // solo los controles interactivos agarran input; lo decorativo (la textura songselect-top,
        // la info del beatmap, los labels Group/Sort) deja pasar el input asi se puede drag-scrollear
        // el carousel donde sea que asome detras del panel.
        private Drawable groupDropdown = null!;
        private Drawable sortDropdown = null!;
        private Drawable groupTabs = null!;
        private Drawable searchBox = null!;

        private ISkinSource skin = null!;
        private SkinManager skins = null!;

        // van como fields (NO locals) asi las copias de config.GetBindable sobreviven al load().
        // osu!framework bindea con weak references, asi que una copia local se la come el GC apenas
        // termina load() y desconecta los tabs/dropdowns de la config sin avisar (el click setea el
        // Current local pero nunca llega a la config, asi que no reagrupa nada). un strong ref lo mantiene vivo.
        private Bindable<GroupMode> groupBindable = null!;
        private Bindable<SortMode> sortBindable = null!;

        // las capas de la textura songselect-top (el default + la propia del skin). se rearman al
        // cambiar de skin asi el panel se actualiza al toque en vez de mostrar el top del skin viejo hasta que salis.
        private readonly List<Drawable> topLayers = new List<Drawable>();

        [BackgroundDependencyLoader]
        private void load(ISkinSource skinSource, SkinManager skinManager)
        {
            skin = skinSource;
            skins = skinManager;

            RelativeSizeAxes = Axes.Both;

            groupBindable = config.GetBindable<GroupMode>(OsuSetting.SongSelectGroupMode);
            sortBindable = config.GetBindable<SortMode>(OsuSetting.SongSelectSortingMode);

            InternalChildren = new Drawable[]
            {
                // la decoracion "mode button" skinneable del skin (selection-mode + mode-*-small), va
                // ENTRE el songselect-top (atras, lo agrega rebuildTopLayers) y la info del beatmap /
                // Group / Sort / Rankings (adelante). el orden de stable: labels > skinnable top > default.
                new LegacyTopDecoration { Depth = 2 },
                new LegacyBeatmapInfoPanel
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    // unos px de padding a la izquierda asi el badge de status + el texto no quedan pegados al borde.
                    Position = new Vector2(5, 0),
                    Alpha = ShowsBeatmapInfo ? 1 : 0,
                    // Ritsu: the panel is only in use when this top shows the beatmap info.
                    ActiveSource = new BindableBool(ShowsBeatmapInfo),
                },
                // label Group + dropdown (stable: x = WidthScaled-140-118-sortLabelWidth). todo el
                // cluster de la derecha tiene que entrar arriba del contorno azul del panel (~y78), asi
                // que los dropdowns van bien arriba y los tabs se meten justo abajo.
                label(@"Group", group_colour, x: -481),
                groupDropdown = new LegacyStableDropdown<GroupMode>
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    // va adelante asi el menu abierto queda por encima de los tabs + el search de abajo.
                    Depth = -1,
                    Position = new Vector2(-291, 28),
                    AccentColour = group_colour,
                    Width = dropdown_width,
                    Items = Enum.GetValues<GroupMode>(),
                    RitsuOrderKey = RitsuMenuOrdering.Group,
                    Current = { BindTarget = groupBindable },
                },
                // label Sort + dropdown (stable: x = WidthScaled-130).
                label(@"Sort", sort_colour, x: -212),
                sortDropdown = new LegacyStableDropdown<SortMode>
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Depth = -1,
                    Position = new Vector2(-15, 28),
                    AccentColour = sort_colour,
                    Width = dropdown_width,
                    Items = Enum.GetValues<SortMode>(),
                    RitsuOrderKey = RitsuMenuOrdering.Sort,
                    Current = { BindTarget = sortBindable },
                },
                // tabs de grouping (arriba a la derecha). van DETRAS de la decoracion (Depth 2.5 > 2) asi
                // el grafico mode-button del skin simula donde estan. stable esconde los botones reales
                // pero siguen clickeables (la decoracion es un sprite sin input, asi que los clicks pasan).
                groupTabs = new LegacyGroupTabs
                {
                    Depth = 2.5f,
                    Position = LegacyGroupTabs.POSITION,
                    Current = { BindTarget = groupBindable },
                },
                // campo de search (arriba a la derecha, justo abajo del contorno del panel).
                searchBox = new LegacySearchBox
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Margin = new MarginPadding { Top = 84, Right = 20 },
                    Current = { BindTarget = FilterControl.SearchQuery },
                    FilterControl = FilterControl,
                },
            };

            if (RitsuOffline.Enabled)
            {
                // Stable has no collection list here. It shows only while a collection chosen elsewhere filters the list, to undo it.
                var collections = new CollectionDropdown
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Position = new Vector2(-343, 82),
                    Width = 163,
                    Depth = -1,
                    Alpha = 0,
                };
                collections.Current.BindValueChanged(c => collections.Alpha = c.NewValue is AllBeatmapsCollectionFilterMenuItem ? 0 : 1);
                AddInternal(collections);
            }

            // Where stable's search is. Under the skin's songselect-top (Depth 3) and over the classic one (Depth 4): a skin that
            // draws its own search there covers these, and the input above merges with its drawing.
            AddRangeInternal(new Drawable[]
            {
                new Container
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Position = new Vector2(-6, 82),
                    Size = new Vector2(357, 30),
                    Depth = 3.5f,
                    Masking = true,
                    CornerRadius = 5,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = new Color4(0f, 0f, 0f, 0.4f),
                    },
                },
                new OsuSpriteText
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.Centre,
                    Position = new Vector2(-320, 97),
                    Depth = 3.5f,
                    Text = @"Search:",
                    Font = LegacyFonts.Get(20, FontWeight.Bold),
                    Colour = Color4.GreenYellow,
                    Shadow = true,
                },
            });

            AddInternal(found = new OsuSpriteText
            {
                Position = new Vector2(1012, 113),
                Font = LegacyFonts.Get(16, FontWeight.Bold),
                Shadow = true,
            });

            rebuildTopLayers();
        }

        private OsuSpriteText found = null!;

        protected override void Update()
        {
            base.Update();

            found.Alpha = string.IsNullOrEmpty(FilterControl.SearchQuery.Value) ? 0 : 1;

            if (found.Alpha > 0)
            {
                // Stable says how to get the list back when a search finds nothing.
                found.Text = FilterControl.StatusText.Equals(SongSelectStrings.MatchesCount(0))
                    ? "No results! Press Esc to reset."
                    : FilterControl.StatusText;
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // rearmar las capas songselect-top cuando cambia el skin asi un cambio en vivo actualiza el
            // panel al toque (la decoracion se refresca sola con su propio handler de SourceChanged).
            skin.SourceChanged += rebuildTopLayers;
        }

        /// <summary>
        /// rearma el songselect-top, como stable: el del skin si trae uno, si no el classic bundleado.
        /// Ritsu: never both, the classic one's blue edge showed beside the skin's panel.
        /// con su Depth mas alto queda detras de la decoracion (Depth 2) y del chrome.
        /// </summary>
        private void rebuildTopLayers()
        {
            if (topLayers.Count > 0)
            {
                foreach (var layer in topLayers)
                    RemoveInternal(layer, true);

                topLayers.Clear();
            }

            var bundledTop = skins.DefaultClassicSkin.GetTexture(@"songselect-top");
            var skinTop = skins.CurrentSkin.Value.GetTexture(@"songselect-top");

            topLayers.Add(skinTop != null && skins.CurrentSkin.Value != skins.DefaultClassicSkin
                ? skinTopLayer(skinTop)
                : topLayer(bundledTop, depth: 4));

            AddRangeInternal(topLayers);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (skin.IsNotNull())
                skin.SourceChanged -= rebuildTopLayers;

            base.Dispose(isDisposing);
        }

        // Ritsu: stable draws a skin's songselect-top at its own size from the top left, whole: a skin may make it wider than the screen
        // and paint its panel's curve and shadow below the classic one's height. Fitted to the screen's width, it shrank.
        private static Drawable skinTopLayer(Texture texture) => new Sprite
        {
            Texture = texture,
            Size = new Vector2(texture.DisplayWidth, texture.DisplayHeight),
            Depth = 3,
        };

        /// <summary>
        /// una capa de textura songselect-top: full-width a su aspecto natural (pegada arriba), recortada
        /// a la franja de 155px de stable asi una textura de skin alta/opaca no tapa la banda de controles.
        /// mas <paramref name="depth"/> = mas atras, asi el backing default queda detras del propio del skin.
        /// </summary>
        private Drawable topLayer(Texture? tex, float depth)
        {
            // sin textura (ni la classic bundleada): un gradiente oscuro de fallback asi la info
            // del beatmap y los controles se leen igual sobre cualquier fondo.
            if (tex == null)
            {
                return new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 1,
                    Height = panel_height,
                    Masking = true,
                    Depth = depth,
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ColourInfo.GradientVertical(new Color4(0f, 0f, 0f, 0.78f), new Color4(0f, 0f, 0f, 0f)),
                    },
                };
            }

            float h = tex.DisplayWidth > 0
                ? logical_width * (tex.DisplayHeight / tex.DisplayWidth)
                : panel_height;

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Width = 1,
                Height = panel_height,
                Masking = true,
                Depth = depth,
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Child = new Sprite
                {
                    Texture = tex,
                    RelativeSizeAxes = Axes.X,
                    Width = 1,
                    Height = h,
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                },
            };
        }

        // este overlay es full-screen, pero solo los controles interactivos tienen que agarrar input.
        // todo lo demas (incluida la textura decorativa songselect-top / la info del beatmap) deja pasar
        // asi se puede drag-scrollear el carousel donde sea que asome detras del panel.
        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
            => groupDropdown.ReceivePositionalInputAt(screenSpacePos)
               || sortDropdown.ReceivePositionalInputAt(screenSpacePos)
               || groupTabs.ReceivePositionalInputAt(screenSpacePos)
               || searchBox.ReceivePositionalInputAt(screenSpacePos);

        /// <summary>
        /// un label coloreado estilo stable ("Group" / "Sort"), anclado por el borde derecho a
        /// <paramref name="x"/> px del borde derecho de la pantalla, justo arriba de su dropdown (stable y=40 x1.6).
        /// </summary>
        private static Drawable label(LocalisableString text, Color4 colour, float x) => new StrokedLegacyText
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.BottomRight,
            // stable pone el label grande bien abajo, asi los descendentes (la "p" de Group) se meten
            // sobre la fila de tabs, igualito a como se ve en stable. detras de la decoracion (2.6 > 2),
            // como los tabs, asi el grafico mode-button del skin queda por encima.
            Position = new Vector2(x, 56),
            Depth = 2.6f,
            Text = text,
            Font = LegacyFonts.Get(34, FontWeight.Light),
            // texto tintado con el contorno fino oscuro de stable (reemplaza el drop shadow suave).
            Colour = colour,
        };
    }
}
