using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class ScribeDBContext
    {
        private readonly string _connectionString;

        public ScribeDBContext(ScribeDBOptions options)
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public void Initialize()
        {
            using var con = new SqliteConnection(_connectionString);

            con.Open();

            try
            {
                InitializeAssets(con);
                InitializeTags(con);
                InitializeAssetTags(con);
                InitializeModels(con);
                InitializeModelVersions(con);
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

        private static void InitializeAssets(SqliteConnection con)
        {
            using var assets = con.CreateCommand();

            assets.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TAssets} (
                    {TAssets_CId} INTEGER PRIMARY KEY,
                    {TAssets_CFileName} TEXT NOT NULL COLLATE NOCASE,
                    {TAssets_CIsVideo} INTEGER NOT NULL DEFAULT 0,
                    {TAssets_CThumbnail} BLOB NOT NULL,
                    {TAssets_CPositive} TEXT NULL COLLATE NOCASE,
                    {TAssets_CNegative} TEXT NULL COLLATE NOCASE,
                    {TAssets_CIsNSFW} INTEGER NOT NULL DEFAULT 0,
                    {TAssets_CSizeBytes} INTEGER NOT NULL,
                    {TAssets_CComment} TEXT NULL COLLATE NOCASE,
                    {TAssets_CContentHash} BLOB NOT NULL UNIQUE,
                    {TAssets_CFId} TEXT NOT NULL,
                    {TAssets_CPixelWidth} INTEGER NOT NULL,
                    {TAssets_CPixelHeight} INTEGER NOT NULL,
                    {TAssets_CDuration} INTEGER NOT NULL DEFAULT 0,
                    {TAssets_CHasComfy} INTEGER NOT NULL DEFAULT 0,
                    {TAssets_CMegapixels} TEXT NULL,
                    {TAssets_CFileType} TEXT NOT NULL,
                    {TAssets_CKSamplerScheduler} TEXT NULL COLLATE NOCASE,
                    {TAssets_CKSamplerSampler} TEXT NULL COLLATE NOCASE,
                    {TAssets_CKSamplerSeed} TEXT NULL COLLATE NOCASE,
                    {TAssets_CKSamplerDenoise} REAL NULL,
                    {TAssets_CKSamplerSteps} INTEGER NULL,
                    {TAssets_CKSamplerCFG} REAL NULL
                );
                """;
            assets.ExecuteNonQuery();

            // full-text search for assets
            using var assetsSearch = con.CreateCommand();

            assetsSearch.CommandText = $"""
                    CREATE VIRTUAL TABLE IF NOT EXISTS {TFTSAssets} USING fts5(
                        {TFTSAssets_CFileName},
                        {TFTSAssets_CPositive},
                        {TFTSAssets_CNegative},
                        {TFTSAssets_CComment},
                        {TFTSAssets_CFileType},
                        {TFTSAssets_CKSamplerScheduler},
                        {TFTSAssets_CKSamplerSampler},
                        {TFTSAssets_CKSamplerSeed},
                        tokenize = 'trigram');

                    CREATE TRIGGER IF NOT EXISTS assets_ai AFTER INSERT ON {TAssets} BEGIN
                        INSERT INTO {TFTSAssets}(
                            {TFTSAssets_CRowId},
                            {TFTSAssets_CFileName},
                            {TFTSAssets_CPositive},
                            {TFTSAssets_CNegative},
                            {TFTSAssets_CComment},
                            {TFTSAssets_CFileType},
                            {TFTSAssets_CKSamplerScheduler},
                            {TFTSAssets_CKSamplerSampler},
                            {TFTSAssets_CKSamplerSeed})
                        VALUES (
                            new.{TAssets_CId},
                            new.{TAssets_CFileName},
                            new.{TAssets_CPositive},
                            new.{TAssets_CNegative},
                            new.{TAssets_CComment},
                            new.{TAssets_CFileType},
                            new.{TAssets_CKSamplerScheduler},
                            new.{TAssets_CKSamplerSampler},
                            new.{TAssets_CKSamplerSeed});
                    END;

                    CREATE TRIGGER IF NOT EXISTS assets_ad AFTER DELETE ON {TAssets} BEGIN
                        DELETE FROM {TFTSAssets}
                        WHERE {TFTSAssets_CRowId} = old.{TAssets_CId};
                    END;

                    CREATE TRIGGER IF NOT EXISTS assets_au AFTER UPDATE ON {TAssets} BEGIN
                        UPDATE {TFTSAssets}
                        SET {TFTSAssets_CFileName} = new.{TAssets_CFileName},
                            {TFTSAssets_CPositive} = new.{TAssets_CPositive},
                            {TFTSAssets_CNegative} = new.{TAssets_CNegative},
                            {TFTSAssets_CComment} = new.{TAssets_CComment},
                            {TFTSAssets_CComment} = new.{TAssets_CFileType},
                            {TFTSAssets_CKSamplerScheduler} = new.{TAssets_CKSamplerScheduler},
                            {TFTSAssets_CKSamplerSampler} = new.{TAssets_CKSamplerSampler},
                            {TFTSAssets_CKSamplerSeed} = new.{TAssets_CKSamplerSeed}
                        WHERE {TFTSAssets_CRowId} = old.{TAssets_CId};
                    END;
                """;

            assetsSearch.ExecuteNonQuery();
        }

        private static void InitializeTags(SqliteConnection con)
        {
            using var command = con.CreateCommand();

            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TTags} (
                    {TTags_CId} INTEGER PRIMARY KEY,
                    {TTags_CName} TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    {TTags_CColor} TEXT NOT NULL
                );
            """;

            command.ExecuteNonQuery();
        }

        private static void InitializeAssetTags(SqliteConnection con)
        {
            using var command = con.CreateCommand();

            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TAssetTags} (
                    {TAssetTags_CAssetId} INTEGER NOT NULL REFERENCES {TAssets}({TAssets_CId}) ON DELETE CASCADE,
                    {TAssetTags_CTagId} INTEGER NOT NULL REFERENCES {TTags}({TTags_CId}) ON DELETE CASCADE,
                    PRIMARY KEY ({TAssetTags_CAssetId}, {TAssetTags_CTagId})
                );
            """;

            command.ExecuteNonQuery();
        }

        private static void InitializeModels(SqliteConnection con)
        {
            using var Models = con.CreateCommand();

            Models.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TModels} (
                    {TModels_Id} INTEGER PRIMARY KEY,
                    {TModels_ModelName} TEXT NOT NULL,
                    {TModels_CivitAIModelId} INTEGER NULL,
                    {TModels_ModelType} TEXT NOT NULL
                );
            """;

            Models.ExecuteNonQuery();
        }

        private static void InitializeModelVersions(SqliteConnection con)
        {
            using var modelVersions = con.CreateCommand();

            modelVersions.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TModelVersions} (
                    {TModelVersions_Id} INTEGER PRIMARY KEY,
                    {TModelVersions_ModelId} INTEGER NOT NULL REFERENCES {TModels}({TModels_Id}) ON DELETE CASCADE,
                    {TModelVersions_FileName} TEXT NOT NULL COLLATE NOCASE,
                    {TModelVersions_BaseModel} TEXT NULL,
                    {TModelVersions_CivitAIPageURL} TEXT NOT NULL,
                    {TModelVersions_CivitAIVersionId} INTEGER NOT NULL UNIQUE,
                    {TModelVersions_CoverFId} TEXT NULL,
                    {TModelVersions_Thumbnail} BLOB NULL,
                    {TModelVersions_IsNSFW} INTEGER NOT NULL DEFAULT 0,
                    {TModelVersions_Prompt} TEXT NULL,
                    {TModelVersions_VersionName} TEXT NOT NULL,
                    {TModelVersions_Description} TEXT NULL,
                    {TModelVersions_ClipSkip} INTEGER NULL,
                    {TModelVersions_RecommendedStrength} TEXT NULL 
                );

                CREATE VIRTUAL TABLE IF NOT EXISTS {TFTSModelVersions} USING fts5(
                    {TFTSModelVersions_Description},
                    {TFTSModelVersions_FileName},
                    {TFTSModelVersions_Prompt},
                    {TFTSModelVersions_VersionName},
                    tokenize = 'trigram'
                );

                CREATE TRIGGER IF NOT EXISTS Modelversions_li AFTER INSERT ON {TModelVersions} BEGIN
                    INSERT INTO {TFTSModelVersions} (
                        {TFTSModelVersions_RowId},
                        {TFTSModelVersions_Description},
                        {TFTSModelVersions_FileName},
                        {TFTSModelVersions_Prompt},
                        {TFTSModelVersions_VersionName}
                    ) VALUES (
                        new.{TModelVersions_Id},
                        new.{TModelVersions_Description},
                        new.{TModelVersions_FileName},
                        new.{TModelVersions_Prompt},
                        new.{TModelVersions_VersionName}
                    );
                END;

                CREATE TRIGGER IF NOT EXISTS Modelversions_lu AFTER UPDATE ON {TModelVersions} BEGIN
                    UPDATE {TFTSModelVersions}
                    SET {TFTSModelVersions_Description} = new.{TModelVersions_Description},
                        {TFTSModelVersions_FileName} = new.{TModelVersions_FileName},
                        {TFTSModelVersions_Prompt} = new.{TModelVersions_Prompt},
                        {TFTSModelVersions_VersionName} = new.{TModelVersions_VersionName}
                    WHERE {TFTSModelVersions_RowId} = new.{TModelVersions_Id};
                END;

                CREATE TRIGGER IF NOT EXISTS Modelversions_ld AFTER DELETE ON {TModelVersions} BEGIN
                    DELETE FROM {TFTSModelVersions}
                    WHERE {TFTSModelVersions_RowId} = old.{TModelVersions_Id};
                END;
            """;

            modelVersions.ExecuteNonQuery();
        }
    }
}