namespace ApecShield.Infrastructure.Interop.ApecJson;

/// <summary>The root of an <c>.asq.json</c> file.</summary>
internal sealed record ApecJsonDocument(string Format, int Version, IReadOnlyList<ApecJsonQuestion> Questions)
{
    public const string FormatName = "apec-shield-questions";
    public const int CurrentVersion = 1;
}
