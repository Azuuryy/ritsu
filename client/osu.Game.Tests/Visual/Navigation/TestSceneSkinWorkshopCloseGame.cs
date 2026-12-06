// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Overlays;
using osu.Game.Screens.Menu;
using osu.Game.Screens.SkinWorkshop;

namespace osu.Game.Tests.Visual.Navigation
{
    /// <summary>Ritsu: closing the game (Alt+F4) from the Skin Workshop with unsaved changes.</summary>
    public partial class TestSceneSkinWorkshopCloseGame : OsuGameTestScene
    {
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
