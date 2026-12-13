// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.Testing;
using osu.Game.Audio;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Online;
using osu.Game.Screens;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Select;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Tests.Visual.Online;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    /// <summary>Ritsu: the osu! Play button is one of Song Select's components, in a lazer version (the logo) and a stable one (Interface Workshop, part 2b).</summary>
    public partial class TestSceneSongSelectPlayButton : SongSelectTestScene
    {
        // The stable footer shows the player's card.
        [Cached(typeof(LocalUserStatisticsProvider))]
        private readonly TestSceneUserPanel.TestUserStatisticsProvider statisticsProvider = new TestSceneUserPanel.TestUserStatisticsProvider();

        private MenuOsuSkinSource skinSource = null!;

        // Counts the plays started from the logo or the stable button.
        private int starts;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.CacheAs<ISkinSource>(skinSource = new MenuOsuSkinSource(parent.Get<ISkinSource>(), parent.Get<IRenderer>()));
            return dependencies;
        }

        [TearDownSteps]
        public void ResetPlayButtonSettings()
        {
            setStable(false);
            setMenuOsu(false);
        }

        [Test]
        public void LazerLogoStaysInPlace()
        {
            setStable(false);
            LoadSongSelect();
            AddUntilStep("logo shown", () => logo.Alpha == 1);
            AddAssert("logo where the footer puts it", () => Vector2.Distance(logo.ScreenSpaceDrawQuad.Centre, footerLogoPlace()) < 1);
        }

        [Test]
        public void MovedFrameMovesTheLogo()
        {
            setStable(false);
            LoadSongSelect();
            AddUntilStep("logo shown", () => logo.Alpha == 1);

            Vector2 before = Vector2.Zero;
            AddStep("note the logo", () => before = logo.ScreenSpaceDrawQuad.Centre);
            AddStep("drive the Play button 100 px left", () =>
            {
                playSlot.Claim(SongSelect);
                playSlot.Drive(new Vector2(-100, 0), Vector2.One);
            });
            AddUntilStep("logo moved with the frame", () => Vector2.Distance(logo.ScreenSpaceDrawQuad.Centre, before + new Vector2(-100, 0)) < 1);
            AddStep("let the Play button go", () => playSlot.Release());
            AddUntilStep("logo back where it was", () => Vector2.Distance(logo.ScreenSpaceDrawQuad.Centre, before) < 1);
        }

        [Test]
        public void ScaledFrameScalesTheLogo()
        {
            setStable(false);
            LoadSongSelect();
            AddUntilStep("logo shown", () => logo.Alpha == 1);

            float defaultScale = 0;
            AddStep("note the logo scale", () => defaultScale = logo.Scale.X);
            AddStep("drive the Play button at half scale", () =>
            {
                playSlot.Claim(SongSelect);
                playSlot.Drive(Vector2.Zero, new Vector2(0.5f));
            });
            AddUntilStep("logo at half scale", () => Math.Abs(logo.Scale.X - defaultScale * 0.5f) < 0.001f);
            AddStep("let the Play button go", () => playSlot.Release());
            AddUntilStep("logo back to its scale", () => Math.Abs(logo.Scale.X - defaultScale) < 0.001f);
        }

        [Test]
        public void StableSkinShowsItsButton()
        {
            setMenuOsu(true);
            setStable(true);
            LoadSongSelect();

            AddUntilStep("stable button shown", () => stableButton.HasTexture && stableButton.Alpha == 1);
            AddUntilStep("logo hidden under it", () => logo.Alpha == 0);
        }

        [Test]
        public void StableWithoutTextureShowsNoLogo()
        {
            setMenuOsu(false);
            setStable(true);
            LoadSongSelect();

            AddAssert("no stable button", () => !stableButton.HasTexture);
            AddUntilStep("no logo, as in stable", () => logo.Alpha == 0);
        }

        [Test]
        public void SkinChangeUpdatesTheButton()
        {
            setMenuOsu(true);
            setStable(true);
            LoadSongSelect();
            AddUntilStep("stable button shown", () => stableButton.HasTexture && logo.Alpha == 0);

            setMenuOsu(false);
            AddUntilStep("no logo without a texture either", () => !stableButton.HasTexture && logo.Alpha == 0);

            setMenuOsu(true);
            AddUntilStep("stable button back", () => stableButton.HasTexture && logo.Alpha == 0);
        }

        [Test]
        public void BothVersionsStartTheSamePlay()
        {
            ImportBeatmapForRuleset(0);

            setStable(false);
            loadCountingSongSelect();
            AddUntilStep("lazer logo shown", () => logo.Alpha == 1);
            // The logo's own click runs its action; the test scene draws the logo beneath the footer, so the click is not routed to it here.
            AddStep("click the logo", () => logo.Action?.Invoke());
            AddUntilStep("lazer logo started a play", () => starts == 1);

            setMenuOsu(true);
            setStable(true);
            loadCountingSongSelect();
            AddUntilStep("stable button shown", () => stableButton.HasTexture && stableButton.Alpha == 1);
            AddStep("click the stable button", () => clickAt(stableButton.ScreenSpaceDrawQuad.Centre));
            AddUntilStep("stable button started a play", () => starts == 1);
        }

        [Test]
        public void LogoRestoredAfterLeaving()
        {
            setMenuOsu(true);
            setStable(true);
            LoadSongSelect();
            AddUntilStep("stable button shown", () => stableButton.HasTexture && stableButton.Alpha == 1);

            // A screen without the logo takes it over: the stable button goes, as the logo is no longer Song Select's.
            AddStep("push another screen", () => Stack.Push(new PlainScreen()));
            AddUntilStep("stable button gone", () => stableButton.Alpha == 0);

            AddStep("leave the other screen", () => Stack.Exit());
            AddUntilStep("stable button shown again", () => stableButton.Alpha == 1 && logo.Alpha == 0);
        }

        [Test]
        public void ModSelectKeepsTheStableLogoHidden()
        {
            setMenuOsu(true);
            setStable(true);
            LoadSongSelect();
            AddUntilStep("logo hidden under the stable button", () => logo.Alpha == 0);

            AddStep("open mod select", () => ScreenFooter.TriggerFooterButton(0));
            AddUntilStep("footer overlay open", () => ScreenFooter.HasActiveOverlay);
            AddStep("close mod select", () => ScreenFooter.TriggerFooterButton(0));
            AddUntilStep("footer overlay closed", () => !ScreenFooter.HasActiveOverlay);
            AddUntilStep("logo still hidden under the stable button", () => logo.Alpha == 0 && stableButton.Alpha == 1);
        }

        private void setStable(bool stable) => AddStep($"stable-style song select {(stable ? "on" : "off")}", () => Config.SetValue(OsuSetting.ToriiLegacyFooterUseSkin, stable));

        // The skin changed: the stable Play button reads the skin again, as it does in the game.
        private void setMenuOsu(bool present) => AddStep($"skin has menu-osu: {present}", () =>
        {
            skinSource.HasMenuOsu = present;
            skinSource.Changed();
        });

        private void loadCountingSongSelect()
        {
            AddStep("reset starts", () => starts = 0);
            AddStep("load song select", () => Stack.Push(new CountingSongSelect(() => starts++)));
            AddUntilStep("wait for load", () => Stack.CurrentScreen is CountingSongSelect s && s.IsLoaded);
            AddUntilStep("wait for filtering", () => !((CountingSongSelect)Stack.CurrentScreen).IsFiltering);
        }

        private void clickAt(Vector2 position)
        {
            InputManager.MoveMouseTo(position);
            InputManager.Click(MouseButton.Left);
        }

        private RitsuStablePlayButton stableButton => this.ChildrenOfType<RitsuStablePlayButton>().Single();

        private OsuLogo logo => this.ChildrenOfType<OsuLogo>().Single();

        private RitsuMainComponentSlot playSlot => SongSelect.Slots[RitsuSongSelectComponents.PLAY_BUTTON];

        // The logo's place: the footer's bottom right, 76 px in and 36 px up, as the footer's logo facade puts it.
        private Vector2 footerLogoPlace() => ScreenFooter.ToScreenSpace(new Vector2(ScreenFooter.DrawWidth - 76, ScreenFooter.DrawHeight - 36));

        /// <summary>A skin source that adds a menu-osu texture on demand, and otherwise answers as the game's own skin does.</summary>
        private class MenuOsuSkinSource : ISkinSource
        {
            private readonly ISkinSource inner;
            private readonly IRenderer renderer;

            private event Action? sourceChanged;

            public bool HasMenuOsu;

            public MenuOsuSkinSource(ISkinSource inner, IRenderer renderer)
            {
                this.inner = inner;
                this.renderer = renderer;

                inner.SourceChanged += () => sourceChanged?.Invoke();
            }

            public event Action SourceChanged
            {
                add => sourceChanged += value;
                remove => sourceChanged -= value;
            }

            /// <summary>Says the skin changed, as a skin source does when its skin changes.</summary>
            public void Changed() => sourceChanged?.Invoke();

            public ISkin? FindProvider(Func<ISkin, bool> lookupFunction) => inner.FindProvider(lookupFunction);

            public IEnumerable<ISkin> AllSources => inner.AllSources;

            public Drawable? GetDrawableComponent(ISkinComponentLookup lookup) => inner.GetDrawableComponent(lookup);

            public Texture? GetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT)
            {
                if (componentName == "menu-osu")
                    return HasMenuOsu ? renderer.WhitePixel : null;

                return inner.GetTexture(componentName, wrapModeS, wrapModeT);
            }

            public ISample? GetSample(ISampleInfo sampleInfo) => inner.GetSample(sampleInfo);

            public IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup)
                where TLookup : notnull
                where TValue : notnull
                => inner.GetConfig<TLookup, TValue>(lookup);
        }

        private partial class CountingSongSelect : SoloSongSelect
        {
            private readonly Action started;

            public CountingSongSelect(Action started)
            {
                this.started = started;
            }

            protected override void OnStart() => started();
        }

        private partial class PlainScreen : OsuScreen
        {
        }
    }
}
