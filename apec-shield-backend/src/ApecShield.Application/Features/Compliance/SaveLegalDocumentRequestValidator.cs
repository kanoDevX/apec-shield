using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Compliance;

internal sealed class SaveLegalDocumentRequestValidator : RequestValidator<SaveLegalDocumentRequest>
{
    public SaveLegalDocumentRequestValidator()
    {
        RuleFor(r => r.Title).NotEmpty().MaximumLength(DomainLimits.LegalTitle);
        RuleFor(r => r.Body).NotEmpty().MaximumLength(DomainLimits.LegalBody);
    }
}
