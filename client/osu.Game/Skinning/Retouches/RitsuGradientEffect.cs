// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Runtime.InteropServices;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Animations;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shaders.Types;
using osu.Framework.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Ritsu: draws a sprite's image tinted by a gradient (Skin Workshop colours, part 2). Linear gradients follow the screen; conic and
    /// linear ones turn with their rotation each frame. With a frame (part 2b), the sprite draws its part of a gradient spanning the frame,
    /// so the shapes of a code-drawn piece share one gradient.
    /// </summary>
    public sealed class RitsuGradientEffect : ISpriteShaderEffect
    {
        /// <summary>The fragment shader, <c>Shaders/sh_RitsuGradientTexture.fs</c> in this assembly.</summary>
        public const string SHADER = @"RitsuGradientTexture";

        private readonly IRitsuColourSources? sources;

        public RitsuGradientEffect(IShader shader, RitsuColour gradient, IRitsuColourSources? sources, Drawable? frame = null, bool tintBorder = false)
        {
            Shader = shader;
            Gradient = gradient;
            this.sources = sources;
            Frame = frame;
            TintBorder = tintBorder;
        }

        public static RitsuGradientEffect Create(ShaderManager shaders, RitsuColour gradient, IRitsuColourSources? sources, Drawable? frame = null,
                                                 bool tintBorder = false)
            => new RitsuGradientEffect(shaders.Load(VertexShaderDescriptor.TEXTURE_2, SHADER), gradient, sources, frame, tintBorder);

        /// <summary>The drawable whose bounds the gradient spans (the whole piece), or null for the sprite's own bounds.</summary>
        public Drawable? Frame { get; }

        /// <summary>Whether the gradient also tints the border of a masking container around the sprite (cursor rings).</summary>
        public bool TintBorder { get; }

        public IShader Shader { get; }

        /// <summary>The gradient drawn; the cursor changes it while it fades between its colours.</summary>
        public RitsuColour Gradient { get; set; }

        public bool Animated => Gradient.Rotation != null && sources != null;

        public object CaptureState(Drawable drawable)
        {
            var frame = Frame ?? drawable;
            var quad = frame.ScreenSpaceDrawQuad;
            float screenRotation = MathHelper.RadiansToDegrees(MathF.Atan2(quad.TopRight.Y - quad.TopLeft.Y, quad.TopRight.X - quad.TopLeft.X));
            double turns = RitsuGradientMotion.Turns(Gradient.Rotation, sources);

            if (Frame == null)
                return Uniforms(Gradient, drawable.DrawSize, screenRotation, turns);

            var shape = drawable.ScreenSpaceDrawQuad;
            var (offset, scale) = FrameOf(new Quad(Frame.ToLocalSpace(shape.TopLeft), Frame.ToLocalSpace(shape.TopRight),
                Frame.ToLocalSpace(shape.BottomLeft), Frame.ToLocalSpace(shape.BottomRight)), Frame.DrawSize);
            return Uniforms(Gradient, Frame.DrawSize, screenRotation, turns, offset, scale, TintBorder);
        }

        /// <summary>Where a shape lies in its frame (its quad in the frame's space), as an offset and a scale of the frame's size.</summary>
        internal static (Vector2 Offset, Vector2 Scale) FrameOf(Quad shapeInFrameSpace, Vector2 frameSize)
        {
            var size = Vector2.ComponentMax(frameSize, new Vector2(1e-4f));
            return (Vector2.Divide(shapeInFrameSpace.TopLeft, size), Vector2.Divide(shapeInFrameSpace.BottomRight - shapeInFrameSpace.TopLeft, size));
        }

        public void Bind(object state, IShader shader, IRenderer renderer, ref IDisposable? resources)
        {
            if (resources is not IUniformBuffer<RitsuGradientUniforms> buffer)
            {
                resources?.Dispose();
                resources = buffer = renderer.CreateUniformBuffer<RitsuGradientUniforms>();
            }

            buffer.Data = (RitsuGradientUniforms)state;
            shader.BindUniformBlock(@"m_RitsuGradientParameters", buffer);
        }

        /// <summary>
        /// Draws <paramref name="target"/> (a sprite or a texture animation) tinted by <paramref name="gradient"/>, or as usual when null.
        /// An effect already showing the same gradient is kept.
        /// </summary>
        public static void Show(Drawable target, RitsuColour? gradient, ShaderManager shaders, IRitsuColourSources? sources, Drawable? frame = null,
                                bool tintBorder = false)
        {
            if (gradient == null)
            {
                Apply(target, null);
                return;
            }

            if (EffectOf(target) is RitsuGradientEffect current && current.Gradient == gradient && current.Frame == frame && current.TintBorder == tintBorder)
                return;

            Apply(target, Create(shaders, gradient, sources, frame, tintBorder));
        }

        /// <summary>The shader effect of a sprite, an icon or a texture animation.</summary>
        public static ISpriteShaderEffect? EffectOf(Drawable target) => target switch
        {
            Sprite sprite => sprite.ShaderEffect,
            SpriteIcon icon => icon.ShaderEffect,
            TextureAnimation animation => animation.ShaderEffect,
            _ => null,
        };

        /// <summary>Sets <paramref name="effect"/> on a sprite, an icon or a texture animation; other drawables are left alone.</summary>
        public static void Apply(Drawable target, ISpriteShaderEffect? effect)
        {
            switch (target)
            {
                case Sprite sprite:
                    sprite.ShaderEffect = effect;
                    break;

                case SpriteIcon icon:
                    icon.ShaderEffect = effect;
                    break;

                case TextureAnimation animation:
                    animation.ShaderEffect = effect;
                    break;
            }
        }

        /// <summary>
        /// The shader's uniforms. Linear gradients keep their angle on screen, so the sprite's own rotation on screen is taken off;
        /// a conic gradient turns with the object (a round image looks the same either way).
        /// </summary>
        internal static RitsuGradientUniforms Uniforms(RitsuColour gradient, Vector2 size, float screenRotationDegrees, double turns)
            => Uniforms(gradient, size, screenRotationDegrees, turns, Vector2.Zero, Vector2.One, false);

        /// <summary>
        /// As above, for a shape lying at <paramref name="frameOffset"/> and <paramref name="frameScale"/> in a frame of <paramref name="size"/>.
        /// </summary>
        internal static RitsuGradientUniforms Uniforms(RitsuColour gradient, Vector2 size, float screenRotationDegrees, double turns, Vector2 frameOffset,
                                                       Vector2 frameScale, bool tintBorder)
        {
            double degrees = gradient.Type switch
            {
                RitsuGradientType.Linear => gradient.Angle + 360 * turns - screenRotationDegrees,
                RitsuGradientType.Conic => gradient.Angle + 360 * turns,
                _ => 0,
            };

            return new RitsuGradientUniforms
            {
                // Read in place rather than through an array: turning gradients build these every frame for every shape.
                Stop0 = stopAt(gradient, 0), Stop1 = stopAt(gradient, 1), Stop2 = stopAt(gradient, 2), Stop3 = stopAt(gradient, 3),
                Stop4 = stopAt(gradient, 4), Stop5 = stopAt(gradient, 5), Stop6 = stopAt(gradient, 6), Stop7 = stopAt(gradient, 7),
                StopCount = gradient.Stops.Count,
                Type = gradient.Type switch
                {
                    RitsuGradientType.Radial => 1,
                    RitsuGradientType.Conic => 2,
                    // Ritsu: slider paths only (part 3); sprites are never offered it.
                    RitsuGradientType.AlongObject => 3,
                    _ => 0,
                },
                Angle = (float)(degrees % 360 * Math.PI / 180),
                Size = size,
                FrameOffset = frameOffset,
                FrameScale = frameScale,
                TintBorder = tintBorder ? 1 : 0,
                Padding = gradient.Recolour ? 1 : 0,
            };
        }

        // A stop premultiplied by its alpha; slots past the last stop repeat it.
        private static Vector4 stopAt(RitsuColour gradient, int index)
        {
            Color4 stop = gradient.Stops[Math.Min(index, gradient.Stops.Count - 1)];
            return new Vector4(stop.R * stop.A, stop.G * stop.A, stop.B * stop.A, stop.A);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal record struct RitsuGradientUniforms
    {
        public UniformVector4 Stop0;
        public UniformVector4 Stop1;
        public UniformVector4 Stop2;
        public UniformVector4 Stop3;
        public UniformVector4 Stop4;
        public UniformVector4 Stop5;
        public UniformVector4 Stop6;
        public UniformVector4 Stop7;
        public UniformInt StopCount;
        public UniformInt Type;
        public UniformFloat Angle;
        public UniformFloat Padding;
        public UniformVector2 Size;
        public UniformVector2 FrameOffset;
        public UniformVector2 FrameScale;
        public UniformInt TintBorder;
        private readonly UniformPadding4 pad2;
    }
}
