using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// One parsed question after normalisation, validation and sanitising. <see cref="Content"/> is <c>null</c> when the
/// item cannot be imported (<see cref="Reason"/> says why); the image is uploaded only on a confirmed import.
/// </summary>
internal sealed record ImportCandidate(
    int Index,
    string? Title,
    QuestionType? Type,
    QuestionContent? Content,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> CategoryPath,
    PortableImage? Image,
    IReadOnlyList<string> Notes,
    string? Reason)
{
    public bool CanImport => Content is not null;
}
