using System.Net;
using System.Text.Json;
using ApecShield.Domain.Common;

namespace ApecShield.Infrastructure.Notifications.Email;

/// <summary>
/// Plain-text and HTML e-mails per event type and language, from the embedded <c>Email.templates.json</c>. The text only
/// says what happened and links to the platform: no names, scores, answers or other personal data. Non-essential mails get
/// <c>List-Unsubscribe</c> and <c>List-Unsubscribe-Post</c> headers (RFC 8058) and a visible unsubscribe link; transactional
/// mails (account, data requests) are marked as such and only link to the notification settings.
/// </summary>
internal static class EmailTemplates
{
    public const string ListUnsubscribe = "List-Unsubscribe";
    public const string ListUnsubscribePost = "List-Unsubscribe-Post";
    public const string CategoryHeader = "X-APEC-Email-Category";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<Dictionary<string, Dictionary<string, Template>>> All = new(Load);

    /// <summary>Service messages about the account itself; they cannot be unsubscribed from.</summary>
    public static bool IsTransactional(string type) =>
        type is Application.Common.Notifications.NotificationTypes.AccountCreated
            or Application.Common.Notifications.NotificationTypes.DataRequestCompleted;

    public static EmailMessage Render(string type, ContentLanguage language, string to, string college, string platformUrl,
        EmailFooter footer)
    {
        ArgumentNullException.ThrowIfNull(footer);
        var templates = All.Value;
        var code = language switch
        {
            ContentLanguage.Ru => "ru",
            ContentLanguage.Kk => "kk",
            _ => "en",
        };
        var set = templates.GetValueOrDefault(code) ?? templates["en"];
        var template = set.GetValueOrDefault(type) ?? templates["en"].GetValueOrDefault(type) ?? set["_default"];
        var transactional = IsTransactional(type);
        var note = set[transactional ? "_transactional" : "_footer"].Body;
        var manage = set["_manage"].Body;
        var unsubscribe = set["_unsubscribe"].Body;
        var subject = $"{college}: {template.Subject}";

        var textLinks = $"{manage}: {footer.ManageUrl}";
        var htmlLinks = $"""<a href="{Attr(footer.ManageUrl)}">{Enc(manage)}</a>""";
        var headers = new Dictionary<string, string>(StringComparer.Ordinal) { [CategoryHeader] = transactional ? "transactional" : "notification" };
        if (!transactional && footer.UnsubscribeUrl is { } url)
        {
            textLinks += $"\n{unsubscribe}: {url}";
            htmlLinks += $""" · <a href="{Attr(url)}">{Enc(unsubscribe)}</a>""";
            headers[ListUnsubscribe] = footer.UnsubscribeMailto is { } mailto ? $"<{url}>, <{mailto}>" : $"<{url}>";
            headers[ListUnsubscribePost] = "List-Unsubscribe=One-Click";
        }

        var text = $"{template.Body}\n\n{platformUrl}\n\n-- \n{note}\n{textLinks}\n{footer.BusinessDetails}";
        var html = $"""
            <!DOCTYPE html><html><body style="font-family:Arial,sans-serif;font-size:14px;color:#222">
            <p>{Enc(template.Body)}</p>
            <p><a href="{Attr(platformUrl)}">{Enc(platformUrl)}</a></p>
            <hr><p style="font-size:12px;color:#555">{Enc(note)}<br>{htmlLinks}</p>
            <p style="font-size:12px;color:#555">{Enc(footer.BusinessDetails)}</p>
            </body></html>
            """;
        return new EmailMessage(to, subject, text, html, headers);
    }

    private static string Enc(string value) => WebUtility.HtmlEncode(value);

    private static string Attr(string value) => WebUtility.HtmlEncode(value);

    private static Dictionary<string, Dictionary<string, Template>> Load()
    {
        using var stream = typeof(EmailTemplates).Assembly.GetManifestResourceStream("Email.templates.json")
            ?? throw new InvalidOperationException("Embedded e-mail templates are missing.");
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Template>>>(stream, Json)
               ?? throw new InvalidOperationException("Embedded e-mail templates are empty.");
    }

    private sealed record Template(string Subject, string Body);
}
