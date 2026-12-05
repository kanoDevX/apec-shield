namespace ApecShield.Application.Features.Settings;

public sealed record FeatureFlagDto(string Name, bool Enabled, bool Default, DateTimeOffset? UpdatedAt);
