namespace ApecShield.Application.Features.Interop;

/// <summary>Question exchange formats (BE10 §4).</summary>
public enum QuestionFormat
{
    /// <summary>APEC Shield JSON (<c>.asq.json</c>), or a zip with <c>questions.asq.json</c> and images. Import and export, lossless.</summary>
    ApecJson = 0,

    /// <summary>Moodle XML (Moodle 3.x/4.x question bank export). Import and export.</summary>
    MoodleXml = 1,

    /// <summary>GIFT text format. Import and export.</summary>
    Gift = 2,

    /// <summary>Aiken text format (single choice only). Import only.</summary>
    Aiken = 3,

    /// <summary>IMS QTI 2.1 content package (zip with <c>imsmanifest.xml</c>). Import and export.</summary>
    Qti21 = 4,
}
