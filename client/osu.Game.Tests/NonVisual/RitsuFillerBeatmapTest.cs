// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using NUnit.Framework;
using osu.Game.Beatmaps;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuFillerBeatmapTest
    {
        [TestCase(2, BeatmapOnlineStatus.Graveyard, true)]
        [TestCase(0, BeatmapOnlineStatus.None, true)]
        [TestCase(3, BeatmapOnlineStatus.Graveyard, false)]
        [TestCase(-1, BeatmapOnlineStatus.None, false)]
        [TestCase(2, BeatmapOnlineStatus.WIP, false)]
        [TestCase(2, BeatmapOnlineStatus.LocallyModified, false)]
        public void OnlyAnUntouchedFillerStaysSilent(int objects, BeatmapOnlineStatus status, bool filler)
            => Assert.That(WorkingBeatmapCache.IsFiller(new BeatmapInfo { TotalObjectCount = objects, Status = status }), Is.EqualTo(filler));
    }
}
