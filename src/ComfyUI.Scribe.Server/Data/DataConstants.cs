namespace ComfyUI.Scribe.Server
{
    public static class DataConstants
    {
        public const string DBName = "ComfyUI.Scribe.Server.db";

        public const string TAssets = "Assets";
        public const string TAssets_Id = "Id";
        public const string TAssets_FileName = "FileName";
        public const string TAssets_FileType = "FileType";
        public const string TAssets_ContentHash = "ContentHash";
        public const string TAssets_Thumbnail = "Thumbnail";
        public const string TAssets_Positive = "Positive";
        public const string TAssets_Negative = "Negative";
        public const string TAssets_IsNSFW = "IsNSFW";
        public const string TAssets_SizeBytes = "SizeBytes";
        public const string TAssets_Comment = "Comment";
        public const string TAssets_StorageKey = "StorageKey";
        public const string TAssets_PixelWidth = "PixelWidth";
        public const string TAssets_PixelHeight = "PixelHeight";
        public const string TAssets_Duration = "Duration";
        public const string TAssets_HasComfy = "HasComfy";
        public const string TAssets_Megapixels = "Megapixels";
        public const string TAssets_KSamplerScheduler = "KSamplerScheduler";
        public const string TAssets_KSamplerSampler = "KSamplerSampler";
        public const string TAssets_KSamplerSeed = "KSamplerSeed";
        public const string TAssets_KSamplerDenoise = "KSamplerDenoise";
        public const string TAssets_KSamplerSteps = "KSamplerSteps";
        public const string TAssets_KSamplerCFG = "KSamplerCFG";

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
        public const string TFTSAssets_Positive = "Positive";
        public const string TFTSAssets_Negative = "Negative";
        public const string TFTSAssets_Comment = "Comment";
        public const string TFTSAssets_FileType = "FileType";
        public const string TFTSAssets_KSamplerScheduler = "KSamplerScheduler";
        public const string TFTSAssets_KSamplerSampler = "KSamplerSampler";
        public const string TFTSAssets_KSamplerSeed = "KSamplerSeed";

        public const string TTags = "Tags";
        public const string TTags_Id = "Id";
        public const string TTags_Name = "Name";
        public const string TTags_Color = "Color";

        public const string TAssetTags = "AssetTags";
        public const string TAssetTags_AssetId = "AssetId";
        public const string TAssetTags_TagId = "TagId";
    }
}