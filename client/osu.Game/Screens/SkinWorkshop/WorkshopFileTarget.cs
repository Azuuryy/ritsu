// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Game.Skinning.Retouches;
using osu.Game.Utils;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>An image or sound of the skin that the workshop can replace.</summary>
    public sealed record WorkshopFileTarget(WorkshopCategory Category, string Key, string Name, bool Image)
    {
        public string? GetPath(SkinRetouches draft) => (Image ? draft.Images : draft.Samples).GetValueOrDefault(Key);

        public void SetPath(SkinRetouches draft, string? path)
        {
            var files = Image ? draft.Images : draft.Samples;

            if (path == null)
                files.Remove(Key);
            else
                files[Key] = path;
        }

        public bool Accepts(string fileName)
        {
            string extension = Path.GetExtension(fileName).ToLowerInvariant();
            return (Image ? SupportedExtensions.IMAGE_EXTENSIONS : SupportedExtensions.AUDIO_EXTENSIONS).Contains(extension);
        }

        public override string ToString() => Name;
    }

    public static class WorkshopFileTargets
    {
        private static readonly string[] banks = { "normal", "soft", "drum" };
        private static readonly string[] bank_samples = { "hitnormal", "hitwhistle", "hitfinish", "hitclap", "slidertick", "sliderslide" };

        /// <summary>The replaceable files of one category, in display order.</summary>
        public static IEnumerable<WorkshopFileTarget> For(WorkshopCategory category, WorkshopSkinStyle style)
        {
            if (category == WorkshopCategory.Sounds)
            {
                foreach (string bank in banks)
                {
                    foreach (string sample in bank_samples)
                        yield return sound($"{bank}-{sample}", $"{bank}: {sample}");
                }

                yield return sound("spinnerspin", "Spinner spin");
                yield return sound("spinnerbonus", "Spinner bonus");
                yield return sound("combobreak", "Combo break");
                yield break;
            }

            // Image replacements only reach Legacy skins.
            if (style != WorkshopSkinStyle.Legacy)
                yield break;

            switch (category)
            {
                case WorkshopCategory.Circles:
                    yield return image("hitcircle", "Hit circle");
                    yield return image("hitcircleoverlay", "Hit circle overlay");
                    yield return image("approachcircle", "Approach circle");
                    break;

                case WorkshopCategory.Sliders:
                    yield return image("sliderb", "Slider ball");
                    yield return image("sliderfollowcircle", "Slider follow circle");
                    yield return image("reversearrow", "Reverse arrow");
                    break;

                case WorkshopCategory.Spinners:
                    yield return image("spinner-background", "Background image");
                    yield return image("spinner-circle", "Spinner circle");
                    yield return image("spinner-approachcircle", "Approach circle");
                    break;

                case WorkshopCategory.Cursor:
                    yield return image("cursor", "Cursor");
                    yield return image("cursormiddle", "Cursor middle");
                    yield return image("cursortrail", "Cursor trail");
                    break;

                case WorkshopCategory.Hud:
                    yield return image("scorebar-bg", "Health bar background");
                    yield return image("scorebar-colour", "Health bar fill");
                    yield return image("scorebar-ki", "Health marker");
                    yield return image("scorebar-kidanger", "Health marker (danger)");
                    yield return image("scorebar-kidanger2", "Health marker (critical)");
                    yield return image("scorebar-marker", "Health marker (new style)");
                    break;
            }

            WorkshopFileTarget image(string key, string name) => new WorkshopFileTarget(category, key, name, true);
            WorkshopFileTarget sound(string key, string name) => new WorkshopFileTarget(category, key, name, false);
        }

        /// <summary>Every replaceable file for a skin style.</summary>
        public static IEnumerable<WorkshopFileTarget> All(WorkshopSkinStyle style)
            => Enum.GetValues<WorkshopCategory>().SelectMany(c => For(c, style));

        /// <summary>
        /// The target a file name refers to, the way skins name their files: "cursortrail@2x.png" is the cursor trail,
        /// "soft-hitclap.wav" the soft hit clap. Null when the name does not match a target of the right kind.
        /// </summary>
        public static WorkshopFileTarget? Match(string fileName, WorkshopSkinStyle style)
        {
            string stem = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
            if (stem.EndsWith("@2x", StringComparison.Ordinal))
                stem = stem[..^3];

            return All(style).FirstOrDefault(t => t.Key == stem && t.Accepts(fileName));
        }
    }
}
