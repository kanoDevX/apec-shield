using ApecShield.Application.Common;

namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>Texts of the official documents in English, Russian and Kazakh. A missing key falls back to English.</summary>
internal sealed class DocumentText
{
    public const string DocumentNumber = "DocumentNumber";
    public const string IssuedAt = "IssuedAt";
    public const string IssuedBy = "IssuedBy";
    public const string VerifyAt = "VerifyAt";
    public const string Page = "Page";
    public const string ExamRecordTitle = "ExamRecordTitle";
    public const string StudentSheetTitle = "StudentSheetTitle";
    public const string IncidentTitle = "IncidentTitle";
    public const string Semester = "Semester";
    public const string Module = "Module";
    public const string Test = "Test";
    public const string Teachers = "Teachers";
    public const string ExamDate = "ExamDate";
    public const string Student = "Student";
    public const string UserName = "UserName";
    public const string Group = "Group";
    public const string Score = "Score";
    public const string Percent = "Percent";
    public const string Letter = "Letter";
    public const string Traditional = "Traditional";
    public const string Status = "Status";
    public const string Totals = "Totals";
    public const string StudentsTotal = "StudentsTotal";
    public const string Present = "Present";
    public const string Absent = "Absent";
    public const string Average = "Average";
    public const string SignTeacher = "SignTeacher";
    public const string SignHead = "SignHead";
    public const string SignStudent = "SignStudent";
    public const string SignCommission = "SignCommission";
    public const string StatusCompleted = "StatusCompleted";
    public const string StatusTerminated = "StatusTerminated";
    public const string StatusAbsent = "StatusAbsent";
    public const string StatusPending = "StatusPending";
    public const string StatusInProgress = "StatusInProgress";
    public const string Weight = "Weight";
    public const string Date = "Date";
    public const string FinalGrade = "FinalGrade";
    public const string Gpa = "Gpa";
    public const string Scope = "Scope";
    public const string WholeModule = "WholeModule";
    public const string Attempt = "Attempt";
    public const string Started = "Started";
    public const string Ended = "Ended";
    public const string EndReason = "EndReason";
    public const string Violations = "Violations";
    public const string Timeline = "Timeline";
    public const string Time = "Time";
    public const string Event = "Event";
    public const string Detail = "Detail";
    public const string EventStart = "EventStart";
    public const string EventRestore = "EventRestore";
    public const string EventEnd = "EventEnd";
    public const string AiTitle = "AiTitle";
    public const string AiAdvisory = "AiAdvisory";
    public const string RiskLevel = "RiskLevel";
    public const string Signals = "Signals";
    public const string NoAi = "NoAi";
    public const string VerdictTitle = "VerdictTitle";
    public const string Verdict = "Verdict";
    public const string Note = "Note";
    public const string ExplanationTitle = "ExplanationTitle";
    public const string Restorations = "Restorations";

    private static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        [DocumentNumber] = "Document No.", [IssuedAt] = "Issued", [IssuedBy] = "Issued by", [VerifyAt] = "Verify", [Page] = "Page",
        [ExamRecordTitle] = "Exam record sheet", [StudentSheetTitle] = "Student result sheet", [IncidentTitle] = "Violation incident report",
        [Semester] = "Semester", [Module] = "Module", [Test] = "Test", [Teachers] = "Teacher(s)", [ExamDate] = "Exam date",
        [Student] = "Student", [UserName] = "Username", [Group] = "Group", [Score] = "Score", [Percent] = "%", [Letter] = "Letter",
        [Traditional] = "Traditional grade", [Status] = "Status", [Totals] = "Totals", [StudentsTotal] = "Students",
        [Present] = "Took the test", [Absent] = "Absent", [Average] = "Average, %", [SignTeacher] = "Teacher",
        [SignHead] = "Head of department", [SignStudent] = "Student", [SignCommission] = "Chair of the disciplinary commission",
        [StatusCompleted] = "Completed", [StatusTerminated] = "Terminated", [StatusAbsent] = "Absent", [StatusPending] = "Grading pending",
        [StatusInProgress] = "In progress", [Weight] = "Weight, %", [Date] = "Date", [FinalGrade] = "Final grade", [Gpa] = "GPA",
        [Scope] = "Scope", [WholeModule] = "Whole module", [Attempt] = "Attempt", [Started] = "Started", [Ended] = "Ended",
        [EndReason] = "End reason", [Violations] = "Violations", [Timeline] = "Attempt timeline (server time)", [Time] = "Time",
        [Event] = "Event", [Detail] = "Details", [EventStart] = "Attempt started", [EventRestore] = "Access restored",
        [EventEnd] = "Attempt ended", [AiTitle] = "AI integrity analysis — advisory",
        [AiAdvisory] = "Advisory only: the AI does not decide. The teacher's verdict below is authoritative.",
        [RiskLevel] = "Risk level", [Signals] = "Signals", [NoAi] = "No AI analysis was made for this attempt.",
        [VerdictTitle] = "Teacher verdict", [Verdict] = "Verdict", [Note] = "Note", [ExplanationTitle] = "Student's explanation",
        [Restorations] = "Restorations",
        ["Risk.Low"] = "Low", ["Risk.Medium"] = "Medium", ["Risk.High"] = "High",
        ["Verdict.None"] = "Not reviewed", ["Verdict.Cleared"] = "Cleared", ["Verdict.Confirmed"] = "Violation confirmed",
        ["Action.Logged"] = "logged", ["Action.Warned"] = "warning", ["Action.Terminated"] = "attempt terminated",
        ["Restore.ResumeSameAttempt"] = "resume the same attempt", ["Restore.GrantNewAttempt"] = "new attempt granted",
        ["Violation.TabHidden"] = "Switched tab", ["Violation.WindowBlur"] = "Left the window", ["Violation.FullscreenExit"] = "Left full screen",
        ["Violation.PageUnload"] = "Closed or reloaded the page", ["Violation.MultipleSessions"] = "Second session",
        ["Violation.HeartbeatLost"] = "Connection lost", ["Violation.ExtendedDisplay"] = "Second display",
        ["Violation.BlockedShortcut"] = "Blocked shortcut", ["Violation.ClipboardAttempt"] = "Copy / paste attempt",
        ["Violation.ClientTampering"] = "Client tampering", ["Violation.DevToolsSuspected"] = "Developer tools suspected",
        ["Violation.BriefFocusLoss"] = "Brief focus loss", ["Violation.NetworkNotAllowed"] = "Network not allowed",
        ["Violation.NetworkChanged"] = "Network changed", ["Violation.AnswerTooFast"] = "Answer too fast",
        ["Violation.UnservedQuestionAnswer"] = "Answer to an unserved question", ["Violation.ClockDrift"] = "Clock drift",
    };

    private static readonly Dictionary<string, string> Russian = new(StringComparer.Ordinal)
    {
        [DocumentNumber] = "Документ №", [IssuedAt] = "Выдан", [IssuedBy] = "Выдал", [VerifyAt] = "Проверка", [Page] = "Страница",
        [ExamRecordTitle] = "Экзаменационная ведомость", [StudentSheetTitle] = "Лист результатов студента",
        [IncidentTitle] = "Акт о нарушении", [Semester] = "Семестр", [Module] = "Модуль", [Test] = "Тест",
        [Teachers] = "Преподаватель(и)", [ExamDate] = "Дата экзамена", [Student] = "Студент", [UserName] = "Логин", [Group] = "Группа",
        [Score] = "Баллы", [Percent] = "%", [Letter] = "Буква", [Traditional] = "Традиционная оценка", [Status] = "Статус",
        [Totals] = "Итоги", [StudentsTotal] = "Студентов", [Present] = "Сдавали", [Absent] = "Не явились", [Average] = "Средний, %",
        [SignTeacher] = "Преподаватель", [SignHead] = "Заведующий отделением", [SignStudent] = "Студент",
        [SignCommission] = "Председатель дисциплинарной комиссии", [StatusCompleted] = "Завершён", [StatusTerminated] = "Прерван",
        [StatusAbsent] = "Не явился", [StatusPending] = "Ожидает проверки", [StatusInProgress] = "Идёт", [Weight] = "Вес, %",
        [Date] = "Дата", [FinalGrade] = "Итоговая оценка", [Gpa] = "GPA", [Scope] = "Охват", [WholeModule] = "Весь модуль",
        [Attempt] = "Попытка", [Started] = "Начало", [Ended] = "Окончание", [EndReason] = "Причина окончания",
        [Violations] = "Нарушения", [Timeline] = "Хронология попытки (время сервера)", [Time] = "Время", [Event] = "Событие",
        [Detail] = "Подробности", [EventStart] = "Попытка начата", [EventRestore] = "Доступ восстановлен", [EventEnd] = "Попытка завершена",
        [AiTitle] = "Анализ честности ИИ — рекомендательный",
        [AiAdvisory] = "Только рекомендация: ИИ ничего не решает. Решающим является вердикт преподавателя ниже.",
        [RiskLevel] = "Уровень риска", [Signals] = "Сигналы", [NoAi] = "Анализ ИИ для этой попытки не проводился.",
        [VerdictTitle] = "Вердикт преподавателя", [Verdict] = "Вердикт", [Note] = "Примечание",
        [ExplanationTitle] = "Объяснение студента", [Restorations] = "Восстановления",
        ["Risk.Low"] = "Низкий", ["Risk.Medium"] = "Средний", ["Risk.High"] = "Высокий",
        ["Verdict.None"] = "Не рассмотрено", ["Verdict.Cleared"] = "Нарушение не подтверждено", ["Verdict.Confirmed"] = "Нарушение подтверждено",
        ["Action.Logged"] = "записано", ["Action.Warned"] = "предупреждение", ["Action.Terminated"] = "попытка прервана",
        ["Restore.ResumeSameAttempt"] = "продолжение той же попытки", ["Restore.GrantNewAttempt"] = "выдана новая попытка",
        ["Violation.TabHidden"] = "Переключение вкладки", ["Violation.WindowBlur"] = "Уход из окна",
        ["Violation.FullscreenExit"] = "Выход из полноэкранного режима", ["Violation.PageUnload"] = "Закрытие или перезагрузка страницы",
        ["Violation.MultipleSessions"] = "Второй сеанс", ["Violation.HeartbeatLost"] = "Потеря связи",
        ["Violation.ExtendedDisplay"] = "Второй монитор", ["Violation.BlockedShortcut"] = "Запрещённое сочетание клавиш",
        ["Violation.ClipboardAttempt"] = "Попытка копирования / вставки", ["Violation.ClientTampering"] = "Вмешательство в клиент",
        ["Violation.DevToolsSuspected"] = "Подозрение на инструменты разработчика", ["Violation.BriefFocusLoss"] = "Кратковременная потеря фокуса",
        ["Violation.NetworkNotAllowed"] = "Недопустимая сеть", ["Violation.NetworkChanged"] = "Смена сети",
        ["Violation.AnswerTooFast"] = "Слишком быстрый ответ", ["Violation.UnservedQuestionAnswer"] = "Ответ на невыданный вопрос",
        ["Violation.ClockDrift"] = "Расхождение часов",
    };

    private static readonly Dictionary<string, string> Kazakh = new(StringComparer.Ordinal)
    {
        [DocumentNumber] = "Құжат №", [IssuedAt] = "Берілген күні", [IssuedBy] = "Берген", [VerifyAt] = "Тексеру", [Page] = "Бет",
        [ExamRecordTitle] = "Емтихан ведомосы", [StudentSheetTitle] = "Студент нәтижелерінің парағы",
        [IncidentTitle] = "Бұзушылық туралы акт", [Semester] = "Семестр", [Module] = "Модуль", [Test] = "Тест",
        [Teachers] = "Оқытушы(лар)", [ExamDate] = "Емтихан күні", [Student] = "Студент", [UserName] = "Логин", [Group] = "Топ",
        [Score] = "Балл", [Percent] = "%", [Letter] = "Әріп", [Traditional] = "Дәстүрлі баға", [Status] = "Күйі",
        [Totals] = "Қорытынды", [StudentsTotal] = "Студенттер", [Present] = "Тапсырды", [Absent] = "Келмеді", [Average] = "Орташа, %",
        [SignTeacher] = "Оқытушы", [SignHead] = "Бөлім меңгерушісі", [SignStudent] = "Студент",
        [SignCommission] = "Тәртіптік комиссия төрағасы", [StatusCompleted] = "Аяқталды", [StatusTerminated] = "Тоқтатылды",
        [StatusAbsent] = "Келмеді", [StatusPending] = "Тексеруді күтуде", [StatusInProgress] = "Жүріп жатыр", [Weight] = "Салмағы, %",
        [Date] = "Күні", [FinalGrade] = "Қорытынды баға", [Gpa] = "GPA", [Scope] = "Қамту", [WholeModule] = "Бүкіл модуль",
        [Attempt] = "Әрекет", [Started] = "Басталуы", [Ended] = "Аяқталуы", [EndReason] = "Аяқталу себебі",
        [Violations] = "Бұзушылықтар", [Timeline] = "Әрекет хронологиясы (сервер уақыты)", [Time] = "Уақыты", [Event] = "Оқиға",
        [Detail] = "Толығырақ", [EventStart] = "Әрекет басталды", [EventRestore] = "Қолжетімділік қалпына келтірілді",
        [EventEnd] = "Әрекет аяқталды", [AiTitle] = "ЖИ адалдық талдауы — ұсыныс ретінде",
        [AiAdvisory] = "Тек ұсыныс: ЖИ шешім қабылдамайды. Төмендегі оқытушы шешімі негізгі болып табылады.",
        [RiskLevel] = "Тәуекел деңгейі", [Signals] = "Белгілер", [NoAi] = "Бұл әрекетке ЖИ талдауы жасалмаған.",
        [VerdictTitle] = "Оқытушы шешімі", [Verdict] = "Шешім", [Note] = "Ескертпе", [ExplanationTitle] = "Студенттің түсініктемесі",
        [Restorations] = "Қалпына келтірулер",
        ["Risk.Low"] = "Төмен", ["Risk.Medium"] = "Орташа", ["Risk.High"] = "Жоғары",
        ["Verdict.None"] = "Қаралмаған", ["Verdict.Cleared"] = "Бұзушылық расталмады", ["Verdict.Confirmed"] = "Бұзушылық расталды",
        ["Action.Logged"] = "тіркелді", ["Action.Warned"] = "ескерту", ["Action.Terminated"] = "әрекет тоқтатылды",
        ["Restore.ResumeSameAttempt"] = "сол әрекетті жалғастыру", ["Restore.GrantNewAttempt"] = "жаңа әрекет берілді",
        ["Violation.TabHidden"] = "Қойындыны ауыстыру", ["Violation.WindowBlur"] = "Терезеден шығу",
        ["Violation.FullscreenExit"] = "Толық экраннан шығу", ["Violation.PageUnload"] = "Бетті жабу немесе қайта жүктеу",
        ["Violation.MultipleSessions"] = "Екінші сеанс", ["Violation.HeartbeatLost"] = "Байланыс үзілді",
        ["Violation.ExtendedDisplay"] = "Екінші монитор", ["Violation.BlockedShortcut"] = "Тыйым салынған пернелер тіркесімі",
        ["Violation.ClipboardAttempt"] = "Көшіру / қою әрекеті", ["Violation.ClientTampering"] = "Клиентке араласу",
        ["Violation.DevToolsSuspected"] = "Әзірлеуші құралдарына күдік", ["Violation.BriefFocusLoss"] = "Фокустың қысқа жоғалуы",
        ["Violation.NetworkNotAllowed"] = "Рұқсат етілмеген желі", ["Violation.NetworkChanged"] = "Желі ауысты",
        ["Violation.AnswerTooFast"] = "Тым жылдам жауап", ["Violation.UnservedQuestionAnswer"] = "Берілмеген сұраққа жауап",
        ["Violation.ClockDrift"] = "Сағаттың сәйкессіздігі",
    };

    private readonly Dictionary<string, string> _texts;

    private DocumentText(Dictionary<string, string> texts, string language)
    {
        _texts = texts;
        Language = language;
    }

    public string Language { get; }

    public string this[string key] => _texts.GetValueOrDefault(key) ?? English.GetValueOrDefault(key) ?? key;

    public static DocumentText For(string? language) => language switch
    {
        LanguageCodes.Russian => new DocumentText(Russian, LanguageCodes.Russian),
        LanguageCodes.Kazakh => new DocumentText(Kazakh, LanguageCodes.Kazakh),
        _ => new DocumentText(English, LanguageCodes.English),
    };

    /// <summary>A localised enum value (<c>Risk.High</c>, <c>Violation.TabHidden</c>, …), or its name.</summary>
    public string Of<TEnum>(string prefix, TEnum value)
        where TEnum : struct, Enum => this[$"{prefix}.{value}"];
}
