// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.IO.Serialization;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Overlays.Settings.Sections.UserInterface;
using osu.Game.Rulesets;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Objects;
using osu.Game.Screens.Play;
using osu.Game.Rulesets.Taiko;
using osu.Framework.Audio.Sample;
using osu.Framework.Graphics.Textures;
using osu.Game.Audio;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>Ritsu: gameplay containers take their layout from the active interface version (Skin Workshop interfaces, part 1).</summary>
    public partial class TestSceneInterfaceLookup : OsuTestScene
    {
        private static readonly RulesetInfo osu = new OsuRuleset().RulesetInfo;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        private TemporaryNativeStorage storage = null!;
        private RitsuInterfaceStore store = null!;
        private RitsuInterfaceLayouts layouts = null!;
        private readonly Bindable<bool> skinOverride = new Bindable<bool>();
        private LayoutSkin skin = null!;

        private SkinnableContainer shared = null!;
        private SkinnableContainer rulesetHud = null!;
        private SkinnableContainer playfield = null!;
        private SkinnableContainer taiko = null!;
        private SkinProvidingContainer skinProvider = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create store", () =>
            {
                storage?.Dispose();
                storage = new TemporaryNativeStorage("ritsu-interface-lookup");
                store = new RitsuInterfaceStore(storage);
                skinOverride.Value = false;
                layouts = new RitsuInterfaceLayouts(store, skinOverride);
                skin = new LayoutSkin();
            });
        }

        private static SerialisedDrawableInfo counter(float x, float y) => new SerialisedDrawableInfo { Type = typeof(ElementA), Position = new Vector2(x, y) };

        private static SerialisedDrawableInfo combo(float x, float y) => new SerialisedDrawableInfo { Type = typeof(ElementB), Position = new Vector2(x, y) };

        private void giveSkinASharedHud() => AddStep("skin lays out the shared HUD", () =>
        {
            var layout = new SkinLayoutInfo();
            layout.Update(null, new[] { combo(300, 300) });
            skin.Layouts[GlobalSkinnableContainers.MainHUDComponents] = layout;
        });

        private void activate(System.Action<RitsuInterfaceVersion>? edit = null) => AddStep("activate a version", () =>
        {
            var version = RitsuInterfaceVersion.CreateFrom("Mine", new Dictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]>
            {
                [RitsuInterfaceZone.SharedHud] = new[] { counter(10, 20) },
                [RitsuInterfaceZone.Playfield] = new[] { counter(50, 60) },
            });
            edit?.Invoke(version);
            store.Save(version);
            store.ActiveID = version.ID;
        });

        /// <param name="playing">The ruleset of the run the containers belong to.</param>
        private void load(Ruleset? playing = null) => AddStep("load containers", () =>
        {
            Child = new DependencyProvidingContainer
            {
                RelativeSizeAxes = Axes.Both,
                CachedDependencies = new (System.Type, object)[]
                {
                    (typeof(RitsuInterfaceLayouts), layouts),
                    (typeof(GameplayState), new GameplayState(new Beatmap { HitObjects = { new HitObject() } }, playing ?? new OsuRuleset())),
                },
                Child = skinProvider = new SkinProvidingContainer(skin)
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        shared = new SkinnableContainer(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.MainHUDComponents)),
                        rulesetHud = new SkinnableContainer(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.MainHUDComponents, osu)),
                        playfield = new SkinnableContainer(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.Playfield, osu)),
                        taiko = new SkinnableContainer(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.MainHUDComponents, new TaikoRuleset().RulesetInfo)),
                    },
                },
            };
        });

        private void waitLoaded() => AddUntilStep("components loaded", () => new[] { shared, rulesetHud, playfield, taiko }.All(c => c.ComponentsLoaded));

        private static Drawable only(SkinnableContainer container) => (Drawable)container.Components.Single();

        [Test]
        public void NoVersionLeavesTheSkinLayout()
        {
            giveSkinASharedHud();
            load();
            waitLoaded();
            AddAssert("the skin's layout", () => only(shared), () => Is.InstanceOf<ElementB>());
            AddAssert("at the skin's position", () => only(shared).Position, () => Is.EqualTo(new Vector2(300)));
        }

        [Test]
        public void ActiveVersionWinsWithSettingOff()
        {
            giveSkinASharedHud();
            activate();
            load();
            waitLoaded();
            AddAssert("the version's element in the osu! HUD", () => only(rulesetHud), () => Is.InstanceOf<ElementA>());
            AddAssert("at its position", () => only(rulesetHud).Position, () => Is.EqualTo(new Vector2(10, 20)));
            AddAssert("playfield from the version", () => only(playfield).Position, () => Is.EqualTo(new Vector2(50, 60)));
        }

        [Test]
        public void ScreenElementsGoToTheRulesetHud()
        {
            giveSkinASharedHud();
            activate();
            load();
            waitLoaded();
            AddAssert("shared HUD empty", () => shared.Components, () => Is.Empty);
            AddAssert("osu! HUD has the screen element", () => only(rulesetHud).Position, () => Is.EqualTo(new Vector2(10, 20)));
        }

        [Test]
        public void PlayfieldElementsGoToThePlayfield()
        {
            activate();
            load();
            waitLoaded();
            AddAssert("playfield has its element", () => only(playfield).Position, () => Is.EqualTo(new Vector2(50, 60)));
            AddAssert("osu! HUD does not", () => rulesetHud.Components.All(c => ((Drawable)c).Position != new Vector2(50, 60)));
        }

        [Test]
        public void FormatOneWithoutAZoneKeepsTheSkinThere()
        {
            activateFormatOne(RitsuInterfaceZone.Playfield);
            AddStep("skin lays out the osu! HUD", () =>
            {
                var layout = new SkinLayoutInfo();
                layout.Update(osu, new[] { combo(300, 300) });
                skin.Layouts[GlobalSkinnableContainers.MainHUDComponents] = layout;
            });
            load();
            waitLoaded();
            AddAssert("playfield has its imported element", () => only(playfield).Position, () => Is.EqualTo(new Vector2(50, 60)));
            AddAssert("osu! HUD has the skin's element", () => rulesetHud.Components.OfType<ElementB>().Select(b => b.Position), () => Is.EqualTo(new[] { new Vector2(300) }));
        }

        [TestCase(RitsuInterfaceZone.SharedHud)]
        [TestCase(RitsuInterfaceZone.RulesetHud)]
        public void FormatOneWithOnlyOneHudKeepsTheOtherFromTheSkin(RitsuInterfaceZone interfaceZone)
        {
            bool sharedFromVersion = interfaceZone == RitsuInterfaceZone.SharedHud;

            activateFormatOne(interfaceZone);
            AddStep("skin lays out both HUDs and the playfield", () =>
            {
                var screen = new SkinLayoutInfo();
                screen.Update(null, new[] { combo(300, 300) });
                screen.Update(osu, new[] { combo(400, 400) });
                skin.Layouts[GlobalSkinnableContainers.MainHUDComponents] = screen;

                var field = new SkinLayoutInfo();
                field.Update(osu, new[] { combo(500, 500) });
                skin.Layouts[GlobalSkinnableContainers.Playfield] = field;
            });
            AddStep("duplicate and clone the version", () =>
            {
                var duplicate = store.Active!.Duplicate("Copy");
                layouts.Draft = RitsuInterfaceEditSession.Clone(duplicate);
            });
            load();
            waitLoaded();
            AddAssert("the included HUD is from the interface", () => only(sharedFromVersion ? shared : rulesetHud).Position, () => Is.EqualTo(new Vector2(50, 60)));
            AddAssert("the missing HUD is from the skin", () => only(sharedFromVersion ? rulesetHud : shared).Position, () => Is.EqualTo(new Vector2(sharedFromVersion ? 400 : 300)));
            AddAssert("the missing playfield is from the skin", () => only(playfield).Position, () => Is.EqualTo(new Vector2(500)));
        }

        private void activateFormatOne(RitsuInterfaceZone zone) => AddStep("activate a format 1 version with one zone", () =>
        {
            string element = JsonConvert.SerializeObject(counter(50, 60), JsonSerializableExtensions.CreateGlobalSettings());
            File.WriteAllText(storage.GetFullPath("ritsu/interfaces/gameplay/old.json", true), $$"""
                {
                    "FormatVersion": 1,
                    "ID": "old",
                    "Zones": { "{{zone}}": [{ "Name": "{{zone}}", "Elements": [{{element}}] }] }
                }
                """);
            File.WriteAllText(storage.GetFullPath("ritsu/interfaces/gameplay/active.json", true), @"{ ""ID"": ""old"" }");

            // Ritsu: a format 1 version reaches the game through the one-time conversion to interface sets (part 2a).
            var sets = new RitsuInterfaceSetStore(storage);
            RitsuInterfaceSetConversion.Run(storage, sets, new RitsuInterfaceSetConversion.OldOptions(false, false, ResultsScreenStyle.Default));
            store = new RitsuInterfaceStore(sets);
            layouts = new RitsuInterfaceLayouts(store, skinOverride);
        });

        [Test]
        public void SkinOverrideTakesBothHudContainers()
        {
            giveSkinASharedHud();
            activate();
            AddStep("skin interfaces override", () => skinOverride.Value = true);
            load();
            waitLoaded();
            AddAssert("shared HUD is the skin's", () => only(shared), () => Is.InstanceOf<ElementB>());
            AddAssert("osu! HUD is the skin's too", () => rulesetHud.Components.OfType<ElementA>(), () => Is.Empty);
            AddAssert("playfield is the version's", () => only(playfield).Position, () => Is.EqualTo(new Vector2(50, 60)));
        }

        [Test]
        public void ChangingTheSettingReloads()
        {
            giveSkinASharedHud();
            activate();
            load();
            waitLoaded();
            AddStep("skin interfaces override", () => skinOverride.Value = true);
            AddUntilStep("shared HUD becomes the skin's", () => shared.ComponentsLoaded && shared.Components.SingleOrDefault() is ElementB);
        }

        [Test]
        public void HiddenLayerIsNotDrawn()
        {
            activate(v =>
            {
                var hidden = new RitsuInterfaceLayer { Name = "Hidden", Hidden = true };
                hidden.Add(combo(1, 1), false);
                v.Layers.Add(hidden);
            });
            load();
            waitLoaded();
            AddAssert("only the visible layer's element", () => only(rulesetHud), () => Is.InstanceOf<ElementA>());
        }

        [Test]
        public void LayerOrderCrossesHudContainers()
        {
            RitsuInterfaceLayer top = null!;

            activate(v =>
            {
                top = new RitsuInterfaceLayer { Name = "Top" };
                top.Add(combo(1, 1), false);
                v.Layers.Add(top);
            });
            load();
            waitLoaded();
            AddAssert("second layer drawn in front", () =>
            {
                var back = rulesetHud.Components.OfType<ElementA>().Single();
                var front = rulesetHud.Components.OfType<ElementB>().Single();
                return front.Depth < back.Depth;
            });
            AddAssert("elements know their layer", () => RitsuInterfaceLayouts.LayerOf(rulesetHud.Components.OfType<ElementB>().Single()), () => Is.EqualTo(top.ID));
        }

        [Test]
        public void VersionSurvivesSkinChange()
        {
            activate();
            load();
            waitLoaded();
            AddStep("change the skin", () =>
            {
                var other = new LayoutSkin();
                var layout = new SkinLayoutInfo();
                layout.Update(osu, new[] { combo(300, 300) });
                other.Layouts[GlobalSkinnableContainers.MainHUDComponents] = layout;

                var parent = (Container)skinProvider.Parent!;
                skinProvider.Remove(rulesetHud, false);
                parent.Clear(false);
                parent.Child = skinProvider = new SkinProvidingContainer(other) { RelativeSizeAxes = Axes.Both, Child = rulesetHud };
            });
            AddUntilStep("still the version's element", () => rulesetHud.ComponentsLoaded && rulesetHud.Components.SingleOrDefault() is ElementA s && s.Position == new Vector2(10, 20));
        }

        [Test]
        public void OtherRulesetsKeepTheSkinHud()
        {
            giveSkinASharedHud();
            activate();
            load(new ManiaRuleset());
            waitLoaded();
            AddAssert("shared HUD is the skin's", () => only(shared), () => Is.InstanceOf<ElementB>());
            AddAssert("no version element anywhere outside osu!", () => new[] { shared, taiko }.SelectMany(c => c.Components).OfType<ElementA>(), () => Is.Empty);
        }

        [Test]
        public void SettingIsInAppearanceInterface()
        {
            InterfaceSetSettings settings = null!;
            FormCheckBox? box() => settings.ChildrenOfType<FormCheckBox>().SingleOrDefault(c => c.Caption.ToString() == "Skin interfaces override the current interface when they exist");

            AddStep("show settings", () => Child = new DependencyProvidingContainer
            {
                RelativeSizeAxes = Axes.Both,
                CachedDependencies = new (System.Type, object)[] { (typeof(OverlayColourProvider), new OverlayColourProvider(OverlayColourScheme.Purple)) },
                Child = settings = new InterfaceSetSettings(),
            });
            AddUntilStep("checkbox shown", () => box() != null);
            AddAssert("off by default", () => box()!.Current.Value, () => Is.False);
            AddStep("turn the setting on", () => config.SetValue(OsuSetting.RitsuSkinInterfacesOverride, true));
            AddAssert("checkbox follows the setting", () => box()!.Current.Value);
            AddStep("turn it off again", () => config.SetValue(OsuSetting.RitsuSkinInterfacesOverride, false));
        }

        public partial class ElementA : CompositeDrawable, ISerialisableDrawable
        {
            public bool UsesFixedAnchor { get; set; }
        }

        public partial class ElementB : CompositeDrawable, ISerialisableDrawable
        {
            public bool UsesFixedAnchor { get; set; }
        }

        /// <summary>A skin that lays out only the containers given to it, and answers the others with an empty layout.</summary>
        private class LayoutSkin : ISkin
        {
            public readonly Dictionary<GlobalSkinnableContainers, SkinLayoutInfo> Layouts = new Dictionary<GlobalSkinnableContainers, SkinLayoutInfo>();

            public Drawable? GetDrawableComponent(ISkinComponentLookup lookup)
            {
                switch (lookup)
                {
                    case UserSkinComponentLookup { Component: GlobalSkinnableContainerLookup user }:
                        if (!Layouts.TryGetValue(user.Lookup, out var layout) || !layout.TryGetDrawableInfo(user.Ruleset, out var infos))
                            return null;

                        return new Container { RelativeSizeAxes = Axes.Both, ChildrenEnumerable = infos.Select(i => i.CreateInstance()) };

                    case GlobalSkinnableContainerLookup:
                        return new Container { RelativeSizeAxes = Axes.Both };
                }

                return null;
            }

            public Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT) => null;

            public ISample? GetSample(ISampleInfo sampleInfo) => null;

            public IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup) where TLookup : notnull where TValue : notnull => null;
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            storage?.Dispose();
        }
    }
}
