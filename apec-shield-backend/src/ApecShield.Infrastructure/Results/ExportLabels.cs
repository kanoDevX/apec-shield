using ApecShield.Application.Common;

namespace ApecShield.Infrastructure.Results;

/// <summary>Localised sheet names and column headers of the results export (en / ru / kk).</summary>
internal sealed record ExportLabels(
    string ResultsSheet,
    string QuestionsSheet,
    string ViolationsSheet,
    IReadOnlyList<string> Results,
    IReadOnlyList<string> Questions,
    IReadOnlyList<string> Violations,
    string Yes,
    string No)
{
    private static readonly ExportLabels English = new(
        "Results", "Questions", "Violations",
        ["Full name", "Username", "Attempt", "Status", "Started (UTC)", "Ended (UTC)", "Duration (min)", "Score", "Max score",
            "Percent", "Passed", "Violations", "Warnings", "Flagged", "Restores", "Risk", "Adjustment"],
        ["#", "Question", "Type", "Max points", "Served", "Answered", "Difficulty (p)", "Discrimination (D)", "Point-biserial",
            "Avg time (s)", "Most common wrong answer", "Review"],
        ["Full name", "Username", "Attempt", "Time (UTC)", "Type", "Action", "Duration (ms)"],
        "Yes", "No");

    private static readonly ExportLabels Russian = new(
        "Результаты", "Вопросы", "Нарушения",
        ["ФИО", "Логин", "Попытка", "Статус", "Начало (UTC)", "Окончание (UTC)", "Длительность (мин)", "Баллы", "Макс. баллы",
            "Процент", "Сдал", "Нарушения", "Предупреждения", "Отмечено", "Восстановления", "Риск", "Поправка"],
        ["№", "Вопрос", "Тип", "Макс. баллы", "Выдан", "Отвечен", "Трудность (p)", "Дискриминация (D)", "Точечно-бисериальная",
            "Ср. время (с)", "Частый неверный ответ", "Проверить"],
        ["ФИО", "Логин", "Попытка", "Время (UTC)", "Тип", "Действие", "Длительность (мс)"],
        "Да", "Нет");

    private static readonly ExportLabels Kazakh = new(
        "Нәтижелер", "Сұрақтар", "Бұзушылықтар",
        ["Аты-жөні", "Логин", "Әрекет", "Күйі", "Басталуы (UTC)", "Аяқталуы (UTC)", "Ұзақтығы (мин)", "Балл", "Макс. балл",
            "Пайыз", "Өтті", "Бұзушылықтар", "Ескертулер", "Белгіленген", "Қалпына келтірулер", "Тәуекел", "Түзету"],
        ["№", "Сұрақ", "Түрі", "Макс. балл", "Берілді", "Жауап берілді", "Қиындық (p)", "Дискриминация (D)", "Нүктелік-бисериалды",
            "Орт. уақыт (с)", "Жиі қате жауап", "Тексеру"],
        ["Аты-жөні", "Логин", "Әрекет", "Уақыты (UTC)", "Түрі", "Әрекет түрі", "Ұзақтығы (мс)"],
        "Иә", "Жоқ");

    public static ExportLabels For(string? language) => language switch
    {
        LanguageCodes.Russian => Russian,
        LanguageCodes.Kazakh => Kazakh,
        _ => English,
    };

    public string YesNo(bool? value) => value switch
    {
        true => Yes,
        false => No,
        null => string.Empty,
    };
}
