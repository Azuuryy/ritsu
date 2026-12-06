// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using NUnit.Framework;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class SkinElementMatcherTest
    {
        [TestCase(LibraryComponentType.HitCircle, "hitcircle@2x.png", true)]
        [TestCase(LibraryComponentType.HitCircle, "HitCircleOverlay.PNG", true)]
        [TestCase(LibraryComponentType.HitCircle, "approachcircle.png", false)]
        [TestCase(LibraryComponentType.HitCircle, "hitcircle.wav", false)]
        [TestCase(LibraryComponentType.SliderBall, "sliderb12.png", true)]
        [TestCase(LibraryComponentType.SliderBall, "sliderbx.png", false)]
        [TestCase(LibraryComponentType.HitJudgements, "hit300-3@2x.png", true)]
        [TestCase(LibraryComponentType.FollowPoint, "followpoint-0.png", true)]
        [TestCase(LibraryComponentType.SoundSet, "soft-hitclap.wav", true)]
        [TestCase(LibraryComponentType.SoundSet, "sample.ogg", false)]
        [TestCase(LibraryComponentType.SoundSet, "hitcircle.png", false)]
        public void MatchesOwnFiles(LibraryComponentType type, string file, bool expected) =>
            Assert.That(SkinElementMatcher.HasOwn(type, new[] { file }, null, new SkinRetouches()), Is.EqualTo(expected));

        [Test]
        public void SkinElementMatcherFindsRankLetters()
            => Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.RankLetters, new[] { "ranking-S-small@2x.png" }, null, new SkinRetouches()), Is.True);

        [Test]
        public void SkinElementMatcherFindsKeyOverlay()
            => Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.KeyOverlay, new[] { "inputoverlay-key.png" }, null, new SkinRetouches()), Is.True);

        [Test]
        public void NumbersFollowTheSkinPrefix()
        {
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.HitCircleNumbers, new[] { "fonts/circle-4.png" }, @"fonts\circle", new SkinRetouches()), Is.True);
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.HitCircleNumbers, new[] { "default-4.png" }, "fonts/circle", new SkinRetouches()), Is.False);
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.HitCircleNumbers, new[] { "default-4@2x.png" }, null, new SkinRetouches()), Is.True);
        }

        [Test]
        public void TrailIsItsOwnElement()
        {
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.CursorTrail, new[] { "cursortrail@2x.png" }, null, new SkinRetouches()), Is.True);
            // A skin with only a trail has no cursor of its own, and the other way round.
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.Cursor, new[] { "cursortrail.png" }, null, new SkinRetouches()), Is.False);
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.CursorTrail, new[] { "cursor.png", "cursormiddle.png" }, null, new SkinRetouches()), Is.False);
            Assert.That(LibraryComponentLayers.ConfigKeys(LibraryComponentType.CursorTrail), Is.EqualTo(new[] { "CursorTrailRotate" }));
        }

        [Test]
        public void SavedRetouchCounts()
        {
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.Cursor, Array.Empty<string>(), null,
                new SkinRetouches { Images = { ["cursor"] = "images/cursor-1.png" } }), Is.True);
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.SoundSet, Array.Empty<string>(), null,
                new SkinRetouches { Samples = { ["drum-hitfinish"] = "samples/drum-hitfinish-1.wav" } }), Is.True);
            Assert.That(SkinElementMatcher.HasOwn(LibraryComponentType.Cursor, Array.Empty<string>(), null,
                new SkinRetouches { Images = { ["hitcircle"] = "images/hitcircle-1.png" } }), Is.False);
        }
    }
}
