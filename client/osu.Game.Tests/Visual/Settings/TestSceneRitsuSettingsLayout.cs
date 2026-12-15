// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Overlays.Settings.Sections.Twitch;
using osu.Game.Overlays.Settings.Sections.General;
using osu.Game.Overlays.Settings.Sections.Appearance;
using osu.Game.Configuration;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.LocalPriority;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections;
using osu.Game.Overlays.Settings.Sections.Input;
using osu.Game.Overlays.Settings.Sections.Maintenance;
using osu.Game.Overlays.Settings.Sections.Torii;

namespace osu.Game.Tests.Visual.Settings
{
    /// <summary>
    /// Each setting that used to sit in the "Ritsu" tab is shown once, in the section it belongs to, and search still finds it.
    /// </summary>
    public partial class TestSceneRitsuSettingsLayout : OsuTestScene
    {
        private SettingsOverlay settings = null!;

        // Only the game itself caches it; the Max PP controls are left out without it.
        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.Cache(new PerfectPerformanceWarmup());
            return dependencies;
        }

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create settings", () => Child = settings = new SettingsOverlay { State = { Value = Visibility.Visible } });
            AddUntilStep("all sections loaded", () => sections.OfType<DebugSection>().SingleOrDefault()?.IsLoaded == true);
        }

        private IEnumerable<SettingsSection> sections => settings.SectionsContainer.ChildrenOfType<SettingsSection>();

        [Test]
        public void TestNoRitsuTab()
        {
            AddAssert("no section is headed Ritsu", () => sections.Select(s => s.Header.ToString()), () => Does.Not.Contain("Ritsu"));
        }

        [TestCase("Use stable font (Aller)", typeof(UserInterfaceSection))]
        [TestCase("Song select background blur", typeof(UserInterfaceSection))]
        [TestCase("Menu cursor style", typeof(UserInterfaceSection))]
        [TestCase("Auto-hide toolbar", typeof(UserInterfaceSection))]
        [TestCase("Interface set", typeof(SkinSection))]
        [TestCase("Custom UI hue", typeof(SkinSection))]
        [TestCase("UI hue", typeof(SkinSection))]
        [TestCase("Separate accent hue", typeof(SkinSection))]
        [TestCase("Accent hue", typeof(SkinSection))]
        [TestCase("Seasonal backgrounds", typeof(SkinSection))]
        [TestCase("Prefer downloads without video", typeof(LibrarySection))]
        [TestCase("Show explicit content in search results", typeof(LibrarySection))]
        [TestCase("Import files", typeof(LibrarySection))]
        [TestCase("Add requests automatically", typeof(TwitchSection))]
        [TestCase("Input/audio thread rate", typeof(GraphicsSection))]
        [TestCase("Local profile playtime method", typeof(LocalPrioritySection))]
        [TestCase("Confirm Retry/Quit on long attempts", typeof(GameplaySection))]
        [TestCase("Skip directly to the end of breaks", typeof(GameplaySection))]
        [TestCase("Clear Max PP cache", typeof(MaintenanceSection))]
        public void TestShownOnceInItsSection(string caption, Type section)
        {
            AddUntilStep("shown once", () => itemsNamed(caption).Count() == 1);
            AddAssert("in its section", () => sectionOf(itemsNamed(caption).Single()), () => Is.EqualTo(section));
        }

        [Test]
        public void TestLocalisedSettingsMoved()
        {
            AddUntilStep("constant hitsound volume is under gameplay", () => sections.OfType<GameplaySection>().Single().ChildrenOfType<ISettingsItem>()
                                                                                     .OfType<IFilterable>()
                                                                                     .Count(i => i.FilterTerms.Contains(ToriiSettingsStrings.ConstantHitsoundVolume)) == 1);
        }

        [TestCase(typeof(UIThemeDropdownAndRestart), typeof(SkinSection))]
        [TestCase(typeof(WorkshopSettings), typeof(SkinSection))]
        [TestCase(typeof(PotatoModeToggleAndRestart), typeof(GraphicsSection))]
        [TestCase(typeof(KeyDebounceSettings), typeof(InputSection))]
        [TestCase(typeof(ToriiCatalogueSettings), typeof(LibrarySection))]
        [TestCase(typeof(InstallationSettings), typeof(LibrarySection))]
        [TestCase(typeof(RitsuTwitchSettings), typeof(TwitchSection))]
        [TestCase(typeof(ExclusiveAudioSettings), typeof(AudioSection))]
        public void TestBlockShownOnceInItsSection(Type block, Type section)
        {
            AddUntilStep("shown once", () => blocks(block).Count() == 1);
            AddAssert("in its section", () => sectionOf(blocks(block).Single()), () => Is.EqualTo(section));
        }

        [TestCase("font", "Use stable font (Aller)")]
        [TestCase("torii", "Use stable font (Aller)")]
        [TestCase("polling", "Input/audio thread rate")]
        [TestCase("style", "Menu cursor style")]
        public void TestSearchStillFindsMovedSettings(string search, string caption)
        {
            AddUntilStep("item loaded", () => itemsNamed(caption).Count() == 1);
            AddStep("search", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().First().Current.Value = search);
            AddUntilStep("found", () => itemsNamed(caption).Single().IsPresent);
        }

        [Test]
        public void TestWorkshopsReplaceTheLayoutEditorButton()
        {
            AddUntilStep("both workshops", () => cards.Select(c => c.Title.ToString()), () => Is.EquivalentTo(new[] { "Skin Workshop", "Interface Workshop" }));
            AddAssert("no layout editor button", () => itemsNamed(SkinSettingsStrings.SkinLayoutEditor.ToString()).Count(), () => Is.Zero);
            AddStep("search the old name", () => search("layout editor"));
            AddUntilStep("workshops found", () => cards.All(c => c.IsPresent));
        }

        [Test]
        public void TestDependentSettings()
        {
            AddStep("custom hue off", () => config.SetValue(OsuSetting.CustomUIHueEnabled, false));
            AddUntilStep("hue hidden", () => !item("UI hue").IsPresent);
            AddStep("search it", () => search("UI hue"));
            AddUntilStep("found, saying what to turn on", () => item("UI hue").IsPresent && item("UI hue").Note.Value != null);
            AddStep("clear search", () => search(string.Empty));
            AddUntilStep("hidden again", () => !item("UI hue").IsPresent);
            AddStep("custom hue on", () => config.SetValue(OsuSetting.CustomUIHueEnabled, true));
            AddUntilStep("hue shown, without the note", () => item("UI hue").IsPresent && item("UI hue").Note.Value == null);
            AddStep("custom hue off", () => config.SetValue(OsuSetting.CustomUIHueEnabled, false));
        }

        [Test]
        public void TestDeletionsInDangerZones()
        {
            AddUntilStep("every deletion is in a danger zone", () => sections.OfType<MaintenanceSection>().Single()
                                                                             .ChildrenOfType<DangerousSettingsButtonV2>()
                                                                             .Count(b => b.FindClosestParent<DangerZoneSubsection>() != null), () => Is.EqualTo(7));
        }

        [Test]
        public void TestSidebar()
        {
            AddUntilStep("four groups", () => settings.ChildrenOfType<SidebarGroupLabel>().Select(l => l.Text.ToString()),
                () => Is.EqualTo(new[] { "You", "Game", "Look & sound", "System" }));
            AddStep("go to appearance", () => settings.SectionsContainer.ScrollTo(sections.OfType<SkinSection>().Single()));
            AddUntilStep("its subsections listed", () => settings.ChildrenOfType<SidebarSubsectionButton>().Select(b => b.Title.ToString()),
                () => Does.Contain("Workshops").And.Contain("Backgrounds"));
            AddStep("search", () => search("hue"));
            AddUntilStep("no subsections while searching", () => !settings.ChildrenOfType<SidebarSubsectionButton>().Any());
        }

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        private IEnumerable<SettingsWorkshopCard> cards => settings.SectionsContainer.ChildrenOfType<SettingsWorkshopCard>();

        private SettingsItemV2 item(string caption) => (SettingsItemV2)itemsNamed(caption).Single();

        private void search(string term) => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().First().Current.Value = term;

        private IEnumerable<Drawable> itemsNamed(string caption) => settings.SectionsContainer.ChildrenOfType<Drawable>()
                                                                            .Where(d => d is ISettingsItem || d is SettingsButtonV2)
                                                                            .OfType<IFilterable>()
                                                                            .Where(i => i.FilterTerms.Any(t => t.ToString() == caption))
                                                                            .Cast<Drawable>();

        private IEnumerable<Drawable> blocks(Type type) => settings.SectionsContainer.ChildrenOfType<Drawable>().Where(d => d.GetType() == type);

        private static Type sectionOf(Drawable drawable)
        {
            Drawable current = drawable;
            while (current is not SettingsSection)
                current = current.Parent!;
            return current.GetType();
        }
    }
}
