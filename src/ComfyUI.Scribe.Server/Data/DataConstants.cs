namespace ComfyUI.Scribe.Server
{
    public static class DataConstants
    {
        public const string DBName = "ComfyUI.Scribe.Server.db";

        public const string TAssets = "Assets";
        public const string TAssets_CId = "Id";
        public const string TAssets_CFileName = "FileName";
        public const string TAssets_CFileType = "FileType";
        public const string TAssets_CContentHash = "ContentHash";
        public const string TAssets_CThumbnail = "Thumbnail";
        public const string TAssets_CIsVideo = "IsVideo";
        public const string TAssets_CPositive = "Positive";
        public const string TAssets_CNegative = "Negative";
        public const string TAssets_CIsNSFW = "IsNSFW";
        public const string TAssets_CSizeBytes = "SizeBytes";
        public const string TAssets_CComment = "Comment";
        public const string TAssets_CVolumeId = "VolumeId";
        public const string TAssets_CPixelWidth = "PixelWidth";
        public const string TAssets_CPixelHeight = "PixelHeight";
        public const string TAssets_CDuration = "Duration";
        public const string TAssets_CHasComfy = "HasComfy";
        public const string TAssets_CMegapixels = "Megapixels";
        public const string TAssets_CKSamplerScheduler = "KSamplerScheduler";
        public const string TAssets_CKSamplerSampler = "KSamplerSampler";
        public const string TAssets_CKSamplerSeed = "KSamplerSeed";
        public const string TAssets_CKSamplerDenoise = "KSamplerDenoise";
        public const string TAssets_CKSamplerSteps = "KSamplerSteps";
        public const string TAssets_CKSamplerCFG = "KSamplerCFG";

        public const string TFTSAssets = "Assets_FTS";
        public const string TFTSAssets_CRowId = "rowid";
        public const string TFTSAssets_CFileName = "FileName";
        public const string TFTSAssets_CPositive = "Positive";
        public const string TFTSAssets_CNegative = "Negative";
        public const string TFTSAssets_CComment = "Comment";
        public const string TFTSAssets_CFileType = "FileType";
        public const string TFTSAssets_CKSamplerScheduler = "KSamplerScheduler";
        public const string TFTSAssets_CKSamplerSampler = "KSamplerSampler";
        public const string TFTSAssets_CKSamplerSeed = "KSamplerSeed";

        public const string TTags = "Tags";
        public const string TTags_CId = "Id";
        public const string TTags_CName = "Name";
        public const string TTags_CColor = "Color";

        public const string TAssetTags = "AssetTags";
        public const string TAssetTags_CAssetId = "AssetId";
        public const string TAssetTags_CTagId = "TagId";

        public const string TModels = "Models";
        public const string TModels_Id = "Id";
        public const string TModels_ModelName = "ModelName";
        public const string TModels_CivitAIModelId = "CivitAIModelId";
        public const string TModels_ModelType = "ModelType";

        public const string TModelVersions = "ModelVersions";
        public const string TModelVersions_Id = "Id";
        public const string TModelVersions_ModelId = "ModelId";
        public const string TModelVersions_VersionName = "VersionName";
        public const string TModelVersions_FileName = "FileName";
        public const string TModelVersions_Cover = "Cover";
        public const string TModelVersions_Thumbnail = "Thumbnail";
        public const string TModelVersions_Prompt = "Prompt";
        public const string TModelVersions_BaseModel = "BaseModel";
        public const string TModelVersions_CivitAIPageURL = "CivitAIPageURL";
        public const string TModelVersions_IsNSFW = "IsNSFW";
        public const string TModelVersions_CivitAIVersionId = "CivitAIVersionId";
        public const string TModelVersions_Description = "Description";
        public const string TModelVersions_ClipSkip = "ClipSkip";
        public const string TModelVersions_RecommendedStrength = "RecommendedStrength";

        public const string TFTSModelVersions = "ModelVersions_FTS";
        public const string TFTSModelVersions_RowId = "rowid";
        public const string TFTSModelVersions_FileName = "FileName";
        public const string TFTSModelVersions_Description = "Description";
        public const string TFTSModelVersions_Prompt = "Prompt";
        public const string TFTSModelVersions_VersionName = "VersionName";
    }
}