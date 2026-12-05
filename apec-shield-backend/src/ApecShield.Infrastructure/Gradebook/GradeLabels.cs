using ApecShield.Application.Common;

namespace ApecShield.Infrastructure.Gradebook;

/// <summary>Localised gradebook and grade texts (en / ru / kk), shared by the XLSX export and the PDF documents.</summary>
internal sealed record GradeLabels(
    string GradebookSheet,
    string Student,
    string UserName,
    string Group,
    string WeightedTotal,
    string Adjusted,
    string Final,
    string Letter,
    string Gpa,
    string Traditional,
    string Comment,
    string NotFinal,
    IReadOnlyList<string> TraditionalNames)
{
    private static readonly GradeLabels English = new("Gradebook", "Student", "Username", "Group", "Weighted total, %", "Adjusted, %",
        "Final, %", "Letter", "GPA", "Traditional grade", "Comment", "Not final: the weights do not sum to 100%.",
        ["", "Unsatisfactory (1)", "Unsatisfactory (2)", "Satisfactory (3)", "Good (4)", "Excellent (5)"]);

    private static readonly GradeLabels Russian = new("Журнал", "Студент", "Логин", "Группа", "Взвешенный итог, %", "Поправка, %",
        "Итог, %", "Буква", "GPA", "Традиционная оценка", "Комментарий", "Не итоговый: сумма весов не равна 100%.",
        ["", "Неудовлетворительно (1)", "Неудовлетворительно (2)", "Удовлетворительно (3)", "Хорошо (4)", "Отлично (5)"]);

    private static readonly GradeLabels Kazakh = new("Журнал", "Студент", "Логин", "Топ", "Салмақталған қорытынды, %", "Түзету, %",
        "Қорытынды, %", "Әріп", "GPA", "Дәстүрлі баға", "Түсініктеме", "Қорытынды емес: салмақтар қосындысы 100% емес.",
        ["", "Қанағаттанарлықсыз (1)", "Қанағаттанарлықсыз (2)", "Қанағаттанарлық (3)", "Жақсы (4)", "Өте жақсы (5)"]);

    public static GradeLabels For(string? language) => language switch
    {
        LanguageCodes.Russian => Russian,
        LanguageCodes.Kazakh => Kazakh,
        _ => English,
    };

    public string TraditionalName(int grade) => grade is >= 1 and <= 5 ? TraditionalNames[grade] : string.Empty;
}
