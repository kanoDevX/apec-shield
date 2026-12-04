using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Bank;

internal sealed class ShareCategoryRequestValidator : RequestValidator<ShareCategoryRequest>
{
    public ShareCategoryRequestValidator()
    {
        RuleFor(r => r.TeacherId).NotEmpty();
        RuleFor(r => r.Role).IsInEnum();
    }
}
