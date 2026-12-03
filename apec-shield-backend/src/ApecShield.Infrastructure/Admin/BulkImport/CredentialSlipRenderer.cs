using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;

namespace ApecShield.Infrastructure.Admin.BulkImport;

/// <summary>Printable HTML credential slips (one cut-out card per student) in English, Russian or Kazakh.</summary>
internal static class CredentialSlipRenderer
{
    public sealed record Entry(string FullName, string? GroupName, string UserName, string TemporaryPassword);

    private static readonly Dictionary<string, (string Title, string Login, string Password, string Url, string Note)> Texts =
        new(StringComparer.Ordinal)
        {
            ["en"] = ("APEC Shield — sign-in details", "Login", "Temporary password", "Address",
                "Change the password at first sign-in. Do not share this slip."),
            ["ru"] = ("APEC Shield — данные для входа", "Логин", "Временный пароль", "Адрес",
                "Смените пароль при первом входе. Никому не передавайте этот листок."),
            ["kk"] = ("APEC Shield — кіру деректері", "Логин", "Уақытша құпиясөз", "Мекенжай",
                "Алғаш кіргенде құпиясөзді өзгертіңіз. Бұл парақты ешкімге бермеңіз."),
        };

    public static byte[] Render(IReadOnlyList<Entry> entries, string language, string platformUrl, string collegeName)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var t = Texts.GetValueOrDefault(language, Texts["en"]);
        var html = HtmlEncoder.Default;
        var sb = new StringBuilder(entries.Count * 600 + 1500);
        sb.Append("<!DOCTYPE html><html lang=\"").Append(html.Encode(language)).Append("\"><head><meta charset=\"utf-8\">")
          .Append("<meta name=\"robots\" content=\"noindex\"><title>").Append(html.Encode(t.Title)).Append("</title><style>")
          .Append("body{font-family:Arial,Helvetica,sans-serif;margin:16px;color:#111}")
          .Append(".card{border:1px dashed #555;padding:12px 16px;margin:0 0 12px;break-inside:avoid;page-break-inside:avoid}")
          .Append("h1{font-size:16px;margin:0 0 4px}.meta{font-size:12px;color:#333;margin:0 0 8px}")
          .Append("dl{display:grid;grid-template-columns:max-content 1fr;gap:4px 12px;margin:0}dt{font-weight:bold}")
          .Append("dd{margin:0;font-family:Consolas,monospace;font-size:15px}.note{font-size:11px;margin-top:8px}")
          .Append("</style></head><body>");

        foreach (var e in entries)
        {
            sb.Append("<section class=\"card\"><h1>").Append(html.Encode(e.FullName)).Append("</h1><p class=\"meta\">")
              .Append(html.Encode(collegeName));
            if (!string.IsNullOrEmpty(e.GroupName))
            {
                sb.Append(" · ").Append(html.Encode(e.GroupName));
            }

            sb.Append("</p><dl><dt>").Append(html.Encode(t.Url)).Append("</dt><dd>").Append(html.Encode(platformUrl))
              .Append("</dd><dt>").Append(html.Encode(t.Login)).Append("</dt><dd>").Append(html.Encode(e.UserName))
              .Append("</dd><dt>").Append(html.Encode(t.Password)).Append("</dt><dd>").Append(html.Encode(e.TemporaryPassword))
              .Append("</dd></dl><p class=\"note\">").Append(html.Encode(t.Note)).Append("</p></section>");
        }

        sb.Append("<p class=\"note\">").Append(entries.Count.ToString(CultureInfo.InvariantCulture)).Append("</p></body></html>");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
