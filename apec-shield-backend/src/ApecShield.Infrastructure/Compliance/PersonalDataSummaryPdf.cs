using System.Globalization;
using ApecShield.Infrastructure.Documents.Pdf;
using MigraDoc.DocumentObjectModel;

namespace ApecShield.Infrastructure.Compliance;

/// <summary>The PDF summary of a personal data export: account details and how many records of each kind are held.</summary>
internal static class PersonalDataSummaryPdf
{
    private static readonly Dictionary<string, string[]> Labels = new(StringComparer.Ordinal)
    {
        // title, account, name, user name, e-mail, roles, created, categories, groups, modules, attempts, violations,
        // appeals, consents, notifications, activity, exported
        ["en"] = ["Personal data summary", "Account", "Full name", "User name", "E-mail", "Roles", "Account created",
            "Records held", "Groups", "Modules", "Test attempts", "Anti-cheat events", "Appeals", "Privacy consents",
            "Notifications", "Own actions in the audit log", "Exported"],
        ["ru"] = ["Сводка персональных данных", "Учётная запись", "ФИО", "Логин", "Эл. почта", "Роли", "Создана",
            "Хранимые записи", "Группы", "Модули", "Попытки тестов", "События антисписывания", "Апелляции",
            "Согласия на обработку данных", "Уведомления", "Собственные действия в журнале аудита", "Выгружено"],
        ["kk"] = ["Дербес деректер жиынтығы", "Тіркелгі", "Аты-жөні", "Логин", "Эл. пошта", "Рөлдер", "Құрылған",
            "Сақталған жазбалар", "Топтар", "Модульдер", "Тест әрекеттері", "Көшіруге қарсы оқиғалар", "Апелляциялар",
            "Деректерді өңдеуге келісімдер", "Хабарламалар", "Аудит журналындағы өз әрекеттері", "Жүктелген"],
    };

    public static byte[] Render(PersonalData data, string language, DateTimeOffset now)
    {
        var l = Labels.GetValueOrDefault(language) ?? Labels["en"];
        var document = new Document();
        document.Info.Title = l[0];
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = NotoFontResolver.Family;
        normal.Font.Size = 10;
        var section = document.AddSection();
        section.PageSetup = document.DefaultPageSetup.Clone();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.AddParagraph(l[0]).Format.Font.Size = 14;
        PdfLayout.Heading(section, l[1]);
        PdfLayout.Fields(section,
        [
            (l[2], data.Account.FullName), (l[3], data.Account.UserName), (l[4], data.Account.Email),
            (l[5], string.Join(", ", data.Account.Roles)), (l[6], Date(data.Account.CreatedAt)), (l[16], Date(now)),
        ]);
        PdfLayout.Heading(section, l[7]);
        PdfLayout.Fields(section,
        [
            (l[8], Count(data.Groups.Count)), (l[9], Count(data.Modules.Count)), (l[10], Count(data.Attempts.Count)),
            (l[11], Count(data.Violations.Count)), (l[12], Count(data.Appeals.Count)), (l[13], Count(data.Consents.Count)),
            (l[14], Count(data.Notifications.Count)), (l[15], Count(data.Activity.Count)),
        ]);
        return PdfLayout.Render(document);
    }

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Date(DateTimeOffset value) => value.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
}
