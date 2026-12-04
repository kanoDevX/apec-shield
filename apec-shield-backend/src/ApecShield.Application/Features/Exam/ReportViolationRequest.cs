namespace ApecShield.Application.Features.Exam;

/// <summary>A client-detected event. <see cref="Type"/> is a <c>ViolationType</c> name; the server stamps the time.</summary>
public sealed record ReportViolationRequest(string? Type, DateTimeOffset? ClientTimestamp, int? DurationMs, string? Details)
{
    /// <summary>Longest accepted <see cref="Details"/> text.</summary>
    public const int MaxDetailsLength = 1024;
}
