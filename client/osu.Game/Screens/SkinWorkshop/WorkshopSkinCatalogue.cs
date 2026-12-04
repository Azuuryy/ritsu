// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>A skin offered in the Skin Workshop library for one element.</summary>
    /// <param name="Skin">The skin.</param>
    /// <param name="Name">Its name as the skin selector shows it.</param>
    /// <param name="IsDefault">Whether it is the built-in classic skin, which stands for the defaults every legacy skin falls back to.</param>
    public record WorkshopSkinEntry(Live<SkinInfo> Skin, string Name, bool IsDefault);

    /// <summary>
    /// Ritsu: the skins the Skin Workshop library offers for an element: the built-in classic skin first, then every installed skin that
    /// has its own version of the element (<see cref="SkinElementMatcher"/>), by name. Reads file names from the realm, skin.ini for
    /// glyph prefixes and saved retouches; never an image or a sound, and never writes.
    /// </summary>
    public static class WorkshopSkinCatalogue
    {
        private static readonly Guid[] built_in_code_skins = { SkinInfo.ARGON_SKIN, SkinInfo.ARGON_PRO_SKIN, SkinInfo.TRIANGLES_SKIN, SkinInfo.RANDOM_SKIN };

        public static IReadOnlyList<WorkshopSkinEntry> For(LibraryComponentType type, SkinManager skins)
        {
            bool sounds = type == LibraryComponentType.SoundSet;
            string? prefixSetting = prefixSettingOf(type);

            WorkshopSkinEntry? classic = null;
            var own = new List<WorkshopSkinEntry>();

            foreach (var live in skins.GetAllUsableSkins())
            {
                if (built_in_code_skins.Contains(live.ID))
                    continue;

                if (live.ID == SkinInfo.CLASSIC_SKIN)
                {
                    classic = new WorkshopSkinEntry(live, live.PerformRead(s => s.ToString()), true);
                    continue;
                }

                var (name, legacy, files) = live.PerformRead(s => (s.ToString(), WorkshopSkinStyles.StyleOf(s) == WorkshopSkinStyle.Legacy,
                    s.Files.Select(f => f.Filename).ToArray()));

                // Images only reach legacy skins; sound sets come from any style.
                if (!sounds && !legacy)
                    continue;

                var saved = skins.RetouchStore.Load(live.ID);
                string? prefix = prefixSetting == null ? null : prefixOf(live, prefixSetting, saved, skins);

                if (SkinElementMatcher.HasOwn(type, files, prefix, saved))
                    own.Add(new WorkshopSkinEntry(live, name, false));
            }

            var entries = own.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();

            if (classic != null)
                entries.Insert(0, classic);

            return entries;
        }

        private static string? prefixSettingOf(LibraryComponentType type) => type switch
        {
            LibraryComponentType.HitCircleNumbers => nameof(SkinConfiguration.LegacySetting.HitCirclePrefix),
            LibraryComponentType.ScoreFont => nameof(SkinConfiguration.LegacySetting.ScorePrefix),
            LibraryComponentType.ComboFont => nameof(SkinConfiguration.LegacySetting.ComboPrefix),
            _ => null,
        };

        /// <summary>The prefix the game looks glyphs up with: the saved retouch wins over skin.ini.</summary>
        private static string? prefixOf(Live<SkinInfo> skin, string setting, SkinRetouches saved, SkinManager skins)
        {
            if (saved.Config.TryGetValue(setting, out string? retouched))
                return retouched;

            var store = new RealmBackedResourceStore<SkinInfo>(skin, ((IStorageResourceProvider)skins).Files, null);
            using var stream = store.GetStream(@"skin.ini");
            if (stream == null)
                return null;

            using var reader = new LineBufferedReader(stream);
            return new LegacySkinDecoder().Decode(reader).ConfigDictionary.GetValueOrDefault(setting);
        }
    }
}
