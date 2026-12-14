// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using NUnit.Framework;
using osu.Framework.Audio.Track;
using osu.Framework.Graphics.Textures;
using osu.Game.Beatmaps;
using osu.Game.Skinning;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class WorkingBeatmapPreviewTrackTest
    {
        private const double track_length = 20000;

        [TestCase(5000, 0, 5000)]
        [TestCase(5000, 1000, 6000)]
        [TestCase(5000, -10000, 0)]
        [TestCase(-1, 0, 0.4 * track_length)]
        public void TestPreviewRestartPointIsSetOnVirtualTrack(int previewTime, double offset, double expectedRestartPoint)
        {
            var working = new TestWorkingBeatmap(previewTime, track_length);

            var track = working.LoadTrack();

            working.PrepareTrackForPreview(false, offset);

            Assert.That(track.RestartPoint, Is.EqualTo(expectedRestartPoint).Within(0.001));
        }

        private class TestWorkingBeatmap : WorkingBeatmap
        {
            private readonly double length;

            public TestWorkingBeatmap(int previewTime, double length)
                : base(new BeatmapInfo { Metadata = new BeatmapMetadata { PreviewTime = previewTime } }, null)
            {
                this.length = length;
            }

            protected override IBeatmap GetBeatmap() => throw new NotImplementedException();

            public override Texture GetBackground() => throw new NotImplementedException();

            protected override Track GetBeatmapTrack() => new TrackVirtual(length);

            protected internal override ISkin GetSkin() => throw new NotImplementedException();

            public override Stream GetStream(string storagePath) => throw new NotImplementedException();
        }
    }
}
