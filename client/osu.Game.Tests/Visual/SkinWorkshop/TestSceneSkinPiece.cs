// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osu.Game.Extensions;
using osu.Game.Graphics.Cursor;
using osu.Game.Overlays;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Osu;
using osu.Game.Screens.Edit;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Library;
using osu.Game.Tests.Visual.Gameplay;
using osuTK;
using osuTK.Input;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneSkinPiece : PlayerTestScene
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
        private RitsuInterfacePieceStore pieces = null!;
        private RitsuInterfaceLayouts layouts = null!;
        private SkinEditor editor = null!;
        private OsuContextMenuContainer menu = null!;
        private RitsuLayersSection section = null!;

        protected override bool Autoplay => true;

        protected override Ruleset CreatePlayerRuleset() => new OsuRuleset();

        private SkinnableContainer zone(RitsuInterfaceZone zone) =>
            Player.ChildrenOfType<SkinnableContainer>().Single(c => RitsuInterfaceZones.For(c.Lookup) == zone);

        private SkinnableContainer hud => zone(RitsuInterfaceZone.RulesetHud);
        private SkinnableContainer playfield => zone(RitsuInterfaceZone.Playfield);

        private RitsuInterfaceEditSession session => editor.InterfaceSession!;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            storage = new TemporaryNativeStorage("ritsu-skin-piece");
            store = new RitsuInterfaceStore(storage);
            pieces = new RitsuInterfacePieceStore(storage);
            layouts = new RitsuInterfaceLayouts(store, new Bindable<bool>());
            dependencies.Cache(store);
            dependencies.Cache(pieces);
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

                if (editor.IsNotNull() && editor.Parent != null)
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
        public void PieceDrawsItsOwnImages()
        {
            addPiece("Red");
            AddUntilStep("the health bar background is the piece's", () => background()?.Texture?.Width, () => Is.EqualTo(16));
        }

        [Test]
        public void MissingPieceDrawsTheActiveSkins()
        {
            RitsuSkinPiece missing = null!;

            AddStep("add a missing piece", () =>
            {
                missing = new RitsuSkinPiece { Anchor = Anchor.Centre, Origin = Anchor.Centre };
                missing.PieceID.Value = "missing";
                missing.ComponentType.Value = typeof(LegacyHealthDisplay).AssemblyQualifiedName!;
                hud.Add(missing);
            });
            AddUntilStep("it loads", () => missing.IsLoaded);
            AddAssert("it draws its component", () => missing.ChildrenOfType<LegacyHealthDisplay>().Count(), () => Is.EqualTo(1));
            AddAssert("its name falls back to the component", () => missing.DisplayName, () => Is.EqualTo(nameof(LegacyHealthDisplay)));
        }

        [Test]
        public void PieceSurvivesSaveAndReload()
        {
            string id = null!;

            addPiece("Red", p => id = p);
            AddStep("show the captured interface", () =>
            {
                session.Capture();
                session.Show(session.Draft);
            });
            waitForReload();
            AddAssert("the rebuilt HUD has the piece", () => hudPieces().Select(p => p.PieceID.Value), () => Is.EqualTo(new[] { id }));
            AddUntilStep("it still draws its images", () => background()?.Texture?.Width, () => Is.EqualTo(16));
        }

        [Test]
        public void PieceSurvivesUndoCopyPasteAndFollowsPlayfield()
        {
            string id = null!;

            addPiece("Red", p => id = p);
            AddStep("capture the interface", () => session.Capture());
            AddStep("copy the piece", () =>
            {
                editor.SelectedComponents.Clear();
                editor.SelectedComponents.Add(hudPieces().Single());
                InputManager.Keys(PlatformAction.Copy);
            });
            AddStep("paste", () => InputManager.Keys(PlatformAction.Paste));
            AddUntilStep("two pieces with the same id", () => allPieces().Select(p => p.PieceID.Value), () => Is.EqualTo(new[] { id, id }));

            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            waitForReload();
            AddUntilStep("one piece left", () => allPieces().Select(p => p.PieceID.Value), () => Is.EqualTo(new[] { id }));
            AddStep("redo", () => InputManager.Keys(PlatformAction.Redo));
            waitForReload();
            AddUntilStep("two pieces again", () => allPieces().Select(p => p.PieceID.Value), () => Is.EqualTo(new[] { id, id }));

            AddStep("make one follow the playfield", () => session.SetFollowsPlayfield(new Drawable[] { allPieces().First() }, true));
            waitForReload();
            AddAssert("the playfield has a piece with the same id", () => playfield.Components.OfType<RitsuSkinPiece>().Select(p => p.PieceID.Value),
                () => Is.EqualTo(new[] { id }));
        }

        [Test]
        public void PieceIsNotListedAsAComponent()
        {
            AddAssert("not among the available components", () => SerialisedDrawableInfo.GetAllAvailableDrawables(), () => Does.Not.Contain(typeof(RitsuSkinPiece)));
            AddAssert("not among them with Torii's either", () => SerialisedDrawableInfo.GetAllAvailableDrawables(includeToriiExclusive: true),
                () => Does.Not.Contain(typeof(RitsuSkinPiece)));
        }

        [Test]
        public void PasteOutsideTheInterfaceSkipsPieces()
        {
            Container screen = null!;
            SkinnableContainer songSelect = null!;
            SkinEditor other = null!;

            AddStep("close the gameplay editor", () =>
            {
                Remove(menu, true);
                Remove(editor, true);
            });
            AddStep("show a song select container", () => Add(screen = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Child = songSelect = new SkinnableContainer(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.SongSelect)),
            }));
            AddUntilStep("it loads", () => songSelect.ComponentsLoaded);
            AddStep("edit it", () => LoadComponentAsync(other = new SkinEditor(screen), Add));
            AddUntilStep("wait for the editor", () => other.IsLoaded);
            AddStep("put a piece and a box in the clipboard", () =>
            {
                string id = createPiece("Red");
                var piece = RitsuSkinPiece.For(pieces.Get(id)!);
                Clipboard.Content.Value = JsonConvert.SerializeObject(new[] { piece.CreateSerialisedInfo(), new BigBlackBox().CreateSerialisedInfo() });
            });
            AddStep("target song select", () => other.SelectedTarget.Value = songSelect.Lookup);
            AddStep("paste", () => InputManager.Keys(PlatformAction.Paste));
            AddUntilStep("the box is pasted", () => songSelect.Components.OfType<BigBlackBox>().Count(), () => Is.EqualTo(1));
            AddAssert("the piece is not", () => songSelect.Components.OfType<RitsuSkinPiece>(), () => Is.Empty);
            AddStep("close it", () =>
            {
                Remove(other, true);
                Remove(screen, true);
            });
        }

        [Test]
        public void LayersListShowsTheSourceName()
        {
            addPiece("WhiteCat");
            AddStep("show the captured interface", () =>
            {
                session.Capture();
                session.Show(session.Draft);
            });
            waitForReload();
            AddStep("expand the layer", () =>
            {
                InputManager.MoveMouseTo(control("Expand layer", session.Draft!.Layers[0].ID).ScreenSpaceDrawQuad.Centre);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("a row names WhiteCat", () => section.ChildrenOfType<Drawable>().Any(d => d.Name.Contains("WhiteCat", StringComparison.Ordinal)));
        }

        private string createPiece(string source) => pieces.Create(typeof(LegacyHealthDisplay), LibraryComponentType.HealthBar, Guid.NewGuid(), source,
            new Dictionary<string, byte[]> { ["scorebar-bg.png"] = redSquare() }, new Dictionary<string, string>());

        private void addPiece(string source, Action<string>? created = null) => AddStep($"add a piece from {source}", () =>
        {
            string id = createPiece(source);
            created?.Invoke(id);

            var piece = RitsuSkinPiece.For(pieces.Get(id)!);
            piece.Anchor = Anchor.Centre;
            piece.Origin = Anchor.Centre;
            hud.Add(piece);
        });

        private RitsuSkinPiece[] hudPieces() => hud.Components.OfType<RitsuSkinPiece>().ToArray();

        private RitsuSkinPiece[] allPieces() => Player.ChildrenOfType<SkinnableContainer>().SelectMany(c => c.Components.OfType<RitsuSkinPiece>()).ToArray();

        // The health bar's first sprite is its background.
        private Sprite? background() => hudPieces().FirstOrDefault()?.ChildrenOfType<LegacyHealthDisplay>().FirstOrDefault()?.ChildrenOfType<Sprite>().FirstOrDefault();

        private void waitForReload() => AddUntilStep("wait for the containers to rebuild",
            () => !session.ReloadPending && Player.ChildrenOfType<SkinnableContainer>().All(c => c.ComponentsLoaded));

        private Drawable control(string name, string id)
        {
            var matches = section.ChildrenOfType<Drawable>().Where(d => d.Name == $"{name} ({id})").ToArray();
            Assert.That(matches, Has.Length.EqualTo(1), $"{name} in the Layers section");
            return matches[0];
        }

        private static byte[] redSquare()
        {
            using var image = new Image<Rgba32>(16, 16, new Rgba32(255, 0, 0));
            using var stream = new MemoryStream();
            image.SaveAsPng(stream);
            return stream.ToArray();
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            storage?.Dispose();
        }
    }
}
