using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class ScribeDBContext
    {
        private readonly string _connectionString;

        public ScribeDBContext(ScribeDBOptions options)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
        }

        public void Initialize()
        {
            using var con = new SqliteConnection(_connectionString);

            con.Open();

            try
            {
                ApplyPerformancePragmas(con);
                InitializeAssets(con);
                InitializeTags(con);
                InitializeSeaweedFS(con);
                InitializeAssetTags(con);
                InitializeAssetNodes(con);
                InitializeAppSettings(con);
                InitializeComfyCloudJobs(con);
                InitializeHotPathIndexes(con);
            }
            catch
            {
                throw;
            }
            finally
            {
                con.Close();
                con.Dispose();
            }
        }

        /// <summary>
        /// WAL + sane sync for concurrent read/write on the assets hot path.
        /// </summary>
        private static void ApplyPerformancePragmas(SqliteConnection con)
        {
            using var pragma = con.CreateCommand();
            pragma.CommandText = """
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                PRAGMA temp_store=MEMORY;
                PRAGMA foreign_keys=ON;
                """;
            pragma.ExecuteNonQuery();
        }

        private static void InitializeHotPathIndexes(SqliteConnection con)
        {
            using var indexes = con.CreateCommand();
            indexes.CommandText = $"""
                CREATE INDEX IF NOT EXISTS IX_Assets_UploadDate_Id
                    ON {TAssets}({TAssets_UploadDate} DESC, {TAssets_Id} DESC);
                CREATE INDEX IF NOT EXISTS IX_AssetTags_TagId
                    ON {TAssetTags}({TAssetTags_TagId});
                CREATE INDEX IF NOT EXISTS IX_AssetTags_AssetId
                    ON {TAssetTags}({TAssetTags_AssetId});
                CREATE INDEX IF NOT EXISTS IX_AssetNodes_AssetId
                    ON {TAssetNodes}({TAssetNodes_AssetId});
                """;
            indexes.ExecuteNonQuery();
        }

        private static void InitializeAssets(SqliteConnection con)
        {
            using var assets = con.CreateCommand();

            assets.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TAssets} (
                    {TAssets_Id} INTEGER PRIMARY KEY,
                    {TAssets_FileName} TEXT NOT NULL COLLATE NOCASE,
                    {TAssets_FileType} TEXT NOT NULL,
                    {TAssets_MIMEType} TEXT NOT NULL,
                    {TAssets_ContentHash} TEXT NOT NULL UNIQUE,
                    {TAssets_IsNSFW} INTEGER NOT NULL DEFAULT 0,
                    {TAssets_SizeBytes} INTEGER NOT NULL,
                    {TAssets_Comment} TEXT NULL COLLATE NOCASE,
                    {TAssets_AssetStorageKey} TEXT NOT NULL,
                    {TAssets_ThumbnailStorageKey} TEXT NOT NULL,
                    {TAssets_PixelWidth} INTEGER NOT NULL,
                    {TAssets_PixelHeight} INTEGER NOT NULL,
                    {TAssets_Duration} REAL NULL,
                    {TAssets_Megapixels} REAL NULL,
                    {TAssets_FrameRate} REAL NULL,
                    {TAssets_UploadDate} INTEGER NOT NULL,
                    {TAssets_HasWorkflow} INTEGER NOT NULL DEFAULT 0,
                    {TAssets_HasPrompt} INTEGER NOT NULL DEFAULT 0
                );
                """;
            assets.ExecuteNonQuery();

            EnsureColumn(con, TAssets, TAssets_HasPrompt, $"INTEGER NOT NULL DEFAULT 0");

            // full-text search for assets
            using var assetsSearch = con.CreateCommand();

            assetsSearch.CommandText = $"""
                    CREATE VIRTUAL TABLE IF NOT EXISTS {TFTSAssets} USING fts5(
                        {TFTSAssets_FileName},
                        {TFTSAssets_Comment},
                        tokenize = 'trigram');

                    CREATE TRIGGER IF NOT EXISTS assets_ai AFTER INSERT ON {TAssets} BEGIN
                        INSERT INTO {TFTSAssets}(
                            {TFTSAssets_RowId},
                            {TFTSAssets_FileName},
                            {TFTSAssets_Comment})
                        VALUES (
                            new.{TAssets_Id},
                            new.{TAssets_FileName},
                            new.{TAssets_Comment});
                    END;

                    CREATE TRIGGER IF NOT EXISTS assets_ad AFTER DELETE ON {TAssets} BEGIN
                        DELETE FROM {TFTSAssets}
                        WHERE {TFTSAssets_RowId} = old.{TAssets_Id};
                    END;

                    CREATE TRIGGER IF NOT EXISTS assets_au AFTER UPDATE ON {TAssets} BEGIN
                        UPDATE {TFTSAssets}
                        SET {TFTSAssets_FileName} = new.{TAssets_FileName},
                            {TFTSAssets_Comment} = new.{TAssets_Comment}
                        WHERE {TFTSAssets_RowId} = old.{TAssets_Id};
                    END;
                """;

            assetsSearch.ExecuteNonQuery();
        }

        private static void InitializeTags(SqliteConnection con)
        {
            using var command = con.CreateCommand();

            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TTags} (
                    {TTags_Id} INTEGER PRIMARY KEY,
                    {TTags_Name} TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    {TTags_Color} TEXT NOT NULL
                );
            """;

            command.ExecuteNonQuery();
        }

        private static void InitializeSeaweedFS(SqliteConnection con)
        {
            using var command = con.CreateCommand();

            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TSeaweedFS} (
                    {TSeaweedFS_Id} INTEGER PRIMARY KEY,
                    {TSeaweedFS_ActiveAssetDirectory} INTEGER NOT NULL,
                    {TSeaweedFS_ActiveThumbnailDirectory} INTEGER NOT NULL
                );

                SELECT * FROM {TSeaweedFS}
            """;

            using var reader = command.ExecuteReader();

            if (reader.HasRows)
            {
                return;
            }

            reader.Close();

            var unixTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var insert = con.CreateCommand();

            insert.CommandText = $"""
                INSERT INTO {TSeaweedFS} ({TSeaweedFS_ActiveAssetDirectory}, {TSeaweedFS_ActiveThumbnailDirectory})
                VALUES ($assetDir, $thumbnailDir);
            """;

            insert.Parameters.AddWithValue("$assetDir", unixTime);
            insert.Parameters.AddWithValue("$thumbnailDir", unixTime + 1);

            insert.ExecuteNonQuery();
        }

        private static void InitializeAssetTags(SqliteConnection con)
        {
            using var command = con.CreateCommand();

            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TAssetTags} (
                    {TAssetTags_AssetId} INTEGER NOT NULL REFERENCES {TAssets}({TAssets_Id}) ON DELETE CASCADE,
                    {TAssetTags_TagId} INTEGER NOT NULL REFERENCES {TTags}({TTags_Id}) ON DELETE CASCADE,
                    PRIMARY KEY ({TAssetTags_AssetId}, {TAssetTags_TagId})
                );
            """;

            command.ExecuteNonQuery();
        }

        private static void InitializeAssetNodes(SqliteConnection con)
        {
            using var assetNodes = con.CreateCommand();

            assetNodes.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TAssetNodes} (
                    {TAssetNodes_Id} INTEGER PRIMARY KEY,
                    {TAssetNodes_AssetId} INTEGER NOT NULL REFERENCES {TAssets}({TAssets_Id}) ON DELETE CASCADE,
                    {TAssetNodes_ComfyUIId} INTEGER NOT NULL,
                    {TAssetNodes_Title} TEXT NOT NULL,
                    {TAssetNodes_ClassType} TEXT NOT NULL,
                    {TAssetNodes_Inputs} TEXT NULL COLLATE NOCASE
                );
            """;
            assetNodes.ExecuteNonQuery();

            // full-text search for assets
            using var assetNodesSearch = con.CreateCommand();

            assetNodesSearch.CommandText = $"""
                CREATE VIRTUAL TABLE IF NOT EXISTS {TFTSAssetNodes} USING fts5(
                    {TFTSAssetNodes_Title},
                    {TFTSAssetNodes_ClassType},
                    {TFTSAssetNodes_Inputs},
                    tokenize = 'trigram');

                CREATE TRIGGER IF NOT EXISTS assetnodes_ai AFTER INSERT ON {TAssetNodes} BEGIN
                    INSERT INTO {TFTSAssetNodes}(
                        {TFTSAssets_RowId},
                        {TFTSAssetNodes_Title},
                        {TFTSAssetNodes_ClassType},
                        {TFTSAssetNodes_Inputs})
                    VALUES (
                        new.{TAssetNodes_Id},
                        new.{TAssetNodes_Title},
                        new.{TAssetNodes_ClassType},
                        new.{TAssetNodes_Inputs});
                END;

                CREATE TRIGGER IF NOT EXISTS assetnodes_ad AFTER DELETE ON {TAssetNodes} BEGIN
                    DELETE FROM {TFTSAssetNodes}
                    WHERE {TFTSAssetNodes_RowId} = old.{TAssetNodes_Id};
                END;

                CREATE TRIGGER IF NOT EXISTS assetnodes_au AFTER UPDATE ON {TAssetNodes} BEGIN
                    UPDATE {TFTSAssetNodes}
                    SET {TFTSAssetNodes_Title} = new.{TAssetNodes_Title},
                        {TFTSAssetNodes_ClassType} = new.{TAssetNodes_ClassType},
                        {TFTSAssetNodes_Inputs} = new.{TAssetNodes_Inputs}
                    WHERE {TFTSAssetNodes_RowId} = old.{TAssetNodes_Id};
                END;
            """;

            assetNodesSearch.ExecuteNonQuery();
        }

        private static void InitializeAppSettings(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TAppSettings} (
                    {TAppSettings_Key} TEXT PRIMARY KEY,
                    {TAppSettings_Value} TEXT NOT NULL
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeComfyCloudJobs(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TComfyCloudJobs} (
                    {TComfyCloudJobs_Id} INTEGER PRIMARY KEY,
                    {TComfyCloudJobs_CloudJobId} TEXT NOT NULL UNIQUE,
                    {TComfyCloudJobs_SourceAssetId} INTEGER NOT NULL REFERENCES {TAssets}({TAssets_Id}) ON DELETE CASCADE,
                    {TComfyCloudJobs_Status} TEXT NOT NULL,
                    {TComfyCloudJobs_Progress} REAL NULL,
                    {TComfyCloudJobs_ProgressMessage} TEXT NULL,
                    {TComfyCloudJobs_ErrorMessage} TEXT NULL,
                    {TComfyCloudJobs_CreatedAt} INTEGER NOT NULL,
                    {TComfyCloudJobs_UpdatedAt} INTEGER NOT NULL,
                    {TComfyCloudJobs_IngestedAssetIds} TEXT NULL,
                    {TComfyCloudJobs_IngestMeta} TEXT NULL,
                    {TComfyCloudJobs_OutputsJson} TEXT NULL,
                    {TComfyCloudJobs_PromptJson} TEXT NULL
                );
                """;
            command.ExecuteNonQuery();

            // Existing Phase A DBs: wizard ingest meta + cached Cloud outputs (no auto-ingest).
            EnsureColumn(con, TComfyCloudJobs, TComfyCloudJobs_IngestMeta, "TEXT NULL");
            EnsureColumn(con, TComfyCloudJobs, TComfyCloudJobs_OutputsJson, "TEXT NULL");
            // Job history Rerun: persist the submitted API-format Prompt.
            EnsureColumn(con, TComfyCloudJobs, TComfyCloudJobs_PromptJson, "TEXT NULL");
        }

        /// <summary>
        /// Adds a column when missing (existing DBs created before the column existed).
        /// </summary>
        private static void EnsureColumn(
            SqliteConnection con,
            string table,
            string column,
            string columnTypeSql)
        {
            using var info = con.CreateCommand();
            info.CommandText = $"PRAGMA table_info({table})";
            using var reader = info.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            reader.Close();

            using var alter = con.CreateCommand();
            alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {columnTypeSql}";
            alter.ExecuteNonQuery();
        }
    }
}