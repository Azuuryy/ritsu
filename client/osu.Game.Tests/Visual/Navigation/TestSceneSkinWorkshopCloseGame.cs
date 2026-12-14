// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Overlays;
using osu.Game.Screens.Menu;
using osu.Game.Screens.SkinWorkshop;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Navigation
{
    /// <summary>Ritsu: closing the game (Alt+F4) from the Skin Workshop with unsaved changes.</summary>
    public partial class TestSceneSkinWorkshopCloseGame : OsuGameTestScene
    {
        [Test]
        public void FullPreviewHidesTheGameBarsAndEscapeReturns()
        {
            SkinWorkshopScreen workshop = null!;

            AddUntilStep("wait for main menu", () => Game.ScreenStack.CurrentScreen is MainMenu);
            PushAndConfirm(() => workshop = new SkinWorkshopScreen());
            AddStep("select Gameplay", () => workshop.SelectedCategory.Value = WorkshopCategory.Gameplay);
            AddUntilStep("the Gameplay category is shown", () => workshop.GameplayEditor?.IsLoaded == true);

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("the toolbar hides", () => Game.Toolbar.State.Value, () => Is.EqualTo(Visibility.Hidden));

            AddStep("press Escape", () => InputManager.Key(Key.Escape));
            AddAssert("back from full preview", () => workshop.FullPreview.Value, () => Is.False);
            AddAssert("the workshop is still open", () => workshop.IsCurrentScreen());
            AddUntilStep("the toolbar is back", () => Game.Toolbar.State.Value, () => Is.EqualTo(Visibility.Visible));
        }

        [Test]
        public void ThePreviewHasTheShapeOfTheScreenGameplayPlaysOn()
        {
            SkinWorkshopScreen workshop = null!;

            AddUntilStep("wait for main menu", () => Game.ScreenStack.CurrentScreen is MainMenu);
            PushAndConfirm(() => workshop = new SkinWorkshopScreen());
            AddStep("select Gameplay", () => workshop.SelectedCategory.Value = WorkshopCategory.Gameplay);
            AddUntilStep("the Gameplay category is shown", () => workshop.GameplayEditor?.IsLoaded == true);
            AddAssert("the toolbar is shown", () => Game.Toolbar.State.Value, () => Is.EqualTo(Visibility.Visible));

            // Gameplay hides the toolbar, so it plays on the whole window, not on the area below the bar.
            AddUntilStep("the preview has the window's shape", () => workshop.GameplayEditor!.ScreenAspect, () => Is.EqualTo(Game.DrawWidth / Game.DrawHeight).Within(0.01f));

            AddStep("press F4", () => InputManager.Key(Key.F4));
            AddUntilStep("the toolbar hides", () => Game.Toolbar.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddUntilStep("the full preview keeps that shape", () => workshop.GameplayEditor!.ScreenAspect, () => Is.EqualTo(Game.DrawWidth / Game.DrawHeight).Within(0.01f));
            AddStep("press Escape", () => InputManager.Key(Key.Escape));
        }

        [Test]
        public void ClosingTheGameWithUnsavedRetouchesAsks()
        {
            MainMenu mainMenu = null!;
            SkinWorkshopScreen workshop = null!;

            AddUntilStep("get main menu", () => (mainMenu = (Game.ScreenStack.CurrentScreen as MainMenu)!) != null);
            PushAndConfirm(() => workshop = new SkinWorkshopScreen());
            AddUntilStep("workshop loaded", () => workshop.IsLoaded);

            AddStep("retouch the circles", () =>
            {
                var draft = workshop.Draft.Value.Clone();
                draft.CircleScale = 1.5f;
                workshop.Draft.Value = draft;
            });
            AddUntilStep("unsaved", () => workshop.HasUnsavedChanges.Value);

            // Follows the Alt+F4 code path: the game makes the menu current, exiting every screen above it.
            AddStep("close the game", () => mainMenu.MakeCurrent());

            AddUntilStep("the unsaved dialog asks", () => Game.ChildrenOfType<DialogOverlay>().SingleOrDefault()?.CurrentDialog is WorkshopUnsavedChangesDialog);
            AddAssert("the workshop is still open", () => workshop.IsCurrentScreen());

            AddStep("discard", () => Game.ChildrenOfType<DialogOverlay>().Single().CurrentDialog!.PerformAction<osu.Game.Overlays.Dialog.PopupDialogDangerousButton>());
            AddUntilStep("the workshop exits", () => !workshop.IsCurrentScreen());
        }
    }
}
