namespace ApecShield.Application.Features.Ai;

/// <summary>An AI quality review of a test. Advisory: nothing in the test is changed.</summary>
public sealed record QualityReportDto(Guid Id, Guid TestId, DateTimeOffset CreatedAt, string Summary, string Language,
    string? ModelUsed, IReadOnlyList<QualityIssueDto> Issues);
