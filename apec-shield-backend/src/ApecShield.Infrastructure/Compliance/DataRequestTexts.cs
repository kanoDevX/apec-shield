using System.Globalization;
using ApecShield.Application.Common;
using ApecShield.Domain.Compliance;

namespace ApecShield.Infrastructure.Compliance;

/// <summary>
/// What a data request's state means, in the person's language (spec §14 #20): the deadline while it is open, and for an
/// erasure what had to be kept and why.
/// </summary>
internal static class DataRequestTexts
{
    public static string Explain(DataRequest request, string language, IReadOnlyList<string> kept)
    {
        ArgumentNullException.ThrowIfNull(request);
        var due = request.DueAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var keptList = string.Join(", ", kept.Select(k => Kept(k, language)));
        return (request.Status, request.Kind, language) switch
        {
            (DataRequestStatus.Pending, _, LanguageCodes.Russian) => $"Запрос принят. Колледж ответит до {due}.",
            (DataRequestStatus.Pending, _, LanguageCodes.Kazakh) => $"Сұрау қабылданды. Колледж {due} дейін жауап береді.",
            (DataRequestStatus.Pending, _, _) => $"Your request was received. The college will answer by {due}.",
            (DataRequestStatus.Rejected, _, LanguageCodes.Russian) => $"Запрос отклонён: {request.Note}",
            (DataRequestStatus.Rejected, _, LanguageCodes.Kazakh) => $"Сұрау қабылданбады: {request.Note}",
            (DataRequestStatus.Rejected, _, _) => $"Your request was rejected: {request.Note}",
            (_, DataRequestKind.Export, LanguageCodes.Russian) =>
                "Копия ваших данных готова. Ссылку для однократного скачивания (действует 24 часа) выдаёт администратор.",
            (_, DataRequestKind.Export, LanguageCodes.Kazakh) =>
                "Деректеріңіздің көшірмесі дайын. Бір реттік жүктеу сілтемесін (24 сағат жарамды) әкімші береді.",
            (_, DataRequestKind.Export, _) =>
                "The copy of your data is ready. The administrator gives you the one-time download link (valid for 24 hours).",
            (DataRequestStatus.Restricted, _, LanguageCodes.Russian) =>
                $"Ваши ФИО, логин, почта и другие персональные данные удалены или обезличены. Официальные записи, которые колледж обязан хранить ({keptList}), сохранены и связаны с обезличенной учётной записью.",
            (DataRequestStatus.Restricted, _, LanguageCodes.Kazakh) =>
                $"Аты-жөніңіз, логиніңіз, поштаңыз және басқа дербес деректеріңіз жойылды немесе иесіздендірілді. Колледж сақтауға міндетті ресми жазбалар ({keptList}) иесіздендірілген тіркелгімен байланысты сақталды.",
            (DataRequestStatus.Restricted, _, _) =>
                $"Your name, user name, e-mail and other personal data were deleted or anonymised. Official records the college must keep ({keptList}) remain, linked to an anonymised account.",
            (_, _, LanguageCodes.Russian) => "Ваша учётная запись обезличена, персональные данные удалены.",
            (_, _, LanguageCodes.Kazakh) => "Тіркелгіңіз иесіздендірілді, дербес деректеріңіз жойылды.",
            _ => "Your account was anonymised and your personal data deleted.",
        };
    }

    /// <summary>The kept-record names stored in the request's note (<c>Kept (...): attempts, appeals</c>).</summary>
    public static IReadOnlyList<string> KeptFrom(string? note)
    {
        var colon = note?.IndexOf("):", StringComparison.Ordinal) ?? -1;
        return colon < 0
            ? []
            : note![(colon + 2)..].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Adds working days (Monday–Friday). Public holidays are not known to the platform.</summary>
    public static DateTimeOffset AddWorkingDays(DateTimeOffset start, int days)
    {
        var result = start;
        var added = 0;
        while (added < days)
        {
            result = result.AddDays(1);
            if (result.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                added++;
            }
        }

        return result;
    }

    private static string Kept(string record, string language) => (record, language) switch
    {
        ("attempts", LanguageCodes.Russian) => "попытки и оценки",
        ("appeals", LanguageCodes.Russian) => "апелляции",
        ("documents", LanguageCodes.Russian) => "выданные документы",
        ("modules", LanguageCodes.Russian) => "модули преподавателя",
        ("attempts", LanguageCodes.Kazakh) => "әрекеттер мен бағалар",
        ("appeals", LanguageCodes.Kazakh) => "апелляциялар",
        ("documents", LanguageCodes.Kazakh) => "берілген құжаттар",
        ("modules", LanguageCodes.Kazakh) => "оқытушы модульдері",
        ("attempts", _) => "attempts and grades",
        ("documents", _) => "issued documents",
        ("modules", _) => "teacher's modules",
        _ => record,
    };
}
