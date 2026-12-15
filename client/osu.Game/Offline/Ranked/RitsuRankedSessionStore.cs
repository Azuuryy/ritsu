// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using Newtonsoft.Json;
using osu.Framework.Platform;

namespace osu.Game.Offline.Ranked
{
    /// <summary>
    /// A signed-in Ranked session: the server's token and the osu! account it belongs to.
    /// </summary>
    internal sealed record RitsuRankedSession(
        [property: JsonProperty("token")] Guid Token,
        [property: JsonProperty("osu_id")] long OsuId,
        [property: JsonProperty("username")] string Username,
        [property: JsonProperty("country_code")] string CountryCode)
    {
        // The token is a secret: never print it in logs.
        public override string ToString() => $"{nameof(RitsuRankedSession)} {{ {nameof(OsuId)} = {OsuId}, {nameof(Username)} = {Username} }}";
    }

    /// <summary>
    /// Keeps the Ranked session in one file of the given storage. Pass Ritsu's own data storage, never a linked osu!lazer folder.
    /// The file holds a secret; it is never read into logs.
    /// </summary>
    internal sealed class RitsuRankedSessionStore
    {
        internal const string FILENAME = "ritsu-ranked-session.json";

        private readonly Storage storage;
        private readonly object sync = new object();

        public RitsuRankedSessionStore(Storage storage)
        {
            this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        public RitsuRankedSession? Load()
        {
            lock (sync)
            {
                try
                {
                    if (!storage.Exists(FILENAME))
                        return null;

                    using var stream = storage.GetStream(FILENAME, FileAccess.Read, FileMode.Open);
                    using var reader = new StreamReader(stream);
                    var session = JsonConvert.DeserializeObject<RitsuRankedSession>(reader.ReadToEnd());

                    return session is { OsuId: > 0 } && session.Token != Guid.Empty ? session : null;
                }
                catch (Exception)
                {
                    // Unreadable: treated as signed out. The exception is not logged, as it could carry file contents.
                    return null;
                }
            }
        }

        public void Save(RitsuRankedSession session)
        {
            lock (sync)
            {
                using var stream = storage.CreateFileSafely(FILENAME);
                using var writer = new StreamWriter(stream);

                writer.Write(JsonConvert.SerializeObject(session));
            }
        }

        public void Clear()
        {
            lock (sync)
            {
                if (storage.Exists(FILENAME))
                    storage.Delete(FILENAME);
            }
        }
    }
}
