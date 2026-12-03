namespace ApecShield.Domain.Questions.Keys;

/// <summary>One blank of a fill-in-the-blanks question; the text references it as <c>[[id]]</c>.</summary>
public sealed record BlankKey(string Id, IReadOnlyList<string> Accepted);
