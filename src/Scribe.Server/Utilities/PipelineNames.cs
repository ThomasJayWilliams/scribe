namespace Scribe.Server
{
    public static class PipelineNames
    {
        public static string Validate(string? name)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length is < 5 or > 50)
            {
                throw new ServerException(
                    ErrorCode.PipelineNameInvalid,
                    "Pipeline name must be 5–50 characters.",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }
    }
}
