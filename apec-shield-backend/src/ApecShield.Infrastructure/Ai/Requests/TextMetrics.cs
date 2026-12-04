using System.Net;
using System.Text;

namespace ApecShield.Infrastructure.Ai.Requests;

/// <summary>Size of a stored (sanitized HTML) question text without sending the text itself.</summary>
internal static class TextMetrics
{
    public static int WordCount(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        var text = new StringBuilder(html.Length);
        var inTag = false;
        foreach (var c in html)
        {
            if (c == '<')
            {
                inTag = true;
                text.Append(' ');
            }
            else if (c == '>')
            {
                inTag = false;
            }
            else if (!inTag)
            {
                text.Append(c);
            }
        }

        return WebUtility.HtmlDecode(text.ToString())
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Count(w => w.Any(char.IsLetterOrDigit));
    }
}
