namespace ApecShield.Application.Features.StudentResults;

/// <summary>An option shown in the post-exam review (real ids; only after the test window closed).</summary>
public sealed record ReviewOptionDto(Guid Id, string Text, bool IsCorrect);
