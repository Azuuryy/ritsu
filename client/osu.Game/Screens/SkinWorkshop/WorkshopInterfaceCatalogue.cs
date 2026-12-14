// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Graphics.Containers;
using osu.Game.Database;
using osu.Game.Graphics.UserInterface;
using osu.Game.Rulesets;
using osu.Game.Screens.Play.HUD;
using osu.Game.Skinning;
using osu.Game.Skinning.Interfaces;
using osu.Game.Skinning.Library;

namespace osu.Game.Screens.SkinWorkshop
{
    public enum WorkshopInterfaceTab
    {
        Health,
        Score,
        Combo,
        Accuracy,
        Rank,
        Keys,
        Progress,
        Other,

        /// <summary>Ritsu: the screen's own components, one tile per version (Interface Workshop, part 1a). Shown on screens that have them.</summary>
        Components,
    }

    public abstract record WorkshopInterfaceEntry(string Name);

    public sealed record GenericEntry(Type Component) : WorkshopInterfaceEntry($"{Component.Name} (active skin)");

    public sealed record CodeEntry(Live<SkinInfo> Skin, SerialisedDrawableInfo Info) : WorkshopInterfaceEntry(Skin.PerformRead(s => s.Name));

    public sealed record LegacyEntry(WorkshopSkinEntry Skin, Type Component, LibraryComponentType ImageSet) : WorkshopInterfaceEntry(Skin.Name);

    /// <summary>Ritsu: one version of one of a screen's own components (Interface Workshop, part 1a).</summary>
    public sealed record MainComponentEntry(string ComponentID, RitsuComponentVersion Version)
        : WorkshopInterfaceEntry($"{componentName(ComponentID)} — {versionName(ComponentID, Version)}")
    {
        private static string componentName(string id)
            => RitsuResultsBlocks.All.Contains(id) ? RitsuResultsBlocks.NameOf(id) : RitsuSongSelectComponents.NameOf(id);

        // The stable top bar is no bar at all: its tile says so.
        private static string versionName(string id, RitsuComponentVersion version)
            => id == RitsuSongSelectComponents.TOP_BAR && version == RitsuComponentVersion.Stable ? "No top bar"
                : version == RitsuComponentVersion.G0v0 ? "g0v0" : version.ToString();
    }

    public static class WorkshopInterfaceCatalogue
    {
        private static readonly Guid[] built_in_code_skins = { SkinInfo.ARGON_SKIN, SkinInfo.ARGON_PRO_SKIN, SkinInfo.TRIANGLES_SKIN };

        public static string Title(WorkshopInterfaceTab tab) => tab.ToString();

        public static WorkshopInterfaceTab TabOf(Type component)
        {
            if (typeof(HealthDisplay).IsAssignableFrom(component))
                return WorkshopInterfaceTab.Health;

            if (typeof(ScoreCounter).IsAssignableFrom(component))
                return WorkshopInterfaceTab.Score;

            if (typeof(ComboCounter).IsAssignableFrom(component) || component == typeof(LegacyDefaultComboCounter))
                return WorkshopInterfaceTab.Combo;

            if (typeof(GameplayAccuracyCounter).IsAssignableFrom(component))
                return WorkshopInterfaceTab.Accuracy;

            if (component.Name.Contains("RankDisplay", StringComparison.Ordinal))
                return WorkshopInterfaceTab.Rank;

            if (typeof(KeyCounterDisplay).IsAssignableFrom(component))
                return WorkshopInterfaceTab.Keys;

            if (typeof(SongProgress).IsAssignableFrom(component))
                return WorkshopInterfaceTab.Progress;

            return WorkshopInterfaceTab.Other;
        }

        public static (Type Component, LibraryComponentType ImageSet)? LegacyOf(WorkshopInterfaceTab tab) => tab switch
        {
            WorkshopInterfaceTab.Health => (typeof(LegacyHealthDisplay), LibraryComponentType.HealthBar),
            WorkshopInterfaceTab.Score => (typeof(LegacyScoreCounter), LibraryComponentType.ScoreFont),
            WorkshopInterfaceTab.Combo => (typeof(LegacyDefaultComboCounter), LibraryComponentType.ComboFont),
            WorkshopInterfaceTab.Accuracy => (typeof(LegacyAccuracyCounter), LibraryComponentType.ScoreFont),
            WorkshopInterfaceTab.Rank => (typeof(LegacyRankDisplay), LibraryComponentType.RankLetters),
            WorkshopInterfaceTab.Keys => (typeof(LegacyKeyCounterDisplay), LibraryComponentType.KeyOverlay),
            _ => null,
        };

        public static IReadOnlyList<WorkshopInterfaceEntry> EntriesFor(WorkshopInterfaceTab tab, IEnumerable<Type> available, SkinManager skins)
        {
            var entries = new List<WorkshopInterfaceEntry>();
            entries.AddRange(available.Where(type => matchesTab(type, tab))
                                      .OrderBy(type => type.Name, StringComparer.OrdinalIgnoreCase)
                                      .Select(type => new GenericEntry(type)));

            var osu = new RulesetInfo { ShortName = RitsuInterfaceZones.OSU_RULESET, OnlineID = 0 };

            foreach (var live in skins.GetAllUsableSkins().OrderBy(skin => codeSkinOrder(skin.ID)))
            {
                var layout = live.PerformRead(info =>
                {
                    if (WorkshopSkinStyles.StyleOf(info) == WorkshopSkinStyle.Legacy)
                        return Array.Empty<SerialisedDrawableInfo>();

                    using var skin = skins.GetSkin(info);
                    return hudDrawables(skin, osu);
                });

                var counts = new Dictionary<Type, int>();

                foreach (var info in layout)
                {
                    if (!matchesTab(info.Type, tab))
                        continue;

                    int count = counts.GetValueOrDefault(info.Type) + 1;
                    counts[info.Type] = count;

                    var entry = new CodeEntry(live, info);
                    entries.Add(count == 1 ? entry : entry with { Name = $"{entry.Name} {count}" });
                }
            }

            if (LegacyOf(tab) is { } legacy)
                entries.AddRange(WorkshopSkinCatalogue.For(legacy.ImageSet, skins).Select(skin => new LegacyEntry(skin, legacy.Component, legacy.ImageSet)));

            return entries;
        }

        private static bool matchesTab(Type type, WorkshopInterfaceTab tab) => TabOf(type) == tab;

        private static int codeSkinOrder(Guid id)
        {
            int index = Array.IndexOf(built_in_code_skins, id);
            return index < 0 ? built_in_code_skins.Length : index;
        }

        /// <summary>The components a skin's HUD draws in one zone (<paramref name="ruleset"/> null: the shared HUD).</summary>
        /// <remarks>As the HUD loads: a zone the skin stored (even empty) is what it draws; a zone it did not store draws the skin's defaults.</remarks>
        internal static SerialisedDrawableInfo[] ZoneDrawables(Skin skin, RulesetInfo? ruleset)
        {
            if (skin.LayoutInfos.TryGetValue(GlobalSkinnableContainers.MainHUDComponents, out var layout) && layout.TryGetDrawableInfo(ruleset, out var stored))
                return stored;

            return defaultHudDrawables(skin, ruleset).ToArray();
        }

        private static SerialisedDrawableInfo[] hudDrawables(Skin skin, RulesetInfo osu)
            => ZoneDrawables(skin, null).Concat(ZoneDrawables(skin, osu)).ToArray();

        private static IEnumerable<SerialisedDrawableInfo> defaultHudDrawables(Skin skin, RulesetInfo? ruleset)
        {
            using var hud = skin.GetDrawableComponent(new GlobalSkinnableContainerLookup(GlobalSkinnableContainers.MainHUDComponents, ruleset));

            if (hud is Container container)
            {
                foreach (var child in container)
                {
                    if (child is ISerialisableDrawable)
                        yield return child.CreateSerialisedInfo();
                }
            }
        }
    }
}
