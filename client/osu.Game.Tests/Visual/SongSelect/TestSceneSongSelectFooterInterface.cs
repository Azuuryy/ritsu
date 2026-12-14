// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Online;
using osu.Game.Screens;
using osu.Game.Screens.Footer;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Select;
using osu.Game.Tests.Visual.Online;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    /// <summary>Ritsu: Song Select's footer and Back button laid out by a saved Song Select interface (Interface Workshop, part 1b).</summary>
    public partial class TestSceneSongSelectFooterInterface : SongSelectTestScene
    {
        // The stable footer shows the player's card.
        [Cached(typeof(LocalUserStatisticsProvider))]
        private readonly TestSceneUserPanel.TestUserStatisticsProvider statisticsProvider = new TestSceneUserPanel.TestUserStatisticsProvider();

        private RitsuInterfaceLayoutSet interfaces = null!;

        private RitsuInterfaceStore store => interfaces.SongSelect.Store;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            var noOverride = new Bindable<bool>();

            dependencies.Cache(interfaces = new RitsuInterfaceLayoutSet(
                new RitsuInterfaceLayouts(new RitsuInterfaceStore(LocalStorage), noOverride),
                new RitsuInterfaceLayouts(new RitsuInterfaceStore(LocalStorage, RitsuInterfaceScreen.SongSelect), noOverride)));

            return dependencies;
        }

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            setStable(false);
            AddStep("standalone stable footer off", () => Config.SetValue(OsuSetting.ToriiLegacySongSelectFooter, false));
            AddStep("no saved interface", () =>
            {
                foreach (var version in store.Versions.ToList())
                    store.Delete(version.ID);
            });
        }

        private ScreenStackFooter stackFooter => this.ChildrenOfType<ScreenStackFooter>().Single();

        private RitsuMainComponentSlot footerSlot => stackFooter.FooterSlot;

        private RitsuMainComponentSlot backSlot => stackFooter.BackButtonSlot;

        private void setStable(bool stable) => AddStep($"stable-style song select {(stable ? "on" : "off")}", () => Config.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, stable));

        private static SerialisedDrawableInfo frame(string id, RitsuComponentVersion version) => RitsuMainComponent.For(id, version).CreateSerialisedInfo();

        private void saveInterface(string name, params SerialisedDrawableInfo[] elements) => AddStep($"save interface {name}", () => save(name, elements));

        private void save(string name, params SerialisedDrawableInfo[] elements)
        {
            var version = RitsuInterfaceVersion.CreateFrom(name, new Dictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]> { [RitsuInterfaceZone.SongSelect] = elements });
            store.Save(version);
            store.ActiveID = version.ID;
        }

        private RitsuMainComponent frameOf(string id) => SongSelect.ChildrenOfType<RitsuMainComponent>().Single(f => f.ComponentID.Value == id);

        private void waitForFrame(string id) => AddUntilStep($"{id} frame drives its slot", () => SongSelect.ChildrenOfType<RitsuMainComponent>().Any(f => f.ComponentID.Value == id && f.Slot != null));

        /// <summary>Whether <paramref name="drawable"/> is drawn: it and every parent are present and not see-through.</summary>
        private static bool shown(Drawable drawable)
        {
            for (Drawable? d = drawable; d != null; d = d.Parent)
            {
                if (!d.IsPresent || d.Alpha < 0.99f)
                    return false;
            }

            return true;
        }

        /// <summary>Whether any of <paramref name="drawable"/> is drawn, even mid-fade.</summary>
        private static bool drawnAtAll(Drawable drawable)
        {
            for (Drawable? d = drawable; d != null; d = d.Parent)
            {
                if (!d.IsPresent || d.Alpha <= 0)
                    return false;
            }

            return true;
        }

        private LegacyFooter? legacyFooter => stackFooter.ChildrenOfType<LegacyFooter>().SingleOrDefault();

        private LegacyBackButton[] legacyBackButtons => stackFooter.ChildrenOfType<LegacyBackButton>().ToArray();

        private ScreenBackButton lazerBackButton => stackFooter.Footer.BackButton;

        /// <summary>How far the footer's shown version is from where the screen puts it, in screen space.</summary>
        private Vector2 footerOffset => footerSlot.DrawableOf(footerSlot.Version.Value)!.ScreenSpaceDrawQuad.AABBFloat.TopLeft - footerSlot.DefaultScreenBounds.TopLeft;

        [Test]
        public void StableFooterFromInterface()
        {
            saveInterface("stable footer", frame(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Stable));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.FOOTER);
            AddUntilStep("stable footer shown", () => legacyFooter is LegacyFooter f && shown(f));
            AddUntilStep("lazer footer buttons hidden", () => !stackFooter.Footer.DefaultChromeVisible);
        }

        [Test]
        public void StableBackWithLazerFooter()
        {
            saveInterface("stable back", frame(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Lazer), frame(RitsuSongSelectComponents.BACK_BUTTON, RitsuComponentVersion.Stable));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.BACK_BUTTON);
            AddUntilStep("only the stable back button shown", () => legacyBackButtons.Count(shown) == 1 && !shown(lazerBackButton));
            AddAssert("lazer footer shown", () => stackFooter.Footer.DefaultChromeVisible);
            AddStep("click the stable back button", () =>
            {
                InputManager.MoveMouseTo(legacyBackButtons.Single(shown));
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("song select exited", () => !SongSelect.IsCurrentScreen());
        }

        [Test]
        public void LazerBackWithStableFooter()
        {
            saveInterface("lazer back", frame(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Stable), frame(RitsuSongSelectComponents.BACK_BUTTON, RitsuComponentVersion.Lazer));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.BACK_BUTTON);
            AddUntilStep("stable footer shown", () => legacyFooter is LegacyFooter f && shown(f));
            AddUntilStep("only the lazer back button shown", () => shown(lazerBackButton) && !legacyBackButtons.Any(shown));
            AddAssert("the stable footer has no back button", () => !legacyFooter!.ChildrenOfType<LegacyBackButton>().Any());
            AddStep("click the lazer back button", () =>
            {
                InputManager.MoveMouseTo(lazerBackButton);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("song select exited", () => !SongSelect.IsCurrentScreen());
        }

        private void loadMovedFooter()
        {
            Vector2 moved = Vector2.Zero;

            saveInterface("lazer footer", frame(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Lazer));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.FOOTER);
            AddUntilStep("footer on its place", () => footerOffset.Length < 1);
            AddStep("move the footer frame up and save", () =>
            {
                var f = frameOf(RitsuSongSelectComponents.FOOTER);
                float before = f.ScreenSpaceDrawQuad.AABBFloat.Y;
                f.Y -= 100;
                moved = new Vector2(0, f.ScreenSpaceDrawQuad.AABBFloat.Y - before);
                save("moved footer", f.CreateSerialisedInfo());
            });

            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.FOOTER);
            AddUntilStep("footer moved", () => moved.Y < -50 && Vector2.Distance(footerOffset, moved) < 2);
        }

        [Test]
        public void MovedFooterStaysMoved() => loadMovedFooter();

        [Test]
        public void FooterResetsOnOtherScreens()
        {
            loadMovedFooter();
            AddStep("push another screen with a footer", () => Stack.Push(new FooterScreen()));
            AddUntilStep("footer at its place", () => footerSlot.Driver == null && footerOffset.Length < 1);
            AddStep("exit it", () => Stack.Exit());
            AddUntilStep("song select current", () => SongSelect.IsCurrentScreen());
            AddUntilStep("footer moved again", () => footerSlot.Driver != null && footerOffset.Y < -50);
        }

        [Test]
        public void FooterResetsWhileAnOverlayHoldsIt()
        {
            loadMovedFooter();
            AddStep("open mod select", () => stackFooter.Footer.TriggerFooterButton(0));
            AddUntilStep("footer at its place", () => stackFooter.Footer.HasActiveOverlay && footerSlot.Driver == null && footerOffset.Length < 1);
            AddStep("close mod select", () => stackFooter.Footer.ActiveOverlay!.Hide());
            AddUntilStep("footer moved again", () => !stackFooter.Footer.HasActiveOverlay && footerSlot.Driver != null && footerOffset.Y < -50);
        }

        [Test]
        public void OldInterfaceKeepsTheOptionsFooter()
        {
            setStable(true);
            saveInterface("leaderboard only", frame(RitsuSongSelectComponents.LEADERBOARD, RitsuComponentVersion.Lazer));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.LEADERBOARD);
            AddUntilStep("stable footer shown", () => legacyFooter is LegacyFooter f && shown(f));
            AddUntilStep("stable back button shown", () => legacyBackButtons.Count(shown) == 1 && !shown(lazerBackButton));
            AddAssert("footer and back at their places", () => footerSlot.Driver == null && backSlot.Driver == null
                                                                      // The stable footer's content is the whole 1366x768 space, larger than its outline: it is not moved.
                                                                      && footerSlot.PartOf(RitsuComponentVersion.Stable)!.Held!.Parent!.Position == Vector2.Zero);
        }

        [Test]
        public void HiddenFooterLeavesModSelectAlone()
        {
            AddStep("save a hidden lazer footer", () =>
            {
                var version = RitsuInterfaceVersion.CreateFrom("hidden footer", new Dictionary<RitsuInterfaceZone, SerialisedDrawableInfo[]>
                {
                    [RitsuInterfaceZone.SongSelect] = new[] { frame(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Lazer) }
                });
                foreach (var layer in version.Layers)
                    layer.Hidden = true;
                store.Save(version);
                store.ActiveID = version.ID;
            });
            LoadSongSelect();
            AddUntilStep("footer hidden", () => footerSlot.Driver != null && !footerSlot.PartOf(RitsuComponentVersion.Lazer)!.IsPresent);
            AddStep("open mod select", () => stackFooter.Footer.TriggerFooterButton(0));
            AddUntilStep("mod select holds the footer", () => stackFooter.Footer.HasActiveOverlay);
            AddWaitStep("let the hidden layer act", 5);
            AddAssert("the footer shows for mod select", () => footerSlot.PartOf(RitsuComponentVersion.Lazer)!.IsPresent);
            AddStep("close mod select", () => stackFooter.Footer.ActiveOverlay!.Hide());
            AddUntilStep("hidden again", () => !stackFooter.Footer.HasActiveOverlay && !footerSlot.PartOf(RitsuComponentVersion.Lazer)!.IsPresent);
        }

        [Test]
        public void OtherSongSelectsKeepTheirFooter()
        {
            loadMovedFooter();
            AddStep("exit song select", () => Stack.Exit());
            NotLendingSongSelect other = null!;
            AddStep("push a song select that does not lend the footer", () => Stack.Push(other = new NotLendingSongSelect()));
            AddUntilStep("its frames loaded", () => other.IsLoaded && other.ChildrenOfType<RitsuMainComponent>().Any());
            AddWaitStep("let the frames act", 5);
            AddAssert("the footer stays at its place", () => footerSlot.Driver == null && footerOffset.Length < 1);
        }

        [Test]
        public void BackButtonSwitchesAtOnce()
        {
            saveInterface("stable back", frame(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Lazer), frame(RitsuSongSelectComponents.BACK_BUTTON, RitsuComponentVersion.Stable));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.BACK_BUTTON);
            AddUntilStep("stable back shown", () => legacyBackButtons.Count(shown) == 1);
            AddStep("open mod select", () => stackFooter.Footer.TriggerFooterButton(0));
            // The very next frame: a fade would still show both Back buttons.
            AddAssert("only the lazer back shows, at once", () => stackFooter.Footer.HasActiveOverlay && shown(lazerBackButton) && !legacyBackButtons.Any(drawnAtAll));
        }

        [Test]
        public void LazerBackDrawnOverTheStableFooter()
        {
            saveInterface("lazer back", frame(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Stable), frame(RitsuSongSelectComponents.BACK_BUTTON, RitsuComponentVersion.Lazer));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.BACK_BUTTON);
            AddUntilStep("stable footer shown", () => legacyFooter is LegacyFooter f && shown(f));
            AddAssert("the lazer back is drawn after the stable footer", () =>
            {
                var drawn = stackFooter.ChildrenOfType<Drawable>().ToList();
                return drawn.IndexOf(lazerBackButton) > drawn.IndexOf(legacyFooter!);
            });
        }

        [Test]
        public void StableFooterFromInterfaceUsesTheSkin()
        {
            saveInterface("stable footer", frame(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Stable));
            LoadSongSelect();
            waitForFrame(RitsuSongSelectComponents.FOOTER);
            AddUntilStep("the stable footer uses the skin", () => legacyFooter is LegacyFooter f && f.IsLoaded && f.UsesSkin);
        }

        private partial class NotLendingSongSelect : Screens.Select.SoloSongSelect
        {
            public override bool AllowLegacyFooterSkinning => false;
        }

        private partial class FooterScreen : OsuScreen
        {
            public FooterScreen()
            {
                FooterContent.Value = ScreenFooterContent.Argon();
            }
        }
    }
}
