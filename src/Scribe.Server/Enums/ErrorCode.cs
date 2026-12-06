namespace Scribe.Server
{
    public enum ErrorCode
    {
        Unknown = 0,
        IdIsInvalid,
        TagNameIsOccupied,
        TagAddRequestBodyIsNull,
        TagUpdateRequestBodyIsNull,
        // Unused — kept so numeric wire codes stay stable for the SPA.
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
        ComfyCloudJobNotFound,
        WorkflowNotFound,
        WorkflowNameInvalid,
        WorkflowNameOccupied,
        WorkflowJsonInvalid,
        WorkflowHasNoPrompt,
        WorkflowAddRequestBodyIsNull
    }
}
