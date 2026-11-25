using FluentValidation.Results;

namespace ComfyUI.Scribe.Server.Extensions
{
    public static class ValidationResultExtensions
    {
        public static IEnumerable<JsonError> ToJsonErrors(this ValidationResult result)
        {
            if (result.IsValid || result.Errors.Count < 1)
            {
                return [];
            }

            var errors = result.Errors.Select(e =>
            {
                _ = Enum.TryParse<ErrorCode>(e.ErrorCode, out var code);

                return new JsonError(code, e.ErrorMessage);
            });

            return errors;
        }
    }
}
