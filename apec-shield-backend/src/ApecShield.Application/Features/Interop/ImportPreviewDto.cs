namespace ApecShield.Application.Features.Interop;

/// <summary>The preview report shown before an import is confirmed. Nothing is saved.</summary>
public sealed record ImportPreviewDto(
    QuestionFormat Format,
    int Total,
    int Ok,
    int ConvertedWithLoss,
    int Unsupported,
    IReadOnlyList<ImportPreviewItemDto> Items);
