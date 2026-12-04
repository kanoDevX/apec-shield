namespace ApecShield.Application.Features.Questions;

/// <summary>
/// Preview of a calculated definition. <c>Stable</c>: 1000 random draws all gave a finite answer (what publishing
/// requires). <c>UnusedVariables</c>: declared but not in the formula (often a typo).
/// </summary>
public sealed record CalculatedPreviewDto(IReadOnlyList<CalculatedSampleDto> Samples, bool Stable, IReadOnlyList<string> UnusedVariables);
