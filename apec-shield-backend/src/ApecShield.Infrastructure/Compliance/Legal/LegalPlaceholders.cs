using System.Globalization;
using System.Text;
using ApecShield.Application.Common.Options;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Settings;

namespace ApecShield.Infrastructure.Compliance.Legal;

/// <summary>
/// Values of the placeholders in legal texts: the college's business details and retention periods from the settings, the
/// cookie table from <see cref="CookieRegistry"/> and the academic-integrity rules from the anti-cheat defaults — so the
/// texts never drift from what the platform does.
/// </summary>
internal static class LegalPlaceholders
{
    public static async Task<IReadOnlyDictionary<string, string>> ValuesAsync(ISystemSettings settings, CollegeOptions college,
        string language, CancellationToken cancellationToken)
    {
        async Task<string> Get(string key) => Escape(await settings.GetAsync(key, cancellationToken));
        var dpoName = await Get(SettingKeys.CollegeDpoName);
        var dpoEmail = await Get(SettingKeys.CollegeDpoEmail);
        var dpoContact = string.Join(", ", new[] { dpoName, dpoEmail }.Where(v => v.Length > 0));
        if (dpoContact.Length == 0)
        {
            dpoContact = await Get(SettingKeys.CollegeDataProtectionContact);
        }

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["College.Name"] = Escape(await settings.CollegeNameAsync(college, cancellationToken)),
            ["College.ShortName"] = await Get(SettingKeys.CollegeShortName),
            ["College.LegalName"] = await Get(SettingKeys.CollegeLegalName),
            ["College.Address"] = await Get(SettingKeys.CollegeAddress),
            ["College.Bin"] = await Get(SettingKeys.CollegeBin),
            ["College.Email"] = await Get(SettingKeys.CollegeContactEmail),
            ["College.Phone"] = await Get(SettingKeys.CollegeContactPhone),
            ["College.DpoName"] = dpoName,
            ["College.DpoEmail"] = dpoEmail,
            ["College.DpoContact"] = dpoContact,
            ["College.SupportEmail"] = await Get(SettingKeys.CollegeSupportEmail),
            ["Retention.ExamEvidenceYears"] = await Get(SettingKeys.RetentionExamEvidenceYears),
            ["Retention.NotificationDays"] = await Get(SettingKeys.RetentionNotificationDays),
            ["Retention.DeactivatedAccountYears"] = await Get(SettingKeys.RetentionDeactivatedAccountYears),
            ["Privacy.DataRequestDueWorkingDays"] = await Get(SettingKeys.DataRequestDueWorkingDays),
            ["CookieTable"] = CookieTable(language),
            ["AcademicIntegrityRules"] = IntegrityRules(language),
        };
    }

    /// <summary>Setting values go into Markdown: characters that would start markup are escaped.</summary>
    internal static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value.Where(c => !char.IsControl(c)))
        {
            if (c is '\\' or '`' or '*' or '_' or '[' or ']' or '<' or '>' or '#' or '|' or '!' or '{' or '}')
            {
                builder.Append('\\');
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    private static string CookieTable(string language)
    {
        var (name, purpose, lifetime, kind, necessary, storage) = language switch
        {
            "ru" => ("Название", "Назначение", "Срок", "Тип", "строго необходимый", "хранится только в браузере"),
            "kk" => ("Атауы", "Мақсаты", "Мерзімі", "Түрі", "қатаң қажет", "тек браузерде сақталады"),
            _ => ("Name", "Purpose", "Lifetime", "Type", "strictly necessary", "kept only in the browser"),
        };
        var table = new StringBuilder();
        table.Append(CultureInfo.InvariantCulture, $"| {name} | {purpose} | {lifetime} | {kind} |\n|---|---|---|---|\n");
        foreach (var cookie in CookieRegistry.Cookies)
        {
            table.Append(CultureInfo.InvariantCulture, $"| `{cookie.Name}` | {cookie.Purpose} | {cookie.Lifetime} | {necessary} |\n");
        }

        foreach (var entry in CookieRegistry.BrowserStorage)
        {
            table.Append(CultureInfo.InvariantCulture, $"| `{entry.Key}` (localStorage) | {entry.Purpose} | {entry.Lifetime} | {storage} |\n");
        }

        return table.ToString();
    }

    /// <summary>Rules generated from the anti-cheat defaults of each test kind (exam, quiz, practice).</summary>
    private static string IntegrityRules(string language)
    {
        var exam = TestKindPreset.For(TestKind.Exam).AntiCheat;
        var quiz = TestKindPreset.For(TestKind.Quiz).AntiCheat;
        var seconds = (exam.BlurToleranceMs / 1000m).ToString("0.#", CultureInfo.InvariantCulture);
        var heartbeat = exam.HeartbeatTimeoutSeconds.ToString(CultureInfo.InvariantCulture);
        var warnings = quiz.MaxWarnings.ToString(CultureInfo.InvariantCulture);
        return language switch
        {
            "ru" => $"""
                - Экзамены проходят в полноэкранном режиме{(exam.BlockClipboard ? "; копирование и вставка отключены" : string.Empty)}.
                - Уход со страницы теста (другая вкладка или окно, выход из полноэкранного режима) дольше {seconds} с фиксируется как нарушение.
                - На экзамене по умолчанию первое нарушение завершает попытку; на контрольном опросе по умолчанию допускается предупреждений: {warnings}. Преподаватель может изменить эти настройки для своего теста, и правила показываются перед началом.
                - Если страница экзамена не отвечает дольше {heartbeat} с (например, пропало соединение), это фиксируется.
                - Нарушение — это запись о событии, а не доказательство списывания. Преподаватель рассматривает каждый случай и может восстановить доступ; решение можно обжаловать через апелляцию.
                """,
            "kk" => $"""
                - Емтихандар толық экран режимінде өтеді{(exam.BlockClipboard ? "; көшіру және қою өшірілген" : string.Empty)}.
                - Тест бетінен {seconds} секундтан ұзақ кету (басқа қойынды немесе терезе, толық экраннан шығу) бұзушылық ретінде тіркеледі.
                - Емтиханда әдепкі бойынша бірінші бұзушылық әрекетті аяқтайды; бақылау сауалнамасында әдепкі бойынша рұқсат етілген ескертулер саны: {warnings}. Оқытушы өз тестінің баптауларын өзгерте алады, ережелер басталар алдында көрсетіледі.
                - Емтихан беті {heartbeat} секундтан ұзақ жауап бермесе (мысалы, байланыс үзілсе), бұл тіркеледі.
                - Бұзушылық — көшірудің дәлелі емес, оқиға туралы жазба. Оқытушы әр жағдайды қарайды және қолжетімділікті қалпына келтіре алады; шешімге апелляция беруге болады.
                """,
            _ => $"""
                - Exams run in full screen{(exam.BlockClipboard ? "; copy and paste are turned off" : string.Empty)}.
                - Leaving the test page (another tab or window, leaving full screen) for longer than {seconds} s is recorded as a violation.
                - By default the first violation ends an exam attempt; a quiz allows {warnings} warning(s) by default. Teachers may change these settings for their test, and the rules are shown before the test starts.
                - If the exam page stops responding for longer than {heartbeat} s (for example, the connection is lost), this is recorded.
                - A violation is a record of an event, not proof of cheating. The teacher reviews every case and can restore access; you can appeal a decision.
                """,
        };
    }
}
