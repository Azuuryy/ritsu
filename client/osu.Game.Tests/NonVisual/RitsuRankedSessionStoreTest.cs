// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Offline.Ranked;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuRankedSessionStoreTest
    {
        [Test]
        public void SessionRoundTripsAndClears()
        {
            using var storage = new TemporaryNativeStorage($"ritsu-ranked-store-{Guid.NewGuid():N}");
            var store = new RitsuRankedSessionStore(storage);

            Assert.That(store.Load(), Is.Null);

            var session = new RitsuRankedSession(Guid.NewGuid(), 42, "osu handle", "FR");
            store.Save(session);

            Assert.That(store.Load(), Is.EqualTo(session));
            Assert.That(storage.Exists(RitsuRankedSessionStore.FILENAME), Is.True);

            store.Clear();

            Assert.That(store.Load(), Is.Null);
            Assert.DoesNotThrow(() => store.Clear());
        }

        [Test]
        public void UnreadableFileIsTreatedAsSignedOut()
        {
            using var storage = new TemporaryNativeStorage($"ritsu-ranked-store-{Guid.NewGuid():N}");

            using (var stream = storage.CreateFileSafely(RitsuRankedSessionStore.FILENAME))
            using (var writer = new StreamWriter(stream))
                writer.Write("{ not json");

            Assert.That(new RitsuRankedSessionStore(storage).Load(), Is.Null);
        }

        [Test]
        public void SessionToStringHidesTheToken()
        {
            var token = Guid.NewGuid();
            var session = new RitsuRankedSession(token, 42, "osu handle", "FR");

            Assert.That(session.ToString(), Does.Not.Contain(token.ToString()));
            Assert.That(session.ToString(), Does.Contain("osu handle"));
        }
    }
}
