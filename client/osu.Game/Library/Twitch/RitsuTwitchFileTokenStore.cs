// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.IO;
using Newtonsoft.Json;
using osu.Framework.Platform;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// Keeps the signed-in session in one file of the given storage. Pass Ritsu's own data storage, never a linked osu!lazer folder.
    /// The file holds secrets; it is never read into logs.
    /// </summary>
    internal sealed class RitsuTwitchFileTokenStore : IRitsuTwitchTokenStore
    {
        internal const string FILENAME = "ritsu-twitch-session.json";

        private readonly Storage storage;
        private readonly object sync = new object();

        public RitsuTwitchFileTokenStore(Storage storage)
        {
            this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        public RitsuTwitchSession? Load()
        {
            lock (sync)
            {
                try
                {
                    if (!storage.Exists(FILENAME))
                        return null;

                    using var stream = storage.GetStream(FILENAME, FileAccess.Read, FileMode.Open);
                    using var reader = new StreamReader(stream);

                    return JsonConvert.DeserializeObject<RitsuTwitchSession>(reader.ReadToEnd());
                }
                catch (Exception)
                {
                    // Unreadable: treated as signed out. The exception is not logged, as it could carry file contents.
                    return null;
                }
            }
        }

        public void Save(RitsuTwitchSession session)
        {
            lock (sync)
            {
                string json = JsonConvert.SerializeObject(session);

                using var stream = storage.CreateFileSafely(FILENAME);
                using var writer = new StreamWriter(stream);

                writer.Write(json);
            }
        }

        public void Delete()
        {
            lock (sync)
            {
                if (storage.Exists(FILENAME))
                    storage.Delete(FILENAME);
            }
        }
    }
}
