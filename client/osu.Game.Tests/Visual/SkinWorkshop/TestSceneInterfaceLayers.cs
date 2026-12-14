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
using osu.Game.Graphics.Cursor;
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
        private OsuContextMenuContainer menu = null!;
        private RitsuLayersSection section = null!;

        protected override bool Autoplay => true;

        protected override Ruleset CreatePlayerRuleset() => new OsuRuleset();

        private SkinnableContainer zone(RitsuInterfaceZone zone) =>
            Player.ChildrenOfType<SkinnableContainer>().Single(c => RitsuInterfaceZones.For(c.Lookup) == zone);

        private SkinnableContainer shared => zone(RitsuInterfaceZone.SharedHud);
        private SkinnableContainer hud => zone(RitsuInterfaceZone.RulesetHud);
        private SkinnableContainer playfield => zone(RitsuInterfaceZone.Playfield);

        private RitsuInterfaceEditSession session => editor.InterfaceSession!;

        private List<RitsuInterfaceLayer> layers => session.Draft!.Layers;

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
                if (menu.IsNotNull())
                    Remove(menu, true);

                if (editor.IsNotNull())
                    Remove(editor, true);

                foreach (var version in store.Versions.ToArray())
                    store.Delete(version.ID);

                store.ActiveID = null;
                layouts.Draft = null;
            });

            AddStep("reset skin", () => skins.CurrentSkinInfo.SetDefault());

            base.SetUpSteps();

            AddUntilStep("wait for HUD load", () => Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));
            AddStep("open the skin editor", () =>
            {
                Player.ScaleTo(0.4f);
                LoadComponentAsync(editor = new SkinEditor(Player), Add);
            });
            AddUntilStep("wait for the editor", () => editor.IsLoaded && editor.InterfaceSession != null);
            AddStep("add the layers section", () => Add(menu = new OsuContextMenuContainer
            {
                RelativeSizeAxes = Axes.Both,
                Depth = -1000,
                Child = new Container
                {
                    Width = 270,
                    AutoSizeAxes = Axes.Y,
                    Position = new Vector2(10, 10),
                    Child = section = new RitsuLayersSection(session, editor.SelectedComponents),
                },
            }));
        }

        [Test]
        public void ShowsOneList()
        {
            addBox(() => shared, -40);
            addBox(() => hud);
            addBox(() => playfield, 40);
            AddStep("show the captured interface", () =>
            {
                session.Capture();
                session.Show(session.Draft);
            });
            waitForReload();

            AddAssert("one layer row", () => section.ChildrenOfType<Drawable>().Count(d => d.Name.StartsWith("Layer (", StringComparison.Ordinal)), () => Is.EqualTo(1));
            click("expand the only layer", () => control("Expand layer", layers[0].ID));
            AddAssert("the one layer lists elements from all three containers", () => section.ChildrenOfType<Drawable>().Count(d => d.Name == $"BigBlackBox ({layers[0].ID})"), () => Is.EqualTo(3));
            AddAssert("both screen elements now draw in the ruleset HUD", () => hud.Components.OfType<BigBlackBox>().Count(), () => Is.EqualTo(2));
            AddAssert("the playfield still draws its one element", () => playfield.Components.OfType<BigBlackBox>().Count(), () => Is.EqualTo(1));
        }

        [Test]
        public void ClickingEyeHidesTheLayer()
        {
            addBox(() => hud);
            click("hide the layer", () => control("Hide layer", layers[0].ID));
            waitForReload();
            AddAssert("the box is gone from the HUD", () => !hud.Components.OfType<BigBlackBox>().Any());
            AddStep("save the interface", () => editor.Save());
            AddAssert("the saved layer is hidden", () => store.Active!.Layers[0].Hidden);
            AddAssert("the saved layer keeps the box", () => store.Active!.Layers[0].Readable().Any(e => e.info.Type == typeof(BigBlackBox)));
        }

        [Test]
        public void DragReordersLayers()
        {
            string front = null!;
            string back = null!;

            addBox(() => hud, -40);
            addFrontLayer();
            addBox(() => hud, 40);
            AddStep("apply the initial drawing order", () =>
            {
                back = layers[0].ID;
                front = layers[1].ID;
                session.Show(session.Draft);
            });
            waitForReload();
            AddAssert("the right box starts in front", () => boxAt(40).Depth < boxAt(-40).Depth);
            AddAssert("the front layer is at the top", () => row(front).ScreenSpaceDrawQuad.Centre.Y < row(back).ScreenSpaceDrawQuad.Centre.Y);
            AddStep("grab the front layer", () =>
            {
                InputManager.MoveMouseTo(row(front).ScreenSpaceDrawQuad.Centre);
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("drag over the back layer", () => InputManager.MoveMouseTo(row(back).ScreenSpaceDrawQuad.Centre));
            AddStep("drop the layer", () => InputManager.ReleaseButton(MouseButton.Left));
            waitForReload();
            AddAssert("the draft puts the former front layer at the back", () => layers.Select(l => l.ID).ToArray(), () => Is.EqualTo(new[] { front, back }));
            AddAssert("the right box is now behind", () => boxAt(40).Depth > boxAt(-40).Depth);
        }

        [Test]
        public void DragReordersElementsInALayer()
        {
            addBox(() => hud, -40);
            addBox(() => hud, 40);
            AddStep("apply the drawing order", () => session.Show(session.Draft));
            waitForReload();
            click("expand the layer", () => control("Expand layer", layers[0].ID));
            AddAssert("the right box starts in front", () => boxAt(40).Depth < boxAt(-40).Depth);
            dragElement(() => elementRows(layers[0].ID)[0], () => elementRows(layers[0].ID)[1]);
            waitForReload();
            AddAssert("the right box is now behind", () => boxAt(40).Depth > boxAt(-40).Depth);
        }

        [Test]
        public void DragMovesAnElementInFrontOfAnotherLayersElement()
        {
            addBox(() => hud, -40);
            addFrontLayer();
            addBox(() => hud, 40);
            AddStep("apply the drawing order", () => session.Show(session.Draft));
            waitForReload();
            click("expand the front layer", () => control("Expand layer", layers[1].ID));
            click("expand the back layer", () => control("Expand layer", layers[0].ID));
            dragElement(() => elementRows(layers[0].ID)[0], () => elementRows(layers[1].ID)[0]);
            waitForReload();
            AddAssert("the left box moved to the front layer", () => RitsuInterfaceLayouts.LayerOf(boxAt(-40)), () => Is.EqualTo(layers[1].ID));
            AddAssert("it is drawn in front of the right box", () => boxAt(-40).Depth < boxAt(40).Depth);
        }

        private Drawable[] elementRows(string id) => section.ChildrenOfType<Drawable>().Where(d => d.Name == $"BigBlackBox ({id})")
                                                           .OrderBy(d => d.ScreenSpaceDrawQuad.Centre.Y).ToArray();

        private void dragElement(Func<Drawable> source, Func<Drawable> target)
        {
            AddStep("grab the element", () =>
            {
                InputManager.MoveMouseTo(source().ScreenSpaceDrawQuad.Centre);
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("drag over the other element", () => InputManager.MoveMouseTo(target().ScreenSpaceDrawQuad.Centre));
            AddStep("drop the element", () => InputManager.ReleaseButton(MouseButton.Left));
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
            AddAssert("the draft layer has the new name", () => layers[0].Name, () => Is.EqualTo("hud"));
            AddAssert("clicking made this layer current", () => session.CurrentLayer, () => Is.EqualTo(layers[0].ID));
        }

        [Test]
        public void MoveSelectionHere()
        {
            addBox(() => hud);
            addFrontLayer();
            AddStep("select the box in the editor", () => editor.SelectedComponents.Add(boxAt(0)));
            AddAssert("the box is selected", () => editor.SelectedComponents.Contains(boxAt(0)));
            click("open the front layer menu", () => row(layers[1].ID), MouseButton.Right);
            click("move the selected box", () => menu.ChildrenOfType<Menu.DrawableMenuItem>().Single(m => m.Item.Text.ToString() == "Move selection here"));
            waitForReload();
            AddAssert("the rebuilt box belongs to the front layer", () => RitsuInterfaceLayouts.LayerOf(boxAt(0)), () => Is.EqualTo(layers[1].ID));
        }

        [Test]
        public void SelectingAnElementHighlightsItsLayer()
        {
            addBox(() => hud);
            addFrontLayer();
            AddAssert("the back layer starts without a border", () => row(layers[0].ID).BorderThickness, () => Is.Zero);
            AddStep("select the box in the editor", () => editor.SelectedComponents.Add(boxAt(0)));
            AddAssert("the back layer gains a border", () => row(layers[0].ID).BorderThickness, () => Is.GreaterThan(0));
            AddStep("clear selection", () => editor.SelectedComponents.Clear());
            click("expand the back layer", () => control("Expand layer", layers[0].ID));
            click("select the box from the layer", () => control("BigBlackBox", layers[0].ID));
            AddAssert("the box is selected in the editor", () => ReferenceEquals(editor.SelectedComponents.SingleOrDefault(), boxAt(0)));
        }

        [Test]
        public void PlayfieldElementsAreMarked()
        {
            addBox(() => hud);
            addFrontLayer();
            addBox(() => playfield);
            AddStep("show the captured interface", () => session.Show(session.Draft));
            waitForReload();
            click("expand the playfield element's layer", () => control("Expand layer", layers[1].ID));
            click("expand the screen element's layer", () => control("Expand layer", layers[0].ID));
            AddAssert("the playfield element has the mark", () => elementRow(layers[1].ID).ChildrenOfType<Drawable>().Any(d => d.Name == "Playfield mark"));
            AddAssert("the screen element has no mark", () => !elementRow(layers[0].ID).ChildrenOfType<Drawable>().Any(d => d.Name == "Playfield mark"));
        }

        private void addBox(Func<SkinnableContainer> target, float x = 0) => AddStep("add a box", () => target().Add(new BigBlackBox
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            X = x,
        }));

        private BigBlackBox boxAt(float x) => hud.Components.OfType<BigBlackBox>().Single(b => b.X == x);

        private void addFrontLayer()
        {
            AddStep("add a front layer", () => session.AddLayer());
            waitForReload();
        }

        private void waitForReload() => AddUntilStep("wait for the containers to rebuild",
            () => !session.ReloadPending && Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));

        private CompositeDrawable row(string id) => (CompositeDrawable)control("Layer", id);

        private CompositeDrawable elementRow(string id) => (CompositeDrawable)control("BigBlackBox", id);

        private Drawable control(string name, string id)
        {
            var matches = section.ChildrenOfType<Drawable>().Where(d => d.Name == $"{name} ({id})").ToArray();
            Assert.That(matches, Has.Length.EqualTo(1), $"{name} in the Layers section");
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
