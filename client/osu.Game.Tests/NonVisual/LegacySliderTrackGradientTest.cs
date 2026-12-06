// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>Ritsu: which gradient the Legacy slider track draws (Skin Workshop colours, part 3).</summary>
    [TestFixture]
    public class LegacySliderTrackGradientTest
    {
        private static readonly RitsuColour along = RitsuColour.Gradient(RitsuGradientType.AlongObject, 0, new[] { Color4.Red, Color4.Blue });
        private static readonly RitsuColour combo = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { Color4.Lime, Color4.Magenta });
        private static readonly RitsuColour conic = RitsuColour.Gradient(RitsuGradientType.Conic, 0, new[] { Color4.Lime, Color4.Magenta });

        [Test]
        public void RetouchShownDraws() => Assert.That(LegacySliderBody.TrackGradient(along, Color4.Red, combo), Is.SameAs(along));

        [Test]
        public void BeatmapTrackColourWins() => Assert.That(LegacySliderBody.TrackGradient(along, Color4.Yellow, combo), Is.Null);

        [Test]
        public void NoTrackColourFollowsTheCombo() => Assert.That(LegacySliderBody.TrackGradient(null, null, combo), Is.SameAs(combo));

        [Test]
        public void ConicComboIsNotDrawn() => Assert.That(LegacySliderBody.TrackGradient(null, null, conic), Is.Null);
    }
}
