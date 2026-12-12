// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using osu.Framework.Graphics.Shaders;
using osu.Framework.IO.Stores;
using osu.Game.Resources;
using Veldrid.SPIRV;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>
    /// Ritsu shaders are written once and translated by the framework for each renderer. This translates them for all of them,
    /// with the framework's own preprocessing, so no graphics device is needed. It shows that they compile, not that they look the same.
    /// </summary>
    [TestFixture]
    public class RitsuShaderCompilationTest
    {
        [TestCase("sh_CursorTrail.vs", "sh_RitsuRecolourTexture.fs")]
        [TestCase("sh_Texture2D.vs", "sh_RitsuGradientTexture.fs")]
        [TestCase("sh_Texture2D.vs", "sh_RitsuGradientPath.fs")]
        [TestCase("sh_RitsuGradientTriangle.vs", "sh_RitsuGradientTriangle.fs")]
        [TestCase("sh_Texture2D.vs", "sh_RitsuMotion.fs")]
        public void TestCompilesForEveryRenderer(string vertexName, string fragmentName)
        {
            var framework = new NamespacedResourceStore<byte[]>(new DllResourceStore(typeof(IShader).Assembly), @"Resources/Shaders");
            var game = new NamespacedResourceStore<byte[]>(new DllResourceStore(typeof(OsuGameBase).Assembly), @"Shaders");
            var store = new ResourceStore<byte[]>(framework);
            store.AddStore(game);
            store.AddStore(new NamespacedResourceStore<byte[]>(new DllResourceStore(OsuResources.ResourceAssembly), @"Shaders"));

            object vertex = createPart(store, vertexName, "Vertex");
            object fragment = createPart(store, fragmentName, "Fragment");

            // As in the framework's VeldridShader: unused vertex outputs are passed through the fragment shader.
            fragment = invoke(fragment, "WithPassthroughInput", field(vertex, "Outputs"));

            string vertexText = (string)invoke(vertex, "GetRawText");
            string fragmentText = (string)invoke(fragment, "GetRawText");

            foreach (var target in new[] { CrossCompileTarget.HLSL, CrossCompileTarget.MSL, CrossCompileTarget.GLSL, CrossCompileTarget.ESSL })
            {
                // Vulkan uses the SPIR-V produced on the way to each of these.
                var compilation = new ShaderCompilationStore().CompileVertexFragment(vertexText, fragmentText, target);

                Assert.That(compilation.FragmentText, Is.Not.Empty, target.ToString());
                Assert.That(compilation.FragmentBytes, Is.Not.Empty, target.ToString());
            }
        }

        private static readonly Type part_type = typeof(IShader).Assembly.GetType("osu.Framework.Graphics.Veldrid.Shaders.VeldridShaderPart", true)!;

        private const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static object createPart(ResourceStore<byte[]> store, string name, string type)
        {
            byte[]? data = store.Get(name);
            Assert.That(data, Is.Not.Null, name);

            var constructor = Array.Find(part_type.GetConstructors(any), c => c.GetParameters()[0].ParameterType == typeof(string))!;
            var shaderType = Enum.Parse(constructor.GetParameters()[2].ParameterType, type);
            var shaderStore = new RawShaderStore(store);

            object part = constructor.Invoke(new[] { string.Empty, string.Empty, shaderType, shaderStore });
            string code = (string)invoke(part, "loadFile", data!, true);

            // As in the framework's constructor: binding sets are shifted so that none is negative.
            var pattern = (Regex)part_type.GetField("uniform_pattern", any)!.GetValue(null)!;
            int minSet = 0;
            foreach (Match match in pattern.Matches(code))
                minSet = Math.Min(minSet, int.Parse(match.Groups[2].Value));
            code = pattern.Replace(code, match => $"{match.Groups[1].Value}set = {int.Parse(match.Groups[2].Value) - minSet}{match.Groups[3].Value}");

            part_type.GetField("code", any)!.SetValue(part, code);
            return part;
        }

        private class RawShaderStore : IShaderStore
        {
            private readonly ResourceStore<byte[]> store;

            public RawShaderStore(ResourceStore<byte[]> store) => this.store = store;

            public byte[]? GetRawData(string fileName) => store.Get(fileName);
        }

        private static object invoke(object instance, string method, params object[] arguments) => part_type.GetMethod(method, any)!.Invoke(instance, arguments)!;

        private static object field(object instance, string name) => part_type.GetField(name, any)!.GetValue(instance)!;
    }
}
