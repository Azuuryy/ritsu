// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Audio;
using osuTK.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Answers colour, texture and sample lookups from a <see cref="SkinRetouches"/> document.
    /// Only reads the skin's retouch folder; never the skin's own files.
    /// </summary>
    public class SkinRetouchResolver : IDisposable
    {
        private const string gameplay_prefix = "Gameplay/";

        // Ritsu: Legacy elements drawn as animations, with the separator before their frame number.
        /// <summary>The frame prefix of an animated element (<c>sliderb</c>, <c>hit300-</c>), or null if it is not animated.</summary>
        public static string? AnimationPrefix(string elementName)
            => Array.Find(animation_prefixes, a => a.ElementName == elementName).Prefix;

        private static readonly (string ElementName, string Prefix)[] animation_prefixes =
        {
            ("sliderb", "sliderb"),
            ("sliderfollowcircle", "sliderfollowcircle-"),
            ("scorebar-colour", "scorebar-colour-"),
            ("followpoint", "followpoint-"),
            ("hit0", "hit0-"),
            ("hit50", "hit50-"),
            ("hit100", "hit100-"),
            ("hit100k", "hit100k-"),
            ("hit300", "hit300-"),
            ("hit300k", "hit300k-"),
            ("hit300g", "hit300g-"),
        };

        public SkinRetouches Retouches { get; }

        private readonly Storage skinStorage;
        private readonly IRenderer renderer;

        private readonly TextureStore textures;
        private readonly ISampleStore? hitSamples;
        private readonly ISampleStore? samples;

        private readonly IReadOnlyList<Color4>? comboColours;

        private readonly HashSet<string> loggedPaths = new HashSet<string>();

        private readonly object transparentLock = new object();
        private Texture? transparentTexture;

        private bool isDisposed;

        public SkinRetouchResolver(SkinRetouches retouches, Storage skinStorage, IRenderer renderer, AudioManager? audio)
        {
            Retouches = retouches;
            this.skinStorage = skinStorage;
            this.renderer = renderer;

            textures = new TextureStore(renderer, new MaxDimensionLimitedTextureLoaderStore(new TextureLoaderStore(new StorageBackedResourceStore(skinStorage))), scaleAdjust: 1);

            if (audio != null)
            {
                // Mirror Skin.RecycleSamples(): hitsounds skip global adjustments, other samples apply them.
                hitSamples = audio.GetSampleStore(new StorageBackedResourceStore(skinStorage), applyGlobalAdjustments: false);
                hitSamples.PlaybackConcurrency = OsuGameBase.SAMPLE_CONCURRENCY;

                samples = audio.GetSampleStore(new StorageBackedResourceStore(skinStorage), applyGlobalAdjustments: true);
                samples.PlaybackConcurrency = OsuGameBase.SAMPLE_CONCURRENCY;
            }

            var parsedComboColours = retouches.ComboColours?
                                              .Where(colour => colour != null)
                                              .Select(colour => colour.Rest)
                                              .ToList();

            if (parsedComboColours?.Count > 0)
                comboColours = parsedComboColours;
        }

        public bool TryGetConfig<TLookup, TValue>(TLookup lookup, out IBindable<TValue>? value)
            where TLookup : notnull
            where TValue : notnull
        {
            value = null;

            switch (lookup)
            {
                case GlobalSkinColours global when global == GlobalSkinColours.ComboColours:
                    return comboColours != null && answer(new Bindable<IReadOnlyList<Color4>>(comboColours), out value);

                case SkinComboColourLookup comboLookup:
                    if (comboColours == null)
                        return false;

                    int index = comboLookup.ColourIndex % comboColours.Count;
                    if (index < 0)
                        index += comboColours.Count;

                    return answer(new Bindable<Color4>(comboColours[index]), out value);

                // Ritsu: the whole retouched colour, with its kind and stops (Skin Workshop colours).
                case RitsuColourLookup colourLookup:
                    RitsuColour? retouched = colourLookup.Element switch
                    {
                        RitsuColourElement.Combo => comboColour(colourLookup.ComboIndex),
                        RitsuColourElement.ApproachCircle => Retouches.ApproachCircleColour,
                        RitsuColourElement.CursorTint => Retouches.CursorTint,
                        RitsuColourElement.CursorPressed => Retouches.CursorPressedColour,
                        RitsuColourElement.CursorTrail => Retouches.CursorTrailColour,
                        RitsuColourElement.SliderTrack => Retouches.SliderTrack,
                        RitsuColourElement.SliderBorder => Retouches.SliderBorder,
                        RitsuColourElement.SliderBall => Retouches.SliderBall,
                        RitsuColourElement.SpinnerBackground => Retouches.SpinnerBackground,
                        RitsuColourElement.Judgement300 => Retouches.Judgement300Colour,
                        RitsuColourElement.Judgement100 => Retouches.Judgement100Colour,
                        RitsuColourElement.Judgement50 => Retouches.Judgement50Colour,
                        RitsuColourElement.JudgementMiss => Retouches.JudgementMissColour,
                        _ => null,
                    };

                    if (retouched != null && Retouches.ExactColours.Contains(colourLookup.Element.ToString())
                        && RitsuColourElements.SupportsExactColour(colourLookup.Element))
                    {
                        if (retouched.Kind == RitsuColourKind.Fixed)
                            retouched = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { retouched.Rest, retouched.Rest });

                        if (retouched.Kind == RitsuColourKind.Gradient)
                            retouched = retouched.WithRecolour(true);
                    }

                    return retouched != null && answer(new Bindable<RitsuColour>(retouched), out value);

                case SkinCustomColourLookup customLookup:
                    RitsuColour? colour = customLookup.Lookup.ToString() switch
                    {
                        "SliderTrackOverride" => Retouches.SliderTrack,
                        "SliderBorder" => Retouches.SliderBorder,
                        "SliderBall" => Retouches.SliderBall,
                        "SpinnerBackground" => Retouches.SpinnerBackground,
                        _ => null,
                    };

                    return answerColour(colour, out value);

                case RitsuSkinSetting setting:
                    switch (setting)
                    {
                        case RitsuSkinSetting.CursorTint:
                            return answerColour(Retouches.CursorTint, out value);

                        case RitsuSkinSetting.CursorPressedColour:
                            return answerColour(Retouches.CursorPressedColour, out value);

                        case RitsuSkinSetting.CursorTrailColour:
                            return answerColour(Retouches.CursorTrailColour, out value);

                        case RitsuSkinSetting.HealthBarColour:
                            return answerHexColour(Retouches.HealthBarColour, out value);

                        case RitsuSkinSetting.ScoreFontColour:
                            return answerHexColour(Retouches.ScoreFontColour, out value);

                        case RitsuSkinSetting.ComboFontColour:
                            return answerHexColour(Retouches.ComboFontColour, out value);

                        case RitsuSkinSetting.CursorScale:
                            return Retouches.CursorScale is float scale && answer(new Bindable<float>(scale), out value);

                        case RitsuSkinSetting.CursorTrailLength:
                            return Retouches.CursorTrailLength is float length && answer(new Bindable<float>(length), out value);

                        case RitsuSkinSetting.CursorTrailDensity:
                            return Retouches.CursorTrailDensity is float density && answer(new Bindable<float>(density), out value);

                        case RitsuSkinSetting.CursorTrailWidth:
                            return Retouches.CursorTrailWidth is float width && answer(new Bindable<float>(width), out value);

                        case RitsuSkinSetting.CursorPressedScale:
                            return Retouches.CursorPressedScale is float pressed && answer(new Bindable<float>(pressed), out value);

                        case RitsuSkinSetting.CircleScale:
                            return Retouches.CircleScale is float circle && answer(new Bindable<float>(circle), out value);

                        case RitsuSkinSetting.SliderScale:
                            return Retouches.SliderScale is float slider && answer(new Bindable<float>(slider), out value);

                        case RitsuSkinSetting.SliderThickness:
                            return Retouches.SliderThickness is float thickness && answer(new Bindable<float>(thickness), out value);

                        case RitsuSkinSetting.SliderBorderWidth:
                            return Retouches.SliderBorderWidth is float border && answer(new Bindable<float>(border), out value);

                        case RitsuSkinSetting.ApproachCircleScale:
                            return Retouches.ApproachCircleScale is float approach && answer(new Bindable<float>(approach), out value);

                        case RitsuSkinSetting.ApproachCircleColour:
                            return answerColour(Retouches.ApproachCircleColour, out value);

                        case RitsuSkinSetting.SpinnerScale:
                            return Retouches.SpinnerScale is float spinner && answer(new Bindable<float>(spinner), out value);

                        case RitsuSkinSetting.CursorTrailEnabled:
                            return Retouches.CursorTrailEnabled is bool trail && answer(new Bindable<bool>(trail), out value);

                        case RitsuSkinSetting.ShowHitCircleNumbers:
                            return Retouches.ShowHitCircleNumbers is bool numbers && answer(new Bindable<bool>(numbers), out value);

                        case RitsuSkinSetting.ShowKiaiFlash:
                            return Retouches.ShowKiaiFlash is bool kiai && answer(new Bindable<bool>(kiai), out value);
                    }

                    break;

                // Ritsu: skin.ini values carried by placed library components, parsed the way LegacySkin parses skin.ini.
                case Enum setting when setting.GetType().Name is nameof(SkinConfiguration.LegacySetting) or "OsuSkinConfiguration":
                    return Retouches.Config.TryGetValue(setting.ToString(), out string? text) && answerConfig(text, out value);
            }

            return false;
        }

        private static bool answerConfig<TValue>(string text, out IBindable<TValue>? value)
            where TValue : notnull
        {
            value = null;

            try
            {
                // Like LegacySkin: booleans may be written 0 or 1.
                if (typeof(TValue) == typeof(bool) && !bool.TryParse(text, out _))
                    text = (System.Convert.ToInt32(text, CultureInfo.InvariantCulture) != 0).ToString();

                var bindable = new Bindable<TValue>();
                bindable.Parse(text, CultureInfo.InvariantCulture);
                value = bindable;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool TryGetTexture(string componentName, WrapMode wrapModeS, WrapMode wrapModeT, out Texture? texture)
        {
            texture = null;

            if (isDisposed)
                return false;

            string name = componentName.Replace(@"@2x", string.Empty);

            // A hidden element wins over an imported image for the same element.
            if (isHidden(name))
            {
                texture = getTransparentTexture();
                return true;
            }

            // Ritsu: Legacy looks up numbered textures before trying the base name.
            if (Retouches.Images.Count == 0)
                return false;

            var (elementName, prefix, firstFrame) = getAnimationElement(name);

            if (elementName != null)
            {
                // Ritsu: imported frames replace the skin's whole series; a handled null ends it, so the skin's extra frames never show.
                if (Retouches.Images.ContainsKey(prefix + "0"))
                {
                    texture = getImportedTexture(name, wrapModeS, wrapModeT);
                    return true;
                }

                if (getImportedTexture(elementName, wrapModeS, wrapModeT) is Texture animationTexture)
                {
                    // Ritsu: a single imported image is the only frame.
                    texture = firstFrame ? animationTexture : null;
                    return true;
                }
            }

            texture = getImportedTexture(name, wrapModeS, wrapModeT);
            return texture != null;
        }

        // Ritsu: share media loading and missing-file fallback between frame and direct lookups.
        private Texture? getImportedTexture(string name, WrapMode wrapModeS, WrapMode wrapModeT)
        {
            if (!Retouches.Images.TryGetValue(name, out string? path) || string.IsNullOrEmpty(path))
                return null;

            Texture? loaded = null;

            try
            {
                if (skinStorage.Exists(path))
                    loaded = textures.Get(path, wrapModeS, wrapModeT);
            }
            catch (Exception e)
            {
                logOnce(path, $"Ritsu: could not load retouched image \"{path}\" ({e.Message}); using the skin's own element.");
                return null;
            }

            if (loaded == null)
            {
                logOnce(path, $"Ritsu: retouched image \"{path}\" is missing or unreadable; using the skin's own element.");
                return null;
            }

            loaded.ScaleAdjust = Path.GetFileNameWithoutExtension(path).EndsWith(@"@2x", StringComparison.Ordinal) ? 2 : 1;
            return loaded;
        }

        // Ritsu: match the separators used by LegacySliderBall and OsuLegacySkinTransformer.
        private static (string? ElementName, string Prefix, bool FirstFrame) getAnimationElement(string name)
        {
            foreach (var (elementName, prefix) in animation_prefixes)
            {
                if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length == prefix.Length)
                    continue;

                var suffix = name.AsSpan(prefix.Length);
                if (suffix.IndexOfAnyExceptInRange('0', '9') < 0)
                    return (elementName, prefix, suffix.SequenceEqual("0"));
            }

            return (null, string.Empty, false);
        }

        public bool TryGetSample(ISampleInfo sampleInfo, out ISample? sample)
        {
            sample = null;

            var store = sampleInfo.IsHitsound ? hitSamples : samples;

            if (store == null || isDisposed || Retouches.Samples.Count == 0)
                return false;

            foreach (string key in getSampleKeys(sampleInfo))
            {
                if (!Retouches.Samples.TryGetValue(key, out string? path) || string.IsNullOrEmpty(path))
                    continue;

                try
                {
                    if (skinStorage.Exists(path))
                        sample = store.Get(path);
                }
                catch (Exception e)
                {
                    logOnce(path, $"Ritsu: could not load retouched sample \"{path}\" ({e.Message}); using the skin's own sample.");
                    continue;
                }

                if (sample != null)
                    return true;

                logOnce(path, $"Ritsu: retouched sample \"{path}\" is missing or unreadable; using the skin's own sample.");
            }

            return false;
        }

        private static IEnumerable<string> getSampleKeys(ISampleInfo sampleInfo)
        {
            if (sampleInfo is HitSampleInfo hitSample)
            {
                // The suffix is ignored on purpose: numbered variants fall back to the base retouch.
                yield return $"{hitSample.Bank}-{hitSample.Name}";
                yield return hitSample.Name;
                // Ritsu: match the max-bonus sample's normal fallback once explicit retouches have been tried.
                if (hitSample.Name == "spinnerbonus-max")
                {
                    yield return $"{hitSample.Bank}-spinnerbonus";
                    yield return "spinnerbonus";
                }

                yield break;
            }

            foreach (string name in sampleInfo.LookupNames)
                yield return name.StartsWith(gameplay_prefix, StringComparison.Ordinal) ? name.Substring(gameplay_prefix.Length) : name;
        }

        private bool isHidden(string name)
        {
            switch (name)
            {
                case "approachcircle":
                    return Retouches.ShowApproachCircles == false;

                case "lighting":
                    return Retouches.ShowHitLighting == false;
            }

            if (Retouches.ShowFollowPoints == false)
            {
                if (name == "followpoint")
                    return true;

                const string prefix = "followpoint-";

                if (name.Length > prefix.Length && name.StartsWith(prefix, StringComparison.Ordinal))
                    return name.Skip(prefix.Length).All(char.IsAsciiDigit);
            }

            return false;
        }

        private Texture getTransparentTexture()
        {
            lock (transparentLock)
            {
                if (transparentTexture != null)
                    return transparentTexture;

                var created = renderer.CreateTexture(1, 1, initialisationColour: Color4.Transparent);
                created.SetData(new TextureUpload(new Image<Rgba32>(1, 1, new Rgba32(0, 0, 0, 0))));
                return transparentTexture = created;
            }
        }

        private void logOnce(string path, string message)
        {
            lock (loggedPaths)
            {
                if (!loggedPaths.Add(path))
                    return;
            }

            Logger.Log(message, level: LogLevel.Important);
        }

        /// <summary>The retouched combo colour at <paramref name="index"/>, wrapped like <see cref="SkinComboColourLookup"/>.</summary>
        private RitsuColour? comboColour(int index)
        {
            var colours = Retouches.ComboColours?.Where(colour => colour != null).ToList();

            if (colours == null || colours.Count == 0)
                return null;

            index %= colours.Count;
            return colours[index < 0 ? index + colours.Count : index];
        }

        private static bool answerColour<TValue>(RitsuColour? colour, out IBindable<TValue>? value)
        {
            value = null;
            return colour != null && answer(new Bindable<Color4>(colour.Rest), out value);
        }

        private static bool answerHexColour<TValue>(string? colourString, out IBindable<TValue>? value)
        {
            value = null;
            return !string.IsNullOrWhiteSpace(colourString) && Colour4.TryParseHex(colourString.Trim(), out var colour)
                   && answer(new Bindable<Color4>(colour), out value);
        }

        /// <summary>
        /// Same shape as the skins' <see cref="SkinUtils.As{TValue}"/>, but a mismatched <typeparamref name="TValue"/> is "not answered" instead of throwing.
        /// </summary>
        private static bool answer<TValue>(object bindable, out IBindable<TValue>? value)
        {
            value = bindable as Bindable<TValue>;
            return value != null;
        }

        public void Dispose()
        {
            if (isDisposed)
                return;

            isDisposed = true;

            textures.Dispose();
            hitSamples?.Dispose();
            samples?.Dispose();

            lock (transparentLock)
            {
                transparentTexture?.Dispose();
                transparentTexture = null;
            }
        }
    }
}
