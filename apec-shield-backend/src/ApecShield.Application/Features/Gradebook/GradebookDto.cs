namespace ApecShield.Application.Features.Gradebook;

/// <summary>
/// The matrix students × items of a module (F11). <see cref="IsFinal"/> is true when the weights sum to 100; otherwise
/// the totals are normalised by the actual sum and <see cref="Warnings"/> contains <c>GRADEBOOK_WEIGHTS_NOT_100</c>.
/// </summary>
public sealed record GradebookDto(
    Guid ModuleId,
    GradingScaleDto Scale,
    decimal WeightTotal,
    bool IsFinal,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<GradebookItemDto> Items,
    IReadOnlyList<GradebookRowDto> Students);
