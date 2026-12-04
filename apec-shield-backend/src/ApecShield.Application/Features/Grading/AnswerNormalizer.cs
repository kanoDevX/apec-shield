using System.Globalization;
using System.Text;

namespace ApecShield.Application.Features.Grading;

/// <summary>
/// Normalisation of free-text answers before comparison: trim, Unicode NFC, culture-invariant case
/// folding, whitespace collapsed to single spaces, optional removal of diacritics (then also Ё → Е),
/// punctuation and Ё/Е folding. Kazakh letters (Ә, Ғ, Қ, Ң, Ө, Ұ, Ү, Һ, І) are distinct base letters
/// and are kept as they are.
/// </summary>
public static class AnswerNormalizer
{
    public static string Normalize(string? value, bool caseSensitive, bool ignoreDiacritics) =>
        Normalize(value, new TextMatchOptions(caseSensitive, ignoreDiacritics));

    public static string Normalize(string? value, TextMatchOptions options)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var text = value.Normalize(NormalizationForm.FormC);
        if (options.IgnoreDiacritics)
        {
            text = RemoveDiacritics(text);
        }

        if (options.TreatYoAsYe)
        {
            text = text.Replace('ё', 'е').Replace('Ё', 'Е');
        }

        if (options.IgnorePunctuation)
        {
            text = RemovePunctuation(text);
        }

        if (!options.CaseSensitive)
        {
            text = text.ToLowerInvariant();
        }

        return CollapseWhitespace(text);
    }

    /// <summary>Drops punctuation; dashes become spaces so "well-known" equals "well known".</summary>
    private static string RemovePunctuation(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.DashPunctuation)
            {
                builder.Append(' ');
            }
            else if (!char.IsPunctuation(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static string RemoveDiacritics(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string CollapseWhitespace(string text)
    {
        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        return builder.ToString();
    }
}
