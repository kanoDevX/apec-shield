using System.Text;

namespace ApecShield.Infrastructure.Interop.Gift;

/// <summary>
/// GIFT lexical rules: <c>\~ \= \# \{ \} \: \\</c> escapes, <c>\n</c> for a line break, blocks separated by blank
/// lines, <c>//</c> comment lines. APEC Shield keeps metadata in comment extensions such as <c>// [tag:x] [points:2]</c>,
/// which other GIFT readers ignore.
/// </summary>
internal static class GiftSyntax
{
    private const string Specials = "~=#{}:\\";

    public static string Escape(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length + 8);
        foreach (var c in value.Replace("\r\n", "\n", StringComparison.Ordinal))
        {
            if (c == '\n')
            {
                builder.Append("\\n");
                continue;
            }

            if (Specials.Contains(c, StringComparison.Ordinal))
            {
                builder.Append('\\');
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    public static string Unescape(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length);
        var i = 0;
        while (i < value.Length)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                builder.Append(value[i + 1] == 'n' ? '\n' : value[i + 1]);
                i += 2;
                continue;
            }

            builder.Append(value[i]);
            i++;
        }

        return builder.ToString();
    }

    /// <summary>Index of <paramref name="token"/> not preceded by an escaping backslash, or -1.</summary>
    public static int IndexOfUnescaped(string value, string token, int start = 0)
    {
        ArgumentNullException.ThrowIfNull(value);
        var i = start;
        while (i <= value.Length - token.Length)
        {
            if (value[i] == '\\')
            {
                i += 2;
                continue;
            }

            if (string.CompareOrdinal(value, i, token, 0, token.Length) == 0)
            {
                return i;
            }

            i++;
        }

        return -1;
    }

    /// <summary>Splits at unescaped <paramref name="separator"/>; the escapes stay in the parts.</summary>
    public static List<string> SplitUnescaped(string value, string separator)
    {
        var parts = new List<string>();
        var start = 0;
        var index = IndexOfUnescaped(value, separator);
        while (index >= 0)
        {
            parts.Add(value[start..index]);
            start = index + separator.Length;
            index = IndexOfUnescaped(value, separator, start);
        }

        parts.Add(value[start..]);
        return parts;
    }

    /// <summary>Question blocks: lines separated by blank lines outside braces. Comment lines are returned separately.</summary>
    public static List<(string Body, List<string> Comments)> Blocks(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var blocks = new List<(string, List<string>)>();
        var body = new StringBuilder();
        var comments = new List<string>();
        var depth = 0;
        foreach (var line in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            var trimmed = line.Trim();
            if (depth == 0 && trimmed.Length == 0)
            {
                Flush(blocks, body, ref comments);
                continue;
            }

            if (trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                comments.Add(trimmed[2..]);
                continue;
            }

            body.Append(line).Append('\n');
            depth = Math.Max(0, depth + Depth(line));
        }

        Flush(blocks, body, ref comments);
        return blocks;
    }

    /// <summary><c>[key:value]</c> and <c>[key]</c> items of comment lines; repeated keys keep every value.</summary>
    public static List<(string Key, string Value)> Extensions(IEnumerable<string> comments)
    {
        var result = new List<(string, string)>();
        foreach (var comment in comments)
        {
            var index = comment.IndexOf('[', StringComparison.Ordinal);
            while (index >= 0)
            {
                var end = comment.IndexOf(']', index + 1);
                if (end < 0)
                {
                    break;
                }

                var item = comment[(index + 1)..end];
                var colon = item.IndexOf(':', StringComparison.Ordinal);
                result.Add(colon < 0
                    ? (item.Trim().ToLowerInvariant(), string.Empty)
                    : (item[..colon].Trim().ToLowerInvariant(), item[(colon + 1)..].Trim()));
                index = comment.IndexOf('[', end + 1);
            }
        }

        return result;
    }

    private static void Flush(List<(string, List<string>)> blocks, StringBuilder body, ref List<string> comments)
    {
        if (body.ToString().Trim().Length > 0)
        {
            blocks.Add((body.ToString().Trim(), comments));
            comments = [];
        }

        body.Clear();
    }

    private static int Depth(string line)
    {
        var depth = 0;
        var i = 0;
        while (i < line.Length)
        {
            if (line[i] == '\\')
            {
                i += 2;
                continue;
            }

            depth += line[i] switch { '{' => 1, '}' => -1, _ => 0 };
            i++;
        }

        return depth;
    }
}
