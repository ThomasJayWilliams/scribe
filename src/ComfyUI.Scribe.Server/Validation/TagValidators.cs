using FluentValidation;

namespace ComfyUI.Scribe.Server
{
    public class TagGetRequestValidator : AbstractValidator<TagGetRequest>
    {
        public TagGetRequestValidator()
        {
            RuleFor(r => r.PageNumber)
                .NotEmpty()
                .WithErrorCode(ErrorCode.PageNumberCannotBeLessThanOrEqualToZero.ToString())
                .GreaterThan(0)
                .WithErrorCode(ErrorCode.PageNumberCannotBeLessThanOrEqualToZero.ToString());

            RuleFor(r => r.PageSize)
                .NotEmpty()
                .WithErrorCode(ErrorCode.PageSizeCannotBeLessThanOrEqualToZero.ToString())
                .GreaterThan(0)
                .WithErrorCode(ErrorCode.PageSizeCannotBeLessThanOrEqualToZero.ToString());

            RuleFor(r => r.Name)
                .MaximumLength(TagAddUpdateRequestValidator.MaxLength)
                .When(r => !string.IsNullOrWhiteSpace(r.Name))
                .WithMessage(ErrorCode.TagNameIsTooLong.ToString());
        }
    }

    public class TagAddUpdateRequestValidator : AbstractValidator<string>
    {
        public const int MaxLength = 50;
        public const int MinLength = 3;

        public TagAddUpdateRequestValidator()
        {
            RuleFor(t => t)
                .NotEmpty()
                .WithErrorCode(ErrorCode.TagNameIsEmpty.ToString())
                .MaximumLength(MaxLength)
                .WithErrorCode(ErrorCode.TagNameIsTooLong.ToString())
                .MinimumLength(MinLength)
                .WithErrorCode(ErrorCode.TagNameIsTooShort.ToString())
                .Must(IsNameValid)
                .WithErrorCode(ErrorCode.TagNameContainsInvalidCharacters.ToString());
        }

        private static bool IsNameValid(string name)
        {
            foreach (var c in name)
            {
                if (!char.IsLetterOrDigit(c) &&
                    !char.IsWhiteSpace(c))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
