namespace ApecShield.Domain.Questions;

/// <summary>
/// Alternative text of question images (spec §14 #13): 5–250 characters, required whenever a question has an image.
/// Importers that receive an image without usable text store <see cref="AltTextPlaceholder"/> and warn: the teacher must
/// replace it before the test can be published.
/// </summary>
public static class QuestionImageRules
{
    public const string AltTextRequiredCode = "IMAGE_ALT_TEXT_REQUIRED";
    public const string AltTextMissingNote = "IMAGE_ALT_TEXT_MISSING";
    public const string AltTextPlaceholder = "[Describe this image]";
    public const int MinAltText = 5;
    public const int MaxAltText = 250;

    /// <summary>True when an image has real alternative text (not missing, not the import placeholder, within limits).</summary>
    public static bool HasUsableAltText(Guid? imageFileId, string? altText) =>
        imageFileId is null || (IsUsable(altText));

    public static bool IsUsable(string? altText) =>
        altText is not null && !string.Equals(altText.Trim(), AltTextPlaceholder, StringComparison.Ordinal)
        && altText.Trim().Length is >= MinAltText and <= MaxAltText;
}
