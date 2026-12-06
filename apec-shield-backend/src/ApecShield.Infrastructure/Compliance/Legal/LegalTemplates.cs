using ApecShield.Domain.Compliance;

namespace ApecShield.Infrastructure.Compliance.Legal;

/// <summary>
/// Draft texts of the privacy notice, terms of use and cookie policy in en/ru/kk (embedded <c>Legal.{kind}.{lang}.md</c>),
/// seeded as version 1 drafts when a kind has no text yet. They contain placeholders and must be reviewed by the college's
/// lawyer before they are published.
/// </summary>
internal static class LegalTemplates
{
    public const string ReviewNotice = "Have these texts reviewed by the college's lawyer before publishing them.";

    public static IReadOnlyList<string> Languages { get; } = ["en", "ru", "kk"];

    public static (string Title, string Body) Load(LegalDocumentKind kind, string language)
    {
        var name = $"Legal.{kind.ToString().ToLowerInvariant()}.{language}.md";
        using var stream = typeof(LegalTemplates).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded legal template {name} is missing.");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
        var lines = text.Split('\n', 2);
        var title = lines[0].TrimStart('#', ' ').Trim();
        return (title, lines.Length > 1 ? lines[1].TrimStart('\n') : string.Empty);
    }
}
