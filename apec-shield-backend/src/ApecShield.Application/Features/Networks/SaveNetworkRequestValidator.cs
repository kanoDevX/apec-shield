using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using ApecShield.Domain.Networks;
using FluentValidation;

namespace ApecShield.Application.Features.Networks;

internal sealed class SaveNetworkRequestValidator : RequestValidator<SaveNetworkRequest>
{
    public SaveNetworkRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(DomainLimits.NetworkName);
        RuleFor(r => r.Cidrs).NotEmpty().Must(c => c.Count <= DomainLimits.MaxCidrsPerNetwork).WithErrorCode("NETWORK_CIDRS_COUNT");
        RuleForEach(r => r.Cidrs).Custom((cidr, context) =>
        {
            if (NetworkRange.Problem(cidr) is { } problem)
            {
                context.AddFailure(new FluentValidation.Results.ValidationFailure(context.PropertyPath, problem) { ErrorCode = problem });
            }
        });
    }
}
