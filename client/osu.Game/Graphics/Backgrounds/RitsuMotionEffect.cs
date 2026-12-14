// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Runtime.InteropServices;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shaders.Types;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Utils;

namespace osu.Game.Graphics.Backgrounds
{
    /// <summary>
    /// Ritsu: draws a background's own texture with <c>Shaders/sh_RitsuMotion.fs</c>, which moves it slowly and, optionally, twinkles stars over it.
    /// <see cref="RitsuBackground"/> advances <see cref="Time"/> and redraws the sprite every frame.
    /// </summary>
    public sealed class RitsuMotionEffect : ISpriteShaderEffect
    {
        /// <summary>The fragment shader, <c>Shaders/sh_RitsuMotion.fs</c> in this assembly.</summary>
        public const string SHADER = @"RitsuMotion";

        private readonly int mode;
        private readonly bool twinkle;

        private RitsuMotionEffect(IShader shader, int mode, bool twinkle)
        {
            Shader = shader;
            this.mode = mode;
            this.twinkle = twinkle;
        }

        /// <param name="shaders">The manager that loads the shader.</param>
        /// <param name="mode">0 none, 1 flow, 2 sway, 3 ripple, 4 swirl.</param>
        /// <param name="twinkle">Whether stars pulse over the image.</param>
        public static RitsuMotionEffect Create(ShaderManager shaders, int mode, bool twinkle)
            => new RitsuMotionEffect(shaders.Load(VertexShaderDescriptor.TEXTURE_2, SHADER), mode, twinkle);

        public IShader Shader { get; }

        /// <summary>The uniforms change only when <see cref="RitsuBackground"/> advances the time, which it does and redraws the sprite itself.</summary>
        public bool Animated => false;

        /// <summary>Seconds of motion.</summary>
        public float Time { get; set; }

        /// <summary>Random per instance, so two backgrounds differ.</summary>
        public float Seed { get; } = RNG.NextSingle() * 100;

        public object CaptureState(Drawable drawable)
        {
            float time = Time;
            var size = drawable.DrawSize;

            return new RitsuMotionUniforms
            {
                Time = time,
                Seed = Seed,
                Aspect = size.Y > 0 ? size.X / size.Y : 1f,
                Mode = (float)mode,
                Twinkle = twinkle ? 1f : 0f,
            };
        }

        public void Bind(object state, IShader shader, IRenderer renderer, ref IDisposable? resources)
        {
            if (resources is not IUniformBuffer<RitsuMotionUniforms> buffer)
            {
                resources?.Dispose();
                resources = buffer = renderer.CreateUniformBuffer<RitsuMotionUniforms>();
            }

            buffer.Data = (RitsuMotionUniforms)state;
            shader.BindUniformBlock(@"m_RitsuMotionParameters", buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal record struct RitsuMotionUniforms
    {
        public UniformFloat Time;
        public UniformFloat Seed;
        public UniformFloat Aspect;
        public UniformFloat Mode;
        public UniformFloat Twinkle;
        public UniformFloat Padding0;
        public UniformFloat Padding1;
        public UniformFloat Padding2;
    }
}
