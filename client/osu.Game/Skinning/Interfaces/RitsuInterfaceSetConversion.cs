// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using osu.Framework.Platform;
using osu.Game.Configuration;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: turns the interface versions saved per screen and the old display options into interface sets, once (part 2a). The old folders
    /// are only read: nothing in them is written, moved or deleted.
    /// </summary>
    public static class RitsuInterfaceSetConversion
    {
        public const string MY_INTERFACE = "My interface";

        /// <summary>The display options the sets replace, as they were set.</summary>
        public record OldOptions(bool StableSongSelect, bool LegacyFooter, ResultsScreenStyle Results);

        public static bool RunOnce(Storage gameStorage, RitsuInterfaceSetStore sets, bool alreadyConverted, OldOptions options)
        {
            if (sets.ConversionComplete)
                return false;

            if (!alreadyConverted)
                Run(gameStorage, sets, options);

            sets.MarkConversionComplete();
            return !alreadyConverted;
        }

        public static void Run(Storage gameStorage, RitsuInterfaceSetStore sets, OldOptions options)
        {
            var gameplay = new RitsuInterfaceFolder(gameStorage, RitsuInterfaceScreen.Gameplay);
            var songSelect = new RitsuInterfaceFolder(gameStorage, RitsuInterfaceScreen.SongSelect);
            var start = options.StableSongSelect ? RitsuComponentVersion.Stable : RitsuComponentVersion.Lazer;

            foreach (var folder in new[] { gameplay, songSelect })
            {
                foreach (var version in folder.Versions)
                {
                    string id = "converted-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{folder.Screen}:{version.ID}")));
                    if (sets.Get(id) != null)
                        continue;

                    sets.Edit(id, s =>
                    {
                        reset(s);
                        s.Name = sets.UniqueName(version.Name);
                        s.PlayMenuStart = start;
                        s.SetEntry(folder.Screen, version.Duplicate(version.Name));
                    });
                }
            }

            var activeGameplay = gameplay.Active;
            var activeSongSelect = songSelect.Active;
            bool footerMix = options.LegacyFooter && !options.StableSongSelect;

            if (activeGameplay == null && activeSongSelect == null && !footerMix)
            {
                string? builtIn = (options.StableSongSelect, options.Results) switch
                {
                    (false, ResultsScreenStyle.Default) => RitsuBuiltInSets.LAZER,
                    (true, ResultsScreenStyle.Legacy) => RitsuBuiltInSets.STABLE,
                    (false, ResultsScreenStyle.V2) => RitsuBuiltInSets.G0V0,
                    _ => null,
                };

                if (builtIn != null)
                {
                    sets.ActiveID = builtIn;
                    return;
                }
            }

            const string converted_active_id = "converted-active";
            if (sets.Get(converted_active_id) != null)
            {
                sets.ActiveID = converted_active_id;
                return;
            }

            sets.ActiveID = sets.Edit(converted_active_id, s =>
            {
                reset(s);
                s.Name = sets.UniqueName(MY_INTERFACE);
                s.PlayMenuStart = start;
                s.Results = options.Results;
                s.Gameplay = activeGameplay?.Duplicate(s.Name);
                s.PlayMenu = activeSongSelect?.Duplicate(s.Name);
                if (footerMix)
                {
                    s.PlayMenu ??= new RitsuInterfaceVersion { Name = s.Name };
                    addMissingStableFooter(s.PlayMenu);
                }
            });
        }

        /// <summary>A new set starts from Lazer, whatever set is active while converting.</summary>
        private static void reset(RitsuInterfaceSet set)
        {
            set.Gameplay = null;
            set.PlayMenu = null;
            set.PlayMenuStart = RitsuComponentVersion.Lazer;
            set.Results = ResultsScreenStyle.Default;
        }

        /// <summary>A lazer Play menu whose bottom bar and Back button are stable: what the old "Legacy footer" option showed.</summary>
        private static void addMissingStableFooter(RitsuInterfaceVersion version)
        {
            var existing = version.Layers.SelectMany(l => l.Readable()).Where(e => !e.followsPlayfield)
                                  .Select(e => RitsuMainComponent.StoredComponentID(e.info)).ToHashSet();
            var missing = RitsuSongSelectComponents.InFooter.Where(id => !existing.Contains(id)).ToArray();
            if (missing.Length == 0)
                return;

            var layer = version.Layers.LastOrDefault(l => !l.Hidden && !l.Locked);
            if (layer == null)
            {
                layer = new RitsuInterfaceLayer { Name = version.Layers.Count == 0 ? RitsuInterfaceVersion.FIRST_LAYER_NAME : "Footer" };
                version.Layers.Add(layer);
            }

            foreach (string id in missing)
                layer.Add(RitsuMainComponent.For(id, RitsuComponentVersion.Stable).CreateSerialisedInfo(), false);
        }
    }
}
