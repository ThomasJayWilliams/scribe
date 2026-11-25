using FluentValidation;

namespace ComfyUI.Scribe.Server
{
    public static class ExceptionExtensions
    {
        public static JsonError ToJsonError(this Exception ex)
        {
            if (ex is ServerException se)
            {
                return new JsonError(se.Code, ex.Message);
            }

            return new JsonError(ErrorCode.Unknown, ex.Message);
        }

        public static JsonError ToJsonError(this ServerException ex)
        {
            return new JsonError(ex.Code, ex.Message);
        }

        public static IEnumerable<JsonError> ToJsonErrors(this ValidationException ex)
        {
            return ex.Errors.Select(e =>
            {
                _ = Enum.TryParse<ErrorCode>(e.ErrorCode, out var code);

                return new JsonError(code, e.ErrorMessage);
            });
        }
    }
}
