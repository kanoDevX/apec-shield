namespace ApecShield.Application.Features.Exam;

/// <summary>
/// An answer option (or matching item) as a student sees it: an opaque per-attempt id and the text.
/// Matching items use string ids, so <see cref="Id"/> is a string for every kind.
/// </summary>
public sealed record StudentOptionDto(string Id, string Text);
