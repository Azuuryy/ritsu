// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Osu;
using osu.Game.Screens.Edit;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Visual.Gameplay;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneInterfaceLayers : PlayerTestScene
    {
        private const RitsuInterfaceZone shared_zone = RitsuInterfaceZone.SharedHud;

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        [Cached]
        public readonly EditorClipboard Clipboard = new EditorClipboard();

        [Cached(typeof(TextInputSource))]
        private readonly ManualTextInputSource textInput = new ManualTextInputSource();

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private TemporaryNativeStorage storage = null!;
        private RitsuInterfaceStore store = null!;
        private RitsuInterfaceLayouts layouts = null!;
        private SkinEditor editor = null!;

        protected override bool Autoplay => true;

        protected override Ruleset CreatePlayerRuleset() => new OsuRuleset();

        private SkinnableContainer shared => Player.ChildrenOfType<SkinnableContainer>().Single(c => RitsuInterfaceZones.For(c.Lookup) == shared_zone);

        private RitsuInterfaceEditSession session => editor.InterfaceSession!;

        private List<RitsuInterfaceLayer> layers => session.Draft!.Zones[shared_zone];

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            storage = new TemporaryNativeStorage("ritsu-interface-layers");
            store = new RitsuInterfaceStore(storage);
            layouts = new RitsuInterfaceLayouts(store, new Bindable<bool>());
            dependencies.Cache(store);
            dependencies.Cache(layouts);
            return dependencies;
        }

        [SetUpSteps]
        public override void SetUpSteps()
        {
            AddStep("clear interfaces", () =>
            {
                if (editor.IsNotNull())
                    editor.Expire();

                foreach (var version in store.Versions.ToArray())
                    store.Delete(version.ID);

                store.ActiveID = null;
                layouts.Draft = null;
            });

            base.SetUpSteps();

            AddStep("reset skin", () => skins.CurrentSkinInfo.SetDefault());
            AddUntilStep("wait for HUD load", () => Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));
            AddStep("open the skin editor", () =>
            {
                Player.ScaleTo(0.4f);
                LoadComponentAsync(editor = new SkinEditor(Player), Add);
            });
            AddUntilStep("wait for the editor", () => editor.IsLoaded && editor.InterfaceSession != null);
        }

        [Test]
        public void ShowsOneSectionPerZone()
        {
            RitsuInterfaceEditSession uncaptured = null!;
            RitsuLayersPanel panel = null!;

            foreach (string title in new[] { "Shared HUD", "osu! HUD", "Playfield" })
                AddAssert($"one {title} section", () => editor.ChildrenOfType<Drawable>().Count(d => d.Name == title), () => Is.EqualTo(1));

            AddStep("open the layers panel without an editor change handler", () =>
            {
                editor.Expire();
                uncaptured = new RitsuInterfaceEditSession(layouts, () => Player.ChildrenOfType<SkinnableContainer>());
                Add(panel = new RitsuLayersPanel(uncaptured, new BindableList<ISerialisableDrawable>())
                {
                    RelativeSizeAxes = Axes.None,
                    Width = 250,
                    Targets = Player.ChildrenOfType<SkinnableContainer>(),
                });
            });
            AddAssert("the panel starts without a draft", () => uncaptured.Draft == null);
            AddAssert("one placeholder per zone", () => panel.ChildrenOfType<Drawable>().Count(d => d.Name.StartsWith("Layer (", StringComparison.Ordinal)), () => Is.EqualTo(3));
            click("add a layer from the uncaptured interface", () => panel.ChildrenOfType<Drawable>().Single(d => d.Name == "Add layer (Shared HUD)"));
            AddUntilStep("the first interface loads", () => !uncaptured.ReloadPending);
            AddAssert("the shared HUD now has two layers", () => uncaptured.Draft!.Zones[shared_zone].Count, () => Is.EqualTo(2));
            AddStep("close the uncaptured interface", () =>
            {
                panel.Expire();
                uncaptured.End();
            });
        }

        [Test]
        public void ClickingEyeHidesTheLayer()
        {
            addBox();
            click("hide the layer", () => control("Hide layer", layers[0].ID));
            waitForReload();
            AddAssert("the box is gone from the HUD", () => !shared.Components.OfType<BigBlackBox>().Any());
        }

        [Test]
        public void LockedLayerElementsCannotBeSelected()
        {
            addBox();
            AddUntilStep("the box has a blueprint", () => hasBoxBlueprint());
            click("select the box", () => shared.Components.OfType<BigBlackBox>().Single());
            AddAssert("the box starts selected", () => editor.SelectedComponents.OfType<BigBlackBox>().Any());
            click("lock the layer", () => control("Lock layer", layers[0].ID));
            AddUntilStep("the box has no blueprint", () => !hasBoxBlueprint());
            click("click the locked box", () => shared.Components.OfType<BigBlackBox>().Single());
            AddAssert("the locked box is not selected", () => !editor.SelectedComponents.OfType<BigBlackBox>().Any());
            click("unlock the layer", () => control("Unlock layer", layers[0].ID));
            AddUntilStep("the blueprint is restored", () => hasBoxBlueprint());
        }

        [Test]
        public void DragReordersLayers()
        {
            addBox(-40);
            addFrontLayer();
            addBox(40);
            AddStep("apply the initial drawing order", () => session.Show(session.Draft));
            waitForReload();
            AddAssert("the right box starts in front", () => boxAt(40).Depth < boxAt(-40).Depth);
            AddStep("grab the front layer", () =>
            {
                InputManager.MoveMouseTo(row(layers[1].ID).ScreenSpaceDrawQuad.Centre);
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("drag over the back layer", () => InputManager.MoveMouseTo(row(layers[0].ID).ScreenSpaceDrawQuad.Centre));
            AddStep("drop the layer", () => InputManager.ReleaseButton(MouseButton.Left));
            waitForReload();
            AddAssert("the right box is now behind", () => boxAt(40).Depth > boxAt(-40).Depth);
        }

        [Test]
        public void DoubleClickRenames()
        {
            addFrontLayer();
            AddStep("double-click the layer name", () =>
            {
                InputManager.MoveMouseTo(control("Layer name", layers[0].ID).ScreenSpaceDrawQuad.Centre);
                InputManager.Click(MouseButton.Left);
                InputManager.Click(MouseButton.Left);
            });
            AddStep("type a name", () => textInput.Text("hud"));
            AddStep("confirm the name", () => InputManager.Key(Key.Enter));
            AddAssert("the layer has the new name", () => layers[0].Name, () => Is.EqualTo("hud"));
            AddAssert("clicking made this layer current", () => session.CurrentLayer(shared_zone), () => Is.EqualTo(layers[0].ID));
        }

        [Test]
        public void MoveSelectionHere()
        {
            addBox();
            addFrontLayer();
            click("select the box in the preview", () => shared.Components.OfType<BigBlackBox>().Single());
            AddAssert("the box is selected", () => editor.SelectedComponents.OfType<BigBlackBox>().Any());
            click("open the front layer menu", () => row(layers[1].ID), MouseButton.Right);
            click("move the selected box", () => editor.ChildrenOfType<Menu.DrawableMenuItem>().Single(m => m.Item.Text.ToString() == "Move selection here"));
            waitForReload();
            AddAssert("the box belongs to the front layer",
                () => RitsuInterfaceLayouts.LayerOf(shared.Components.OfType<BigBlackBox>().Single()), () => Is.EqualTo(layers[1].ID));
        }

        [Test]
        public void SelectingAnElementHighlightsItsLayer()
        {
            addBox();
            addFrontLayer();
            AddAssert("the back layer starts without a border", () => row(layers[0].ID).BorderThickness, () => Is.Zero);
            click("select the box in the preview", () => shared.Components.OfType<BigBlackBox>().Single());
            AddAssert("the back layer gains a border", () => row(layers[0].ID).BorderThickness, () => Is.GreaterThan(0));
            AddStep("clear selection", () => editor.SelectedComponents.Clear());
            click("expand the back layer", () => control("Expand layer", layers[0].ID));
            click("select the box from the layer", () => control("BigBlackBox", layers[0].ID));
            AddAssert("the box is selected in the editor", () => editor.SelectedComponents.SingleOrDefault() == shared.Components.OfType<BigBlackBox>().Single());
        }

        private void addBox(float x = 0) => AddStep("add a box", () => shared.Add(new BigBlackBox
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Position = new Vector2(x, 0),
        }));

        private BigBlackBox boxAt(float x) => shared.Components.OfType<BigBlackBox>().Single(b => b.X == x);

        private bool hasBoxBlueprint() => editor.ChildrenOfType<SkinBlueprint>().Any(b => b.Item is BigBlackBox);

        private void addFrontLayer()
        {
            AddStep("add a front layer", () => session.AddLayer(shared_zone));
            waitForReload();
        }

        private void waitForReload() => AddUntilStep("wait for the containers to rebuild",
            () => !session.ReloadPending && Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));

        private CompositeDrawable row(string id) => (CompositeDrawable)control("Layer", id);

        private Drawable control(string name, string id)
        {
            var matches = editor.ChildrenOfType<Drawable>().Where(d => d.Name == $"{name} ({id})").ToArray();
            Assert.That(matches, Has.Length.EqualTo(1), $"{name} in the Layers panel");
            return matches[0];
        }

        private void click(string step, Func<Drawable> target, MouseButton button = MouseButton.Left) => AddStep(step, () =>
        {
            InputManager.MoveMouseTo(target().ScreenSpaceDrawQuad.Centre);
            InputManager.Click(button);
        });

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            storage?.Dispose();
        }
    }
}
