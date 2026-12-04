using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Bank;

internal sealed class AddFromBankRequestValidator : RequestValidator<AddFromBankRequest>
{
    public AddFromBankRequestValidator()
    {
        RuleFor(r => r.BankQuestionIds).NotEmpty()
            .Must(ids => ids.Count <= DomainLimits.MaxQuestionsPerTest && ids.Distinct().Count() == ids.Count)
            .WithErrorCode("IDS_INVALID");
    }
}
