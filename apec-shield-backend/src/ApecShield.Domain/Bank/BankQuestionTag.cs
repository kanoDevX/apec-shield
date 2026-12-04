using System.Text;
using ApecShield.Domain.Common;

namespace ApecShield.Domain.Bank;

/// <summary>A lower-case label of a bank question (at most <see cref="DomainLimits.MaxTagsPerQuestion"/> per question).</summary>
public sealed class BankQuestionTag
{
    private BankQuestionTag()
    {
        Value = string.Empty;
    }

    internal BankQuestionTag(string value)
    {
        Value = value;
    }

    public Guid BankQuestionId { get; private set; }

    public string Value { get; private set; }

    /// <summary>
    /// Trims, lower-cases and collapses inner whitespace. Letters, digits, space, <c>-</c>, <c>_</c> and <c>.</c>
    /// are allowed; anything else is a validation error.
    /// </summary>
    public static string Normalize(string? tag)
    {
        var trimmed = Guard.NotBlank(tag, "BANK_TAG_INVALID", DomainLimits.Tag);
        var builder = new StringBuilder(trimmed.Length);
        var previousSpace = false;
        foreach (var c in trimmed.ToLowerInvariant())
        {
            if (char.IsWhiteSpace(c))
            {
                if (!previousSpace)
                {
                    builder.Append(' ');
                }

                previousSpace = true;
                continue;
            }

            Guard.That(char.IsLetterOrDigit(c) || c is '-' or '_' or '.', "BANK_TAG_INVALID",
                "Tags contain letters, digits, spaces, '-', '_' and '.' only.");
            builder.Append(c);
            previousSpace = false;
        }

        return builder.ToString();
    }

    /// <summary>Normalises, removes duplicates and enforces the per-question limit.</summary>
    public static IReadOnlyList<string> NormalizeAll(IEnumerable<string>? tags)
    {
        var normalized = (tags ?? []).Select(Normalize).Distinct(StringComparer.Ordinal).ToList();
        Guard.That(normalized.Count <= DomainLimits.MaxTagsPerQuestion, "BANK_TOO_MANY_TAGS",
            $"A question has at most {DomainLimits.MaxTagsPerQuestion} tags.");
        return normalized;
    }
}
