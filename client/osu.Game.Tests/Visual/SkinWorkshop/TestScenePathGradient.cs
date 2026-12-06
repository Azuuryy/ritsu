// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Lines;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Sprites;
using osuTK;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the framework hook letting a path write gradient coordinates and draw its final pass with a shader effect
    /// (Skin Workshop colours, part 3).
    /// </summary>
    public partial class TestScenePathGradient : OsuTestScene
    {
        [Resolved]
        private ShaderManager shaders { get; set; } = null!;

        private SmoothPath path = null!;
        private ProbeEffect probe = null!;

        private void loadPath(bool coordinates) => AddStep("load path", () =>
        {
            Child = path = new SmoothPath
            {
                PathRadius = 20,
                Vertices = new[] { Vector2.Zero, new Vector2(100, 0), new Vector2(150, 80) },
                WritesGradientCoordinates = coordinates,
            };
            probe = new ProbeEffect(shaders.Load(VertexShaderDescriptor.TEXTURE_2, @"RitsuGradientTexture"));
        });

        [Test]
        public void EffectDrawsTheFinalPass()
        {
            loadPath(true);
            AddStep("set the effect", () => path.ShaderEffect = probe);
            // Headless tests do not run the draw thread: the final pass's shader and the captured uniforms are what reaches it.
            // Binding is checked once in a real window (VALIDATION.md).
            AddUntilStep("final pass uses the effect's shader", () => path.TextureShader == probe.Shader);
            AddUntilStep("uniforms captured for the draw", () => probe.Captures > 0);
        }

        [Test]
        public void NoEffectKeepsTheFrameworkShader()
        {
            loadPath(false);
            AddUntilStep("path drawn", () => path.IsLoaded);
            AddAssert("no effect", () => path.ShaderEffect, () => Is.Null);
            AddStep("set then clear an effect", () =>
            {
                path.ShaderEffect = probe;
                path.ShaderEffect = null;
            });
            AddWaitStep("draw a few frames", 3);
            AddAssert("framework shader again", () => path.TextureShader, () => Is.Not.EqualTo(probe.Shader));
            AddAssert("cleared effect never captured", () => probe.Captures, () => Is.Zero);
        }

        private class ProbeEffect : ISpriteShaderEffect
        {
            public ProbeEffect(IShader shader) => Shader = shader;

            public IShader Shader { get; }

            public bool Animated => false;

            public int Captures;
            public int Binds;
            public IShader? BoundShader;

            public object CaptureState(Drawable drawable) => ++Captures;

            public void Bind(object state, IShader shader, IRenderer renderer, ref IDisposable? resources)
            {
                Binds++;
                BoundShader = shader;
            }
        }
    }
}
