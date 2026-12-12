// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Library;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchQueueViewerTest
    {
        [Test]
        public void AddKeepsTheViewerAndHandAddedItemsHaveNone()
        {
            var queue = new RitsuBeatmapQueue();

            Assert.That(queue.Add(map("a"), "alice"), Is.True);
            Assert.That(queue.Add(map("b")), Is.True);

            Assert.That(queue.Snapshot().Select(item => item.Viewer), Is.EqualTo(new string?[] { "alice", null }));
            Assert.That(queue.ViewerOf("a"), Is.EqualTo("alice"));
            Assert.That(queue.ViewerOf("b"), Is.Null);
        }

        [Test]
        public void MoveAndShufflePreserveTheViewer()
        {
            var queue = new RitsuBeatmapQueue();
            queue.Add(map("a"), "alice");
            queue.Add(map("b"));
            queue.Add(map("c"), "carol");

            Assert.That(queue.Move("a", 1), Is.True);
            Assert.That(queue.Snapshot().Select(item => item.Hash), Is.EqualTo(new[] { "b", "a", "c" }));

            queue.Shuffle(new Random(1));

            Assert.That(viewers(queue), Is.EqualTo(new Dictionary<string, string?> { ["a"] = "alice", ["b"] = null, ["c"] = "carol" }));
        }

        [Test]
        public void PlayNextMovesTheQueuedItemWithItsViewer()
        {
            var queue = new RitsuBeatmapQueue();
            queue.Add(map("a"));
            queue.Add(map("b"), "bob");

            Assert.That(queue.AddNext(map("b")), Is.True);

            Assert.That(queue.Snapshot().Select(item => item.Hash), Is.EqualTo(new[] { "b", "a" }));
            Assert.That(queue.Snapshot()[0].Viewer, Is.EqualTo("bob"));
        }

        [Test]
        public void TakenItemKeepsItsViewerWhileItPlays()
        {
            var queue = new RitsuBeatmapQueue();
            var a = map("a");
            queue.Add(a, "alice");
            queue.Add(map("b"));

            Assert.That(queue.Start(hash => hash == "a" ? a : null, _ => { }), Is.True);

            Assert.That(queue.Current, Is.EqualTo("a"));
            Assert.That(queue.ViewerOf("a"), Is.EqualTo("alice"));
            Assert.That(queue.Snapshot().Select(item => item.Hash), Is.EqualTo(new[] { "b" }));
        }

        private static Dictionary<string, string?> viewers(RitsuBeatmapQueue queue) => queue.Snapshot().ToDictionary(item => item.Hash, item => item.Viewer);

        private static BeatmapInfo map(string hash)
        {
            var beatmap = new BeatmapInfo { MD5Hash = hash };
            beatmap.BeatmapSet = new BeatmapSetInfo();
            return beatmap;
        }
    }
}
