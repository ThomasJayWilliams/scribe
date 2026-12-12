namespace Scribe.Server
{
    public static class DataConstants
    {
        public const string DBName = "Scribe.Server.db";

        public const string TAssets = "Assets";
        public const string TAssets_Id = "Id";
        public const string TAssets_FileName = "FileName";
        public const string TAssets_FileType = "FileType";
        public const string TAssets_MIMEType = "MIMEType";
        public const string TAssets_ContentHash = "ContentHash";
        public const string TAssets_IsNSFW = "IsNSFW";
        public const string TAssets_SizeBytes = "SizeBytes";
        public const string TAssets_Comment = "Comment";
        public const string TAssets_AssetStorageKey = "AssetStorageKey";
        public const string TAssets_ThumbnailStorageKey = "ThumbnailStorageKey";
        public const string TAssets_PixelWidth = "PixelWidth";
        public const string TAssets_PixelHeight = "PixelHeight";
        public const string TAssets_Duration = "Duration";
        public const string TAssets_Megapixels = "Megapixels";
        public const string TAssets_FrameRate = "FrameRate";
        public const string TAssets_UploadDate = "UploadDate";
        public const string TAssets_HasWorkflow = "HasWorkflow";
        public const string TAssets_HasPrompt = "HasPrompt";

        public const string TAssetNodes = "AssetNodes";
        public const string TAssetNodes_Id = "Id";
        public const string TAssetNodes_AssetId = "AssetId";
        public const string TAssetNodes_ComfyUIId = "ComfyUIId";
        public const string TAssetNodes_Title = "Title";
        public const string TAssetNodes_ClassType = "ClassType";
        public const string TAssetNodes_Inputs = "Inputs";

        public const string TFTSAssetNodes = "AssetNodes_FTS";
        public const string TFTSAssetNodes_RowId = "rowid";
        public const string TFTSAssetNodes_Title = "Title";
        public const string TFTSAssetNodes_ClassType = "ClassType";
        public const string TFTSAssetNodes_Inputs = "Inputs";

        public const string TFTSAssets = "Assets_FTS";
        public const string TFTSAssets_RowId = "rowid";
        public const string TFTSAssets_FileName = "FileName";
        public const string TFTSAssets_Comment = "Comment";

        public const string TTags = "Tags";
        public const string TTags_Id = "Id";
        public const string TTags_Name = "Name";
        public const string TTags_Color = "Color";

        public const string TAssetTags = "AssetTags";
        public const string TAssetTags_AssetId = "AssetId";
        public const string TAssetTags_TagId = "TagId";

        public const string TSeaweedFS = "SeaweedFS";
        public const string TSeaweedFS_Id = "Id";
        public const string TSeaweedFS_ActiveAssetDirectory = "ActiveAssetDirectory";
        public const string TSeaweedFS_ActiveThumbnailDirectory = "ActiveThumbnailDirectory";
        public const string TSeaweedFS_ActiveModelImageDirectory = "ActiveModelImageDirectory";
        public const string TSeaweedFS_ActiveModelThumbnailDirectory = "ActiveModelThumbnailDirectory";
        public const string TSeaweedFS_TotalAssetsDiskUsage = "TotalAssetsDiskUsage";

        public const string TAppSettings = "AppSettings";
        public const string TAppSettings_Key = "Key";
        public const string TAppSettings_Value = "Value";

        public const string AppSetting_ComfyCloudApiKey = "ComfyCloudApiKey";
        public const string AppSetting_ComfyCloudBaseUrl = "ComfyCloudBaseUrl";
        public const string AppSetting_CivitAiApiKey = "CivitAiApiKey";

        public const string TModels = "Models";
        public const string TModels_Id = "Id";
        public const string TModels_Name = "Name";
        public const string TModels_IsNSFW = "IsNSFW";
        public const string TModels_Description = "Description";
        public const string TModels_CivitAIId = "CivitAIId";
        public const string TModels_CivitAIURL = "CivitAIURL";
        /// <summary>Full CivitAI GET /models/{id} JSON payload (when imported).</summary>
        public const string TModels_CivitAIPayload = "CivitAIPayload";

        public const string TModelVersions = "ModelVersions";
        public const string TModelVersions_Id = "Id";
        public const string TModelVersions_Name = "Name";
        public const string TModelVersions_ModelId = "ModelId";
        public const string TModelVersions_ImageStorageKey = "ImageStorageKey";
        public const string TModelVersions_ThumbnailStorageKey = "ThumbnailStorageKey";
        public const string TModelVersions_ModelType = "ModelType";
        public const string TModelVersions_TriggerWords = "TriggerWords";
        public const string TModelVersions_Filename = "Filename";
        public const string TModelVersions_CivitAIId = "CivitAIId";
        public const string TModelVersions_CivitAIURL = "CivitAIURL";
        public const string TModelVersions_ReleaseDate = "ReleaseDate";
        /// <summary>Full CivitAI modelVersion JSON object (when imported).</summary>
        public const string TModelVersions_CivitAIPayload = "CivitAIPayload";

        public const string TModelTags = "ModelTags";
        public const string TModelTags_ModelId = "ModelId";
        public const string TModelTags_TagId = "TagId";

        /// <summary>Tab-close behavior: shutdown | ask | keep (default keep).</summary>
        public const string AppSetting_TabCloseMode = "TabCloseMode";

        public const string TabCloseMode_Shutdown = "shutdown";
        public const string TabCloseMode_Ask = "ask";
        public const string TabCloseMode_Keep = "keep";

        public const string TComfyCloudJobs = "ComfyCloudJobs";
        public const string TComfyCloudJobs_Id = "Id";
        public const string TComfyCloudJobs_CloudJobId = "CloudJobId";
        public const string TComfyCloudJobs_SourceAssetId = "SourceAssetId";
        public const string TComfyCloudJobs_Status = "Status";
        public const string TComfyCloudJobs_Progress = "Progress";
        public const string TComfyCloudJobs_ProgressMessage = "ProgressMessage";
        public const string TComfyCloudJobs_ErrorMessage = "ErrorMessage";
        public const string TComfyCloudJobs_CreatedAt = "CreatedAt";
        public const string TComfyCloudJobs_UpdatedAt = "UpdatedAt";
        public const string TComfyCloudJobs_IngestedAssetIds = "IngestedAssetIds";
        public const string TComfyCloudJobs_IngestMeta = "IngestMeta";
        public const string TComfyCloudJobs_OutputsJson = "OutputsJson";
        public const string TComfyCloudJobs_PromptJson = "PromptJson";
        public const string TComfyCloudJobs_CreditsUsed = "CreditsUsed";
        public const string TComfyCloudJobs_SourceWorkflowId = "SourceWorkflowId";

        public const string TWorkflows = "Workflows";
        public const string TWorkflows_Id = "Id";
        public const string TWorkflows_Name = "Name";
        public const string TWorkflows_PromptJson = "PromptJson";
        public const string TWorkflows_WorkflowJson = "WorkflowJson";
        public const string TWorkflows_CreatedAt = "CreatedAt";
        public const string TWorkflows_UpdatedAt = "UpdatedAt";

        public const string TFTSWorkflows = "Workflows_FTS";
        public const string TFTSWorkflows_RowId = "rowid";
        public const string TFTSWorkflows_Name = "Name";
        public const string TFTSWorkflows_PromptJson = "PromptJson";

        public const string TWorkflowTags = "WorkflowTags";
        public const string TWorkflowTags_WorkflowId = "WorkflowId";
        public const string TWorkflowTags_TagId = "TagId";

        public const string TProjects = "Projects";
        public const string TProjects_Id = "Id";
        public const string TProjects_Name = "Name";
        public const string TProjects_Description = "Description";
        public const string TProjects_IsFinished = "IsFinished";
        public const string TProjects_CreatedAt = "CreatedAt";
        public const string TProjects_UpdatedAt = "UpdatedAt";

        public const string TProjectAssets = "ProjectAssets";
        public const string TProjectAssets_ProjectId = "ProjectId";
        public const string TProjectAssets_AssetId = "AssetId";
        public const string TProjectAssets_Role = "Role";
        public const string ProjectAssetRole_Source = "Source";
        public const string ProjectAssetRole_Output = "Output";

        public const string TProjectWorkflows = "ProjectWorkflows";
        public const string TProjectWorkflows_ProjectId = "ProjectId";
        public const string TProjectWorkflows_WorkflowId = "WorkflowId";

        public const string TProjectJobs = "ProjectJobs";
        public const string TProjectJobs_ProjectId = "ProjectId";
        public const string TProjectJobs_JobId = "JobId";

        public const string TPipelines = "Pipelines";
        public const string TPipelines_Id = "Id";
        public const string TPipelines_Name = "Name";
        public const string TPipelines_Description = "Description";
        public const string TPipelines_CreatedAt = "CreatedAt";
        public const string TPipelines_UpdatedAt = "UpdatedAt";

        public const string TPipelineStages = "PipelineStages";
        public const string TPipelineStages_PipelineId = "PipelineId";
        public const string TPipelineStages_StageOrder = "StageOrder";
        public const string TPipelineStages_WorkflowId = "WorkflowId";
        public const string TPipelineStages_HandoffJson = "HandoffJson";

        public const string TProjectPipelines = "ProjectPipelines";
        public const string TProjectPipelines_ProjectId = "ProjectId";
        public const string TProjectPipelines_PipelineId = "PipelineId";

        // Confirmed schema (Jerry): ComfyCloudJobs.PipelineId + PipelineStageOrder —
        // no PipelineRuns table; chain identity is the prior stage job id (afterJobId).
        // PauseAfterEachStage is per Run (start request), stored on the stage job row.
        public const string TComfyCloudJobs_PipelineId = "PipelineId";
        public const string TComfyCloudJobs_PipelineStageOrder = "PipelineStageOrder";
        public const string TComfyCloudJobs_PipelinePauseAfterEachStage = "PipelinePauseAfterEachStage";
    }
}