using System.Text;
using System.Text.Encodings.Web;

namespace ApecShield.Infrastructure.Admin.BulkImport;

/// <summary>
/// Printable HTML credential slips in English, Russian or Kazakh: A4 sheets of 8 cut-out cards (2 × 4) with
/// dashed cut lines; each sheet ends with a page break.
/// </summary>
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

    public const int CardsPerPage = 8;

    public static byte[] Render(IReadOnlyList<Entry> entries, string language, string platformUrl, string collegeName)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var t = Texts.GetValueOrDefault(language, Texts["en"]);
        var html = HtmlEncoder.Default;
        var sb = new StringBuilder(entries.Count * 600 + 1500);
        sb.Append("<!DOCTYPE html><html lang=\"").Append(html.Encode(language)).Append("\"><head><meta charset=\"utf-8\">")
          .Append("<meta name=\"robots\" content=\"noindex\"><title>").Append(html.Encode(t.Title)).Append("</title><style>")
          .Append("@page{size:A4;margin:10mm}*{box-sizing:border-box}")
          .Append("body{font-family:Arial,Helvetica,sans-serif;margin:0;color:#111}")
          .Append(".sheet{display:grid;grid-template-columns:1fr 1fr;grid-template-rows:repeat(4,68mm);width:190mm;")
          .Append("break-after:page;page-break-after:always}.sheet:last-of-type{break-after:auto;page-break-after:auto}")
          .Append(".card{border:1px dashed #777;padding:5mm 6mm;overflow:hidden;break-inside:avoid}")
          .Append("h1{font-size:14px;margin:0 0 2px}.meta{font-size:11px;color:#333;margin:0 0 3mm}")
          .Append("dl{display:grid;grid-template-columns:max-content 1fr;gap:2px 8px;margin:0;font-size:12px}dt{font-weight:bold}")
          .Append("dd{margin:0;font-family:Consolas,monospace;font-size:13px;word-break:break-all}.note{font-size:10px;margin:3mm 0 0}")
          .Append("</style></head><body>");

        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (i % CardsPerPage == 0)
            {
                sb.Append(i == 0 ? "<div class=\"sheet\">" : "</div><div class=\"sheet\">");
            }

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

        sb.Append(entries.Count > 0 ? "</div>" : string.Empty).Append("</body></html>");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
