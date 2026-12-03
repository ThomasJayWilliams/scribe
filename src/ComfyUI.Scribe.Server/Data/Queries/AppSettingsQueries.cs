using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class AppSettingsQueries
    {
        private readonly string _connectionString;

        public AppSettingsQueries(ScribeDBOptions options)
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public async Task<string?> GetAsync(string key, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TAppSettings_Value}
                FROM {TAppSettings}
                WHERE {TAppSettings_Key} = $key
                """;
            read.Parameters.AddWithValue("$key", key);

            var value = await read.ExecuteScalarAsync(cancellationToken);
            return value is string s && !string.IsNullOrWhiteSpace(s) ? s : null;
        }
    }
}
