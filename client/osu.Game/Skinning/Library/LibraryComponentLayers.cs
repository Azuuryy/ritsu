// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// The layers each <see cref="LibraryComponentType"/> covers, in drawing order, and the skin.ini values it carries.
    /// Animated layers are listed by their base name; their frames (<c>name-0</c>, <c>name-1</c>…) belong to the same layer.
    /// </summary>
    public static class LibraryComponentLayers
    {
        private static readonly string[] digits = Enumerable.Range(0, 10).Select(i => i.ToString()).ToArray();

        private static readonly string[] score_glyphs = digits.Concat(new[] { "comma", "dot", "percent", "x" }).ToArray();
        private static readonly string[] combo_glyphs = digits.Append("x").ToArray();

        private static readonly string[] spinner =
        {
            "spinner-background", "spinner-circle", "spinner-approachcircle", "spinner-metre", "spinner-bottom", "spinner-top",
            "spinner-glow", "spinner-middle", "spinner-middle2", "spinner-clear", "spinner-spin", "spinner-rpm",
        };

        // The Skin Workshop's sound list (step 1).
        private static readonly string[] sounds = new[] { "normal", "soft", "drum" }
                                                  .SelectMany(bank => new[] { "hitnormal", "hitwhistle", "hitfinish", "hitclap", "slidertick", "sliderslide" }
                                                      .Select(sample => $"{bank}-{sample}"))
                                                  .Concat(new[] { "spinnerspin", "spinnerbonus", "combobreak" })
                                                  .ToArray();

        /// <summary>
        /// Layer names of <paramref name="type"/>. Fonts and hit circle numbers use glyph names, mapped to the skin's prefix when placed;
        /// every other type uses full lookup names.
        /// </summary>
        public static IReadOnlyList<string> For(LibraryComponentType type) => type switch
        {
            LibraryComponentType.HitCircle => new[] { "hitcircle", "hitcircleoverlay" },
            LibraryComponentType.ApproachCircle => new[] { "approachcircle" },
            LibraryComponentType.HitCircleNumbers => digits,
            LibraryComponentType.SliderBall => new[] { "sliderb", "sliderfollowcircle", "reversearrow" },
            LibraryComponentType.Spinner => spinner,
            LibraryComponentType.Cursor => new[] { "cursor", "cursormiddle" },
            LibraryComponentType.CursorTrail => new[] { "cursortrail" },
            LibraryComponentType.HitJudgements => new[] { "hit0", "hit50", "hit100", "hit100k", "hit300", "hit300k", "hit300g" },
            LibraryComponentType.FollowPoint => new[] { "followpoint" },
            LibraryComponentType.HealthBar => new[] { "scorebar-bg", "scorebar-colour", "scorebar-ki", "scorebar-kidanger", "scorebar-kidanger2", "scorebar-marker" },
            LibraryComponentType.ScoreFont => score_glyphs,
            LibraryComponentType.ComboFont => combo_glyphs,
            LibraryComponentType.SoundSet => sounds,
            LibraryComponentType.RankLetters => new[] { "XH", "X", "SH", "S", "A", "B", "C", "D" }.Select(rank => $"ranking-{rank}-small").ToArray(),
            LibraryComponentType.KeyOverlay => new[] { "inputoverlay-key", "inputoverlay-background" },
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        /// <summary>
        /// The skin.ini settings that change how <paramref name="type"/>'s files are drawn
        /// (<see cref="SkinConfiguration.LegacySetting"/> or osu! ruleset names, as retouch config keys).
        /// </summary>
        public static IReadOnlyList<string> ConfigKeys(LibraryComponentType type) => type switch
        {
            LibraryComponentType.HitCircleNumbers => new[] { "HitCircleOverlap" },
            LibraryComponentType.ScoreFont => new[] { "ScoreOverlap" },
            LibraryComponentType.ComboFont => new[] { "ComboOverlap" },
            LibraryComponentType.Cursor => new[] { "CursorExpand", "CursorCentre", "CursorRotate" },
            LibraryComponentType.CursorTrail => new[] { "CursorTrailRotate" },
            LibraryComponentType.SliderBall => new[] { "AllowSliderBallTint", "AnimationFramerate" },
            LibraryComponentType.HitJudgements or LibraryComponentType.FollowPoint or LibraryComponentType.HealthBar => new[] { "AnimationFramerate" },
            _ => Array.Empty<string>(),
        };
    
        /// <summary>
        /// Ritsu: whether the library frames <paramref name="type"/> like a cursor: on its opaque part, small, never enlarged past its pixels,
        /// so soft glows neither shrink it nor is it pixelated.
        /// </summary>
        public static bool FramedAsCursor(LibraryComponentType type) => type is LibraryComponentType.Cursor or LibraryComponentType.CursorTrail;

        /// <summary>The element's name in the workshop library.</summary>
        public static string TitleOf(LibraryComponentType type) => type switch
        {
            LibraryComponentType.HitCircle => "Hit circle",
            LibraryComponentType.ApproachCircle => "Approach circle",
            LibraryComponentType.HitCircleNumbers => "Numbers",
            LibraryComponentType.SliderBall => "Slider ball",
            LibraryComponentType.Spinner => "Spinner",
            LibraryComponentType.Cursor => "Cursor",
            LibraryComponentType.HitJudgements => "Judgements",
            LibraryComponentType.FollowPoint => "Follow points",
            LibraryComponentType.HealthBar => "Health bar",
            LibraryComponentType.ScoreFont => "Score font",
            LibraryComponentType.ComboFont => "Combo font",
            LibraryComponentType.SoundSet => "Sound set",
            LibraryComponentType.CursorTrail => "Cursor trail",
            LibraryComponentType.RankLetters => "Rank letters",
            LibraryComponentType.KeyOverlay => "Key overlay",
            _ => type.ToString(),
        };
    }
}
