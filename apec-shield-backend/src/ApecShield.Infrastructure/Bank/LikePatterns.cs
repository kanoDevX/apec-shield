namespace ApecShield.Infrastructure.Bank;

/// <summary>Builds <c>LIKE</c> patterns from user input with the wildcards escaped (escape character <c>\</c>).</summary>
internal static class LikePatterns
{
    public const string Escape = "\\";

    public static string Contains(string term)
    {
        ArgumentNullException.ThrowIfNull(term);
        var escaped = term.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)
            .Replace("[", "\\[", StringComparison.Ordinal);
        return "%" + escaped + "%";
    }
}
