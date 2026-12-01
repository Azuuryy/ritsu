using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

namespace osu.Game.Beatmaps
{
    internal sealed class PerfectPerformanceStorage
    {
        /// <param name="PP">The perfect-score PP with the mods of the key.</param>
        /// <param name="Stars">The star rating, when known.</param>
        /// <param name="MaxCombo">The maximum combo, when the star rating is known.</param>
        /// <param name="Attributes">Serialized <see cref="PerfectPerformanceAttributes"/>, when known.</param>
        internal readonly record struct Entry(double PP, double? Stars = null, int MaxCombo = 0, string? Attributes = null)
        {
            public StarDifficulty? Preview => Stars is double stars ? new StarDifficulty(stars, MaxCombo) : null;
        }

        private readonly string connectionString;

        public PerfectPerformanceStorage(string path)
        {
            SQLitePCL.Batteries_V2.Init();
            connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
            using var connection = open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                PRAGMA journal_mode = WAL;
                CREATE TABLE IF NOT EXISTS performance (
                    key TEXT PRIMARY KEY, preset TEXT NOT NULL, pp REAL NOT NULL, stars REAL, max_combo INTEGER
                );
                CREATE INDEX IF NOT EXISTS performance_preset ON performance(preset);
                CREATE TABLE IF NOT EXISTS metadata (key TEXT PRIMARY KEY);
                """;
            command.ExecuteNonQuery();

            using var migration = connection.BeginTransaction();
            command.Transaction = migration;
            command.CommandText = "SELECT 1 FROM pragma_table_info('performance') WHERE name = 'stars'";
            if (command.ExecuteScalar() == null)
            {
                command.CommandText = "ALTER TABLE performance ADD COLUMN stars REAL; ALTER TABLE performance ADD COLUMN max_combo INTEGER;";
                command.ExecuteNonQuery();
            }

            command.CommandText = "SELECT 1 FROM pragma_table_info('performance') WHERE name = 'attributes'";
            if (command.ExecuteScalar() == null)
            {
                command.CommandText = "ALTER TABLE performance ADD COLUMN attributes TEXT;";
                command.ExecuteNonQuery();
            }

            migration.Commit();
        }

        public static string Preset(string[] parts) =>
            JsonConvert.SerializeObject(new[] { parts[0], parts[1], parts[2], parts[4] });

        public void ImportJson(Func<Dictionary<string, double>> read)
        {
            const string marker = "json-v2";
            if (HasMarker(marker))
                return;

            Save(read());
            SaveMarker(marker);
        }

        internal bool HasMarker(string marker)
        {
            using var connection = open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1 FROM metadata WHERE key = $key";
            command.Parameters.AddWithValue("$key", marker);
            return command.ExecuteScalar() != null;
        }

        internal void SaveMarker(string marker)
        {
            using var connection = open();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT OR IGNORE INTO metadata(key) VALUES ($key)";
            command.Parameters.AddWithValue("$key", marker);
            command.ExecuteNonQuery();
        }

        /// <summary>
        /// Removes every stored value and completion marker, so the next precalculation starts from scratch. The marker of the JSON import
        /// is kept, so an old JSON cache is not imported again. The file is compacted afterwards.
        /// </summary>
        public void Clear()
        {
            using (var connection = open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "DELETE FROM performance; DELETE FROM metadata WHERE key <> 'json-v2';";
                command.ExecuteNonQuery();
                command.CommandText = "VACUUM;";
                command.ExecuteNonQuery();
            }
        }

        public double? Read(string key) => ReadEntry(key)?.PP;

        public Entry? ReadEntry(string key)
        {
            using var connection = open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT pp, stars, max_combo, attributes FROM performance WHERE key = $key";
            command.Parameters.AddWithValue("$key", key);
            using var reader = command.ExecuteReader();
            return reader.Read() ? readEntry(reader, 0) : null;
        }

        public Dictionary<string, Entry> ReadPreset(string preset)
        {
            using var connection = open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT key, pp, stars, max_combo, attributes FROM performance WHERE preset = $preset";
            command.Parameters.AddWithValue("$preset", preset);
            using var reader = command.ExecuteReader();
            var values = new Dictionary<string, Entry>();
            while (reader.Read())
                values.Add(reader.GetString(0), readEntry(reader, 1));
            return values;
        }

        private static Entry readEntry(SqliteDataReader reader, int column)
        {
            string? attributes = reader.IsDBNull(column + 3) ? null : reader.GetString(column + 3);
            return reader.IsDBNull(column + 1)
                ? new Entry(reader.GetDouble(column), Attributes: attributes)
                : new Entry(reader.GetDouble(column), reader.GetDouble(column + 1), reader.GetInt32(column + 2), attributes);
        }

        public void Save(IReadOnlyDictionary<string, double> values)
            => Save(values.Select(pair => new KeyValuePair<string, Entry>(pair.Key, new Entry(pair.Value))));

        public void Save(IEnumerable<KeyValuePair<string, Entry>> values)
        {
            using var connection = open();
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO performance(key, preset, pp, stars, max_combo, attributes) VALUES ($key, $preset, $pp, $stars, $max_combo, $attributes)
                ON CONFLICT(key) DO UPDATE SET
                    stars = COALESCE(performance.stars, excluded.stars),
                    max_combo = CASE WHEN performance.stars IS NULL THEN excluded.max_combo ELSE performance.max_combo END,
                    attributes = COALESCE(performance.attributes, excluded.attributes)
                WHERE (performance.stars IS NULL AND excluded.stars IS NOT NULL) OR (performance.attributes IS NULL AND excluded.attributes IS NOT NULL)
                """;
            var key = command.Parameters.Add("$key", SqliteType.Text);
            var preset = command.Parameters.Add("$preset", SqliteType.Text);
            var pp = command.Parameters.Add("$pp", SqliteType.Real);
            var stars = command.Parameters.Add("$stars", SqliteType.Real);
            var maxCombo = command.Parameters.Add("$max_combo", SqliteType.Integer);
            var attributes = command.Parameters.Add("$attributes", SqliteType.Text);
            foreach (var (id, value) in values)
            {
                if (!double.IsFinite(value.PP) || value.PP < 0)
                    continue;

                string[]? parts;
                try
                {
                    parts = JsonConvert.DeserializeObject<string[]>(id);
                }
                catch (JsonException)
                {
                    continue;
                }

                if (parts is not { Length: 5 })
                    continue;
                key.Value = id;
                preset.Value = Preset(parts);
                pp.Value = value.PP;
                stars.Value = (object?)value.Stars ?? DBNull.Value;
                maxCombo.Value = value.Stars.HasValue ? value.MaxCombo : DBNull.Value;
                attributes.Value = (object?)value.Attributes ?? DBNull.Value;
                command.ExecuteNonQuery();
            }
            transaction.Commit();
        }

        private SqliteConnection open()
        {
            var connection = new SqliteConnection(connectionString);
            try
            {
                connection.Open();
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }
    }
}
