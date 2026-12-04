using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Bank;

internal sealed class BulkBankRequestValidator : RequestValidator<BulkBankRequest>
{
    public const int MaxPerRequest = 500;

    public BulkBankRequestValidator()
    {
        RuleFor(r => r.QuestionIds).NotEmpty()
            .Must(ids => ids.Count <= MaxPerRequest && ids.Distinct().Count() == ids.Count).WithErrorCode("IDS_INVALID");
        RuleFor(r => r.Action).IsInEnum();
        RuleFor(r => r.CategoryId).NotEmpty().When(r => r.Action == BulkBankAction.Move);
        RuleFor(r => r.Tags).NotEmpty().ValidTags().When(r => r.Action is BulkBankAction.AddTags or BulkBankAction.RemoveTags);
    }
}
