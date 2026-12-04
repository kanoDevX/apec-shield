using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Bank;

internal sealed class SaveToBankRequestValidator : RequestValidator<SaveToBankRequest>
{
    public SaveToBankRequestValidator()
    {
        RuleFor(r => r.CategoryId).NotEmpty();
        RuleFor(r => r.Tags).ValidTags();
    }
}
