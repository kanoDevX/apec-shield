using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Bank;

internal sealed class BankSearchRequestValidator : RequestValidator<BankSearchRequest>
{
    public const int MaxQueryLength = 200;

    public BankSearchRequestValidator()
    {
        RuleFor(r => r.Query).MaximumLength(MaxQueryLength);
        RuleFor(r => r.Type).IsInEnum().When(r => r.Type is not null);
        RuleFor(r => r.Difficulty).IsInEnum().When(r => r.Difficulty is not null);
        RuleFor(r => r.Tags).ValidTags();
        RuleFor(r => r.Page).GreaterThanOrEqualTo(1);
        RuleFor(r => r.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}
