using System.Text.Json;
using ApecShield.Domain.Ai;

namespace ApecShield.Application.Features.Ai;

/// <summary>
/// Status of an AI job. <see cref="Result"/> is the question-import draft (spec §12.4) and is never inserted
/// automatically; analysis jobs list the integrity reports they produced instead.
/// </summary>
public sealed record AiJobDto(
    Guid Id,
    AiJobType Type,
    AiJobStatus Status,
    Guid? TestId,
    Guid? TargetId,
    bool IsAutomatic,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    string? ErrorCode,
    string? ModelUsed,
    JsonElement? Result,
    IReadOnlyList<Guid>? ReportIds);
