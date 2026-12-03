namespace ApecShield.Application.Features.Modules;

/// <summary>Diff of a group sync. <see cref="Kept"/> lists departed students kept because of an active attempt.</summary>
public sealed record GroupSyncResultDto(IReadOnlyList<Guid> Added, IReadOnlyList<Guid> Removed, IReadOnlyList<Guid> Kept);
