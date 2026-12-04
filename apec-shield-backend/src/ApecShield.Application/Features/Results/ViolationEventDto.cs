using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Results;

/// <summary>A stored violation or integrity signal (server time is authoritative).</summary>
public sealed record ViolationEventDto(
    Guid Id,
    ViolationType Type,
    ViolationAction Action,
    DateTimeOffset ServerTimestamp,
    DateTimeOffset? ClientTimestamp,
    int? DurationMs,
    string? DetailsJson);
