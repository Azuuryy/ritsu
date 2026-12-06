// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Runtime.InteropServices;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shaders.Types;
using osu.Framework.Graphics.Sprites;
using osuTK;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Ritsu: draws a slider path's track and border with gradients (Skin Workshop colours, part 3). The path writes gradient coordinates
    /// (its distance from the edge, its position in its bounds, its progress along the object); the shader tints the style's white profile
    /// with the track gradient inside the border and with the border gradient on the border band.
    /// </summary>
    public sealed class RitsuPathGradientEffect : ISpriteShaderEffect
    {
        /// <summary>The fragment shader, <c>Shaders/sh_RitsuGradientPath.fs</c> in this assembly.</summary>
        public const string SHADER = @"RitsuGradientPath";

        private RitsuPathGradientEffect(IShader shader, RitsuColour? track, RitsuColour? border, float shadowEnd, float borderEnd)
        {
            Shader = shader;
            Track = track;
            Border = border;
            ShadowEnd = shadowEnd;
            BorderEnd = borderEnd;
        }

        /// <param name="shadowEnd">Where the style's shadow ends, from the path's edge (0) to its centre (1).</param>
        /// <param name="borderEnd">Where its border ends and its track begins, on the same scale.</param>
        public static RitsuPathGradientEffect Create(ShaderManager shaders, RitsuColour? track, RitsuColour? border, float shadowEnd, float borderEnd)
            => new RitsuPathGradientEffect(shaders.Load(VertexShaderDescriptor.TEXTURE_2, SHADER), track, border, shadowEnd, borderEnd);

        public IShader Shader { get; }

        public RitsuColour? Track { get; }

        public RitsuColour? Border { get; }

        public float ShadowEnd { get; }

        public float BorderEnd { get; }

        // Slider gradients do not turn (spec: rotation on round shapes only).
        public bool Animated => false;

        public object CaptureState(Drawable drawable)
        {
            var quad = drawable.ScreenSpaceDrawQuad;
            float screenRotation = MathHelper.RadiansToDegrees(MathF.Atan2(quad.TopRight.Y - quad.TopLeft.Y, quad.TopRight.X - quad.TopLeft.X));
            return State(Track, Border, ShadowEnd, BorderEnd, drawable.DrawSize, screenRotation);
        }

        /// <summary>The shader's uniforms for a path of <paramref name="size"/> turned <paramref name="screenRotationDegrees"/> on screen.</summary>
        internal static RitsuPathGradientState State(RitsuColour? track, RitsuColour? border, float shadowEnd, float borderEnd, Vector2 size,
                                                     float screenRotationDegrees) => new RitsuPathGradientState
        {
            Track = track == null ? default : RitsuGradientEffect.Uniforms(track, size, screenRotationDegrees, 0),
            Border = border == null ? default : RitsuGradientEffect.Uniforms(border, size, screenRotationDegrees, 0),
            Bands = new RitsuPathBands
            {
                ShadowEnd = shadowEnd,
                BorderEnd = borderEnd,
                HasTrack = track == null ? 0 : 1,
                HasBorder = border == null ? 0 : 1,
            },
        };

        public void Bind(object state, IShader shader, IRenderer renderer, ref IDisposable? resources)
        {
            if (resources is not Buffers buffers)
            {
                resources?.Dispose();
                resources = buffers = new Buffers(renderer);
            }

            var uniforms = (RitsuPathGradientState)state;
            buffers.Track.Data = uniforms.Track;
            buffers.Border.Data = uniforms.Border;
            buffers.Bands.Data = uniforms.Bands;

            shader.BindUniformBlock(@"m_RitsuTrackGradient", buffers.Track);
            shader.BindUniformBlock(@"m_RitsuBorderGradient", buffers.Border);
            shader.BindUniformBlock(@"m_RitsuPathBands", buffers.Bands);
        }

        private sealed class Buffers : IDisposable
        {
            public readonly IUniformBuffer<RitsuGradientUniforms> Track;
            public readonly IUniformBuffer<RitsuGradientUniforms> Border;
            public readonly IUniformBuffer<RitsuPathBands> Bands;

            public Buffers(IRenderer renderer)
            {
                Track = renderer.CreateUniformBuffer<RitsuGradientUniforms>();
                Border = renderer.CreateUniformBuffer<RitsuGradientUniforms>();
                Bands = renderer.CreateUniformBuffer<RitsuPathBands>();
            }

            public void Dispose()
            {
                Track.Dispose();
                Border.Dispose();
                Bands.Dispose();
            }
        }
    }

    internal record struct RitsuPathGradientState
    {
        public RitsuGradientUniforms Track;
        public RitsuGradientUniforms Border;
        public RitsuPathBands Bands;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal record struct RitsuPathBands
    {
        public UniformFloat ShadowEnd;
        public UniformFloat BorderEnd;
        public UniformInt HasTrack;
        public UniformInt HasBorder;
    }
}
