using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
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
                InitializeWorkflows(con);
                InitializeWorkflowTags(con);
                // Pipelines before ComfyCloudJobs (FK PipelineId). Confirmed schema: no PipelineRuns.
                InitializePipelines(con);
                InitializePipelineStages(con);
                InitializeComfyCloudJobs(con);
                InitializeProjects(con);
                InitializeProjectAssets(con);
                InitializeProjectWorkflows(con);
                InitializeProjectJobs(con);
                InitializeProjectPipelines(con);
                InitializeModels(con);
                InitializeModelVersions(con);
                InitializeModelTags(con);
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
                CREATE INDEX IF NOT EXISTS IX_ComfyCloudJobs_CreatedAt
                    ON {TComfyCloudJobs}({TComfyCloudJobs_CreatedAt} DESC);
                CREATE INDEX IF NOT EXISTS IX_ComfyCloudJobs_SourceAssetId
                    ON {TComfyCloudJobs}({TComfyCloudJobs_SourceAssetId});
                CREATE INDEX IF NOT EXISTS IX_ComfyCloudJobs_SourceWorkflowId
                    ON {TComfyCloudJobs}({TComfyCloudJobs_SourceWorkflowId});
                CREATE INDEX IF NOT EXISTS IX_WorkflowTags_TagId
                    ON {TWorkflowTags}({TWorkflowTags_TagId});
                CREATE INDEX IF NOT EXISTS IX_WorkflowTags_WorkflowId
                    ON {TWorkflowTags}({TWorkflowTags_WorkflowId});
                CREATE INDEX IF NOT EXISTS IX_Workflows_CreatedAt
                    ON {TWorkflows}({TWorkflows_CreatedAt} DESC);
                CREATE INDEX IF NOT EXISTS IX_Projects_IsFinished
                    ON {TProjects}({TProjects_IsFinished});
                CREATE INDEX IF NOT EXISTS IX_Projects_CreatedAt
                    ON {TProjects}({TProjects_CreatedAt} DESC);
                CREATE INDEX IF NOT EXISTS IX_ProjectAssets_AssetId
                    ON {TProjectAssets}({TProjectAssets_AssetId});
                CREATE INDEX IF NOT EXISTS IX_ProjectAssets_ProjectId
                    ON {TProjectAssets}({TProjectAssets_ProjectId});
                CREATE INDEX IF NOT EXISTS IX_ProjectWorkflows_WorkflowId
                    ON {TProjectWorkflows}({TProjectWorkflows_WorkflowId});
                CREATE INDEX IF NOT EXISTS IX_ProjectWorkflows_ProjectId
                    ON {TProjectWorkflows}({TProjectWorkflows_ProjectId});
                CREATE INDEX IF NOT EXISTS IX_ProjectJobs_JobId
                    ON {TProjectJobs}({TProjectJobs_JobId});
                CREATE INDEX IF NOT EXISTS IX_ProjectJobs_ProjectId
                    ON {TProjectJobs}({TProjectJobs_ProjectId});
                CREATE INDEX IF NOT EXISTS IX_Pipelines_CreatedAt
                    ON {TPipelines}({TPipelines_CreatedAt} DESC);
                CREATE INDEX IF NOT EXISTS IX_PipelineStages_WorkflowId
                    ON {TPipelineStages}({TPipelineStages_WorkflowId});
                CREATE INDEX IF NOT EXISTS IX_ProjectPipelines_PipelineId
                    ON {TProjectPipelines}({TProjectPipelines_PipelineId});
                CREATE INDEX IF NOT EXISTS IX_ProjectPipelines_ProjectId
                    ON {TProjectPipelines}({TProjectPipelines_ProjectId});
                CREATE INDEX IF NOT EXISTS IX_ComfyCloudJobs_PipelineId
                    ON {TComfyCloudJobs}({TComfyCloudJobs_PipelineId});
                CREATE INDEX IF NOT EXISTS IX_Models_Name
                    ON {TModels}({TModels_Name});
                CREATE INDEX IF NOT EXISTS IX_ModelVersions_ModelId
                    ON {TModelVersions}({TModelVersions_ModelId});
                CREATE INDEX IF NOT EXISTS IX_ModelVersions_Filename
                    ON {TModelVersions}({TModelVersions_Filename});
                CREATE INDEX IF NOT EXISTS IX_ModelVersions_ReleaseDate_Id
                    ON {TModelVersions}({TModelVersions_ReleaseDate} DESC, {TModelVersions_Id} DESC);
                CREATE INDEX IF NOT EXISTS IX_ModelTags_TagId
                    ON {TModelTags}({TModelTags_TagId});
                CREATE INDEX IF NOT EXISTS IX_ModelTags_ModelId
                    ON {TModelTags}({TModelTags_ModelId});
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
                    {TSeaweedFS_ActiveThumbnailDirectory} INTEGER NOT NULL,
                    {TSeaweedFS_ActiveModelImageDirectory} INTEGER NOT NULL,
                    {TSeaweedFS_ActiveModelThumbnailDirectory} INTEGER NOT NULL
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
                INSERT INTO {TSeaweedFS} (
                    {TSeaweedFS_ActiveAssetDirectory},
                    {TSeaweedFS_ActiveThumbnailDirectory},
                    {TSeaweedFS_ActiveModelImageDirectory},
                    {TSeaweedFS_ActiveModelThumbnailDirectory})
                VALUES ($assetDir, $thumbnailDir, $modelImageDir, $modelThumbDir);
            """;

            insert.Parameters.AddWithValue("$assetDir", unixTime);
            insert.Parameters.AddWithValue("$thumbnailDir", unixTime + 1);
            insert.Parameters.AddWithValue("$modelImageDir", unixTime + 2);
            insert.Parameters.AddWithValue("$modelThumbDir", unixTime + 3);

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
                    {TComfyCloudJobs_SourceAssetId} INTEGER NULL REFERENCES {TAssets}({TAssets_Id}) ON DELETE SET NULL,
                    {TComfyCloudJobs_SourceWorkflowId} INTEGER NULL REFERENCES {TWorkflows}({TWorkflows_Id}) ON DELETE SET NULL,
                    {TComfyCloudJobs_PipelineId} INTEGER NULL REFERENCES {TPipelines}({TPipelines_Id}) ON DELETE SET NULL,
                    {TComfyCloudJobs_PipelineStageOrder} INTEGER NULL,
                    {TComfyCloudJobs_PipelinePauseAfterEachStage} INTEGER NULL,
                    {TComfyCloudJobs_Status} TEXT NOT NULL,
                    {TComfyCloudJobs_Progress} REAL NULL,
                    {TComfyCloudJobs_ProgressMessage} TEXT NULL,
                    {TComfyCloudJobs_ErrorMessage} TEXT NULL,
                    {TComfyCloudJobs_CreatedAt} INTEGER NOT NULL,
                    {TComfyCloudJobs_UpdatedAt} INTEGER NOT NULL,
                    {TComfyCloudJobs_IngestedAssetIds} TEXT NULL,
                    {TComfyCloudJobs_IngestMeta} TEXT NULL,
                    {TComfyCloudJobs_OutputsJson} TEXT NULL,
                    {TComfyCloudJobs_PromptJson} TEXT NULL,
                    {TComfyCloudJobs_CreditsUsed} REAL NULL
                );
                """;
            command.ExecuteNonQuery();
            // No EnsureColumn / ALTER shims — Jerry drops DB when schema rolls (prefs).
        }

        private static void InitializeWorkflows(SqliteConnection con)
        {
            using var workflows = con.CreateCommand();
            workflows.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TWorkflows} (
                    {TWorkflows_Id} INTEGER PRIMARY KEY,
                    {TWorkflows_Name} TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    {TWorkflows_PromptJson} TEXT NULL,
                    {TWorkflows_WorkflowJson} TEXT NULL,
                    {TWorkflows_CreatedAt} INTEGER NOT NULL,
                    {TWorkflows_UpdatedAt} INTEGER NOT NULL
                );
                """;
            workflows.ExecuteNonQuery();

            using var workflowsSearch = con.CreateCommand();
            workflowsSearch.CommandText = $"""
                CREATE VIRTUAL TABLE IF NOT EXISTS {TFTSWorkflows} USING fts5(
                    {TFTSWorkflows_Name},
                    {TFTSWorkflows_PromptJson},
                    tokenize = 'trigram');

                CREATE TRIGGER IF NOT EXISTS workflows_ai AFTER INSERT ON {TWorkflows} BEGIN
                    INSERT INTO {TFTSWorkflows}(
                        {TFTSWorkflows_RowId},
                        {TFTSWorkflows_Name},
                        {TFTSWorkflows_PromptJson})
                    VALUES (
                        new.{TWorkflows_Id},
                        new.{TWorkflows_Name},
                        new.{TWorkflows_PromptJson});
                END;

                CREATE TRIGGER IF NOT EXISTS workflows_ad AFTER DELETE ON {TWorkflows} BEGIN
                    DELETE FROM {TFTSWorkflows}
                    WHERE {TFTSWorkflows_RowId} = old.{TWorkflows_Id};
                END;

                CREATE TRIGGER IF NOT EXISTS workflows_au AFTER UPDATE ON {TWorkflows} BEGIN
                    UPDATE {TFTSWorkflows}
                    SET {TFTSWorkflows_Name} = new.{TWorkflows_Name},
                        {TFTSWorkflows_PromptJson} = new.{TWorkflows_PromptJson}
                    WHERE {TFTSWorkflows_RowId} = old.{TWorkflows_Id};
                END;
                """;
            workflowsSearch.ExecuteNonQuery();
        }

        private static void InitializeWorkflowTags(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TWorkflowTags} (
                    {TWorkflowTags_WorkflowId} INTEGER NOT NULL REFERENCES {TWorkflows}({TWorkflows_Id}) ON DELETE CASCADE,
                    {TWorkflowTags_TagId} INTEGER NOT NULL REFERENCES {TTags}({TTags_Id}) ON DELETE CASCADE,
                    PRIMARY KEY ({TWorkflowTags_WorkflowId}, {TWorkflowTags_TagId})
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeProjects(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TProjects} (
                    {TProjects_Id} INTEGER PRIMARY KEY,
                    {TProjects_Name} TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    {TProjects_Description} TEXT NULL,
                    {TProjects_IsFinished} INTEGER NOT NULL DEFAULT 0,
                    {TProjects_CreatedAt} INTEGER NOT NULL,
                    {TProjects_UpdatedAt} INTEGER NOT NULL
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeProjectAssets(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TProjectAssets} (
                    {TProjectAssets_ProjectId} INTEGER NOT NULL REFERENCES {TProjects}({TProjects_Id}) ON DELETE CASCADE,
                    {TProjectAssets_AssetId} INTEGER NOT NULL REFERENCES {TAssets}({TAssets_Id}) ON DELETE CASCADE,
                    {TProjectAssets_Role} TEXT NOT NULL,
                    PRIMARY KEY ({TProjectAssets_ProjectId}, {TProjectAssets_AssetId}, {TProjectAssets_Role})
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeProjectWorkflows(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TProjectWorkflows} (
                    {TProjectWorkflows_ProjectId} INTEGER NOT NULL REFERENCES {TProjects}({TProjects_Id}) ON DELETE CASCADE,
                    {TProjectWorkflows_WorkflowId} INTEGER NOT NULL REFERENCES {TWorkflows}({TWorkflows_Id}) ON DELETE CASCADE,
                    PRIMARY KEY ({TProjectWorkflows_ProjectId}, {TProjectWorkflows_WorkflowId})
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeProjectJobs(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TProjectJobs} (
                    {TProjectJobs_ProjectId} INTEGER NOT NULL REFERENCES {TProjects}({TProjects_Id}) ON DELETE CASCADE,
                    {TProjectJobs_JobId} INTEGER NOT NULL REFERENCES {TComfyCloudJobs}({TComfyCloudJobs_Id}) ON DELETE CASCADE,
                    PRIMARY KEY ({TProjectJobs_ProjectId}, {TProjectJobs_JobId})
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializePipelines(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TPipelines} (
                    {TPipelines_Id} INTEGER PRIMARY KEY,
                    {TPipelines_Name} TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    {TPipelines_Description} TEXT NULL,
                    {TPipelines_CreatedAt} INTEGER NOT NULL,
                    {TPipelines_UpdatedAt} INTEGER NOT NULL
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializePipelineStages(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            // HandoffJson stores {from:{nodeId,slot},to:{nodeId,slot}}[] on the stage row
            // (not a handoff junction table) unless Jerry asks otherwise.
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TPipelineStages} (
                    {TPipelineStages_PipelineId} INTEGER NOT NULL REFERENCES {TPipelines}({TPipelines_Id}) ON DELETE CASCADE,
                    {TPipelineStages_StageOrder} INTEGER NOT NULL,
                    {TPipelineStages_WorkflowId} INTEGER NOT NULL REFERENCES {TWorkflows}({TWorkflows_Id}) ON DELETE RESTRICT,
                    {TPipelineStages_HandoffJson} TEXT NULL,
                    PRIMARY KEY ({TPipelineStages_PipelineId}, {TPipelineStages_StageOrder})
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeProjectPipelines(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TProjectPipelines} (
                    {TProjectPipelines_ProjectId} INTEGER NOT NULL REFERENCES {TProjects}({TProjects_Id}) ON DELETE CASCADE,
                    {TProjectPipelines_PipelineId} INTEGER NOT NULL REFERENCES {TPipelines}({TPipelines_Id}) ON DELETE CASCADE,
                    PRIMARY KEY ({TProjectPipelines_ProjectId}, {TProjectPipelines_PipelineId})
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeModels(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TModels} (
                    {TModels_Id} INTEGER PRIMARY KEY,
                    {TModels_Name} TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    {TModels_IsNSFW} INTEGER NOT NULL DEFAULT 0,
                    {TModels_Description} TEXT NULL COLLATE NOCASE,
                    {TModels_CivitAIId} INTEGER NULL UNIQUE,
                    {TModels_CivitAIURL} TEXT NULL,
                    {TModels_CivitAIPayload} TEXT NULL
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeModelVersions(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TModelVersions} (
                    {TModelVersions_Id} INTEGER PRIMARY KEY,
                    {TModelVersions_Name} TEXT NOT NULL COLLATE NOCASE,
                    {TModelVersions_ModelId} INTEGER NOT NULL REFERENCES {TModels}({TModels_Id}) ON DELETE CASCADE,
                    {TModelVersions_ImageStorageKey} TEXT NULL,
                    {TModelVersions_ThumbnailStorageKey} TEXT NULL,
                    {TModelVersions_ModelType} TEXT NOT NULL,
                    {TModelVersions_TriggerWords} TEXT NULL COLLATE NOCASE,
                    {TModelVersions_Filename} TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    {TModelVersions_CivitAIId} INTEGER NULL UNIQUE,
                    {TModelVersions_CivitAIURL} TEXT NULL,
                    {TModelVersions_ReleaseDate} TEXT NULL,
                    {TModelVersions_CivitAIPayload} TEXT NULL
                );
                """;
            command.ExecuteNonQuery();
        }

        private static void InitializeModelTags(SqliteConnection con)
        {
            using var command = con.CreateCommand();
            command.CommandText = $"""
                CREATE TABLE IF NOT EXISTS {TModelTags} (
                    {TModelTags_ModelId} INTEGER NOT NULL REFERENCES {TModels}({TModels_Id}) ON DELETE CASCADE,
                    {TModelTags_TagId} INTEGER NOT NULL REFERENCES {TTags}({TTags_Id}) ON DELETE CASCADE,
                    PRIMARY KEY ({TModelTags_ModelId}, {TModelTags_TagId})
                );
                """;
            command.ExecuteNonQuery();
        }

    }
}
