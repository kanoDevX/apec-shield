namespace ApecShield.Application.Features.Bank;

/// <summary>One action on many questions, all or nothing. Move needs <see cref="CategoryId"/>, tag actions <see cref="Tags"/>.</summary>
public sealed record BulkBankRequest(
    IReadOnlyList<Guid> QuestionIds,
    BulkBankAction Action,
    Guid? CategoryId = null,
    IReadOnlyList<string>? Tags = null);
