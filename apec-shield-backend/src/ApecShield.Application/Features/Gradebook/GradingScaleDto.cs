namespace ApecShield.Application.Features.Gradebook;

public sealed record GradingScaleDto(Guid Id, string Name, bool IsDefault, IReadOnlyList<GradeBandDto> Bands, int ModuleCount);
