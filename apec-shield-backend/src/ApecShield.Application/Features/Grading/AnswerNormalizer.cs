using System.Globalization;
using System.Text;

namespace ApecShield.Application.Features.Grading;

/// <summary>
/// Normalisation of free-text answers before comparison: trim, Unicode NFC, culture-invariant case
/// folding, whitespace collapsed to single spaces, optional removal of diacritics (then also Ё → Е).
/// Kazakh letters (Ә, Ғ, Қ, Ң, Ө, Ұ, Ү, Һ, І) are distinct base letters and are kept as they are.
/// </summary>
public static class AnswerNormalizer
{
    public static string Normalize(string? value, bool caseSensitive, bool ignoreDiacritics)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var text = value.Normalize(NormalizationForm.FormC);
        if (ignoreDiacritics)
        {
            text = RemoveDiacritics(text);
        }

        if (!caseSensitive)
        {
            text = text.ToLowerInvariant();
        }

        return CollapseWhitespace(text);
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
