namespace ApecShield.Application.Features.Tests;

/// <summary>A published test that is open now or opens before <c>until</c> (teacher home "Today" panel).</summary>
public sealed record TodayTestDto(
    Guid TestId,
    Guid ModuleId,
    string ModuleName,
    string Title,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    int DurationMinutes,
    bool IsOpen,
    int ActiveAttemptCount);
