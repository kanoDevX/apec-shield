using ApecShield.Domain.Questions;
using ApecShield.Application.Features.Questions;

namespace ApecShield.Application.Features.Bank;

/// <summary>
/// Create a bank question in <see cref="CategoryId"/>, or save a new version of one (the category is then
/// ignored: use the bulk move). <see cref="RowVersion"/> guards against concurrent edits. <see cref="Source"/> (create only)
/// marks an AI draft inserted into the bank: <c>AiImport</c>, <c>AiGenerated</c> or <c>AiTranslated</c> (BE15).
/// </summary>
public sealed record SaveBankQuestionRequest(
    Guid CategoryId,
    SaveQuestionRequest Question,
    IReadOnlyList<string>? Tags = null,
    string? RowVersion = null,
    QuestionSource? Source = null);
