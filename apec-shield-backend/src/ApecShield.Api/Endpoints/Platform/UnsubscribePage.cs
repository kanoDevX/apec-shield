using System.Net;

namespace ApecShield.Api.Endpoints.Platform;

/// <summary>
/// Minimal HTML pages for the unsubscribe link (no scripts, no external resources). The confirmation form posts back to
/// the same address with the token in the query string.
/// </summary>
internal static class UnsubscribePage
{
    public static IResult Confirm(string? token, bool valid) => !valid
        ? Invalid()
        : Page(StatusCodes.Status200OK, "Unsubscribe", $"""
            <p>Stop receiving this kind of e-mail from APEC Shield? / Отписаться от этих писем? / Бұл хаттардан бас тарту керек пе?</p>
            <form method="post" action="?t={WebUtility.UrlEncode(token)}">
              <button type="submit">Unsubscribe / Отписаться / Бас тарту</button>
            </form>
            <p>You can turn e-mails back on in your notification settings.</p>
            """);

    public static IResult Done() => Page(StatusCodes.Status200OK, "Unsubscribed",
        "<p>You will no longer receive these e-mails. / Вы отписаны. / Сіз жазылымнан шықтыңыз.</p>");

    public static IResult Invalid() => Page(StatusCodes.Status400BadRequest, "Link not valid",
        "<p>This link is not valid or has expired. Change your e-mail settings after signing in. / Ссылка недействительна или устарела. / Сілтеме жарамсыз немесе мерзімі өтті.</p>");

    private static IResult Page(int status, string title, string body) => Microsoft.AspNetCore.Http.Results.Content($"""
        <!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="robots" content="noindex">
        <title>{title}</title></head><body style="font-family:Arial,sans-serif;max-width:40rem;margin:2rem auto">
        <h1>{title}</h1>{body}</body></html>
        """, "text/html; charset=utf-8", System.Text.Encoding.UTF8, status);
}
