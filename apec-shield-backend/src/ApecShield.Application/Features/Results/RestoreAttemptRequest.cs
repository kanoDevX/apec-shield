using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Results;

/// <summary>Body of <c>POST /attempts/{id}/restore</c>.</summary>
public sealed record RestoreAttemptRequest(RestoreMode Mode, int ExtraMinutes, string Reason)
{
    public const int MaxExtraMinutes = 120;
    public const int MinReasonLength = 10;
    public const int MaxReasonLength = 500;
}
