namespace ApecShield.Application.Common.Text;

/// <summary>
/// Allow-list HTML sanitizer for question content (spec §10 #05). The output is what gets stored;
/// rendering never trusts stored HTML beyond this subset.
/// </summary>
public interface IRichTextSanitizer
{
    /// <summary>Keeps the formatting subset (p, b, i, lists, tables, code, math spans); removes everything else.</summary>
    string Sanitize(string html);

    /// <summary>Removes all markup (option texts of matching/ordering, accepted answers).</summary>
    string ToPlainText(string html);
}
