namespace ApecShield.Domain.Documents;

/// <summary>Official PDF documents (F12).</summary>
public enum DocumentKind
{
    /// <summary>Exam record sheet (экзаменационная ведомость / емтихан ведомосы) of one test.</summary>
    ExamRecordSheet = 1,

    /// <summary>One student's results: one test or the whole module.</summary>
    StudentResultSheet = 2,

    /// <summary>Violation incident report of one attempt, for the disciplinary commission.</summary>
    IncidentReport = 3,
}
