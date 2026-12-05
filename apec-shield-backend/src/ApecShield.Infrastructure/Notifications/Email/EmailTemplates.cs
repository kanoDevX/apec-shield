using System.Net;
using System.Text.Json;
using ApecShield.Domain.Common;

namespace ApecShield.Infrastructure.Notifications.Email;

/// <summary>
/// Plain-text and HTML e-mails per event type and language, from the embedded <c>Email.templates.json</c>. The text only
/// says what happened and links to the platform: no names, scores, answers or other personal data.
/// </summary>
internal static class EmailTemplates
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<Dictionary<string, Dictionary<string, Template>>> All = new(Load);

    public static EmailMessage Render(string type, ContentLanguage language, string to, string college, string platformUrl)
    {
        var templates = All.Value;
        var code = language switch
        {
            ContentLanguage.Ru => "ru",
            ContentLanguage.Kk => "kk",
            _ => "en",
        };
        var set = templates.GetValueOrDefault(code) ?? templates["en"];
        var template = set.GetValueOrDefault(type) ?? templates["en"].GetValueOrDefault(type) ?? set["_default"];
        var footer = set["_footer"].Body;
        var subject = $"{college}: {template.Subject}";
        var text = $"{template.Body}\n\n{platformUrl}\n\n-- \n{footer}";
        var html = $"""
            <!DOCTYPE html><html><body style="font-family:Arial,sans-serif;font-size:14px;color:#222">
            <p>{WebUtility.HtmlEncode(template.Body)}</p>
            <p><a href="{WebUtility.HtmlEncode(platformUrl)}">{WebUtility.HtmlEncode(platformUrl)}</a></p>
            <hr><p style="font-size:12px;color:#666">{WebUtility.HtmlEncode(footer)}</p>
            </body></html>
            """;
        return new EmailMessage(to, subject, text, html);
    }

    private static Dictionary<string, Dictionary<string, Template>> Load()
    {
        using var stream = typeof(EmailTemplates).Assembly.GetManifestResourceStream("Email.templates.json")
            ?? throw new InvalidOperationException("Embedded e-mail templates are missing.");
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Template>>>(stream, Json)
               ?? throw new InvalidOperationException("Embedded e-mail templates are empty.");
    }

    private sealed record Template(string Subject, string Body);
}
