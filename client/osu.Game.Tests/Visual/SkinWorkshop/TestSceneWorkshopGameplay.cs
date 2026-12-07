// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.SkinEditor;
using osu.Framework.Input;
using osu.Game.Overlays.Settings;
using osu.Game.Database;
using osu.Game.Rulesets.Osu;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;
using osu.Game.Skinning.Interfaces;
using osuTK;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>Ritsu: the Gameplay category of the Skin Workshop (Skin Workshop interfaces, part 1).</summary>
    public partial class TestSceneWorkshopGameplay : ScreenTestScene
    {
        [Resolved]
        private RitsuInterfaceStore store { get; set; } = null!;

        [Resolved]
        private RitsuInterfaceLayouts layouts { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private RitsuInterfacePieceStore pieces { get; set; } = null!;

        [Resolved]
        private osu.Framework.Platform.Storage storage { get; set; } = null!;

        private SkinWorkshopScreen screen = null!;

        private WorkshopGameplayEditor editor => screen.GameplayEditor!;

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("clear interfaces", () =>
            {
                foreach (var set in store.Sets.Sets.Where(s => !s.IsBuiltIn).ToList())
                    store.Delete(set.ID);
                store.ActiveID = RitsuBuiltInSets.LAZER;
                layouts.Draft = null;
            });
        }

        /// <summary>A player set holding <paramref name="gameplay"/> (or an empty interface) for gameplay.</summary>
        private RitsuInterfaceSet seed(string name, RitsuInterfaceVersion? gameplay = null)
            => store.Sets.Get(store.Sets.Edit(System.Guid.NewGuid().ToString(), s =>
            {
                s.Name = name;
                s.Gameplay = gameplay ?? new RitsuInterfaceVersion();
            }))!;

        // As the game does (OsuGame), the current screen may handle Back itself.
        protected override void BackButtonPressed()
        {
            if (Stack.CurrentScreen is Screens.OsuScreen current && current.OnBackButton())
                return;

            base.BackButtonPressed();
        }

        public override void TearDownSteps()
        {
            AddStep("drop unsaved changes", () =>
            {
                if (screen?.IsCurrentScreen() == true)
                {
                    screen.Draft.Value = skins.RetouchStore.Load(screen.EditedSkin.Value.ID);
                    screen.GameplayEditor?.Discard();
                }

                DialogOverlay.CurrentDialog?.Hide();
            });

            base.TearDownSteps();
        }

        [Test]
        public void GameplayIsACategory()
        {
            openWorkshop();

            AddAssert("Gameplay is listed first", () => screen.CategoryList.VisibleCategories.First(), () => Is.EqualTo(WorkshopCategory.Gameplay));
            AddAssert("no editor before it is selected", () => screen.GameplayEditor, () => Is.Null);

            selectGameplay();

            AddAssert("three gameplay zones in the preview", () => zones().Count(), () => Is.EqualTo(3));
            AddUntilStep("the tools sit on the preview", () => editor.ChildrenOfType<SkinBlueprintContainer>().Any());
            AddAssert("no skin editor window", () => !screen.ChildrenOfType<SkinEditor>().Any());
            AddAssert("the panel shows the layers", () => screen.GameplayPanel.Layers, () => Is.Not.Null);
        }

        [Test]
        public void ClickSelectsAnElementOnThePreview()
        {
            openGameplayWithBox();

            AddStep("click the box", () =>
            {
                InputManager.MoveMouseTo(box());
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("the box is selected", () => editor.SelectedComponents.SingleOrDefault(), () => Is.SameAs(box()));
        }

        [Test]
        public void DragMovesIt()
        {
            Vector2 start = Vector2.Zero;

            openGameplayWithBox();

            AddStep("press on the box", () =>
            {
                start = box().Position;
                InputManager.MoveMouseTo(box());
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("drag", () => InputManager.MoveMouseTo(box().ScreenSpaceDrawQuad.Centre + new Vector2(40, 25)));
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
            AddAssert("the box moved", () => box().Position, () => Is.Not.EqualTo(start));
            AddAssert("an unsaved change", () => editor.HasUnsavedChanges);
        }

        [Test]
        public void ElementSectionShowsTheSelection()
        {
            openGameplayWithBox();

            AddAssert("nothing shown", () => screen.GameplayPanel.Element.Shown, () => Is.Null);
            selectBox();
            AddUntilStep("the box is shown", () => screen.GameplayPanel.Element.Shown, () => Is.SameAs(box()));
            AddAssert("it follows the screen", () => !screen.GameplayPanel.Element.Follows.Current.Value);
            AddUntilStep("its settings are listed", () => screen.GameplayPanel.Element.ChildrenOfType<SkinSettingsToolbox>().Any());
        }

        [Test]
        public void FollowsSwitchMovesTheElement()
        {
            openGameplayWithBox();
            selectBox();

            AddUntilStep("the switch is shown", () => screen.GameplayPanel.Element.Follows.PlayfieldButton.IsPresent);
            AddStep("click the playfield", () =>
            {
                InputManager.MoveMouseTo(screen.GameplayPanel.Element.Follows.PlayfieldButton);
                InputManager.Click(MouseButton.Left);
            });
            waitReload();
            AddAssert("the box is in the playfield", () => zone(RitsuInterfaceZone.Playfield).Components.OfType<BigBlackBox>().Count(), () => Is.EqualTo(1));
            AddAssert("no box left on the screen HUD", () => zone(RitsuInterfaceZone.RulesetHud).Components.OfType<BigBlackBox>().Any(), () => Is.False);
        }

        [Test]
        public void NewVersionCopiesWhatIsShown()
        {
            openWorkshop();
            selectGameplay();

            AddStep("press New version", () => screen.GameplayPanel.Versions.NewVersionButton.TriggerClick());

            AddUntilStep("one version", () => store.Versions.Count, () => Is.EqualTo(1));
            AddAssert("it is active", () => store.ActiveID, () => Is.EqualTo(store.Versions[0].ID));
            AddUntilStep("the editor is ready again", () => editor.Session != null && !editor.Session.ReloadPending);
            AddAssert("it holds what was shown", () => store.Versions[0].Layers.Sum(l => l.Elements.Count),
                () => Is.EqualTo(zones().Sum(z => z.Components.Count)));
            AddUntilStep("the list shows it active", () => screen.GameplayPanel.Versions.Rows.Single(r => r.IsActive).Set.ID, () => Is.EqualTo(store.ActiveID));
        }

        [Test]
        public void ClickActivatesAVersion()
        {
            RitsuInterfaceSet first = null!, second = null!;

            AddStep("seed two sets", () =>
            {
                first = seed("First");
                second = seed("Second");
                store.ActiveID = first.ID;
            });

            openWorkshop();
            selectGameplay();

            AddStep("show Second in the list", () => screen.GameplayPanel.Versions.ScrollIntoView(row("Second"), false));
            AddWaitStep("let the list settle", 1);
            AddStep("click Second", () =>
            {
                InputManager.MoveMouseTo(row("Second"));
                InputManager.Click(MouseButton.Left);
            });

            AddUntilStep("Second is active", () => store.ActiveID, () => Is.EqualTo(second.ID));
            AddUntilStep("the editor edits Second", () => editor.Session?.Draft?.ID, () => Is.EqualTo(second.ID));
            AddUntilStep("the list marks Second", () => row("Second").IsActive && !row("First").IsActive);
        }

        [Test]
        public void SetsListShowsBuiltInSetsLocked()
        {
            openWorkshop();
            selectGameplay();

            AddUntilStep("the built-in sets come first", () => screen.GameplayPanel.Versions.Rows.Take(3).Select(r => r.Set.ID),
                () => Is.EqualTo(new[] { RitsuBuiltInSets.LAZER, RitsuBuiltInSets.STABLE, RitsuBuiltInSets.G0V0 }));
            AddAssert("Lazer is active", () => row("Lazer").IsActive);
            AddAssert("they show a lock", () => screen.GameplayPanel.Versions.Rows.Take(3).All(r => r.ShowsLock));
            AddAssert("no Rename or Delete in their menu", () => row("Stable").ContextMenuItems.Select(i => i.Text.Value.ToString()),
                () => Is.EqualTo(new[] { "Duplicate" }));
        }

        [Test]
        public void SavingOnABuiltInSetCreatesACopy()
        {
            openWorkshop();
            selectGameplay();

            AddStep("place a box", () => editor.Place(typeof(BigBlackBox)));
            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("save", () => editor.Save());

            AddUntilStep("a copy of Lazer is active", () => store.Sets.Active.Name, () => Is.EqualTo("Lazer (copy)"));
            AddAssert("it holds the box", () => store.Active!.Layers.SelectMany(l => l.Readable()).Count(e => e.info.Type == typeof(BigBlackBox)), () => Is.EqualTo(1));
            AddAssert("Lazer has no gameplay interface", () => store.Sets.Get(RitsuBuiltInSets.LAZER)!.Gameplay, () => Is.Null);
            AddUntilStep("the list marks the copy", () => row("Lazer (copy)").IsActive && !row("Lazer").IsActive);
        }

        [Test]
        public void DiscardOnABuiltInSetLeavesNoSet()
        {
            openWorkshop();
            selectGameplay();

            AddStep("place a box", () => editor.Place(typeof(BigBlackBox)));
            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("discard", () => editor.Discard());

            AddUntilStep("no unsaved changes", () => editor.Session != null && !editor.HasUnsavedChanges);
            AddAssert("no player set", () => store.Sets.Sets.Where(s => !s.IsBuiltIn), () => Is.Empty);
            AddAssert("Lazer still active", () => store.ActiveID, () => Is.EqualTo(RitsuBuiltInSets.LAZER));
        }

        [Test]
        public void DeleteAsksFirst()
        {
            AddStep("seed two sets", () =>
            {
                store.ActiveID = seed("First").ID;
                seed("Second");
            });

            openWorkshop();
            selectGameplay();

            AddStep("delete Second", () => menuItem(row("Second"), "Delete").Action.Value!.Invoke());
            AddUntilStep("a dialog asks", () => DialogOverlay.CurrentDialog is WorkshopDeleteVersionDialog);
            AddAssert("Second kept until confirmed", () => store.Versions.Any(v => v.Name == "Second"));

            AddStep("confirm", () => DialogOverlay.CurrentDialog!.PerformAction<PopupDialogDangerousButton>());
            AddUntilStep("Second deleted", () => store.Versions.Select(v => v.Name), () => Is.EqualTo(new[] { "First" }));
            AddUntilStep("the list follows", () => screen.GameplayPanel.Versions.Rows.Where(r => !r.Set.IsBuiltIn).Select(r => r.Set.Name), () => Is.EqualTo(new[] { "First" }));
        }

        [Test]
        public void DuplicateAddsACopy()
        {
            AddStep("seed a version", () =>
            {
                var version = new RitsuInterfaceVersion();
                version.Layers.Add(new RitsuInterfaceLayer { Name = "Back" });
                store.ActiveID = seed("Mine", version).ID;
            });

            openWorkshop();
            selectGameplay();

            AddStep("duplicate Mine", () => menuItem(row("Mine"), "Duplicate").Action.Value!.Invoke());
            AddUntilStep("two versions", () => store.Versions.Count, () => Is.EqualTo(2));
            AddAssert("the copy has the layers", () => store.Versions.Single(v => v.Name != "Mine").Layers.Single().Name, () => Is.EqualTo("Back"));
            AddAssert("the copy is named after it", () => store.Versions.Any(v => v.Name == "Mine (copy)"));
            AddUntilStep("the list shows both", () => screen.GameplayPanel.Versions.Rows.Count(r => !r.Set.IsBuiltIn), () => Is.EqualTo(2));
        }

        [Test]
        public void SwitchingVersionWithUnsavedChangesAsks()
        {
            RitsuInterfaceSet first = null!, second = null!;

            AddStep("seed two sets", () =>
            {
                first = seed("First");
                second = seed("Second");
                store.ActiveID = first.ID;
            });

            openWorkshop();
            selectGameplay();

            AddStep("edit", () => editor.Session!.MarkEdited());
            AddStep("show Second in the list", () => screen.GameplayPanel.Versions.ScrollIntoView(row("Second"), false));
            AddWaitStep("let the list settle", 1);
            AddStep("click Second", () =>
            {
                InputManager.MoveMouseTo(row("Second"));
                InputManager.Click(MouseButton.Left);
            });

            AddUntilStep("a dialog asks", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog);
            AddAssert("First still active", () => store.ActiveID, () => Is.EqualTo(first.ID));

            AddStep("discard", () => DialogOverlay.CurrentDialog!.PerformAction<PopupDialogDangerousButton>());
            AddUntilStep("Second is active", () => store.ActiveID, () => Is.EqualTo(second.ID));
            AddUntilStep("no unsaved changes", () => editor.Session != null && !editor.HasUnsavedChanges);
        }

        [Test]
        public void SwitchingCategoryKeepsTheDraft()
        {
            openWorkshop();
            selectGameplay();

            AddStep("place a box", () => editor.Place(typeof(BigBlackBox)));
            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));

            AddStep("select Circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddAssert("no dialog", () => DialogOverlay.CurrentDialog, () => Is.Null);
            AddUntilStep("the editor is dropped", () => screen.GameplayEditor, () => Is.Null);
            AddAssert("still unsaved", () => screen.HasUnsavedChanges.Value);
            AddAssert("nothing saved", () => store.Versions, () => Is.Empty);

            selectGameplay();
            AddUntilStep("the box is back", () => boxes().Count(), () => Is.EqualTo(1));
            AddAssert("still unsaved", () => editor.HasUnsavedChanges);
        }

        [Test]
        public void SavingBeforeThePreviewIsBackSavesTheKeptDraft()
        {
            openWorkshop();
            selectGameplay();

            AddStep("place a box", () => editor.Place(typeof(BigBlackBox)));
            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("select Circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("the editor is dropped", () => screen.GameplayEditor, () => Is.Null);

            AddStep("select Gameplay and save at once", () =>
            {
                screen.SelectedCategory.Value = WorkshopCategory.Gameplay;
                editor.Save();
            });
            AddAssert("the interface was saved", () => store.Versions.SingleOrDefault()?.Layers.SelectMany(l => l.Readable()).Count(e => e.info.Type == typeof(BigBlackBox)),
                () => Is.EqualTo(1));
            AddAssert("nothing left unsaved", () => editor.HasUnsavedChanges, () => Is.False);
        }

        [Test]
        public void ResetRevertsToDefault()
        {
            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("press F2", () => InputManager.Key(Key.F2));
            waitReload();
            AddAssert("the box is gone", () => boxes().Any(), () => Is.False);
            // The emptied draft takes the skin's layout again, as with the skin editor's Revert to default.
            AddAssert("the draft has no box", () => editor.Session!.Draft!.AllElements().Any(e => e.element.Info.ToString().Contains(nameof(BigBlackBox))), () => Is.False);
            AddAssert("the saved version still has it", () => store.Active!.AllElements().Count(), () => Is.EqualTo(1));
            AddAssert("unsaved", () => editor.HasUnsavedChanges);
        }

        [Test]
        public void CompareShowsTheScreenWithoutTheVersion()
        {
            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("press F3", () => InputManager.Key(Key.F3));
            waitReload();
            AddAssert("the box is not shown", () => boxes().Any(), () => Is.False);
            AddAssert("the draft keeps it", () => editor.Session!.Draft!.AllElements().Count(), () => Is.EqualTo(1));
            AddAssert("no unsaved change", () => editor.HasUnsavedChanges, () => Is.False);

            AddStep("press F3 again", () => InputManager.Key(Key.F3));
            waitReload();
            AddAssert("the box is back", () => boxes().Count(), () => Is.EqualTo(1));
        }

        [Test]
        public void CompareOnAFirstInterfaceThenEditingStillWorks()
        {
            openWorkshop();
            selectGameplay();

            AddStep("press F3", () => InputManager.Key(Key.F3));
            AddStep("press F3 again", () => InputManager.Key(Key.F3));
            waitReload();

            AddStep("place a box", () => editor.Place(typeof(BigBlackBox)));
            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddAssert("the draft holds it", () => editor.Session!.Draft?.AllElements().Count(e => RitsuInterfaceLayer.Read(e.element)?.Type == typeof(BigBlackBox)),
                () => Is.EqualTo(1));
        }

        [Test]
        public void ANewPlayerGetsFreshTools()
        {
            Drawable? firstTarget = null;

            openWorkshop();
            selectGameplay();

            AddStep("note the tools' zones", () => firstTarget = zone(RitsuInterfaceZone.RulesetHud));
            AddStep("place a box", () => editor.Place(typeof(BigBlackBox)));
            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));

            AddStep("change the map", () => Beatmap.Value = CreateWorkingBeatmap(new OsuRuleset().RulesetInfo));
            AddUntilStep("a new player", () => zones().Count() == 3 && !zones().Contains(firstTarget) && zones().All(z => z.ComponentsLoaded));
            AddUntilStep("the tools sit on the new zones", () => editor.ChildrenOfType<SkinBlueprintContainer>().SingleOrDefault()?.ChildrenOfType<SkinBlueprint>()
                                                                     .All(b => zones().Any(z => z.Components.Contains(b.Item))) == true);
            AddUntilStep("the box is still there", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("place another", () => editor.Place(typeof(BigBlackBox)));
            AddUntilStep("both in the draft", () => editor.Session!.Draft?.AllElements().Count(e => RitsuInterfaceLayer.Read(e.element)?.Type == typeof(BigBlackBox)),
                () => Is.EqualTo(2));
        }

        [Test]
        public void ChangingASettingIsAnUndoableEdit()
        {
            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            selectBox();
            AddUntilStep("its settings are shown", () => screen.GameplayPanel.Element.ChildrenOfType<SkinSettingsToolbox>().Any());
            AddStep("turn on the spinning text from the column", () =>
                screen.GameplayPanel.Element.ChildrenOfType<SettingsCheckbox>().First(c => c.LabelText.ToString() == "Spinning text").Current.Value = true);
            AddUntilStep("unsaved", () => editor.HasUnsavedChanges);
            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("the setting is back", () => box().TextSpin.Value, () => Is.False);
        }

        [Test]
        public void NudgingWithTheArrowsIsAnUndoableEdit()
        {
            Vector2 start = Vector2.Zero;

            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            selectBox();
            AddStep("note its position", () => start = box().Position);
            AddStep("press Right", () => InputManager.Key(Key.Right));
            AddAssert("it moved", () => box().Position, () => Is.Not.EqualTo(start));
            AddUntilStep("unsaved", () => editor.HasUnsavedChanges);
            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("back where it was", () => box().Position, () => Is.EqualTo(start));
        }

        [Test]
        public void NothingIsAddedToALockedLayer()
        {
            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("copy the box", () =>
            {
                editor.SelectedComponents.Clear();
                editor.SelectedComponents.Add(box());
                InputManager.Keys(PlatformAction.Copy);
                editor.SelectedComponents.Clear();
            });
            AddStep("lock the current layer", () => editor.Session!.SetLocked(editor.Session.CurrentLayer!, true));

            AddAssert("placing is refused", () => editor.Place(typeof(BigBlackBox)), () => Is.False);
            AddStep("paste", () => InputManager.Keys(PlatformAction.Paste));
            AddAssert("still one box", () => boxes().Count(), () => Is.EqualTo(1));
            AddAssert("nothing selected", () => editor.SelectedComponents, () => Is.Empty);
        }

        [Test]
        public void AnchorAndOriginAreSetFromTheColumn()
        {
            Vector2 before = Vector2.Zero;

            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            selectBox();
            AddUntilStep("anchor and origin shown", () => screen.GameplayPanel.Element.AnchorChoice.IsPresent && screen.GameplayPanel.Element.OriginChoice.IsPresent);
            AddStep("note where it is", () => before = box().ScreenSpaceDrawQuad.Centre);

            AddStep("click the top right of the anchor grid", () =>
            {
                InputManager.MoveMouseTo(screen.GameplayPanel.Element.AnchorChoice.CellFor(Anchor.TopRight));
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("anchored there, fixed", () => box().Anchor == Anchor.TopRight && box().UsesFixedAnchor);
            AddStep("click the bottom left of the origin grid", () =>
            {
                InputManager.MoveMouseTo(screen.GameplayPanel.Element.OriginChoice.CellFor(Anchor.BottomLeft));
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("origin set", () => box().Origin, () => Is.EqualTo(Anchor.BottomLeft));
            AddAssert("it did not move", () => Vector2.Distance(box().ScreenSpaceDrawQuad.Centre, before), () => Is.LessThan(1));
            AddUntilStep("unsaved", () => editor.HasUnsavedChanges);
            AddStep("undo twice", () =>
            {
                InputManager.Keys(PlatformAction.Undo);
                InputManager.Keys(PlatformAction.Undo);
            });
            AddUntilStep("back to the centre anchor", () => box().Anchor, () => Is.EqualTo(Anchor.Centre));
        }

        [Test]
        public void DraggingNearTheScreenEdgeSnapsToIt()
        {
            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            dragBoxLeftEdgeTo(4);
            AddAssert("a guide is shown while dragging", () => editor.ChildrenOfType<SkinBlueprintContainer>().Single().SnapGuides.Any());
            AddAssert("the screen and the playfield are outlined", () => editor.ChildrenOfType<SkinBlueprintContainer>().Single().ZoneOutlines.Count(), () => Is.EqualTo(2));
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));

            AddAssert("its left edge is on the screen's edge", () => box().ScreenSpaceDrawQuad.AABBFloat.Left - screenLeft(), () => Is.EqualTo(0).Within(0.5f));
            AddAssert("no guide left", () => editor.ChildrenOfType<SkinBlueprintContainer>().Single().SnapGuides.Any(), () => Is.False);
            AddAssert("no outline left", () => editor.ChildrenOfType<SkinBlueprintContainer>().Single().ZoneOutlines.Any(), () => Is.False);

            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("back in the middle", () => box().Position, () => Is.EqualTo(Vector2.Zero));
        }

        [Test]
        public void AltTurnsSnappingOff()
        {
            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("hold Alt", () => InputManager.PressKey(Key.AltLeft));
            dragBoxLeftEdgeTo(4);
            AddStep("release", () =>
            {
                InputManager.ReleaseButton(MouseButton.Left);
                InputManager.ReleaseKey(Key.AltLeft);
            });

            AddAssert("it stays where it was dropped", () => box().ScreenSpaceDrawQuad.AABBFloat.Left - screenLeft(), () => Is.EqualTo(4).Within(0.5f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ResizingNearTheScreenEdgeSnapsToIt(bool holdControl)
        {
            SkinSelectionScaleHandler handler = null!;

            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            selectBox();
            AddUntilStep("get the scale handler", () => (handler = editor.ChildrenOfType<SkinSelectionScaleHandler>().SingleOrDefault()!) != null);

            if (holdControl)
                AddStep("hold Control", () => InputManager.PressKey(Key.ControlLeft));

            AddStep("grow it until its right edge is 4 pixels from the screen's", () =>
            {
                var area = box().ScreenSpaceDrawQuad.AABBFloat;
                float scale = (screenRight() - 4 - area.Left) / area.Width;
                handler.Begin();
                handler.Update(new Vector2(scale), handler.ToLocalSpace(area.TopLeft));
            });

            if (holdControl)
            {
                AddAssert("it stays where it was resized to", () => screenRight() - box().ScreenSpaceDrawQuad.AABBFloat.Right, () => Is.EqualTo(4).Within(0.5f));
                AddAssert("no guide", () => editor.ChildrenOfType<SkinBlueprintContainer>().Single().SnapGuides.Any(), () => Is.False);
            }
            else
            {
                AddAssert("its right edge is on the screen's edge", () => screenRight() - box().ScreenSpaceDrawQuad.AABBFloat.Right, () => Is.EqualTo(0).Within(0.5f));
                AddAssert("a guide is shown", () => editor.ChildrenOfType<SkinBlueprintContainer>().Single().SnapGuides.Any());
            }

            AddStep("finish", () =>
            {
                handler.Commit();
                InputManager.ReleaseKey(Key.ControlLeft);
            });
            AddAssert("no guide left", () => editor.ChildrenOfType<SkinBlueprintContainer>().Single().SnapGuides.Any(), () => Is.False);
        }

        private float screenRight() => zone(RitsuInterfaceZone.RulesetHud).ScreenSpaceDrawQuad.AABBFloat.Right;

        private float screenLeft() => zone(RitsuInterfaceZone.RulesetHud).ScreenSpaceDrawQuad.AABBFloat.Left;

        // Drags the box so that its left edge ends <paramref name="gap"/> screen pixels right of the screen's edge, without releasing.
        private void dragBoxLeftEdgeTo(float gap)
        {
            Vector2 target = Vector2.Zero;

            AddStep("press on the box", () =>
            {
                var quad = box().ScreenSpaceDrawQuad;
                target = quad.Centre + new Vector2(screenLeft() + gap - quad.AABBFloat.Left, 0);
                InputManager.MoveMouseTo(quad.Centre);
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("drag halfway", () => InputManager.MoveMouseTo((box().ScreenSpaceDrawQuad.Centre + target) / 2));
            AddStep("drag near the edge", () => InputManager.MoveMouseTo(target));
        }

        [Test]
        public void FullPreviewFillsTheScreenAndEscapeReturns()
        {
            Quad before = default;

            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("note the preview's place", () => before = zone(RitsuInterfaceZone.RulesetHud).ScreenSpaceDrawQuad);

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddAssert("in full preview", () => screen.FullPreview.Value);
            AddUntilStep("gameplay fills the screen", () => Vector2.Distance(zone(RitsuInterfaceZone.RulesetHud).ScreenSpaceDrawQuad.Size, screen.ScreenSpaceDrawQuad.Size),
                () => Is.LessThan(1));
            AddUntilStep("the editing tools stay", () => editor.ChildrenOfType<SkinBlueprintContainer>().Any(b => b.Parent!.IsPresent));
            AddAssert("the box is still drawn", () => box().IsPresent);

            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddAssert("back from full preview", () => screen.FullPreview.Value, () => Is.False);
            AddAssert("the workshop is still open", () => screen.IsCurrentScreen());
            AddUntilStep("the preview is back in its place", () => Vector2.Distance(zone(RitsuInterfaceZone.RulesetHud).ScreenSpaceDrawQuad.TopLeft, before.TopLeft),
                () => Is.LessThan(1));
            AddUntilStep("the tools are back", () => editor.ChildrenOfType<SkinBlueprintContainer>().Any(b => b.Parent!.IsPresent));
        }

        [Test]
        public void ThePreviewIsLaidOutLikeTheFullScreen()
        {
            Vector2 inPreview = Vector2.Zero;

            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddAssert("the HUD is laid out at the screen's own size", () => Vector2.Distance(zone(RitsuInterfaceZone.RulesetHud).DrawSize, screen.DrawSize), () => Is.LessThan(1));
            AddStep("note where the box sits in the screen", () => inPreview = relativePlace());

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("gameplay fills the screen", () => Vector2.Distance(zone(RitsuInterfaceZone.RulesetHud).ScreenSpaceDrawQuad.Size, screen.ScreenSpaceDrawQuad.Size),
                () => Is.LessThan(1));
            AddAssert("the box sits at the same place", () => Vector2.Distance(relativePlace(), inPreview), () => Is.LessThan(0.002f));
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
        }

        // The box's top left corner, as a fraction of the screen zone.
        private Vector2 relativePlace()
        {
            var hud = zone(RitsuInterfaceZone.RulesetHud).ScreenSpaceDrawQuad.AABBFloat;
            var place = box().ScreenSpaceDrawQuad.AABBFloat;
            return new Vector2((place.Left - hud.Left) / hud.Width, (place.Top - hud.Top) / hud.Height);
        }

        [Test]
        public void ElementsCanBeEditedInFullPreview()
        {
            Vector2 start = Vector2.Zero;

            seedVersionWithBox();
            openWorkshop();
            selectGameplay();

            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddAssert("in full preview", () => screen.FullPreview.Value);
            selectBox();
            AddStep("note its position", () => start = box().Position);
            AddStep("press Right", () => InputManager.Key(Key.Right));
            AddAssert("it moved", () => box().Position, () => Is.Not.EqualTo(start));
            AddUntilStep("unsaved", () => editor.HasUnsavedChanges);
            AddStep("undo", () => InputManager.Keys(PlatformAction.Undo));
            AddUntilStep("back where it was", () => box().Position, () => Is.EqualTo(start));
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddAssert("back from full preview", () => screen.FullPreview.Value, () => Is.False);
        }

        [Test]
        public void FullPreviewWorksInRetouchCategories()
        {
            openWorkshop();
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddAssert("the library is shown", () => screen.ShowingGameplay.Value, () => Is.False);

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddAssert("in full preview", () => screen.FullPreview.Value);
            AddUntilStep("gameplay fills the screen", () => Vector2.Distance(screen.PreviewArea.ScreenSpaceDrawQuad.Size, screen.ScreenSpaceDrawQuad.Size), () => Is.LessThan(1));
            AddUntilStep("gameplay is shown", () => screen.PreviewArea.Alpha, () => Is.EqualTo(1));

            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddAssert("back from full preview", () => screen.FullPreview.Value, () => Is.False);
            AddUntilStep("the library is shown again", () => screen.Library.Alpha == 1 && screen.PreviewArea.Alpha == 0);
            AddAssert("the library is drawn above the preview", () => screen.Library.Parent, () => Is.SameAs(screen.PreviewArea.Parent));
            AddAssert("the preview is behind", () => screen.PreviewArea.Depth, () => Is.GreaterThan(screen.Library.Depth));
        }

        [Test]
        public void TheComponentLibraryOpensInFullPreview()
        {
            openWorkshop();
            selectGameplay();

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("in full preview", () => screen.FullPreview.Value);
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("the component library is shown", () => editor.ChildrenOfType<WorkshopComponentLibrary>().Any(l => l.IsPresent));
            AddAssert("still in full preview", () => screen.FullPreview.Value);
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("the library is hidden", () => editor.ShowLibrary.Value, () => Is.False);
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
        }

        [Test]
        public void TheRetouchLibraryOpensInFullPreview()
        {
            openWorkshop();
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddAssert("the library is shown", () => screen.ShowingGameplay.Value, () => Is.False);

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("gameplay is shown, not the library", () => screen.PreviewArea.Alpha == 1 && screen.Library.Alpha == 0);
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("the library fills the screen", () => screen.Library.Alpha == 1
                                                               && Vector2.Distance(screen.Library.ScreenSpaceDrawQuad.Size, screen.ScreenSpaceDrawQuad.Size) < 1);
            AddAssert("still in full preview", () => screen.FullPreview.Value);
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("gameplay again", () => screen.Library.Alpha == 0 && screen.PreviewArea.Alpha == 1);

            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("the library is back as it was", () => screen.Library.Alpha == 1 && screen.PreviewArea.Alpha == 0);
            AddAssert("in its place", () => screen.Library.Parent, () => Is.SameAs(screen.PreviewArea.Parent));
        }

        [Test]
        public void RetouchPreviewsShowTheInterfaceOnlyInFullPreview()
        {
            AddStep("seed a version with a screen box and a playfield box", () =>
            {
                var version = versionWithBox();
                version.Layers[0].Add(new SerialisedDrawableInfo { Type = typeof(BigBlackBox), Anchor = Anchor.Centre, Origin = Anchor.Centre, Position = new Vector2(80, 0) }, true);
                store.Save(version);
                store.ActiveID = version.ID;
            });
            openWorkshop();
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("the preview plays", () => screen.PreviewArea.PlaybackPlayer?.IsLoaded == true);
            AddWaitStep("let the zones load", 5);
            AddAssert("no interface element in the preview", () => screen.PreviewArea.ChildrenOfType<BigBlackBox>().Count(), () => Is.Zero);

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("both elements are shown in full preview", () => screen.PreviewArea.ChildrenOfType<BigBlackBox>().Count(b => b.IsPresent), () => Is.EqualTo(2));

            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("the preview plays again", () => screen.PreviewArea.PlaybackPlayer?.IsLoaded == true);
            AddWaitStep("let the zones load", 5);
            AddAssert("no interface element again", () => screen.PreviewArea.ChildrenOfType<BigBlackBox>().Count(), () => Is.Zero);
        }

        [Test]
        public void TheLibraryButtonShowsTheComponentLibraryOnGameplay()
        {
            openWorkshop();
            selectGameplay();

            AddAssert("the button is called Library", () => screen.LibraryButton.Text.ToString(), () => Is.EqualTo("Library"));
            AddUntilStep("it is enabled", () => screen.LibraryButton.Enabled.Value);
            AddAssert("it is off", () => screen.LibraryButton.OverlayState.Value, () => Is.EqualTo(Visibility.Hidden));
            AddStep("click it", () => screen.LibraryButton.TriggerClick());
            AddUntilStep("the component library is shown", () => editor.ShowLibrary.Value);
            AddUntilStep("it is on", () => screen.LibraryButton.OverlayState.Value, () => Is.EqualTo(Visibility.Visible));
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("the library is hidden", () => editor.ShowLibrary.Value, () => Is.False);
            AddUntilStep("it is off again", () => screen.LibraryButton.OverlayState.Value, () => Is.EqualTo(Visibility.Hidden));
        }

        [Test]
        public void FullPreviewHasNoButtons()
        {
            openWorkshop();
            selectGameplay();

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("in full preview", () => screen.FullPreview.Value);
            AddAssert("no button over the screen", () => screen.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() is "Back (Esc)" or "Library (Tab)"), () => Is.False);
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("back from full preview", () => screen.FullPreview.Value, () => Is.False);
        }

        [Test]
        public void UnsavedRetouchesAndInterfaceAskOnce()
        {
            openWorkshop();
            selectGameplay();

            AddStep("retouch the circles", () =>
            {
                var draft = screen.Draft.Value.Clone();
                draft.CircleScale = 1.5f;
                screen.Draft.Value = draft;
            });
            AddStep("place a box", () => editor.Place(typeof(BigBlackBox)));
            AddUntilStep("unsaved", () => screen.HasUnsavedChanges.Value);

            AddStep("exit", () => screen.Exit());
            AddUntilStep("one dialog asks about both", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog dialog
                                                             && dialog.BodyText.ToString().Contains("retouches") && dialog.BodyText.ToString().Contains("interface"));

            AddStep("save", () => DialogOverlay.CurrentDialog!.PerformAction<PopupDialogOkButton>());
            AddUntilStep("the workshop exits", () => !screen.IsCurrentScreen());
            AddAssert("no second dialog", () => DialogOverlay.CurrentDialog, () => Is.Null);
            AddAssert("the interface was saved", () => store.Versions.Count, () => Is.EqualTo(1));
            AddAssert("the retouches were saved", () => skins.RetouchStore.Load(screen.EditedSkin.Value.ID).CircleScale, () => Is.EqualTo(1.5f));
            AddStep("clear the saved retouches", () => skins.RetouchStore.Save(screen.EditedSkin.Value.ID, new Skinning.Retouches.SkinRetouches()));
        }

        [Test]
        public void LockedElementsAreNeverSelected()
        {
            string locked = null!;

            AddStep("seed a locked layer under an open one, a box in each", () =>
            {
                var version = versionWithBox();
                version.Layers[0].Locked = true;
                locked = version.Layers[0].ID;

                var front = new RitsuInterfaceLayer { Name = "Front" };
                front.Add(new SerialisedDrawableInfo { Type = typeof(BigBlackBox), Anchor = Anchor.Centre, Origin = Anchor.Centre, Position = new Vector2(80, 0) }, false);
                version.Layers.Add(front);

                store.Save(version);
                store.ActiveID = version.ID;
            });

            openWorkshop();
            selectGameplay();

            AddUntilStep("both boxes are shown", () => boxes().Count(), () => Is.EqualTo(2));

            AddStep("select all", () =>
            {
                InputManager.MoveMouseTo(editor);
                InputManager.PressKey(Key.ControlLeft);
                InputManager.Key(Key.A);
                InputManager.ReleaseKey(Key.ControlLeft);
            });
            AddAssert("only the open box is selected", () => editor.SelectedComponents.Cast<Drawable>().Select(RitsuInterfaceLayouts.LayerOf),
                () => Is.EquivalentTo(new[] { editor.Session!.Draft!.Layers[1].ID }));

            AddStep("clear", () => editor.SelectedComponents.Clear());
            AddStep("drag a box over both boxes", () =>
            {
                var centre = editor.ScreenSpaceDrawQuad.Centre;
                var size = editor.ScreenSpaceDrawQuad.Size;
                InputManager.MoveMouseTo(centre - new Vector2(size.X * 0.45f, size.Y * 0.4f));
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("move", () => InputManager.MoveMouseTo(editor.ScreenSpaceDrawQuad.Centre + new Vector2(editor.ScreenSpaceDrawQuad.Size.X * 0.45f, editor.ScreenSpaceDrawQuad.Size.Y * 0.4f)));
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
            AddAssert("the open box is selected", () => editor.SelectedComponents.Count, () => Is.EqualTo(1));
            AddAssert("the locked box is not", () => editor.SelectedComponents.Cast<Drawable>().Any(d => RitsuInterfaceLayouts.LayerOf(d) == locked), () => Is.False);
        }

        private static RitsuInterfaceVersion versionWithBox()
        {
            var version = new RitsuInterfaceVersion { Name = "Boxed" };
            var layer = new RitsuInterfaceLayer { Name = "Back" };
            layer.Add(new SerialisedDrawableInfo { Type = typeof(BigBlackBox), Anchor = Anchor.Centre, Origin = Anchor.Centre }, false);
            version.Layers.Add(layer);
            return version;
        }

        private void seedVersionWithBox() => AddStep("seed a version with a box", () =>
        {
            var version = versionWithBox();
            store.Save(version);
            store.ActiveID = version.ID;
        });

        private void openGameplayWithBox()
        {
            seedVersionWithBox();
            openWorkshop();
            selectGameplay();
            AddUntilStep("the box is shown", () => boxes().Count(), () => Is.EqualTo(1));
            AddUntilStep("the box has its blueprint", () => editor.ChildrenOfType<SkinBlueprint>().Any(b => b.Item is BigBlackBox));
        }

        [Test]
        public void PickingAComponentPlacesItInTheCurrentLayer()
        {
            string layer = null!;

            openWorkshop();
            selectGameplay();

            AddStep("add a layer and make it current", () =>
            {
                layer = editor.Session!.AddLayer().ID;
                editor.Session.SetCurrentLayer(layer);
            });
            waitReload();

            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddStep("show the Other tab", () => editor.LibraryTab.Value = WorkshopInterfaceTab.Other);
            AddUntilStep("the library is shown", () => library()?.Tiles.Any(t => t.ComponentType == typeof(BigBlackBox)) == true);

            AddStep("click the box tile", () =>
            {
                InputManager.MoveMouseTo(library()!.Tiles.First(t => t.ComponentType == typeof(BigBlackBox)));
                InputManager.Click(MouseButton.Left);
            });

            AddUntilStep("back to the preview", () => library(), () => Is.Null);
            AddAssert("library toggle off", () => editor.ShowLibrary.Value, () => Is.False);
            AddUntilStep("a box on the screen", () => zone(RitsuInterfaceZone.RulesetHud).Components.OfType<BigBlackBox>().Count(), () => Is.EqualTo(1));
            AddAssert("it is selected", () => editor.SelectedComponents.SingleOrDefault(), () => Is.SameAs(box()));
            AddAssert("saved in the current layer", () =>
            {
                editor.Session!.Capture();
                return editor.Session.Draft!.Layers.Single(l => l.ID == layer).Readable().Count(e => e.info.Type == typeof(BigBlackBox));
            }, () => Is.EqualTo(1));
        }

        private WorkshopComponentLibrary? library() => editor.ChildrenOfType<WorkshopComponentLibrary>().SingleOrDefault(l => l.IsPresent);

        [Test]
        public void LibraryHasOneTabPerKind()
        {
            openWorkshop();
            selectGameplay();
            AddStep("press Tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("the library is shown", () => library() != null);
            AddAssert("one tab per kind", () => library()!.TabTitles,
                () => Is.EqualTo(new[] { "Health", "Score", "Combo", "Accuracy", "Rank", "Keys", "Progress", "Other" }));
        }

        [Test]
        public void PickingASkinsHealthBarPlacesAPiece()
        {
            string name = $"Piece source {Guid.NewGuid():N}";
            Live<SkinInfo> source = null!;
            string[] hashes = null!;

            AddStep("import a legacy skin", () =>
            {
                source = importHealthSkin(name);
                hashes = fileHashes(source);
            });
            openWorkshop();
            selectGameplay();
            AddStep("open the library on Health", () =>
            {
                editor.LibraryTab.Value = WorkshopInterfaceTab.Health;
                InputManager.Key(Key.Tab);
            });
            AddUntilStep("the skin's tile is listed", () => library()?.Tiles.Any(t => t.Entry is LegacyEntry legacy && legacy.Skin.Skin.ID == source.ID) == true);
            AddStep("pick it", () => library()!.Tiles.First(t => t.Entry is LegacyEntry legacy && legacy.Skin.Skin.ID == source.ID).TriggerClick());

            AddUntilStep("a piece from the skin is on the screen", () => hudPieces().Any(p => p.DisplayName.Contains(name, StringComparison.Ordinal)));
            AddAssert("its files are in the interface storage", () => pieces.FilesOf(hudPieces().Single().PieceID.Value)?.Get("scorebar-bg.png"), () => Is.Not.Null);
            AddAssert("it keeps the skin's version", () => System.Text.Encoding.UTF8.GetString(pieces.FilesOf(hudPieces().Single().PieceID.Value)!.Get("skin.ini")),
                () => Does.Contain("Version: latest"));
            AddAssert("the skin's files are unchanged", () => fileHashes(source), () => Is.EqualTo(hashes));
        }

        [Test]
        public void PickingAGenericTileWorksAsBefore()
        {
            int before = 0;

            openWorkshop();
            selectGameplay();
            AddStep("count health displays", () => before = zone(RitsuInterfaceZone.RulesetHud).Components.OfType<ArgonHealthDisplay>().Count());
            AddStep("open the library on Health", () =>
            {
                editor.LibraryTab.Value = WorkshopInterfaceTab.Health;
                InputManager.Key(Key.Tab);
            });
            AddUntilStep("the generic tile is listed", () => library()?.Tiles.Any(genericArgonHealth) == true);
            AddAssert("its name says the active skin draws it", () => library()!.Tiles.First(genericArgonHealth).Entry.Name, () => Is.EqualTo("ArgonHealthDisplay (active skin)"));
            AddStep("pick it", () => library()!.Tiles.First(genericArgonHealth).TriggerClick());
            AddUntilStep("one more health display", () => zone(RitsuInterfaceZone.RulesetHud).Components.OfType<ArgonHealthDisplay>().Count(), () => Is.EqualTo(before + 1));
            AddAssert("it is at the centre", () => editor.SelectedComponents.OfType<ArgonHealthDisplay>().Single().Anchor, () => Is.EqualTo(Anchor.Centre));
        }

        [Test]
        public void SelectedElementsTileIsMarked()
        {
            string name = $"Marked source {Guid.NewGuid():N}";
            Live<SkinInfo> source = null!;

            AddStep("import a legacy skin", () => source = importHealthSkin(name));
            openWorkshop();
            selectGameplay();
            AddStep("place its health bar", () => editor.Place(legacyHealth(source)));
            AddUntilStep("the piece is selected", () => editor.SelectedComponents.SingleOrDefault() is RitsuSkinPiece);
            AddStep("open the library on Health", () =>
            {
                editor.LibraryTab.Value = WorkshopInterfaceTab.Health;
                InputManager.Key(Key.Tab);
            });
            AddUntilStep("the library is listed", () => library()?.Listed == true);
            AddUntilStep("only that skin's tile is marked", () => library()!.Tiles.Where(t => t.Marked).Select(t => (t.Entry as LegacyEntry)?.Skin.Skin.ID),
                () => Is.EqualTo(new Guid?[] { source.ID }));
        }

        [Test]
        public void LockedLayerRefusesPieces()
        {
            string name = $"Locked source {Guid.NewGuid():N}";
            Live<SkinInfo> source = null!;

            AddStep("import a legacy skin", () => source = importHealthSkin(name));
            openWorkshop();
            selectGameplay();
            AddStep("lock the current layer", () => editor.Session!.SetLocked(editor.Session.CurrentLayer!, true));
            AddAssert("placing its health bar is refused", () => editor.Place(legacyHealth(source)), () => Is.False);
            AddAssert("no piece added", () => hudPieces(), () => Is.Empty);
        }

        [Test]
        public void AHealthBarWithoutItsBackgroundCopiesTheOneItIsDrawnWith()
        {
            Live<SkinInfo> source = null!;

            AddStep("import a skin with only a health colour", () => source = importHealthSkin($"Colour only {Guid.NewGuid():N}", "scorebar-colour.png"));
            AddAssert("its piece has a background", () => WorkshopGameplayEditor.ReadPiece(legacyHealth(source), skins, storage).Files.Keys,
                () => Has.Some.StartsWith("scorebar-bg"));
        }

        private static bool genericArgonHealth(WorkshopComponentLibrary.EntryTile tile) => tile.Entry is GenericEntry { Component: var type } && type == typeof(ArgonHealthDisplay);

        private RitsuSkinPiece[] hudPieces() => zone(RitsuInterfaceZone.RulesetHud).Components.OfType<RitsuSkinPiece>().ToArray();

        private LegacyEntry legacyHealth(Live<SkinInfo> skin) => WorkshopInterfaceCatalogue.EntriesFor(WorkshopInterfaceTab.Health, Array.Empty<Type>(), skins)
                                                                                           .OfType<LegacyEntry>().Single(e => e.Skin.Skin.ID == skin.ID);

        private static string[] fileHashes(Live<SkinInfo> skin) => skin.PerformRead(s => s.Files.Select(f => $"{f.Filename}:{f.File.Hash}").OrderBy(f => f).ToArray());

        private Live<SkinInfo> importHealthSkin(string name, string image = "scorebar-bg.png")
        {
            using var stream = new MemoryStream();

            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                using (var ini = new StreamWriter(zip.CreateEntry("skin.ini").Open()))
                    ini.Write($"[General]\nName: {name}\nAuthor: Ritsu tests\nVersion: latest\n");

                using var entry = zip.CreateEntry(image).Open();
                using var picture = new Image<Rgba32>(16, 16, new Rgba32(200, 80, 120, 255));
                picture.SaveAsPng(entry);
            }

            stream.Seek(0, SeekOrigin.Begin);
            return skins.Import(new ImportTask(stream, $"{name}.osk")).GetResultSafely()!;
        }

        [Test]
        public void ThePreviewHasTheShapeOfTheScreen()
        {
            openWorkshop();
            selectGameplay();

            AddAssert("the HUD is laid out with the screen's aspect ratio", () =>
            {
                var hud = zone(RitsuInterfaceZone.RulesetHud).ScreenSpaceDrawQuad;
                return hud.Width / hud.Height;
            }, () => Is.EqualTo(screen.DrawWidth / screen.DrawHeight).Within(0.01f));
            AddAssert("elements past the screen's edge stay visible", () => editor.Preview.Masking, () => Is.False);
            AddAssert("the edge is marked", () => editor.ScreenEdge.Alpha, () => Is.GreaterThan(0));
        }

        [Test]
        public void NewLayersGetTheirOwnNames()
        {
            openWorkshop();
            selectGameplay();

            AddStep("add two layers, rename the first new one", () =>
            {
                var added = editor.Session!.AddLayer()!;
                editor.Session.RenameLayer(added.ID, "Layer 3");
                editor.Session.AddLayer();
            });
            AddAssert("three distinct names", () => editor.Session!.Draft!.Layers.Select(l => l.Name).Distinct().Count(), () => Is.EqualTo(3));
        }

        private void selectBox() => AddStep("select the box", () =>
        {
            editor.SelectedComponents.Clear();
            editor.SelectedComponents.Add(box());
        });

        private void waitReload() => AddUntilStep("zones rebuilt", () => editor.Session?.ReloadPending == false && zones().All(z => z.ComponentsLoaded));

        private IEnumerable<SkinnableContainer> zones() => editor.Preview.ChildrenOfType<SkinnableContainer>().Where(c => RitsuInterfaceZones.For(c.Lookup) != null);

        private SkinnableContainer zone(RitsuInterfaceZone zone) => zones().Single(c => RitsuInterfaceZones.For(c.Lookup) == zone);

        private IEnumerable<BigBlackBox> boxes() => zones().SelectMany(z => z.Components).OfType<BigBlackBox>();

        private BigBlackBox box() => boxes().Single();

        private WorkshopInterfaceVersionRow row(string name) => screen.GameplayPanel.Versions.Rows.Single(r => r.Set.Name == name);

        private static osu.Framework.Graphics.UserInterface.MenuItem menuItem(WorkshopInterfaceVersionRow row, string text)
            => row.ContextMenuItems!.Single(i => i.Text.Value.ToString() == text);

        private void openWorkshop()
        {
            AddStep("set an osu! map", () =>
            {
                Ruleset.Value = new OsuRuleset().RulesetInfo;
                Beatmap.Value = CreateWorkingBeatmap(new OsuRuleset().RulesetInfo);
                MusicController.Play(requestedByUser: true);
            });
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("wait for workshop", () => screen.IsCurrentScreen() && screen.IsLoaded);
        }

        private void selectGameplay()
        {
            AddStep("select Gameplay", () => screen.SelectedCategory.Value = WorkshopCategory.Gameplay);
            AddUntilStep("the editor is ready", () => screen.GameplayEditor?.Session != null && zones().Count() == 3
                                                      && zones().All(z => z.ComponentsLoaded) && !editor.Session!.ReloadPending);
        }
    }
}
