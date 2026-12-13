// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Overlays.Toolbar;
using osu.Game.Overlays.ToriiBriefing;
using osu.Game.Screens;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Select;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRitsuTopBar : OsuGameTestScene
    {
        [Test]
        public void LazerSongSelectKeepsTheBar()
        {
            openSongSelect(stable: false);

            AddUntilStep("bar shown", () => Game.Toolbar.State.Value == Visibility.Visible);
            AddAssert("bar not removed", () => !Game.Toolbar.RemovedByInterface);
            AddUntilStep("screen starts under the bar", () => Game.ScreenStack.BackgroundTopExtension == Toolbar.HEIGHT);
        }

        [Test]
        public void StableSongSelectHasNoBar()
        {
            openSongSelect(stable: true);

            AddUntilStep("bar removed", () => Game.Toolbar.RemovedByInterface);
            AddUntilStep("no top margin", () => Game.ScreenStack.BackgroundTopExtension == 0);
        }

        [Test]
        public void BarReturnsOnLeaving()
        {
            openSongSelect(stable: true);
            AddUntilStep("bar removed", () => Game.Toolbar.RemovedByInterface);

            AddStep("exit to the menu", () => Game.ScreenStack.Exit());
            AddUntilStep("bar back", () => !Game.Toolbar.RemovedByInterface && Game.Toolbar.State.Value == Visibility.Visible);
            AddUntilStep("screen under the bar again", () => Game.ScreenStack.BackgroundTopExtension == Toolbar.HEIGHT);
        }

        [Test]
        public void BarReturnsWhenAnotherScreenLeads()
        {
            openSongSelect(stable: true);
            AddUntilStep("bar removed", () => Game.Toolbar.RemovedByInterface);

            AddStep("push another screen", () => Game.ScreenStack.Push(new PlainScreen()));
            AddUntilStep("bar back", () => !Game.Toolbar.RemovedByInterface && Game.Toolbar.State.Value == Visibility.Visible);
            AddUntilStep("screen under the bar again", () => Game.ScreenStack.BackgroundTopExtension == Toolbar.HEIGHT);

            AddStep("exit the screen", () => Game.ScreenStack.Exit());
            AddUntilStep("bar removed again on song select", () => Game.Toolbar.RemovedByInterface);
        }

        [Test]
        public void HotkeysWorkWithTheBar()
        {
            openSongSelect(stable: false);
            AddUntilStep("bar shown", () => Game.Toolbar.State.Value == Visibility.Visible);
            dismissPopups();

            AddStep("press ctrl+O", () => pressControl(Key.O));
            AddUntilStep("settings open", () => Game.Settings.State.Value == Visibility.Visible);
            AddUntilStep("settings sections loaded", settingsSectionsLoaded);
        }

        [Test]
        public void HotkeysWorkWithoutTheBar()
        {
            openSongSelect(stable: true);
            AddUntilStep("bar removed", () => Game.Toolbar.RemovedByInterface);
            dismissPopups();

            AddStep("press ctrl+O", () => pressControl(Key.O));
            AddUntilStep("settings open", () => Game.Settings.State.Value == Visibility.Visible);
            AddUntilStep("settings sections loaded", settingsSectionsLoaded);
            AddStep("close settings", () => Game.Settings.Hide());
            AddUntilStep("settings closed", () => Game.Settings.State.Value == Visibility.Hidden);

            AddStep("press ctrl+T", () => pressControl(Key.T));
            AddAssert("bar still removed", () => Game.Toolbar.RemovedByInterface);
            AddAssert("ctrl+T does not show the bar", () => Game.Toolbar.State.Value == Visibility.Hidden);

            AddStep("leave song select", () => Game.ScreenStack.Exit());
            AddUntilStep("back on the menu", () => Game.ScreenStack.CurrentScreen is MainMenu);
        }

        [Test]
        public void ClickInTheBarStripReachesTheScreen()
        {
            SoloSongSelect select = null!;

            openSongSelect(stable: true);
            AddStep("grab song select", () => select = (SoloSongSelect)Game.ScreenStack.CurrentScreen);
            AddUntilStep("bar removed", () => Game.Toolbar.RemovedByInterface);

            AddStep("click in the old bar strip", () =>
            {
                InputManager.MoveMouseTo(new Vector2(Game.DrawWidth / 2, 20));
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("the bar receives nothing", () => !InputManager.HoveredDrawables.Any(d => isWithin(d, Game.Toolbar)));
            AddAssert("the click reaches the screen", () => Game.ScreenStack.CurrentScreen == select && Game.Settings.State.Value == Visibility.Hidden);
        }

        [Test]
        public void ModSelectDoesNotBringTheBarBack()
        {
            openSongSelect(stable: true);
            AddUntilStep("bar removed", () => Game.Toolbar.RemovedByInterface);

            AddStep("open mod select", () => Game.ChildrenOfType<ScreenFooter>().Single().TriggerFooterButton(0));
            AddUntilStep("footer overlay open", () => Game.ChildrenOfType<ScreenFooter>().Single().HasActiveOverlay);
            AddAssert("bar still removed", () => Game.Toolbar.RemovedByInterface);
            AddAssert("still no top margin", () => Game.ScreenStack.BackgroundTopExtension == 0);
        }

        [Test]
        public void AddedLazerBarShows()
        {
            RitsuMainComponent frame = null!;

            openSongSelect(stable: true);
            AddUntilStep("bar removed", () => Game.Toolbar.RemovedByInterface);

            // A frame on the top bar in the Lazer version, as a saved interface would hold it.
            AddStep("add a Lazer top bar frame", () => ((SoloSongSelect)Game.ScreenStack.CurrentScreen).ChildrenOfType<SkinnableContainer>().First().Add(frame = RitsuMainComponent.For(RitsuSongSelectComponents.TOP_BAR, RitsuComponentVersion.Lazer)));
            AddUntilStep("frame loaded", () => frame.IsLoaded);
            AddUntilStep("frame drives the bar", () => frame.Slot != null);
            AddUntilStep("bar shown", () => !Game.Toolbar.RemovedByInterface && Game.Toolbar.State.Value == Visibility.Visible);
            AddUntilStep("screen under the bar", () => Game.ScreenStack.BackgroundTopExtension == Toolbar.HEIGHT);
        }

        private void openSongSelect(bool stable)
        {
            AddStep($"set {(stable ? "stable" : "lazer")} song select", () => Game.LocalConfig.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, stable));
            PushAndConfirm(() => new SoloSongSelect());
            AddUntilStep("song select loaded", () => Game.ScreenStack.CurrentScreen is SoloSongSelect select && select.IsLoaded);
        }

        // Song Select's briefing popups take the keyboard while they show, so the hotkey tests close them first.
        private void dismissPopups()
        {
            AddStep("dismiss briefing popups", () =>
            {
                foreach (var popup in Game.ChildrenOfType<ToriiBriefingOverlay>())
                    popup.Hide();

                GetContainingFocusManager()?.ChangeFocus(null);
            });
        }

        private bool settingsSectionsLoaded()
        {
            var sections = Game.Settings.ChildrenOfType<osu.Game.Overlays.Settings.SettingsSection>().ToArray();
            return sections.Length > 0 && sections.All(s => s.IsLoaded);
        }

        private static bool isWithin(Drawable drawable, Drawable root)
        {
            for (Drawable? d = drawable; d != null; d = d.Parent)
            {
                if (d == root)
                    return true;
            }

            return false;
        }

        private void pressControl(Key key)
        {
            InputManager.PressKey(Key.ControlLeft);
            InputManager.Key(key);
            InputManager.ReleaseKey(Key.ControlLeft);
        }

        private partial class PlainScreen : OsuScreen
        {
        }
    }
}
