using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Interop;

/// <summary>One question of the file: what it becomes and what is lost. <see cref="Notes"/> are stable codes.</summary>
public sealed record ImportPreviewItemDto(
    int Index,
    string? Title,
    QuestionType? Type,
    ImportItemStatus Status,
    IReadOnlyList<string> Notes,
    string? CategoryPath,
    string? Preview);
