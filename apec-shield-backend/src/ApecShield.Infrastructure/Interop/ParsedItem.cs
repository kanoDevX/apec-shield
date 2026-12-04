namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// One question read from a file. <see cref="Question"/> is <c>null</c> when it cannot be imported
/// (<see cref="UnsupportedReason"/> says why); <see cref="Notes"/> list what was lost in the conversion.
/// </summary>
internal sealed record ParsedItem(string? Title, PortableQuestion? Question, IReadOnlyList<string> Notes, string? UnsupportedReason = null)
{
    public static ParsedItem Unsupported(string? title, string reason) => new(title, null, [], reason);

    public static ParsedItem Converted(PortableQuestion question, IReadOnlyList<string>? notes = null) =>
        new(question.Title, question, notes ?? []);
}
