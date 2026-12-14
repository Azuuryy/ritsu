// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Game.Audio;
using osuTK;
using SixLabors.ImageSharp.PixelFormats;
using Image = SixLabors.ImageSharp.Image;
using RectangleF = osu.Framework.Graphics.Primitives.RectangleF;

namespace osu.Game.Skinning.Select
{
    public partial class LegacyFooterButton : ClickableContainer
    {
        private readonly string kind;

        private Sprite hoverSprite = null!;
        private SkinnableSound hoverSound = null!;
        private SkinnableSound clickSound = null!;

        /// <summary>de donde salen las texturas del boton. null = el skin actual.</summary>
        public ISkin? TextureSource { get; init; }

        /// <summary>
        /// cuando el glyph base de este boton es en realidad la decoracion skinnable-top gigante del skin
        /// (tipico de selection-mode), no lo dibujamos como glyph del boton: clampeado al slot saldria una
        /// mini version rara de toda la decoracion. la decoracion la dibuja aparte LegacyFooter.
        /// </summary>
        public bool SuppressBaseGlyph { get; init; }

        // el slot del boton de stable. el hit area clickeable es COMO MINIMO esto, asi una textura que
        // falta / es 0x0 nunca deja el boton sin click; y crece hasta cubrir el glyph de hover cuando el
        // skin trae botones mas grandes (stable toma el input del sprite -over, o sea que su hit area
        // tambien escala con la textura).
        private const float slot_width = 74;
        private const float slot_height = 90;

        // mas alla de esto la textura es arte de decoracion del footer, no un glyph de boton.
        private const float max_glyph_dimension = 250;

        // Ritsu: where the button is drawn, from its bottom left, y downwards. Null answers anywhere in its box.
        private RectangleF? drawnArea;

        /// <summary>How far beyond its painted area a button still answers, where no other is nearer: small ones are hard to hit.</summary>
        internal const float REACH = 30;

        private LegacyFooterButton[] others = Array.Empty<LegacyFooterButton>();
        private LegacyFooterButton[] yieldsTo = Array.Empty<LegacyFooterButton>();

        /// <summary>
        /// Ritsu: says which button answers where the images of two overlap. A skin's wide Mods button reaches under the next ones,
        /// which would take its clicks as they are over it.
        /// </summary>
        internal static void ShareOverlaps(LegacyFooterButton mode, LegacyFooterButton mods, LegacyFooterButton random, LegacyFooterButton options)
        {
            mode.yieldsTo = new[] { mods };
            random.yieldsTo = new[] { mods, mode };
            options.yieldsTo = new[] { mods, mode, random };

            var all = new[] { mode, mods, random, options };
            foreach (var button in all)
                button.others = all.Where(b => b != button).ToArray();
        }

        // The nearest painted area answers; where two are as near, as where they overlap, the one set to keep it.
        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
        {
            float distance = distanceTo(screenSpacePos);

            if (distance > REACH)
                return false;

            foreach (var other in others)
            {
                float theirs = other.distanceTo(screenSpacePos);

                if (theirs < distance || (theirs == distance && yieldsTo.Contains(other)))
                    return false;
            }

            return true;
        }

        // From the painted area, or from the button's box when its images tell none; 0 inside.
        private float distanceTo(Vector2 screenSpacePos)
        {
            var at = ToLocalSpace(screenSpacePos) - new Vector2(0, DrawHeight);
            var area = drawnArea ?? new RectangleF(0, -DrawHeight, DrawWidth, DrawHeight);

            float x = Math.Max(0, Math.Max(area.Left - at.X, at.X - area.Right));
            float y = Math.Max(0, Math.Max(area.Top - at.Y, at.Y - area.Bottom));

            return MathF.Sqrt(x * x + y * y);
        }

        public LegacyFooterButton(string kind)
        {
            this.kind = kind;

            Enabled.Value = true;
        }

        [BackgroundDependencyLoader]
        private void load(ISkinSource skin, SkinManager skins)
        {
            // los botones pueden quedar de alturas distintas cuando el skin trae glyphs oversized;
            // anclados abajo quedan alineados por la base dentro de la fila del footer.
            Anchor = Anchor.BottomLeft;
            Origin = Anchor.BottomLeft;

            ISkin source = TextureSource ?? skin;
            const Anchor sprite_anchor = Anchor.BottomLeft;

            Texture? texture(string name)
            {
                var tex = source.GetTexture(name) ?? skins.DefaultClassicSkin.GetTexture(name);

                // una textura tamaño-decoracion no sirve como glyph de boton (hay skins que meten
                // el arte entero del footer en estos slots); caemos al glyph classic bundleado en
                // vez de dibujarla gigante encima de todo.
                if (tex != null && Math.Max(tex.DisplayWidth, tex.DisplayHeight) > max_glyph_dimension)
                    tex = skins.DefaultClassicSkin.GetTexture(name);

                return tex;
            }

            // las dos texturas: el glyph base (siempre visible) y el "-over" (glow aditivo de hover, como
            // en stable). si el skin no trae el "-over" caemos al base asi igual hay feedback en hover.
            var baseTex = texture($"selection-{kind}");
            var overTex = texture($"selection-{kind}-over") ?? baseTex;

            // si este boton lleva en realidad la decoracion gigante (ej: selection-mode usado como
            // skinnable-top), no la dibujamos como glyph ni como hover: la dibuja aparte LegacyFooter.
            // Ritsu: only the glyph is left out; the skin's own -over still answers the cursor.
            if (SuppressBaseGlyph)
            {
                overTex = source.GetTexture($"selection-{kind}-over") is Texture ownOver && Math.Max(ownOver.DisplayWidth, ownOver.DisplayHeight) <= max_glyph_dimension
                    ? ownOver
                    : null;
                baseTex = null;
            }

            var overSize = overTex != null ? new Vector2(overTex.DisplayWidth, overTex.DisplayHeight) : Vector2.Zero;
            Size = Vector2.ComponentMax(new Vector2(slot_width, slot_height), overSize);

            // Ritsu: the clicks follow what the images paint, not their transparent parts.
            drawnArea = union(paintedArea($"selection-{kind}", baseTex), paintedArea($"selection-{kind}-over", overTex));

            Children = new Drawable[]
            {
                new Sprite
                {
                    Anchor = sprite_anchor,
                    Origin = sprite_anchor,
                    Texture = baseTex,
                    BypassAutoSizeAxes = Axes.Both,
                    Size = sizeFor(baseTex),
                },
                // stable dibuja el -over EXACTAMENTE en la misma posicion que el base (mismo
                // field/origin/position), solo fadeado por alpha en hover. nada de nudges.
                hoverSprite = new Sprite
                {
                    Anchor = sprite_anchor,
                    Origin = sprite_anchor,
                    Texture = overTex,
                    BypassAutoSizeAxes = Axes.Both,
                    Size = sizeFor(overTex),
                    Alpha = 0,
                    AlwaysPresent = true,
                    // Ritsu: drawn over the base as stable does; added to it, a skin's plates lit up.
                },
                hoverSound = new SkinnableSound(new SampleInfo("click-short")),
                clickSound = new SkinnableSound(new SampleInfo("click-short-confirm")),
            };

            // tamaño natural, como stable: un boton grande simplemente sobresale de la barra del footer.
            Vector2 sizeFor(Texture? tex) => tex == null ? Vector2.Zero : new Vector2(tex.DisplayWidth, tex.DisplayHeight);

            // The painted part of an image drawn at the button's bottom left.
            RectangleF? paintedArea(string name, Texture? tex)
            {
                if (tex == null)
                    return null;

                byte[]? data = imageData(source, name) ?? imageData(skins.DefaultClassicSkin, name);
                if (data == null)
                    return null;

                using var image = Image.Load<Rgba32>(data);
                int left = image.Width, top = image.Height, right = 0, bottom = 0;

                for (int y = 0; y < image.Height; y++)
                {
                    for (int x = 0; x < image.Width; x++)
                    {
                        if (image[x, y].A <= 16)
                            continue;

                        left = Math.Min(left, x);
                        top = Math.Min(top, y);
                        right = Math.Max(right, x + 1);
                        bottom = Math.Max(bottom, y + 1);
                    }
                }

                // Nothing painted, as with the 1x1 images some skins use to hide a button.
                if (right <= left || tex.DisplayWidth <= 1)
                    return null;

                float scale = tex.DisplayWidth / image.Width;
                return new RectangleF(left * scale, top * scale - tex.DisplayHeight, (right - left) * scale, (bottom - top) * scale);
            }
        }

        private static byte[]? imageData(ISkin skin, string name) => skin switch
        {
            ISkinSource layered => layered.FindProvider(s => s.GetTexture(name) != null) is ISkin provider && provider != layered ? imageData(provider, name) : null,
            SkinTransformer transformer => imageData(transformer.Skin, name),
            IImageDataSkin data => data.ReadImage(name),
            _ => null,
        };

        private static RectangleF? union(RectangleF? a, RectangleF? b)
            => a is RectangleF first && b is RectangleF second ? RectangleF.Union(first, second) : a ?? b;

        protected override bool OnHover(HoverEvent e)
        {
            hoverSprite.FadeIn(100);
            hoverSound.Play();
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hoverSprite.FadeOut(100);
            base.OnHoverLost(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            clickSound.Play();
            return base.OnClick(e);
        }
    }
}
