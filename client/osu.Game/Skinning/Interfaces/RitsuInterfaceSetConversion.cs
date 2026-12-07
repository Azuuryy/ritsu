// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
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

        public static void Run(Storage gameStorage, RitsuInterfaceSetStore sets, OldOptions options)
        {
            var gameplay = new RitsuInterfaceFolder(gameStorage, RitsuInterfaceScreen.Gameplay);
            var songSelect = new RitsuInterfaceFolder(gameStorage, RitsuInterfaceScreen.SongSelect);
            var start = options.StableSongSelect ? RitsuComponentVersion.Stable : RitsuComponentVersion.Lazer;

            foreach (var folder in new[] { gameplay, songSelect })
            {
                foreach (var version in folder.Versions)
                {
                    sets.Edit(Guid.NewGuid().ToString(), s =>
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

            sets.ActiveID = sets.Edit(Guid.NewGuid().ToString(), s =>
            {
                reset(s);
                s.Name = sets.UniqueName(MY_INTERFACE);
                s.PlayMenuStart = start;
                s.Results = options.Results;
                s.Gameplay = activeGameplay?.Duplicate(s.Name);
                s.PlayMenu = activeSongSelect?.Duplicate(s.Name) ?? (footerMix ? stableFooter(s.Name) : null);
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
        private static RitsuInterfaceVersion stableFooter(string name)
        {
            var layer = new RitsuInterfaceLayer { Name = RitsuInterfaceVersion.FIRST_LAYER_NAME };
            layer.Add(RitsuMainComponent.For(RitsuSongSelectComponents.FOOTER, RitsuComponentVersion.Stable).CreateSerialisedInfo(), false);
            layer.Add(RitsuMainComponent.For(RitsuSongSelectComponents.BACK_BUTTON, RitsuComponentVersion.Stable).CreateSerialisedInfo(), false);
            return new RitsuInterfaceVersion { Name = name, Layers = { layer } };
        }
    }
}
