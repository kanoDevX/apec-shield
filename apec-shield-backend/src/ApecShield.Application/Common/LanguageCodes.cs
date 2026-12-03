using ApecShield.Domain.Common;

namespace ApecShield.Application.Common;

/// <summary>ISO 639-1 codes of the supported UI/test languages and their mapping to <see cref="ContentLanguage"/>.</summary>
public static class LanguageCodes
{
    public const string English = "en";
    public const string Russian = "ru";
    public const string Kazakh = "kk";

    public static readonly IReadOnlyList<string> Supported = [English, Russian, Kazakh];

    public static bool IsSupported(string? code) => code is English or Russian or Kazakh;

    public static ContentLanguage ToContentLanguage(string code) => code switch
    {
        Russian => ContentLanguage.Ru,
        Kazakh => ContentLanguage.Kk,
        _ => ContentLanguage.En,
    };

    public static string FromContentLanguage(ContentLanguage language) => language switch
    {
        ContentLanguage.Ru => Russian,
        ContentLanguage.Kk => Kazakh,
        _ => English,
    };
}
