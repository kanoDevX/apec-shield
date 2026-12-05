namespace ApecShield.Application.Features.Gradebook;

public sealed record SaveGradingScaleRequest(string Name, IReadOnlyList<GradeBandDto> Bands, bool IsDefault = false);
