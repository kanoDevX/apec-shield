namespace ApecShield.Application.Features.Exam;

/// <summary>An answer option as a student sees it: text only, in the attempt's shuffled order.</summary>
public sealed record StudentOptionDto(Guid Id, string Text);
