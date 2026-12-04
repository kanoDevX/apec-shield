namespace ApecShield.Application.Features.Grading;

/// <summary>How strictly a free-text answer is compared with the accepted answers.</summary>
/// <param name="CaseSensitive">Compare letter case.</param>
/// <param name="IgnoreDiacritics">Remove accents (Kazakh letters are base letters and stay).</param>
/// <param name="IgnorePunctuation">Remove punctuation; dashes become spaces.</param>
/// <param name="TreatYoAsYe">Fold Ё/ё into Е/е.</param>
public readonly record struct TextMatchOptions(
    bool CaseSensitive = false,
    bool IgnoreDiacritics = false,
    bool IgnorePunctuation = false,
    bool TreatYoAsYe = false);
