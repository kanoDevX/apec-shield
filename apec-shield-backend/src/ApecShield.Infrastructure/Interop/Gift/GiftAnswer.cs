using System.Globalization;

namespace ApecShield.Infrastructure.Interop.Gift;

/// <summary>One <c>=answer</c> or <c>~answer</c> of a GIFT answer block (still escaped), with its weight in percent.</summary>
internal sealed record GiftAnswer(bool IsEquals, decimal Weight, string Raw, bool HadFeedback)
{
    /// <summary>Splits a block like <c>=a#fb ~%50%b</c> at unescaped <c>=</c>/<c>~</c>.</summary>
    public static List<GiftAnswer> Tokenize(string block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var answers = new List<GiftAnswer>();
        var start = -1;
        var i = 0;
        while (i < block.Length)
        {
            if (block[i] == '\\')
            {
                i += 2;
                continue;
            }

            // "->" in matching pairs is not an answer start; '=' always is.
            if (block[i] is '=' or '~')
            {
                if (start >= 0)
                {
                    answers.Add(Create(block[start..i]));
                }

                start = i;
            }

            i++;
        }

        if (start >= 0)
        {
            answers.Add(Create(block[start..]));
        }

        return answers;
    }

    private static GiftAnswer Create(string token)
    {
        var isEquals = token[0] == '=';
        var body = token[1..];
        decimal weight = isEquals ? 100 : 0;
        if (body.StartsWith('%') && body.IndexOf('%', 1) is var end and > 0
            && decimal.TryParse(body[1..end], NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            weight = parsed;
            body = body[(end + 1)..];
        }

        var feedback = GiftSyntax.IndexOfUnescaped(body, "#");
        var hadFeedback = feedback >= 0 && body[(feedback + 1)..].Trim().Length > 0;
        return new GiftAnswer(isEquals, weight, (feedback >= 0 ? body[..feedback] : body).Trim(), hadFeedback);
    }
}
