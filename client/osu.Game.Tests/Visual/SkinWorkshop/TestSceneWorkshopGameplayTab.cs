// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Rulesets.Osu;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneWorkshopGameplayTab : ScreenTestScene
    {
        [Resolved]
        private RitsuInterfaceStore store { get; set; } = null!;

        [Resolved]
        private RitsuInterfaceLayouts layouts { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private SkinWorkshopScreen screen = null!;

        private WorkshopGameplayTab tab => screen.GameplayTab;

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("clear interfaces", () =>
            {
                foreach (var version in store.Versions.ToList())
                    store.Delete(version.ID);
                store.ActiveID = null;
                layouts.Draft = null;
            });
        }

        public override void TearDownSteps()
        {
            AddStep("drop unsaved changes", () =>
            {
                if (screen?.IsCurrentScreen() == true)
                {
                    screen.Draft.Value = skins.RetouchStore.Load(screen.EditedSkin.Value.ID);
                    screen.GameplayTab.Discard();
                }

                DialogOverlay.CurrentDialog?.Hide();
            });

            base.TearDownSteps();
        }

        [Test]
        public void GameplayTabShowsTheEditorOnTheHud()
        {
            openGameplayTab();

            AddAssert("three gameplay zones in the preview", () => gameplayZones().Count(), () => Is.EqualTo(3));
            AddAssert("the editor edits an interface", () => tab.Editor?.InterfaceSession, () => Is.Not.Null);
            AddUntilStep("the editor has blueprints", () => tab.Editor!.ChildrenOfType<SkinBlueprintContainer>().Any());
            AddAssert("no scene library", () => !tab.Editor!.ChildrenOfType<SkinEditorSceneLibrary>().Any());
        }

        [Test]
        public void NewVersionCopiesWhatIsShown()
        {
            openGameplayTab();

            AddStep("press New version", () => tab.Versions.NewVersionButton.TriggerClick());

            AddUntilStep("one version", () => store.Versions.Count, () => Is.EqualTo(1));
            AddAssert("it is active", () => store.ActiveID, () => Is.EqualTo(store.Versions[0].ID));
            AddAssert("it holds the shared HUD", () => store.Versions[0].Zones[RitsuInterfaceZone.SharedHud].Sum(l => l.Elements.Count),
                () => Is.EqualTo(zone(RitsuInterfaceZone.SharedHud).Components.Count));
            AddUntilStep("the list shows it active", () => tab.Versions.Rows.Single().IsActive);
        }

        [Test]
        public void ClickActivatesAVersion()
        {
            RitsuInterfaceVersion first = null!, second = null!;

            AddStep("seed two versions", () =>
            {
                store.Save(first = new RitsuInterfaceVersion { Name = "First" });
                store.Save(second = new RitsuInterfaceVersion { Name = "Second" });
                store.ActiveID = first.ID;
            });

            openGameplayTab();

            AddStep("click Second", () =>
            {
                InputManager.MoveMouseTo(row("Second"));
                InputManager.Click(MouseButton.Left);
            });

            AddUntilStep("Second is active", () => store.ActiveID, () => Is.EqualTo(second.ID));
            AddUntilStep("the editor edits Second", () => tab.Editor?.InterfaceSession?.Draft?.ID, () => Is.EqualTo(second.ID));
            AddAssert("the list marks Second", () => row("Second").IsActive && !row("First").IsActive);
        }

        [Test]
        public void DeleteAsksFirst()
        {
            AddStep("seed two versions", () =>
            {
                store.Save(new RitsuInterfaceVersion { Name = "First" });
                store.Save(new RitsuInterfaceVersion { Name = "Second" });
                store.ActiveID = store.Versions[0].ID;
            });

            openGameplayTab();

            AddStep("delete Second", () => menuItem(row("Second"), "Delete").Action.Value!.Invoke());
            AddUntilStep("a dialog asks", () => DialogOverlay.CurrentDialog is WorkshopDeleteVersionDialog);
            AddAssert("Second kept until confirmed", () => store.Versions.Any(v => v.Name == "Second"));

            AddStep("confirm", () => DialogOverlay.CurrentDialog!.PerformAction<PopupDialogDangerousButton>());
            AddUntilStep("Second deleted", () => store.Versions.Select(v => v.Name), () => Is.EqualTo(new[] { "First" }));
            AddUntilStep("the list follows", () => tab.Versions.Rows.Select(r => r.Version.Name), () => Is.EqualTo(new[] { "First" }));
        }

        [Test]
        public void DuplicateAddsACopy()
        {
            AddStep("seed a version", () =>
            {
                var version = new RitsuInterfaceVersion { Name = "Mine" };
                version.Zones[RitsuInterfaceZone.SharedHud] = new List<RitsuInterfaceLayer> { new RitsuInterfaceLayer { Name = "Back" } };
                store.Save(version);
                store.ActiveID = version.ID;
            });

            openGameplayTab();

            AddStep("duplicate Mine", () => menuItem(row("Mine"), "Duplicate").Action.Value!.Invoke());
            AddUntilStep("two versions", () => store.Versions.Count, () => Is.EqualTo(2));
            AddAssert("the copy has the layers", () => store.Versions.Single(v => v.Name != "Mine").Zones[RitsuInterfaceZone.SharedHud].Single().Name,
                () => Is.EqualTo("Back"));
            AddAssert("the copy is named after it", () => store.Versions.Any(v => v.Name == "Mine (copy)"));
            AddUntilStep("the list shows both", () => tab.Versions.Rows.Count(), () => Is.EqualTo(2));
        }

        [Test]
        public void SwitchingVersionWithUnsavedChangesAsks()
        {
            RitsuInterfaceVersion first = null!, second = null!;

            AddStep("seed two versions", () =>
            {
                store.Save(first = new RitsuInterfaceVersion { Name = "First" });
                store.Save(second = new RitsuInterfaceVersion { Name = "Second" });
                store.ActiveID = first.ID;
            });

            openGameplayTab();

            AddStep("edit", () => tab.Editor!.InterfaceSession!.MarkEdited());
            AddAssert("unsaved changes", () => tab.HasUnsavedChanges);

            AddStep("click Second", () =>
            {
                InputManager.MoveMouseTo(row("Second"));
                InputManager.Click(MouseButton.Left);
            });

            AddUntilStep("a dialog asks", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog);
            AddAssert("First still active", () => store.ActiveID, () => Is.EqualTo(first.ID));

            AddStep("discard", () => DialogOverlay.CurrentDialog!.PerformAction<PopupDialogDangerousButton>());
            AddUntilStep("Second is active", () => store.ActiveID, () => Is.EqualTo(second.ID));
            AddUntilStep("no unsaved changes", () => tab.Editor?.InterfaceSession != null && !tab.HasUnsavedChanges);
        }

        [Test]
        public void LeavingTheTabWithUnsavedChangesAsks()
        {
            openGameplayTab();

            AddStep("edit", () => tab.Editor!.InterfaceSession!.MarkEdited());
            AddStep("switch to Retouches", () => screen.Tab.Value = WorkshopTab.Retouches);

            AddUntilStep("a dialog asks", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog);
            AddAssert("still on Gameplay", () => screen.Tab.Value, () => Is.EqualTo(WorkshopTab.Gameplay));

            AddStep("save", () => DialogOverlay.CurrentDialog!.PerformAction<PopupDialogOkButton>());
            AddUntilStep("on Retouches", () => screen.Tab.Value, () => Is.EqualTo(WorkshopTab.Retouches));
            AddAssert("a version was saved", () => store.Versions.Count, () => Is.EqualTo(1));
        }

        private IEnumerable<SkinnableContainer> gameplayZones() => tab.Preview.ChildrenOfType<SkinnableContainer>().Where(c => RitsuInterfaceZones.For(c.Lookup) != null);

        private SkinnableContainer zone(RitsuInterfaceZone zone) => gameplayZones().Single(c => RitsuInterfaceZones.For(c.Lookup) == zone);

        private WorkshopInterfaceVersionRow row(string name) => tab.Versions.Rows.Single(r => r.Version.Name == name);

        private static osu.Framework.Graphics.UserInterface.MenuItem menuItem(WorkshopInterfaceVersionRow row, string text)
            => row.ContextMenuItems!.Single(i => i.Text.Value.ToString() == text);

        private void openGameplayTab()
        {
            AddStep("set an osu! map", () =>
            {
                Ruleset.Value = new OsuRuleset().RulesetInfo;
                Beatmap.Value = CreateWorkingBeatmap(new OsuRuleset().RulesetInfo);
                MusicController.Play(requestedByUser: true);
            });
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("wait for workshop", () => screen.IsCurrentScreen() && screen.IsLoaded);
            AddStep("show Gameplay", () => screen.Tab.Value = WorkshopTab.Gameplay);
            AddUntilStep("the editor is ready", () => tab.Editor?.InterfaceSession != null && gameplayZones().Count() == 3
                                                      && gameplayZones().All(z => z.ComponentsLoaded));
        }
    }
}
