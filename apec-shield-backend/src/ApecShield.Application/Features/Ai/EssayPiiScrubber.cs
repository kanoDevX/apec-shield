using System.Text;
using System.Text.RegularExpressions;

namespace ApecShield.Application.Features.Ai;

/// <summary>
/// Removes personal data from essay text before it leaves the platform (F24): e-mail addresses, URLs, Kazakhstan IINs
/// (12 digits), phone numbers (10+ digits) and the given names and logins — whole words, case-insensitive, and for
/// name parts of 4+ letters also inflected forms (up to 3 extra letters: Иванов → Иванова, Иванову). The AI service
/// scrubs a second time; this is the first and authoritative layer.
/// </summary>
public static partial class EssayPiiScrubber
{
    public const string Email = "[EMAIL]";
    public const string Url = "[URL]";
    public const string Iin = "[IIN]";
    public const string Phone = "[PHONE]";
    public const string Name = "[NAME]";
    public const int MaxLength = 5000;
    private const int MinNamePart = 3;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    /// <summary>A matcher for these names and logins (build once per request, reuse for every essay).</summary>
    public static Regex? NamePattern(IEnumerable<string?> namesAndLogins)
    {
        ArgumentNullException.ThrowIfNull(namesAndLogins);
        var parts = namesAndLogins
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .SelectMany(n => NameSeparators().Split(n!.Trim()).Append(n.Trim()))
            .Where(p => p.Length >= MinNamePart)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(p => p.Length)
            .Select(p => Regex.Escape(p) + (p.Length >= 4 && p.All(char.IsLetter) ? @"\p{L}{0,3}" : string.Empty))
            .ToList();
        if (parts.Count == 0)
        {
            return null;
        }

        var pattern = new StringBuilder(@"(?<![\p{L}\p{N}_])(?:").AppendJoin('|', parts).Append(@")(?![\p{L}\p{N}_])").ToString();
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
    }

    public static string Scrub(string? text, Regex? names)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var result = text.Length > MaxLength ? text[..MaxLength] : text;
        result = EmailPattern().Replace(result, Email);
        result = UrlPattern().Replace(result, Url);
        result = IinPattern().Replace(result, Iin);
        result = PhonePattern().Replace(result, Phone);
        return names is null ? result : names.Replace(result, Name);
    }

    [GeneratedRegex(@"[\p{L}\p{N}._%+-]+@[\p{L}\p{N}-]+(?:\.[\p{L}\p{N}-]+)+", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"(?:https?://|www\.)\S+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"(?<!\d)\d{12}(?!\d)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex IinPattern();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])\+?\d(?:[\s().-]{0,2}\d){9,14}(?!\d)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"[\s\-.]+", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex NameSeparators();
}
