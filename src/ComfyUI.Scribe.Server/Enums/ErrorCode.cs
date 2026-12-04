namespace ComfyUI.Scribe.Server
{
    public enum ErrorCode
    {
        Unknown = 0,
        IdIsInvalid,
        TagNameIsOccupied,
        TagAddRequestBodyIsNull,
        TagUpdateRequestBodyIsNull,
        TagNameIsEmpty,
        TagNameIsTooShort,
        TagNameIsTooLong,
        TagNameContainsInvalidCharacters,
        TagDoesNotExist,
        PageSizeCannotBeLessThanOrEqualToZero,
        PageNumberCannotBeLessThanOrEqualToZero,
        FailedToParseComfyUIPrompt,
        FailedToExtractMetadata,
        UnsupportedMediaType,
        FailedToSaveAssetToDatabase,
        DuplicateAsset,
        AssetNotFound,
        AssetPublishFailed,
        AssetHasNoWorkflow,
        AssetWorkflowFailed,
        AssetHasNoPrompt,
        AssetPromptFailed,
        SeaweedFilerUnavailable,
        BatchUploadEmpty,
        BatchUploadTooManyFiles,
        ComfyCloudApiKeyMissing,
        ComfyCloudApiKeyInvalid,
        ComfyCloudRequestFailed,
        ComfyCloudJobFailed,
        ComfyCloudJobNotFound
    }
}
