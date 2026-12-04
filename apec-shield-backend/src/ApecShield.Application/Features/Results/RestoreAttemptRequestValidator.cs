using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Results;

internal sealed class RestoreAttemptRequestValidator : RequestValidator<RestoreAttemptRequest>
{
    public RestoreAttemptRequestValidator()
    {
        RuleFor(r => r.Mode).IsInEnum();
        RuleFor(r => r.ExtraMinutes).InclusiveBetween(0, RestoreAttemptRequest.MaxExtraMinutes);
        RuleFor(r => r.Reason).NotEmpty()
            .Must(r => r.Trim().Length >= RestoreAttemptRequest.MinReasonLength).WithErrorCode("REASON_TOO_SHORT")
            .MaximumLength(RestoreAttemptRequest.MaxReasonLength);
    }
}
