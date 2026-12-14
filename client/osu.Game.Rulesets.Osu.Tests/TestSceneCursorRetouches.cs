// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

#nullable disable

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Rulesets.Osu.UI.Cursor;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Visual;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Rulesets.Osu.Tests
{
    /// <summary>
    /// Ritsu: the gameplay cursor and its trail follow the skin's retouches (Skin Workshop), for the Legacy and Argon styles.
    /// </summary>
    [TestFixture]
    public partial class TestSceneCursorRetouches : OsuManualInputManagerTestScene, IStorageResourceProvider
    {
        private static readonly Color4 tint = new Color4(255, 0, 0, 255);
        private static readonly Color4 pressed = new Color4(0, 0, 255, 255);

        [Resolved]
        private GameHost host { get; set; }

        [Resolved]
        private OsuConfigManager config { get; set; }

        private OsuRulesetConfigManager rulesetConfig;

        private TemporaryNativeStorage retouchStorage;

        private readonly List<Skin> createdSkins = new List<Skin>();

        private OsuCursorContainer cursorContainer;

        protected override Ruleset CreateRuleset() => new OsuRuleset();

        [BackgroundDependencyLoader]
        private void load()
        {
            retouchStorage = new TemporaryNativeStorage("ritsu-cursor-retouches");
            rulesetConfig = (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset());
        }

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("reset settings", () =>
            {
                config.SetValue(OsuSetting.AutoCursorSize, false);
                config.SetValue(OsuSetting.GameplayCursorSize, 1f);
                rulesetConfig.SetValue(OsuRulesetSetting.ShowCursorTrail, true);
            });
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestTintApplied(bool legacy)
        {
            loadCursor(legacy, new SkinRetouches { CursorTint = "#FF0000FF" });

            AddUntilStep("cursor has the tint", () => colourTarget.Colour, () => Is.EqualTo((ColourInfo)tint));
        }

        // Ritsu: the code-drawn Argon cursor draws a gradient over their shapes and rings, framed by the cursor (colours, part 2b).
        [TestCase("argon")]
        public void TestGradientTintOnCodeDrawnCursor(string style)
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { tint, pressed });

            loadCursor(style, new SkinRetouches { CursorTint = gradient });

            AddUntilStep("every shape draws the gradient, rings included", () => shapesDraw(gradient));
            AddAssert("cursor left white", () => colourTarget.Colour, () => Is.EqualTo((ColourInfo)Color4.White));
            AddAssert("the centre dot keeps its colour", () => cursorContainer.ActiveCursor.ChildrenOfType<SkinnableCursor>().Single().ChildrenOfType<Sprite>()
                                                                             .Where(s => !colourTarget.ChildrenOfType<Sprite>().Contains(s))
                                                                             .All(s => RitsuGradientEffect.EffectOf(s) == null));
        }

        [TestCase("argon")]
        public void TestPressedGradientOnCodeDrawnCursor(string style)
        {
            var rest = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { tint, pressed });
            var held = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { pressed, tint });

            loadCursor(style, new SkinRetouches { CursorTint = rest, CursorPressedColour = held });

            AddUntilStep("cursor draws its gradient", () => shapesDraw(rest));
            AddStep("move mouse to cursor area", () => InputManager.MoveMouseTo(cursorContainer));
            AddStep("press left button", () => InputManager.PressButton(MouseButton.Left));
            AddUntilStep("cursor draws the pressed gradient", () => shapesDraw(held));
            AddStep("release left button", () => InputManager.ReleaseButton(MouseButton.Left));
            AddUntilStep("cursor back to its gradient", () => shapesDraw(rest));
        }

        [Test]
        public void TestRestingCodeDrawnCursorIsNotRewalkedEachFrame()
        {
            var gradient = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { tint, pressed });

            loadCursor("argon", new SkinRetouches { CursorTint = gradient });

            AddUntilStep("cursor draws its gradient", () => shapesDraw(gradient));
            AddStep("move mouse to cursor area", () => InputManager.MoveMouseTo(cursorContainer));
            AddWaitStep("let the cursor settle", 3);
            // A cursor at rest has nothing to change: its shapes are not walked again every frame (final review, part 2b).
            AddStep("take the effects off", () =>
            {
                foreach (var shape in colourTarget.ChildrenOfType<Sprite>())
                    RitsuGradientEffect.Apply(shape, null);
            });
            AddWaitStep("wait a few frames", 3);
            AddAssert("the cursor left them as they are", () => colourTarget.ChildrenOfType<Sprite>().All(s => RitsuGradientEffect.EffectOf(s) == null));
        }

        private bool shapesDraw(RitsuColour gradient)
        {
            var shapes = colourTarget.ChildrenOfType<Sprite>().ToArray();
            return shapes.Length > 0 && shapes.All(s => RitsuGradientEffect.EffectOf(s) is RitsuGradientEffect effect
                                                        && effect.Gradient == gradient && effect.Frame == colourTarget && effect.TintBorder);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestPressedColourWhileHeld(bool legacy)
        {
            loadCursor(legacy, new SkinRetouches { CursorTint = "#FF0000FF", CursorPressedColour = "#0000FFFF" });

            AddUntilStep("cursor has the tint", () => colourTarget.Colour, () => Is.EqualTo((ColourInfo)tint));

            AddStep("move mouse to cursor area", () => InputManager.MoveMouseTo(cursorContainer));
            AddStep("press left button", () => InputManager.PressButton(MouseButton.Left));
            AddUntilStep("cursor has the pressed colour", () => colourTarget.Colour, () => Is.EqualTo((ColourInfo)pressed));

            AddStep("release left button", () => InputManager.ReleaseButton(MouseButton.Left));
            AddUntilStep("cursor is back to the tint", () => colourTarget.Colour, () => Is.EqualTo((ColourInfo)tint));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestScaleMultipliesUserSize(bool legacy)
        {
            AddStep("set user size to 1.5", () => config.SetValue(OsuSetting.GameplayCursorSize, 1.5f));

            loadCursor(legacy, new SkinRetouches { CursorScale = 2 });

            AddUntilStep("cursor scale is 3", () => cursorContainer.ActiveCursor.CursorScale.Value, () => Is.EqualTo(3f));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestTrailHiddenByRetouch(bool legacy)
        {
            loadCursor(legacy, new SkinRetouches { CursorTrailEnabled = false });

            AddUntilStep("skin trail hidden", () => skinTrail.Alpha, () => Is.EqualTo(0));

            loadCursor(legacy, null);

            AddUntilStep("skin trail visible", () => skinTrail.Alpha, () => Is.EqualTo(1));
        }

        [Test]
        public void TestTrailLengthMultiplied()
        {
            loadCursor(true, new SkinRetouches { CursorTrailLength = 2 });

            AddUntilStep("legacy trail loaded", () => skinTrail.Drawable is LegacyCursorTrail);
            AddAssert("trail is joined", () => ((LegacyCursorTrail)skinTrail.Drawable).DisjointTrail, () => Is.False);
            AddAssert("fade duration doubled", () => ((CursorTrail)skinTrail.Drawable).EffectiveFadeDuration, () => Is.EqualTo(1000));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestNoRetouchUnchanged(bool legacy)
        {
            AddStep("set user size to 1.5", () => config.SetValue(OsuSetting.GameplayCursorSize, 1.5f));

            loadCursor(legacy, null);

            AddUntilStep("cursor loaded", () => cursorContainer.ActiveCursor.ChildrenOfType<SkinnableCursor>().Any());
            AddAssert("cursor colour is white", () => colourTarget.Colour, () => Is.EqualTo((ColourInfo)Color4.White));
            AddAssert("cursor scale is the user size", () => cursorContainer.ActiveCursor.CursorScale.Value, () => Is.EqualTo(1.5f));
            AddAssert("fade duration unchanged", () => ((CursorTrail)skinTrail.Drawable).EffectiveFadeDuration, () => Is.EqualTo(legacy ? 500 : 300));
            AddUntilStep("skin trail visible", () => skinTrail.Alpha, () => Is.EqualTo(1));
        }

        private Drawable colourTarget
        {
            get
            {
                var cursor = cursorContainer.ActiveCursor.ChildrenOfType<SkinnableCursor>().Single();
                return cursor.ExpandTarget ?? cursor;
            }
        }

        private SkinnableDrawable skinTrail => cursorContainer.ChildrenOfType<SkinnableDrawable>().Single(s => s.Drawable is CursorTrail);

        private void loadCursor(bool legacy, SkinRetouches retouches) => loadCursor(legacy ? "legacy" : "argon", retouches);

        private void loadCursor(string style, SkinRetouches retouches) => AddStep($"load {style} cursor", () =>
        {
            Skin skin = style switch
            {
                "legacy" => new DefaultLegacySkin(this),
                "triangles" => new TrianglesSkin(this),
                _ => new ArgonSkin(this),
            };

            if (retouches != null)
                skin.Retouches = new SkinRetouchResolver(retouches, retouchStorage, host.Renderer, Audio);

            createdSkins.Add(skin);

            var ruleset = new OsuRuleset();
            var beatmap = CreateWorkingBeatmap(ruleset.RulesetInfo).GetPlayableBeatmap(ruleset.RulesetInfo);
            ISkin provider = ruleset.CreateSkinTransformer(skin, beatmap) ?? skin;

            Child = new OsuInputManager(ruleset.RulesetInfo)
            {
                RelativeSizeAxes = Axes.Both,
                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (System.Type, object)[] { (typeof(OsuRulesetConfigManager), rulesetConfig) },
                    Child = new SkinProvidingContainer(provider)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = cursorContainer = new OsuCursorContainer(),
                    },
                },
            };
        });

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            foreach (var skin in createdSkins)
                skin.Dispose();

            retouchStorage?.Dispose();
        }

        #region IStorageResourceProvider

        public IRenderer Renderer => host.Renderer;
        public AudioManager AudioManager => Audio;
        public IResourceStore<byte[]> Files => null!;
        public new IResourceStore<byte[]> Resources => base.Resources;
        public IResourceStore<TextureUpload> CreateTextureLoaderStore(IResourceStore<byte[]> underlyingStore) => host.CreateTextureLoaderStore(underlyingStore);
        RealmAccess IStorageResourceProvider.RealmAccess => null!;

        #endregion
    }
}
