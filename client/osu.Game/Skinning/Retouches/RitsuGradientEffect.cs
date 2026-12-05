// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Runtime.InteropServices;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Animations;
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
    /// linear ones turn with their rotation each frame.
    /// </summary>
    public sealed class RitsuGradientEffect : ISpriteShaderEffect
    {
        /// <summary>The fragment shader, <c>Shaders/sh_RitsuGradientTexture.fs</c> in this assembly.</summary>
        public const string SHADER = @"RitsuGradientTexture";

        private readonly IRitsuColourSources? sources;

        public RitsuGradientEffect(IShader shader, RitsuColour gradient, IRitsuColourSources? sources)
        {
            Shader = shader;
            Gradient = gradient;
            this.sources = sources;
        }

        public static RitsuGradientEffect Create(ShaderManager shaders, RitsuColour gradient, IRitsuColourSources? sources)
            => new RitsuGradientEffect(shaders.Load(VertexShaderDescriptor.TEXTURE_2, SHADER), gradient, sources);

        public IShader Shader { get; }

        /// <summary>The gradient drawn; the cursor changes it while it fades between its colours.</summary>
        public RitsuColour Gradient { get; set; }

        public bool Animated => Gradient.Rotation != null && sources != null;

        public object CaptureState(Sprite sprite)
        {
            var quad = sprite.ScreenSpaceDrawQuad;
            float screenRotation = MathHelper.RadiansToDegrees(MathF.Atan2(quad.TopRight.Y - quad.TopLeft.Y, quad.TopRight.X - quad.TopLeft.X));
            return Uniforms(Gradient, sprite.DrawSize, screenRotation, RitsuGradientMotion.Turns(Gradient.Rotation, sources));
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
        public static void Show(Drawable target, RitsuColour? gradient, ShaderManager shaders, IRitsuColourSources? sources)
        {
            if (gradient == null)
            {
                Apply(target, null);
                return;
            }

            if (EffectOf(target) is RitsuGradientEffect current && current.Gradient == gradient)
                return;

            Apply(target, Create(shaders, gradient, sources));
        }

        /// <summary>The shader effect of a sprite or a texture animation.</summary>
        public static ISpriteShaderEffect? EffectOf(Drawable target) => target switch
        {
            Sprite sprite => sprite.ShaderEffect,
            TextureAnimation animation => animation.ShaderEffect,
            _ => null,
        };

        /// <summary>Sets <paramref name="effect"/> on a sprite or a texture animation; other drawables are left alone.</summary>
        public static void Apply(Drawable target, ISpriteShaderEffect? effect)
        {
            switch (target)
            {
                case Sprite sprite:
                    sprite.ShaderEffect = effect;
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
        {
            var stops = new Vector4[RitsuColour.MAX_STOPS];

            for (int i = 0; i < stops.Length; i++)
            {
                Color4 stop = gradient.Stops[Math.Min(i, gradient.Stops.Count - 1)];
                stops[i] = new Vector4(stop.R * stop.A, stop.G * stop.A, stop.B * stop.A, stop.A);
            }

            double degrees = gradient.Type switch
            {
                RitsuGradientType.Linear => gradient.Angle + 360 * turns - screenRotationDegrees,
                RitsuGradientType.Conic => gradient.Angle + 360 * turns,
                _ => 0,
            };

            return new RitsuGradientUniforms
            {
                Stop0 = stops[0], Stop1 = stops[1], Stop2 = stops[2], Stop3 = stops[3],
                Stop4 = stops[4], Stop5 = stops[5], Stop6 = stops[6], Stop7 = stops[7],
                StopCount = gradient.Stops.Count,
                Type = gradient.Type switch
                {
                    RitsuGradientType.Radial => 1,
                    RitsuGradientType.Conic => 2,
                    _ => 0,
                },
                Angle = (float)(degrees % 360 * Math.PI / 180),
                Size = size,
            };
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
        private readonly UniformPadding4 pad1;
        public UniformVector2 Size;
        private readonly UniformPadding8 pad2;
    }
}
