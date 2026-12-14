// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Library.Twitch;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchTokenStoreTest
    {
        [Test]
        public void SessionRoundTripsAndDeletes()
        {
            using var storage = new TemporaryNativeStorage($"ritsu-twitch-store-{Guid.NewGuid():N}");

            var store = new RitsuTwitchFileTokenStore(storage);

            Assert.That(store.Load(), Is.Null);

            var session = new RitsuTwitchSession("access-1", "refresh-1", new DateTimeOffset(2026, 12, 12, 16, 0, 0, TimeSpan.Zero), "nomi", "123");
            store.Save(session);

            var loaded = store.Load();

            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded!.AccessToken, Is.EqualTo("access-1"));
            Assert.That(loaded.RefreshToken, Is.EqualTo("refresh-1"));
            Assert.That(loaded.ExpiresAt, Is.EqualTo(session.ExpiresAt));
            Assert.That(loaded.Login, Is.EqualTo("nomi"));
            Assert.That(loaded.UserId, Is.EqualTo("123"));

            store.Delete();

            Assert.That(store.Load(), Is.Null);
            Assert.DoesNotThrow(() => store.Delete());
        }

        [Test]
        public void UnreadableFileIsTreatedAsSignedOut()
        {
            using var storage = new TemporaryNativeStorage($"ritsu-twitch-store-{Guid.NewGuid():N}");

            using (var stream = storage.CreateFileSafely(RitsuTwitchFileTokenStore.FILENAME))
            using (var writer = new System.IO.StreamWriter(stream))
                writer.Write("{ not json");

            Assert.That(new RitsuTwitchFileTokenStore(storage).Load(), Is.Null);
        }

        [Test]
        public void SessionToStringHidesTokens()
        {
            var session = new RitsuTwitchSession("access-1", "refresh-1", DateTimeOffset.UnixEpoch, "nomi", "123");

            Assert.That(session.ToString(), Does.Not.Contain("access-1"));
            Assert.That(session.ToString(), Does.Not.Contain("refresh-1"));
            Assert.That(session.ToString(), Does.Contain("nomi"));
        }
    }
}
