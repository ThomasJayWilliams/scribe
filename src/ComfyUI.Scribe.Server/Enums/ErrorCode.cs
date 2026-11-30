namespace ComfyUI.Scribe.Server
{
    public enum ErrorCode
    {
        Unknown = 0,
        TagIdIsInvalid,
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
        AssetNotFound
    }
}
