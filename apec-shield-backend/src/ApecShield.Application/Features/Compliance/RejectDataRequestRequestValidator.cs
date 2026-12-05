using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Compliance;

internal sealed class RejectDataRequestRequestValidator : RequestValidator<RejectDataRequestRequest>
{
    public RejectDataRequestRequestValidator() => RuleFor(r => r.Reason).NotEmpty().MaximumLength(DomainLimits.DataRequestNote);
}
