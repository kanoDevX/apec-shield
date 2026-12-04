using ApecShield.Domain.Common;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Application.Features.Questions;

/// <summary>
/// Try a calculated definition before saving it (BE11): <see cref="Samples"/> random value sets (1–20) with their
/// answers. With <see cref="Text"/> each sample also shows the question text as a student in <see cref="Language"/> sees it.
/// </summary>
public sealed record CalculatedPreviewRequest(
    CalculatedKey? Definition,
    int Samples = 5,
    string? Text = null,
    ContentLanguage Language = ContentLanguage.Ru);
