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
    /// Ritsu: draws a sprite with <c>Shaders/sh_RitsuClouds.fs</c>, the cloud backgrounds of the main menu. <see cref="RitsuBackground"/> advances <see cref="Time"/>.
    /// </summary>
    public sealed class RitsuCloudsEffect : ISpriteShaderEffect
    {
        /// <summary>The fragment shader, <c>Shaders/sh_RitsuClouds.fs</c> in this assembly.</summary>
        public const string SHADER = @"RitsuClouds";

        private readonly int mode;

        private RitsuCloudsEffect(IShader shader, int mode)
        {
            Shader = shader;
            this.mode = mode;
        }

        /// <param name="mode">0 soft clouds, 1 painted clouds, 2 textured veils.</param>
        public static RitsuCloudsEffect Create(ShaderManager shaders, int mode)
            => new RitsuCloudsEffect(shaders.Load(VertexShaderDescriptor.TEXTURE_2, SHADER), mode);

        public IShader Shader { get; }

        /// <summary>The uniforms change only when <see cref="RitsuBackground"/> advances the time, so the sprite is not refreshed every frame.</summary>
        public bool Animated => false;

        /// <summary>Seconds of cloud motion.</summary>
        public float Time { get; set; }

        /// <summary>Random per instance, so two backgrounds differ.</summary>
        public float Seed { get; } = RNG.NextSingle() * 100;

        public object CaptureState(Drawable drawable)
        {
            float time = Time;
            var size = drawable.DrawSize;

            return new RitsuCloudsUniforms
            {
                Time = time,
                Seed = Seed,
                Aspect = size.Y > 0 ? size.X / size.Y : 1f,
                Mode = (float)mode,
            };
        }

        public void Bind(object state, IShader shader, IRenderer renderer, ref IDisposable? resources)
        {
            if (resources is not IUniformBuffer<RitsuCloudsUniforms> buffer)
            {
                resources?.Dispose();
                resources = buffer = renderer.CreateUniformBuffer<RitsuCloudsUniforms>();
            }

            buffer.Data = (RitsuCloudsUniforms)state;
            shader.BindUniformBlock(@"m_RitsuCloudsParameters", buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal record struct RitsuCloudsUniforms
    {
        public UniformFloat Time;
        public UniformFloat Seed;
        public UniformFloat Aspect;
        public UniformFloat Mode;
    }
}
