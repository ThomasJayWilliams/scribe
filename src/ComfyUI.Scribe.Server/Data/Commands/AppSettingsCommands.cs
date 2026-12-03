using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class AppSettingsCommands
    {
        private readonly string _connectionString;

        public AppSettingsCommands(ScribeDBOptions options)
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public async Task SetAsync(string key, string value, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var upsert = connection.CreateCommand();
            upsert.CommandText = $"""
                INSERT INTO {TAppSettings} ({TAppSettings_Key}, {TAppSettings_Value})
                VALUES ($key, $value)
                ON CONFLICT ({TAppSettings_Key}) DO UPDATE SET {TAppSettings_Value} = excluded.{TAppSettings_Value}
                """;
            upsert.Parameters.AddWithValue("$key", key);
            upsert.Parameters.AddWithValue("$value", value);
            await upsert.ExecuteNonQueryAsync(cancellationToken);
        }

        public async Task DeleteAsync(string key, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var delete = connection.CreateCommand();
            delete.CommandText = $"""
                DELETE FROM {TAppSettings}
                WHERE {TAppSettings_Key} = $key
                """;
            delete.Parameters.AddWithValue("$key", key);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
