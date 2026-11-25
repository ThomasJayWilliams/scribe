using ComfyUI.Scribe.Server.Models;
using FluentValidation;

namespace ComfyUI.Scribe.Server
{
    public class TagAddValidator : AbstractValidator<TagAddRequest>
    {
        public const int MaxLength = 30;
        public const int MinLength = 3;

        public TagAddValidator()
        {
            RuleFor(t => t.Name)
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
