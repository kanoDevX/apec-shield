using ApecShield.Application.Common.Text;

namespace ApecShield.Infrastructure.Ai.Results;

/// <summary>
/// AI summaries are untrusted text: HtmlSanitizer/AngleSharp strips all markup (scripts and styles with their content),
/// then control characters are removed and the result is cut to <see cref="AiResultParser.MaxSummaryLength"/>.
/// </summary>
internal sealed class AiTextSanitizer(IRichTextSanitizer sanitizer) : IAiTextSanitizer
{
    private const int MaxInputLength = 20_000;

    public string? Plain(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxInputLength)
        {
            return null;
        }

        var plain = sanitizer.ToPlainText(text);
        var result = new string(plain.Where(c => c == '\n' || !char.IsControl(c)).ToArray()).Trim();
        if (result.Length > AiResultParser.MaxSummaryLength)
        {
            result = result[..AiResultParser.MaxSummaryLength].TrimEnd();
        }

        return result.Length == 0 ? null : result;
    }
}
