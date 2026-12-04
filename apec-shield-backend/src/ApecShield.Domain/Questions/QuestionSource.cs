namespace ApecShield.Domain.Questions;

public enum QuestionSource
{
    Manual = 0,
    AiImport = 1,

    /// <summary>Imported from a file (APEC JSON, Moodle XML, GIFT, Aiken, QTI).</summary>
    FileImport = 2,
}
