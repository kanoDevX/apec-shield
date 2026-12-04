using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Results;

/// <summary>An audited restore decision.</summary>
public sealed record RestorationDto(Guid Id, RestoreMode Mode, int ExtraMinutes, string Reason, string TeacherName, DateTimeOffset CreatedAt);
